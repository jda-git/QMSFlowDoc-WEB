using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using PdfSharp.Pdf.IO;
using QMSFlowDoc.Application.Services.Identity;
using QMSFlowDoc.Domain.Entities;
using QMSFlowDoc.Domain.Identity;
using QMSFlowDoc.Infrastructure.Persistence;
using QMSFlowDoc.Web.Services;

namespace QMSFlowDoc.Tests.Compliance;

public sealed class PortfolioRecordTests : IDisposable
{
    private const string Password = "QA-Only-NotARealCredential123!";
    private readonly SqliteConnection connection = new("Data Source=:memory:");
    private readonly DbContextOptions<QmsDbContext> options;
    private readonly QmsDbContext identityDb;
    private readonly UserManager<ApplicationUser> users;
    private readonly ApplicationUser account = new() { Id = Guid.NewGuid(), UserName = "portfolio.qa", FullName = "Calidad QA" };
    private readonly ClaimsPrincipal principal;
    private readonly StubPermissions permission = new();
    private readonly PortfolioRecordService service;
    private readonly Guid staffId = Guid.NewGuid(), methodId = Guid.NewGuid();
    private readonly Dictionary<string, Guid> documents = new();

    public PortfolioRecordTests()
    {
        connection.Open(); options = new DbContextOptionsBuilder<QmsDbContext>().UseSqlite(connection).Options;
        identityDb = new(options); identityDb.Database.EnsureCreated();
        users = new(new UserStore<ApplicationUser, ApplicationRole, QmsDbContext, Guid>(identityDb), Options.Create(new IdentityOptions()),
            new PasswordHasher<ApplicationUser>(), [], [], new UpperInvariantLookupNormalizer(), new IdentityErrorDescriber(), null!, NullLogger<UserManager<ApplicationUser>>.Instance);
        Assert.True(users.CreateAsync(account, Password).GetAwaiter().GetResult().Succeeded);
        var qualityRole = new ApplicationRole("Responsable calidad") { Id = Guid.NewGuid(), NormalizedName = "RESPONSABLE CALIDAD" };
        identityDb.Roles.Add(qualityRole); identityDb.UserRoles.Add(new IdentityUserRole<Guid> { RoleId = qualityRole.Id, UserId = account.Id });
        identityDb.StaffProfiles.Add(new StaffProfile { Id = staffId, UserId = account.Id });
        identityDb.Methods.Add(new Method { Id = methodId, Code = "CIT-QA-01", Name = "Subpoblaciones QA", Status = MethodStatus.ACTIVE, CurrentVersion = "1.0", CreatedAt = DateTime.UtcNow });
        identityDb.MethodVersions.Add(new MethodVersion { Id = Guid.NewGuid(), MethodId = methodId, Version = "1.0", Status = "APPROVED", ApprovedBy = "QA", ApprovedAt = DateTime.UtcNow });
        foreach (var code in new[] { "ANX-CIT-006", "ANX-CIT-007", "ANX-CIT-008", "ANX-CIT-010", "ACR-QA-001" })
        {
            var doc = new Document { Id = Guid.NewGuid(), DocCode = code, Title = "SIMULACRO " + code, Status = DocumentStatus.APPROVED };
            var version = new DocumentVersion { Id = Guid.NewGuid(), DocumentId = doc.Id, VersionLabel = "1.0", IsCurrent = true, MimeType = "application/pdf", FileName = code + ".pdf", Sha256 = new string('c', 64) };
            doc.Versions.Add(version); identityDb.Documents.Add(doc); documents.Add(code, version.Id);
        }
        identityDb.SaveChanges(); principal = new(new ClaimsIdentity(new[] { new Claim(ClaimTypes.NameIdentifier, account.Id.ToString()) }, "test"));
        var factory = new Factory(options); service = new(factory, new ControlledRecordAccessService(factory, permission), users);
    }

    [Fact]
    public async Task PageLoadQueriesExecuteOnSqliteAndStaffAreActiveAndSorted()
    {
        await using (var db = new QmsDbContext(options))
        {
            var first = new ApplicationUser { Id = Guid.NewGuid(), UserName = "ana.qa", FullName = "Ana QA" };
            var inactive = new ApplicationUser { Id = Guid.NewGuid(), UserName = "inactive.qa", FullName = "Inactivo QA", IsActive = false };
            db.Users.AddRange(first, inactive);
            db.StaffProfiles.AddRange(new StaffProfile { Id = Guid.NewGuid(), UserId = first.Id },
                new StaffProfile { Id = Guid.NewGuid(), UserId = inactive.Id },
                new StaffProfile { Id = Guid.NewGuid(), UserId = account.Id, IsActive = false },
                new StaffProfile { Id = Guid.NewGuid(), UserId = null });
            await db.SaveChangesAsync();
        }
        Assert.NotNull(await service.AccessAsync(principal));
        Assert.Empty(await service.ListAsync(principal));
        Assert.Single(await service.MethodsAsync(principal));
        Assert.Equal(new[] { "Ana QA", "Calidad QA" }, (await service.StaffAsync(principal)).Select(s => s.Name));
        Assert.Equal(5, (await service.DocumentsAsync(principal)).Count);
    }

    [Fact]
    public async Task AnnualApprovalFreezesReviewedSourcesWithoutChangingMethods()
    {
        var record = await EvaluatedAsync(PortfolioRecordKind.ANNUAL_REVIEW); var p = PortfolioData.Read(record);
        Assert.Equal(PortfolioRecordStatus.APPROVED, record.Status); Assert.Equal(account.Id, record.ApprovedByUserId);
        Assert.Contains("Responsable calidad", record.ApprovalNotes);
        Assert.Contains("ANX-CIT-008", p.DocumentsSnapshot); Assert.Contains(new string('c', 64), p.DocumentsSnapshot);
        Assert.Contains("Subpoblaciones QA", p.Items.Single().MethodSnapshot); Assert.Contains("APPROVED", p.Items.Single().MethodSnapshot);
        Assert.Equal("Calidad QA", p.Items.Single().OwnerName); Assert.Contains("Responsable técnico", p.ParticipantsSnapshot);
        await using var db = new QmsDbContext(options); Assert.Equal(MethodStatus.ACTIVE, (await db.Methods.SingleAsync()).Status);
    }

    [Fact]
    public async Task DraftAllowsIncompleteEvaluationButApprovalRejectsIt()
    {
        var p = new PortfolioPayload { Items = new() { new() { Code = "NEW-QA", Name = "Propuesta", Matrix = "MO" } } };
        var id = await service.SaveDraftAsync(principal, Input(), p, "Preparación"); var record = await service.GetAsync(principal, id);
        await Assert.ThrowsAsync<ControlledRecordValidationException>(() => service.ApproveAsync(principal, id, record.RevisionToken, Password, "Conforme"));
        Assert.Equal(PortfolioRecordStatus.DRAFT, (await service.GetAsync(principal, id)).Status);
    }

    [Fact]
    public async Task AnnualReviewCannotOmitActiveMethods()
    {
        var p = Payload(); p.Items[0].MethodId = null;
        var id = await service.SaveDraftAsync(principal, Input(), p, "Alta"); var record = await service.GetAsync(principal, id);
        var ex = await Assert.ThrowsAsync<ControlledRecordValidationException>(() => service.ApproveAsync(principal, id, record.RevisionToken, Password, "Conforme"));
        Assert.Contains("CIT-QA-01", ex.Message);
    }

    [Fact]
    public async Task DatesParticipantsAndDuplicateMatricesAreValidated()
    {
        var p = Payload(); p.Items.Add(JsonSerializer.Deserialize<PortfolioReviewItem>(JsonSerializer.Serialize(p.Items[0]))!);
        await Assert.ThrowsAsync<ControlledRecordValidationException>(() => service.SaveDraftAsync(principal, Input(), p, "Alta"));
        foreach (var mutate in new Action<PortfolioPayload>[] { x => x.NextReviewDate = DateTime.Today.AddYears(2), x => x.PeriodTo = DateTime.Today.AddDays(1), x => x.ReviewDate = DateTime.Today.AddDays(1), x => x.ClinicalLeadStaffId = null })
        {
            p = Payload(); mutate(p); var id = await service.SaveDraftAsync(principal, Input(), p, "Alta"); var record = await service.GetAsync(principal, id);
            await Assert.ThrowsAsync<ControlledRecordValidationException>(() => service.ApproveAsync(principal, id, record.RevisionToken, Password, "Conforme"));
        }
    }

    [Fact]
    public async Task MasterDocumentMustBeApprovedCurrentAnx008()
    {
        var p = Payload(); p.MasterDocumentVersionId = documents["ANX-CIT-006"];
        var id = await service.SaveDraftAsync(principal, Input(), p, "Alta"); var record = await service.GetAsync(principal, id);
        await Assert.ThrowsAsync<ControlledRecordValidationException>(() => service.ApproveAsync(principal, id, record.RevisionToken, Password, "Conforme"));
        p.MasterDocumentVersionId = documents["ANX-CIT-008"]; await service.SaveDraftAsync(principal, record, p, "Corregir fuente");
        await using var db = new QmsDbContext(options); var version = await db.DocumentVersions.SingleAsync(v => v.Id == documents["ANX-CIT-008"]); version.IsCurrent = false; await db.SaveChangesAsync();
        record = await service.GetAsync(principal, id);
        await Assert.ThrowsAsync<ControlledRecordValidationException>(() => service.ApproveAsync(principal, id, record.RevisionToken, Password, "Conforme"));
    }

    [Fact]
    public async Task AvailabilityEvaluationAndAccreditationRemainIndependent()
    {
        var p = Payload(); p.Items[0].Before.Availability = p.Items[0].After.Availability = ServiceAvailability.ACT;
        p.Items[0].Before.Evaluation = p.Items[0].After.Evaluation = ServiceEvaluation.PENDING_CHECK;
        var id = await service.SaveDraftAsync(principal, Input(), p, "Contraste documental"); var record = await service.GetAsync(principal, id);
        await service.ApproveAsync(principal, id, record.RevisionToken, Password, "Estado real contrastado con fuente maestra");
        var state = PortfolioData.Read(await service.GetAsync(principal, id)).Items.Single().Before;
        Assert.Equal(ServiceAvailability.ACT, state.Availability); Assert.Equal(ServiceEvaluation.PENDING_CHECK, state.Evaluation); Assert.Equal(ServiceAccreditation.NAC, state.Accreditation);
    }

    [Fact]
    public async Task AccreditationRequiresControlledGrantEvidence()
    {
        var p = Payload(); p.Items[0].Action = PortfolioAction.ACCREDITATION_PLAN; p.Items[0].After.Accreditation = ServiceAccreditation.ACR;
        var id = await service.SaveDraftAsync(principal, Input(PortfolioRecordKind.CHANGE_CONTROL), p, "Alta"); var record = await service.GetAsync(principal, id);
        await Assert.ThrowsAsync<ControlledRecordValidationException>(() => service.ApproveAsync(principal, id, record.RevisionToken, Password, "Conforme"));
        p.Items[0].After.AccreditationEvidenceVersionId = documents["ACR-QA-001"]; await service.SaveDraftAsync(principal, record, p, "Añadir concesión");
        record = await service.GetAsync(principal, id); await service.ApproveAsync(principal, id, record.RevisionToken, Password, "Concesión contrastada");
        Assert.Contains("ACR-QA-001", PortfolioData.Read(await service.GetAsync(principal, id)).Items[0].After.AccreditationEvidenceSnapshot);
    }

    [Fact]
    public async Task MaintainingServiceCannotHideStateChange()
    {
        var p = Payload(); p.Items[0].After.Availability = ServiceAvailability.SUS;
        var id = await service.SaveDraftAsync(principal, Input(), p, "Alta"); var record = await service.GetAsync(principal, id);
        await Assert.ThrowsAsync<ControlledRecordValidationException>(() => service.ApproveAsync(principal, id, record.RevisionToken, Password, "Conforme"));
    }

    [Fact]
    public async Task ApprovalIgnoresSpoofedMetadataAndDraftCannotOverwriteEvaluatedRecord()
    {
        var input = Input(); input.Status = PortfolioRecordStatus.CLOSED; input.ApprovedByName = "spoof"; input.ClosedAt = DateTime.UtcNow;
        var p = Payload(); p.ParticipantsSnapshot = p.DocumentsSnapshot = "spoof"; p.Items[0].OwnerName = p.Items[0].MethodSnapshot = "spoof";
        var id = await service.SaveDraftAsync(principal, input, p, "Alta"); var record = await service.GetAsync(principal, id);
        Assert.Equal(PortfolioRecordStatus.DRAFT, record.Status); Assert.Null(record.ApprovedByName); Assert.Null(record.ClosedAt); Assert.Null(PortfolioData.Read(record).DocumentsSnapshot);
        await service.ApproveAsync(principal, id, record.RevisionToken, Password, "Conforme"); record = await service.GetAsync(principal, id);
        await Assert.ThrowsAsync<ControlledRecordValidationException>(() => service.SaveDraftAsync(principal, record, p, "Sobrescribir"));
    }

    [Fact]
    public async Task ClosureNeedsAllReconciledAnnexesCommunicationAndEffectiveness()
    {
        var record = await EvaluatedAsync(); var close = Closure(); close.EvidenceVersionIds.Remove(documents["ANX-CIT-010"]);
        await Assert.ThrowsAsync<ControlledRecordValidationException>(() => service.CloseAsync(principal, record.Id, record.RevisionToken, close, Password));
        close = Closure(); close.CommunicationEvidence = "";
        await Assert.ThrowsAsync<ControlledRecordValidationException>(() => service.CloseAsync(principal, record.Id, record.RevisionToken, close, Password));
        close = Closure(); close.Verification = "";
        await Assert.ThrowsAsync<ControlledRecordValidationException>(() => service.CloseAsync(principal, record.Id, record.RevisionToken, close, Password));
        var original = record.PayloadJson; await service.CloseAsync(principal, record.Id, record.RevisionToken, Closure(), Password);
        record = await service.GetAsync(principal, record.Id); Assert.Equal(PortfolioRecordStatus.CLOSED, record.Status); Assert.Equal(original, record.PayloadJson);
        Assert.Contains("ANX-CIT-010", record.ClosureDocumentsSnapshot); Assert.Equal("Calidad QA", record.ClosedByName);
        await using var db = new QmsDbContext(options); var audit = await db.AuditLogs.SingleAsync(a => a.Action == "CLOSE"); Assert.NotNull(audit.BeforeSnapshot); Assert.NotNull(audit.AfterSnapshot);
    }

    [Fact]
    public async Task PendingDecisionCanBeReevaluatedWithoutLosingOriginal()
    {
        var record = await EvaluatedAsync(decision: PortfolioDecision.PENDING); var original = record.PayloadJson;
        await Assert.ThrowsAsync<ControlledRecordValidationException>(() => service.CloseAsync(principal, record.Id, record.RevisionToken, Closure(), Password));
        var nextId = await service.ReevaluateAsync(principal, record.Id, record.RevisionToken, "Resultados V/V recibidos");
        Assert.Equal(PortfolioRecordStatus.APPROVED, (await service.GetAsync(principal, record.Id)).Status);
        var next = await service.GetAsync(principal, nextId); var p = PortfolioData.Read(next); p.Decision = PortfolioDecision.APPROVED;
        await service.SaveDraftAsync(principal, next, p, "Actualizar decisión"); next = await service.GetAsync(principal, nextId);
        await service.ApproveAsync(principal, next.Id, next.RevisionToken, Password, "Evidencias evaluadas");
        var old = await service.GetAsync(principal, record.Id); next = await service.GetAsync(principal, nextId);
        Assert.Equal(PortfolioRecordStatus.SUPERSEDED, old.Status); Assert.Equal(original, old.PayloadJson);
        Assert.Equal(old.RecordNumber, next.RecordNumber); Assert.Equal(2, next.EvaluationVersion); Assert.Equal(old.Id, next.PreviousRecordId);
        await service.CloseAsync(principal, next.Id, next.RevisionToken, Closure(), Password);
    }

    [Fact]
    public async Task RejectedChangeCanBeArchivedWithoutPublishingNewAnnexes()
    {
        var record = await EvaluatedAsync(decision: PortfolioDecision.REJECTED); var close = Closure(); close.EvidenceVersionIds.Clear(); close.CommunicationEvidence = "";
        close.ReleaseVerification = "Cambio rechazado, no liberado ni implantado";
        await service.CloseAsync(principal, record.Id, record.RevisionToken, close, Password);
        Assert.Equal(PortfolioRecordStatus.CLOSED, (await service.GetAsync(principal, record.Id)).Status);
    }

    [Fact]
    public async Task RejectedDraftReevaluationDoesNotBlockAReplacementVersion()
    {
        var record = await EvaluatedAsync(decision: PortfolioDecision.PENDING);
        var nextId = await service.ReevaluateAsync(principal, record.Id, record.RevisionToken, "Primera reevaluación");
        var draft = await service.GetAsync(principal, nextId);
        await using var db = new QmsDbContext(options); var role = new ApplicationRole("Administrador") { Id = Guid.NewGuid(), NormalizedName = "ADMINISTRADOR" };
        db.Roles.Add(role); db.UserRoles.Add(new IdentityUserRole<Guid> { RoleId = role.Id, UserId = account.Id }); await db.SaveChangesAsync();
        await service.AnnulAsync(principal, draft.Id, draft.RevisionToken, "Reevaluación creada por error", Password);
        record = await service.GetAsync(principal, record.Id);
        var replacementId = await service.ReevaluateAsync(principal, record.Id, record.RevisionToken, "Reevaluación definitiva");
        var replacement = await service.GetAsync(principal, replacementId);
        Assert.Equal(3, replacement.EvaluationVersion); Assert.Equal(record.RecordNumber, replacement.RecordNumber);
        Assert.Equal(PortfolioRecordStatus.ANNULLED, (await service.GetAsync(principal, nextId)).Status);
    }

    [Fact]
    public async Task SubsequentSourceChangesDoNotRewriteHistoricalEvaluation()
    {
        var record = await EvaluatedAsync(); var original = record.PayloadJson; var hash = PortfolioData.DefinitionHash(record);
        await using var db = new QmsDbContext(options); var method = await db.Methods.SingleAsync(); method.Name = "Nombre futuro";
        var version = await db.DocumentVersions.SingleAsync(v => v.Id == documents["ANX-CIT-008"]); version.IsCurrent = false; await db.SaveChangesAsync();
        record = await service.GetAsync(principal, record.Id); Assert.Equal(original, record.PayloadJson); Assert.Equal(hash, PortfolioData.DefinitionHash(record));
        Assert.DoesNotContain("Nombre futuro", PortfolioData.Read(record).Items.Single().MethodSnapshot);
    }

    [Fact]
    public async Task StaleRevisionsWrongPasswordAndUnconfirmedUsersCannotMutate()
    {
        var record = await EvaluatedAsync();
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => service.CloseAsync(principal, record.Id, Guid.NewGuid(), Closure(), Password));
        await Assert.ThrowsAsync<ControlledRecordValidationException>(() => service.CloseAsync(principal, record.Id, record.RevisionToken, Closure(), "wrong"));
        await using var db = new QmsDbContext(options); var user = await db.Users.SingleAsync(); user.IsActive = false; await db.SaveChangesAsync();
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.CloseAsync(principal, record.Id, record.RevisionToken, Closure(), Password));
    }

    [Fact]
    public async Task ReadOnlyCannotWriteApproveCloseOrExport()
    {
        permission.Value = new(true, false, false, false, false, false);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.SaveDraftAsync(principal, Input(), Payload(), "Alta"));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ApproveAsync(principal, Guid.NewGuid(), Guid.NewGuid(), Password, "Conforme"));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.CloseAsync(principal, Guid.NewGuid(), Guid.NewGuid(), Closure(), Password));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.GetAsync(principal, Guid.NewGuid(), true));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.LogExportAsync(principal, Guid.Empty, "hash", "índice"));
    }

    [Fact]
    public async Task PasswordChangedElsewhereInvalidatesReauthenticationInOldCircuit()
    {
        var record = await EvaluatedAsync();
        await using var db = new QmsDbContext(options); var current = await db.Users.SingleAsync(); current.PasswordHash = users.PasswordHasher.HashPassword(current, "QA-Changed-Password123!"); await db.SaveChangesAsync();
        await Assert.ThrowsAsync<ControlledRecordValidationException>(() => service.CloseAsync(principal, record.Id, record.RevisionToken, Closure(), Password));
        Assert.Equal(PortfolioRecordStatus.APPROVED, (await service.GetAsync(principal, record.Id)).Status);
    }

    [Fact]
    public async Task LockoutAppliedElsewhereBlocksAnExistingCircuit()
    {
        var record = await EvaluatedAsync();
        await using var db = new QmsDbContext(options); var current = await db.Users.SingleAsync(); current.LockoutEnabled = true; current.LockoutEnd = DateTimeOffset.UtcNow.AddMinutes(5); await db.SaveChangesAsync();
        await Assert.ThrowsAsync<ControlledRecordValidationException>(() => service.CloseAsync(principal, record.Id, record.RevisionToken, Closure(), Password));
    }

    [Fact]
    public async Task AnnulmentRequiresDatabaseAdminAndRetainsEvidence()
    {
        var record = await EvaluatedAsync(); var original = record.PayloadJson;
        var forged = new ClaimsPrincipal(new ClaimsIdentity(principal.Claims.Append(new Claim(ClaimTypes.Role, "Administrador")), "test"));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.AnnulAsync(forged, record.Id, record.RevisionToken, "Error", Password));
        await using var db = new QmsDbContext(options); var role = new ApplicationRole("Administrador") { Id = Guid.NewGuid(), NormalizedName = "ADMINISTRADOR" };
        db.Roles.Add(role); db.UserRoles.Add(new IdentityUserRole<Guid> { RoleId = role.Id, UserId = account.Id }); await db.SaveChangesAsync();
        await service.AnnulAsync(principal, record.Id, record.RevisionToken, "Error documental detectado", Password); record = await service.GetAsync(principal, record.Id);
        Assert.Equal(PortfolioRecordStatus.ANNULLED, record.Status); Assert.Equal(original, record.PayloadJson); Assert.NotNull(record.ApprovedAt);
    }

    [Fact]
    public async Task PdfsContainAnnualChangeAndFilteredIndex()
    {
        var annual = await EvaluatedAsync(PortfolioRecordKind.ANNUAL_REVIEW); var change = await EvaluatedAsync();
        await service.CloseAsync(principal, change.Id, change.RevisionToken, Closure(), Password); change = await service.GetAsync(principal, change.Id);
        var pdf = new PortfolioPdfService(); var files = new Dictionary<string, byte[]>
        {
            ["cartera-revision-anual.pdf"] = pdf.Record(annual, "Citometría - SIMULACRO"),
            ["cartera-cambio.pdf"] = pdf.Record(change, "Citometría - SIMULACRO"),
            ["cartera-listado.pdf"] = pdf.List(new[] { annual, change }, "Citometría - SIMULACRO", "Expedientes ficticios QA")
        };
        foreach (var pair in files)
        {
            using var stream = new MemoryStream(pair.Value); using var parsed = PdfReader.Open(stream, PdfDocumentOpenMode.Import); Assert.True(parsed.PageCount > 0);
            var directory = Environment.GetEnvironmentVariable("QMSFLOWDOC_PORTFOLIO_QA_DIR");
            if (!string.IsNullOrWhiteSpace(directory)) await File.WriteAllBytesAsync(Path.Combine(directory, pair.Key), pair.Value);
        }
    }

    private PortfolioRecord Input(PortfolioRecordKind kind = PortfolioRecordKind.ANNUAL_REVIEW) => new() { Title = "Cartera citometría - SIMULACRO", Kind = kind };
    private PortfolioPayload Payload() => new()
    {
        TechnicalLeadStaffId = staffId, QualityLeadStaffId = staffId, ClinicalLeadStaffId = staffId, Decision = PortfolioDecision.APPROVED,
        MasterDocumentVersionId = documents["ANX-CIT-008"], EvidenceVersionIds = new() { documents["ANX-CIT-006"] },
        Reason = "Revisión de utilidad y disponibilidad", ActivityAndTat = "100 estudios QA, TAT 48 h, fuente LIS simulada", QualityAndIncidents = "IQC conforme; EQA revisado, sin incidencias QA",
        ValidationAndPanels = "VAL-QA revisado, panel local conforme a referencia aplicable", ResourcesAndFeedback = "Competencia y recursos suficientes; feedback revisado",
        RisksAndActions = "Riesgo de demora: seguimiento de TAT", ScopeReconciliation = "Todas las prestaciones y matrices de ANX-CIT-008 contrastadas; sin discrepancias QA",
        ChangeDescription = "Cambio de software QA", ImpactAssessment = "Comparabilidad y TAT evaluados, sin acreditación declarada", ValidationNeed = PortfolioValidationNeed.PARTIAL,
        ValidationPlan = "Comparar 20 muestras, criterio previamente aprobado; responsable técnico QA", ReleaseConditions = "Comparabilidad conforme, IQC apto y personal autorizado",
        DocumentsAffected = "ANX-CIT-006/007/008/010, PNT, VAL, panel, SIL e informe revisados", CommunicationPlan = "Informar a clínicos por canal corporativo y conservar evidencia",
        Items = new() { new() { MethodId = methodId, Code = "CIT-QA-01", Name = "Subpoblaciones QA", Matrix = "SP", DiagnosticArea = "Hematología", IntendedUse = "Cuantificación en sangre periférica; sin uso clínico real en este simulacro",
            Before = State(), After = State(), Action = PortfolioAction.MAINTAIN, Rationale = "Demanda y calidad adecuadas", Actions = "Seguimiento habitual según cuadro de mando", OwnerStaffId = staffId, DueDate = DateTime.Today.AddMonths(6) } }
    };
    private static PortfolioServiceState State() => new() { Availability = ServiceAvailability.ACT, Evaluation = ServiceEvaluation.APPROVED, DossierReference = "VAL-QA-01 v1 aprobado; SP", AccreditationPlan = "No aplica; NAC" };
    private PortfolioClosureInput Closure() => new() { Verification = "Acciones completadas y eficacia comprobada en auditoría QA", Reconciliation = "Conciliados PNT, ANX, VAL, panel, SIL e informe; sin discrepancias", CommunicationEvidence = "25/10/2026, responsables clínicos QA, canal corporativo; evidencia QA-COM-01", ReleaseVerification = "Aptitud, controles y autorizaciones contrastados por responsable; sin activación automática", EvidenceVersionIds = documents.Where(d => d.Key.StartsWith("ANX-")).Select(d => d.Value).ToList() };
    private async Task<PortfolioRecord> EvaluatedAsync(PortfolioRecordKind kind = PortfolioRecordKind.CHANGE_CONTROL, PortfolioDecision decision = PortfolioDecision.APPROVED)
    {
        var p = Payload(); p.Decision = decision; var id = await service.SaveDraftAsync(principal, Input(kind), p, "Alta QA"); var record = await service.GetAsync(principal, id);
        await service.ApproveAsync(principal, id, record.RevisionToken, Password, "Evaluación de evidencias QA"); return await service.GetAsync(principal, id);
    }
    public void Dispose() { users.Dispose(); identityDb.Dispose(); connection.Dispose(); }
    private sealed class Factory(DbContextOptions<QmsDbContext> options) : IDbContextFactory<QmsDbContext> { public QmsDbContext CreateDbContext() => new(options); }
    private sealed class StubPermissions : IPermissionService
    {
        public PermissionSettingDto Value { get; set; } = new(true, true, true, true, true, true);
        public Task<PermissionSettingDto> GetPermissionsForUserAsync(ClaimsPrincipal user, string section) => Task.FromResult(Value);
        public Task<List<RolePermissionDto>> GetRolePermissionsAsync() => throw new NotSupportedException();
        public Task SaveRolePermissionsAsync(List<RolePermissionDto> permissions) => throw new NotSupportedException();
    }
}

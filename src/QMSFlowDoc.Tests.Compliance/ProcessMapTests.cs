using System.Security.Claims;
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

public sealed class ProcessMapTests : IDisposable
{
    private const string Password = "QA-Only-NotARealCredential123!";
    private readonly SqliteConnection connection = new("Data Source=:memory:");
    private readonly DbContextOptions<QmsDbContext> options;
    private readonly QmsDbContext identityDb;
    private readonly UserManager<ApplicationUser> users;
    private readonly ApplicationUser account = new() { Id = Guid.NewGuid(), UserName = "process.qa", FullName = "Calidad QA" };
    private readonly ClaimsPrincipal principal;
    private readonly StubPermissions permission = new();
    private readonly ProcessMapService service;
    private readonly Guid staffId = Guid.NewGuid(), documentVersionId = Guid.NewGuid(), indicatorId = Guid.NewGuid();

    public ProcessMapTests()
    {
        connection.Open(); options = new DbContextOptionsBuilder<QmsDbContext>().UseSqlite(connection).Options;
        identityDb = new(options); identityDb.Database.EnsureCreated();
        users = new(new UserStore<ApplicationUser, ApplicationRole, QmsDbContext, Guid>(identityDb), Options.Create(new IdentityOptions()),
            new PasswordHasher<ApplicationUser>(), [], [], new UpperInvariantLookupNormalizer(), new IdentityErrorDescriber(), null!, NullLogger<UserManager<ApplicationUser>>.Instance);
        Assert.True(users.CreateAsync(account, Password).GetAwaiter().GetResult().Succeeded);
        identityDb.StaffProfiles.Add(new StaffProfile { Id = staffId, UserId = account.Id });
        var document = new Document { Id = Guid.NewGuid(), DocCode = "PNT-QA-PRE-001", Title = "Recepción QA - SIMULACRO", Status = DocumentStatus.APPROVED };
        document.Versions.Add(new DocumentVersion { Id = documentVersionId, DocumentId = document.Id, VersionLabel = "1.0", IsCurrent = true, MimeType = "application/pdf", FileName = "procedimiento-qa.pdf", Sha256 = new string('b', 64) });
        identityDb.Documents.Add(document);
        identityDb.QualityIndicators.Add(new QualityIndicator { Id = indicatorId, Name = "I-QA Trazabilidad", Period = "2026-QA", Unit = "%", TargetValue = 99, ActualValue = 100, TargetRule = "Minimo" });
        identityDb.SaveChanges();
        principal = new(new ClaimsIdentity(new[] { new Claim(ClaimTypes.NameIdentifier, account.Id.ToString()), new Claim(ClaimTypes.Name, account.UserName!) }, "test"));
        var factory = new Factory(options); service = new(factory, new ControlledRecordAccessService(factory, permission), users);
    }

    [Fact]
    public async Task PageLoadQueriesExecuteOnSqlite()
    {
        Assert.NotNull(await service.AccessAsync(principal));
        Assert.Empty(await service.ListAsync(principal));
        Assert.Equal("Calidad QA", Assert.Single(await service.StaffAsync(principal)).Name);
        Assert.Single(await service.DocumentsAsync(principal));
        Assert.Single(await service.IndicatorsAsync(principal));
    }

    [Fact]
    public async Task ApprovalFreezesDocumentsAndIndicatorDefinition()
    {
        var map = await ApprovedAsync(); var row = ProcessMapData.Rows(map).Single();
        Assert.Contains("PNT-QA-PRE-001", row.DocumentsSnapshot); Assert.Contains(new string('b', 64), row.DocumentsSnapshot);
        Assert.Contains("I-QA Trazabilidad", row.IndicatorsSnapshot); Assert.Equal("Calidad QA", row.OwnerName);
        Assert.Equal(account.Id, map.ApprovedByUserId);
        await Assert.ThrowsAsync<ControlledRecordValidationException>(() => service.SaveDraftAsync(principal, map, new[] { Row() }, "No sobrescribir"));
    }

    [Fact]
    public async Task DraftAllowsMissingPntButApprovalDoesNot()
    {
        var row = Row(); row.GoverningDocumentVersionId = null;
        var id = await service.SaveDraftAsync(principal, Input(), new[] { row }, "Preparación"); var map = await service.GetAsync(principal, id);
        await Assert.ThrowsAsync<ControlledRecordValidationException>(() => service.ApproveAsync(principal, id, map.RevisionToken, Password, "Conforme"));
        Assert.Equal(ProcessMapStatus.DRAFT, (await service.GetAsync(principal, id)).Status);
    }

    [Fact]
    public async Task DuplicateProcessCodesAndInvalidIntervalsAreRejected()
    {
        var one = Row(); var two = Row(); two.Code = one.Code.ToLowerInvariant();
        await Assert.ThrowsAsync<ControlledRecordValidationException>(() => service.SaveDraftAsync(principal, Input(), new[] { one, two }, "Alta"));
        var input = Input(); input.InitialReviewDueDate = input.EffectiveFrom.AddYears(2);
        await Assert.ThrowsAsync<ControlledRecordValidationException>(() => service.SaveDraftAsync(principal, input, new[] { one }, "Alta"));
    }

    [Fact]
    public async Task NoChangeReviewPreservesMatrixVersionAndDefinitionHash()
    {
        var map = await ApprovedAsync(); var originalJson = map.MatrixJson; var hash = ProcessMapData.DefinitionHash(map);
        var input = Review(); input.IsAnnulled = true; input.ConfirmedByName = "spoofed"; input.ActionsCompletedAt = DateTime.UtcNow;
        await service.ReviewAsync(principal, map.Id, map.RevisionToken, input, Password);
        var result = await service.GetAsync(principal, map.Id); var review = result.Reviews.Single();
        Assert.Equal(originalJson, result.MatrixJson); Assert.Equal(map.Version, result.Version); Assert.Equal(hash, ProcessMapData.DefinitionHash(result));
        Assert.Equal(input.NextReviewDate, ProcessMapData.NextReview(result));
        Assert.False(review.IsAnnulled); Assert.Null(review.ActionsCompletedAt); Assert.Equal("Calidad QA", review.ConfirmedByName);
        Assert.Contains(hash, review.ReviewedVersionSnapshot);
    }

    [Fact]
    public async Task StalePntPreventsNoChangeReviewButAllowsDocumentedChanges()
    {
        var map = await ApprovedAsync();
        await using (var db = new QmsDbContext(options)) { var doc = await db.DocumentVersions.FindAsync(documentVersionId); doc!.IsCurrent = false; await db.SaveChangesAsync(); }
        await Assert.ThrowsAsync<ControlledRecordValidationException>(() => service.ReviewAsync(principal, map.Id, map.RevisionToken, Review(), Password));
        var id = await service.ReviewAsync(principal, map.Id, map.RevisionToken, Changes(), Password);
        var review = (await service.GetAsync(principal, map.Id)).Reviews.Single(r => r.Id == id);
        Assert.Equal(ProcessReviewDecision.CHANGES_REQUIRED, review.Decision); Assert.Equal("Calidad QA", review.ActionOwnerName);
    }

    [Fact]
    public async Task IndicatorMeasurementChangeDoesNotInvalidateDefinitionButTargetChangeDoes()
    {
        var map = await ApprovedAsync();
        await using (var db = new QmsDbContext(options)) { var indicator = await db.QualityIndicators.FindAsync(indicatorId); indicator!.ActualValue = 98; await db.SaveChangesAsync(); }
        await service.ReviewAsync(principal, map.Id, map.RevisionToken, Review(), Password);
        map = await service.GetAsync(principal, map.Id);
        await using (var db = new QmsDbContext(options)) { var indicator = await db.QualityIndicators.FindAsync(indicatorId); indicator!.TargetValue = 97; await db.SaveChangesAsync(); }
        await Assert.ThrowsAsync<ControlledRecordValidationException>(() => service.ReviewAsync(principal, map.Id, map.RevisionToken, Review(), Password));
    }

    [Fact]
    public async Task RequiredChangesNeedOwnerDeadlineAndActionPlan()
    {
        var map = await ApprovedAsync(); var input = Changes(); input.ActionOwnerStaffId = null;
        await Assert.ThrowsAsync<ControlledRecordValidationException>(() => service.ReviewAsync(principal, map.Id, map.RevisionToken, input, Password));
        input = Changes(); input.ActionDueDate = null;
        await Assert.ThrowsAsync<ControlledRecordValidationException>(() => service.ReviewAsync(principal, map.Id, map.RevisionToken, input, Password));
        input = Changes(); input.ActionPlan = "";
        await Assert.ThrowsAsync<ControlledRecordValidationException>(() => service.ReviewAsync(principal, map.Id, map.RevisionToken, input, Password));
    }

    [Fact]
    public async Task ReviewsMustBeAnnualAndNotInFuture()
    {
        var map = await ApprovedAsync(); var review = Review(); review.ReviewDate = DateTime.Today.AddDays(1);
        await Assert.ThrowsAsync<ControlledRecordValidationException>(() => service.ReviewAsync(principal, map.Id, map.RevisionToken, review, Password));
        review = Review(); review.NextReviewDate = DateTime.Today.AddYears(2);
        await Assert.ThrowsAsync<ControlledRecordValidationException>(() => service.ReviewAsync(principal, map.Id, map.RevisionToken, review, Password));
    }

    [Fact]
    public async Task ActionClosureRequiresEffectivenessAndKeepsOriginalReview()
    {
        var map = await ApprovedAsync(); var id = await service.ReviewAsync(principal, map.Id, map.RevisionToken, Changes(), Password);
        var review = (await service.GetAsync(principal, map.Id)).Reviews.Single(r => r.Id == id);
        await Assert.ThrowsAsync<ControlledRecordValidationException>(() => service.CompleteActionsAsync(principal, id, review.RevisionToken, "", Password));
        await Assert.ThrowsAsync<ControlledRecordValidationException>(() => service.CompleteActionsAsync(principal, id, review.RevisionToken, "Verificado", "wrong"));
        await service.CompleteActionsAsync(principal, id, review.RevisionToken, "Matriz actualizada y eficacia comprobada en auditoría QA", Password);
        var completed = (await service.GetAsync(principal, map.Id)).Reviews.Single();
        Assert.NotNull(completed.ActionsCompletedAt); Assert.Equal("Calidad QA", completed.ActionsCompletedByName);
        Assert.Equal(review.Conclusions, completed.Conclusions); Assert.Equal(review.Decision, completed.Decision);
        await using var db = new QmsDbContext(options);
        var audit = await db.AuditLogs.SingleAsync(a => a.EntityId == id && a.Action == "COMPLETE_ACTIONS");
        Assert.NotNull(audit.BeforeSnapshot); Assert.NotNull(audit.AfterSnapshot);
    }

    [Fact]
    public async Task AnnulmentRequiresRealAdminAndRestoresPreviousReviewSchedule()
    {
        var map = await ApprovedAsync(); var id = await service.ReviewAsync(principal, map.Id, map.RevisionToken, Review(), Password);
        var review = (await service.GetAsync(principal, map.Id)).Reviews.Single();
        var forged = new ClaimsPrincipal(new ClaimsIdentity(principal.Claims.Append(new Claim(ClaimTypes.Role, "Administrador")), "test"));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.AnnulReviewAsync(forged, id, review.RevisionToken, "Error", Password));
        await AddAdminAsync(); await service.AnnulReviewAsync(principal, id, review.RevisionToken, "Fecha introducida por error", Password);
        var updated = await service.GetAsync(principal, map.Id);
        Assert.Equal(map.InitialReviewDueDate, ProcessMapData.NextReview(updated)); Assert.True(updated.Reviews.Single().IsAnnulled);
        Assert.Equal(review.Conclusions, updated.Reviews.Single().Conclusions);
    }

    [Fact]
    public async Task NewVersionDoesNotReplaceCurrentMapUntilApproval()
    {
        var previous = await ApprovedAsync(); var originalJson = previous.MatrixJson;
        var id = await service.NewVersionAsync(principal, previous.Id, previous.RevisionToken, "Cambio de interfaces");
        Assert.Equal(ProcessMapStatus.APPROVED, (await service.GetAsync(principal, previous.Id)).Status);
        var next = await service.GetAsync(principal, id); Assert.Equal(2, next.Version); Assert.Null(ProcessMapData.Rows(next).Single().DocumentsSnapshot);
        await service.ApproveAsync(principal, id, next.RevisionToken, Password, "Comprobadas nuevas interfaces");
        var old = await service.GetAsync(principal, previous.Id);
        Assert.Equal(ProcessMapStatus.SUPERSEDED, old.Status); Assert.Equal(originalJson, old.MatrixJson);
    }

    [Fact]
    public async Task ReadOnlyProfilesCannotChangeApproveReviewOrExport()
    {
        permission.Value = new(true, false, false, false, false, false);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.SaveDraftAsync(principal, Input(), new[] { Row() }, "Alta"));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ApproveAsync(principal, Guid.NewGuid(), Guid.NewGuid(), Password, "Aprobación"));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ReviewAsync(principal, Guid.NewGuid(), Guid.NewGuid(), Review(), Password));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.GetAsync(principal, Guid.NewGuid(), export: true));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.LogExportAsync(principal, Guid.Empty, "hash", "Listado"));
    }

    [Fact]
    public async Task StaleRevisionIsRejectedWhenRecordingReview()
    {
        var map = await ApprovedAsync(); await service.ReviewAsync(principal, map.Id, map.RevisionToken, Review(), Password);
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => service.ReviewAsync(principal, map.Id, map.RevisionToken, Review(), Password));
        Assert.Single((await service.GetAsync(principal, map.Id)).Reviews);
    }

    [Fact]
    public async Task ObsoleteMapKeepsMatrixAndReviews()
    {
        var map = await ApprovedAsync(); await service.ReviewAsync(principal, map.Id, map.RevisionToken, Review(), Password);
        map = await service.GetAsync(principal, map.Id);
        await service.EndAsync(principal, map.Id, map.RevisionToken, false, "Cambio de organización del laboratorio", Password);
        var old = await service.GetAsync(principal, map.Id);
        Assert.Equal(ProcessMapStatus.OBSOLETE, old.Status); Assert.Equal(map.MatrixJson, old.MatrixJson); Assert.Single(old.Reviews);
    }

    [Fact]
    public async Task PdfsIncludeMatrixReviewAndFilteredIndex()
    {
        var map = await ApprovedAsync(); var id = await service.ReviewAsync(principal, map.Id, map.RevisionToken, Review(), Password);
        map = await service.GetAsync(principal, map.Id); var review = map.Reviews.Single(r => r.Id == id); var pdfs = new ProcessMapPdfService();
        var output = new Dictionary<string, byte[]>
        {
            ["matriz-simulacro.pdf"] = pdfs.Matrix(map, "Citometría - SIMULACRO"),
            ["revision-simulacro.pdf"] = pdfs.Review(map, review, "Citometría - SIMULACRO"),
            ["listado-simulacro.pdf"] = pdfs.List(new[] { map }, "Citometría - SIMULACRO", "Solo mapa QA")
        };
        foreach (var pair in output)
        {
            using var stream = new MemoryStream(pair.Value); using var pdf = PdfReader.Open(stream, PdfDocumentOpenMode.Import);
            Assert.True(pdf.PageCount >= 1);
            var directory = Environment.GetEnvironmentVariable("QMSFLOWDOC_PROCESS_QA_DIR");
            if (!string.IsNullOrWhiteSpace(directory)) await File.WriteAllBytesAsync(Path.Combine(directory, pair.Key), pair.Value);
        }
        var unrelated = new ProcessMapReview { ProcessMapRecordId = Guid.NewGuid() };
        Assert.Throws<ControlledRecordValidationException>(() => pdfs.Review(map, unrelated, "QA"));
    }

    private ProcessMapRecord Input() => new() { Title = "Mapa de citometría QA", Scope = "Circuito de recepción, adquisición e informe; datos ficticios de prueba" };
    private ProcessMapRow Row() => new()
    {
        Code = "PRE-QA-01", Name = "Recepción y triaje", Category = ProcessCategory.PREANALYTICAL, OwnerStaffId = staffId,
        Inputs = "Petición y muestra recibidas", Outputs = "Muestra aceptada y priorizada", Interfaces = "LIS y recepción del laboratorio",
        RisksAndControls = "Error de identificación: contraste de petición y muestra conforme al PNT", EvidenceReferences = "REG-QA-01; evidencia primaria conservada en LIS, sin pacientes en QMS",
        GoverningDocumentVersionId = documentVersionId, IndicatorIds = new() { indicatorId }
    };
    private ProcessMapReview Review() => new() { Participants = "Calidad QA y responsable técnico QA", Conclusions = "Revisados alcance, versiones, interfaces y controles; sin cambios", NextReviewDate = DateTime.Today.AddMonths(6) };
    private ProcessMapReview Changes() => new() { Participants = "Calidad QA", Conclusions = "Actualizar referencias documentales", Decision = ProcessReviewDecision.CHANGES_REQUIRED,
        ActionPlan = "Revisar PNT y matriz; comprobar impacto", ActionOwnerStaffId = staffId, ActionDueDate = DateTime.Today.AddDays(20), NextReviewDate = DateTime.Today.AddMonths(6) };
    private async Task<ProcessMapRecord> ApprovedAsync()
    {
        var id = await service.SaveDraftAsync(principal, Input(), new[] { Row() }, "Alta de matriz QA"); var map = await service.GetAsync(principal, id);
        await service.ApproveAsync(principal, id, map.RevisionToken, Password, "Validación de referencias y estructura"); return await service.GetAsync(principal, id);
    }
    private async Task AddAdminAsync()
    {
        await using var db = new QmsDbContext(options); var role = new ApplicationRole("Administrador") { Id = Guid.NewGuid(), NormalizedName = "ADMINISTRADOR" };
        db.Roles.Add(role); db.UserRoles.Add(new IdentityUserRole<Guid> { RoleId = role.Id, UserId = account.Id }); await db.SaveChangesAsync();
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

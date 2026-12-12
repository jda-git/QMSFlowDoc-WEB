using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using PdfSharp.Pdf.IO;
using QMSFlowDoc.Application.Services.Documents;
using QMSFlowDoc.DocumentStorage;
using QMSFlowDoc.Domain.Entities;
using QMSFlowDoc.Domain.Identity;
using QMSFlowDoc.Infrastructure.Persistence;
using QMSFlowDoc.Infrastructure.Services.Identity;
using QMSFlowDoc.Web.Services;

namespace QMSFlowDoc.Tests.Compliance;

public sealed class DocumentReviewTests : IDisposable
{
    private const string Password = "QA-Only-NotARealCredential123!";
    private readonly SqliteConnection connection = new("Data Source=:memory:");
    private readonly DbContextOptions<QmsDbContext> options;
    private readonly QmsDbContext identityDb;
    private readonly UserManager<ApplicationUser> users;
    private readonly ApplicationUser uploader = Account("author.qa", "Autor QA"), technical = Account("technical.qa", "Técnico facultativo QA"), quality = Account("quality.qa", "Calidad QA"), auditor = Account("audit.qa", "Auditor QA");
    private readonly ClaimsPrincipal authorPrincipal, techPrincipal, qualityPrincipal, auditPrincipal;
    private readonly Guid docId = Guid.NewGuid(), versionId = Guid.NewGuid(), qualityRoleId = Guid.NewGuid();
    private readonly DocumentReviewService service;
    private readonly QMSFlowDoc.Infrastructure.Services.Documents.DocumentService documents;
    private readonly Storage storage;
    public DocumentReviewTests()
    {
        connection.Open(); options = new DbContextOptionsBuilder<QmsDbContext>().UseSqlite(connection).Options; identityDb = new(options); identityDb.Database.EnsureCreated();
        users = new(new UserStore<ApplicationUser, ApplicationRole, QmsDbContext, Guid>(identityDb), Options.Create(new IdentityOptions()), new PasswordHasher<ApplicationUser>(), [], [], new UpperInvariantLookupNormalizer(), new IdentityErrorDescriber(), null!, NullLogger<UserManager<ApplicationUser>>.Instance);
        foreach (var u in new[] { uploader, technical, quality, auditor }) Assert.True(users.CreateAsync(u, Password).GetAwaiter().GetResult().Succeeded);
        var faculty = new ApplicationRole("Facultativo") { Id = Guid.NewGuid(), NormalizedName = "FACULTATIVO" }; var qr = new ApplicationRole("Responsable calidad") { Id = qualityRoleId, NormalizedName = "RESPONSABLE CALIDAD" }; var ar = new ApplicationRole("Auditor") { Id = Guid.NewGuid(), NormalizedName = "AUDITOR" };
        identityDb.Roles.AddRange(faculty, qr, ar);
        foreach (var pair in new[] { (uploader, faculty), (technical, faculty), (quality, qr), (auditor, ar) })
        {
            identityDb.UserRoles.Add(new IdentityUserRole<Guid> { UserId = pair.Item1.Id, RoleId = pair.Item2.Id });
            identityDb.StaffProfiles.Add(new() { Id = Guid.NewGuid(), UserId = pair.Item1.Id, PositionTitle = pair.Item2.Name, Department = "Citometría QA" });
        }
        foreach (var role in new[] { faculty, qr, ar }) foreach (var section in new[] { "Documents", "DocumentReviews" }) identityDb.RolePermissions.Add(new() { RoleId = role.Id, Section = section, CanRead = true, CanCreate = role.Id != ar.Id, CanEdit = role.Id != ar.Id, CanPrint = true, CanApprove = role.Id == qr.Id });
        storage = new(new ControlledRecordPdfService().Create(new("SIMULACRO", "PNT-QA", "Documento original QA", "En revisión", "1.0", "QA", new[] { new ControlledRecordSection("QA", "Fuente", new[] { new ControlledRecordField("Contenido", "Datos ficticios de verificación documental; sin información clínica") }) })));
        var d = new Document { Id = docId, DocCode = "PNT-QA-REV-001", Title = "Revisión documental SIMULACRO", ReviewIntervalMonths = 12, NextReviewDue = DateTime.Today.AddDays(-1), Status = DocumentStatus.REVIEW };
        d.Versions.Add(new() { Id = versionId, DocumentId = docId, VersionLabel = "1.0", CreatedAt = DateTime.UtcNow.AddDays(-10), CreatedByUserId = uploader.Id, IsCurrent = true, MimeType = "application/pdf", FileName = "original-qa.pdf", LocalFilePath = "memoria/original-qa.pdf", Sha256 = Convert.ToHexString(SHA256.HashData(storage.Content)) });
        identityDb.Documents.Add(d); identityDb.SaveChanges();
        authorPrincipal = Principal(uploader); techPrincipal = Principal(technical); qualityPrincipal = Principal(quality); auditPrincipal = Principal(auditor);
        var factory = new Factory(options); var permissions = new PermissionService(identityDb, null!, users);
        service = new(factory, new ControlledRecordAccessService(factory, permissions), users, storage);
        documents = new(identityDb, storage, users);
    }
    [Fact]
    public async Task FingerprintDoesNotDependOnSqliteDateTimeKindMaterialisation()
    {
        var d = await CurrentDocumentAsync(); var v = d.Versions.Single(); v.CreatedAt = DateTime.SpecifyKind(v.CreatedAt, DateTimeKind.Utc);
        var expected = DocumentReviewPolicy.Fingerprint(d, v, DocumentReviewKind.VERSION_APPROVAL);
        v.CreatedAt = DateTime.SpecifyKind(v.CreatedAt, DateTimeKind.Unspecified);
        Assert.Equal(expected, DocumentReviewPolicy.Fingerprint(d, v, DocumentReviewKind.VERSION_APPROVAL));
    }

    [Fact]
    public async Task PageQueriesAndPermissionsReflectCurrentDatabaseRoles()
    {
        Assert.Empty(await service.ListAsync(techPrincipal)); Assert.Single(await service.SourcesAsync(techPrincipal));
        var a = await service.AccessAsync(auditPrincipal); Assert.True(a!.Print); Assert.False(a.Edit); Assert.False(a.Approve);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.SaveAsync(auditPrincipal, Guid.Empty, Guid.Empty, versionId, DocumentReviewKind.VERSION_APPROVAL, Form()));
    }
    [Fact]
    public async Task OrdinaryApprovalCannotBypassTheRequiredControl()
    {
        var e = await Assert.ThrowsAsync<DocumentWorkflowException>(() => ApproveAsync(null)); Assert.Contains("control previo", e.Message);
        var d = await CurrentDocumentAsync(); Assert.Equal(DocumentStatus.REVIEW, d.Status); Assert.Null(d.Versions.Single().ApprovalDate);
    }
    [Fact]
    public async Task TechnicalThenQualityReviewDoesNotItselfApproveTheVersion()
    {
        var r = await DraftAsync(); await Assert.ThrowsAsync<DocumentWorkflowException>(() => service.QualityAsync(qualityPrincipal, r.Id, r.RevisionToken, "Sin técnica", Password));
        await service.TechnicalAsync(techPrincipal, r.Id, r.RevisionToken, "Práctica y contenido comprobados", Password); r = await service.GetAsync(techPrincipal, r.Id);
        Assert.Equal(DocumentReviewStatus.TECHNICALLY_REVIEWED, r.Status); Assert.Equal(DocumentStatus.REVIEW, (await CurrentDocumentAsync()).Status);
        await service.QualityAsync(qualityPrincipal, r.Id, r.RevisionToken, "Calidad conforme", Password); r = await service.GetAsync(techPrincipal, r.Id);
        Assert.Equal(DocumentReviewStatus.READY_FOR_APPROVAL, r.Status); Assert.Null(r.CompletedAt); Assert.Equal(DocumentStatus.REVIEW, (await CurrentDocumentAsync()).Status);
    }
    [Fact]
    public async Task DraftMustEnterReviewBeforeFinalApprovalWithoutLosingItsControl()
    {
        await using (var db = new QmsDbContext(options)) { (await db.Documents.SingleAsync()).Status = DocumentStatus.DRAFT; await db.SaveChangesAsync(); }
        var r = await ReadyAsync(); await Assert.ThrowsAsync<DocumentWorkflowException>(() => ApproveAsync(r.RevisionToken));
        await documents.UpdateStatusAsync(docId, DocumentStatus.REVIEW, "Enviar versión comprobada a revisión", technical.Id, "spoof");
        Assert.True(await ApproveAsync(r.RevisionToken));
    }

    [Fact]
    public async Task ReviewedAndCompletedFormsCannotBeOverwritten()
    {
        var r = await ReadyAsync(); await Assert.ThrowsAsync<DocumentWorkflowException>(() => service.SaveAsync(authorPrincipal, r.Id, r.RevisionToken, versionId, r.Kind, Form()));
        await ApproveAsync(r.RevisionToken); r = await service.GetAsync(qualityPrincipal, r.Id);
        await Assert.ThrowsAsync<DocumentWorkflowException>(() => service.ReturnToDraftAsync(qualityPrincipal, r.Id, r.RevisionToken, "No sobrescribir", Password));
        await Assert.ThrowsAsync<DocumentWorkflowException>(() => service.EndAsync(qualityPrincipal, r.Id, r.RevisionToken, false, "No borrar decisión", Password));
    }

    [Fact]
    public async Task FailedDatabaseWriteCannotLeakAnApprovalThroughALaterIdentitySave()
    {
        var r = await ReadyAsync();
        await identityDb.Database.ExecuteSqlRawAsync("CREATE TRIGGER QA_BlockApproval BEFORE UPDATE ON Documents WHEN NEW.Status = 'APPROVED' BEGIN SELECT RAISE(ABORT, 'QA simulated write failure'); END;");
        await Assert.ThrowsAsync<DbUpdateException>(() => ApproveAsync(r.RevisionToken));
        await identityDb.Database.ExecuteSqlRawAsync("DROP TRIGGER QA_BlockApproval;");
        var q = await users.FindByIdAsync(quality.Id.ToString()); await users.ResetAccessFailedCountAsync(q!);
        var unchanged = await CurrentDocumentAsync(); Assert.Equal(DocumentStatus.REVIEW, unchanged.Status); Assert.Null(unchanged.Versions.Single().ApprovalDate);
        Assert.Equal(DocumentReviewStatus.READY_FOR_APPROVAL, (await service.GetAsync(qualityPrincipal, r.Id)).Status);
        Assert.True(await ApproveAsync(r.RevisionToken));
    }

    [Fact]
    public async Task ApprovalCompletesControlAndFixesActualIdentityAndDatesAtomically()
    {
        var r = await ReadyAsync(); Assert.True(await ApproveAsync(r.RevisionToken));
        r = await service.GetAsync(qualityPrincipal, r.Id); var d = await CurrentDocumentAsync(); var v = d.Versions.Single();
        Assert.Equal(DocumentStatus.APPROVED, d.Status); Assert.Equal(quality.Id, v.ApprovedByUserId); Assert.Equal(v.ApprovalDate, v.EffectiveFrom);
        Assert.Equal(Form().NextReviewOn, d.NextReviewDue); Assert.Equal(DocumentReviewStatus.COMPLETED, r.Status); Assert.Null(r.OpenSlot); Assert.Equal("Calidad QA", r.CompletedByName);
        Assert.Contains(r.Actions, a => a.Action == "APPROVE_VERSION" && a.UserId == quality.Id);
        await using var db = new QmsDbContext(options); Assert.NotNull((await db.AuditLogs.SingleAsync(a => a.EntityType == nameof(DocumentVersion) && a.Action == "APPROVE")).BeforeSnapshot);
    }
    [Fact]
    public async Task SelfApprovalIsRefusedEvenWithRealAdministrativeRole()
    {
        var r = await ReadyAsync(); var role = new ApplicationRole("Administrador") { Id = Guid.NewGuid(), NormalizedName = "ADMINISTRADOR" }; identityDb.Roles.Add(role); identityDb.UserRoles.Add(new IdentityUserRole<Guid> { RoleId = role.Id, UserId = uploader.Id }); await identityDb.SaveChangesAsync();
        var e = await Assert.ThrowsAsync<DocumentWorkflowException>(() => documents.UpdateStatusAsync(docId, DocumentStatus.APPROVED, "Aprobar propia", uploader.Id, "spoof", Password, versionId, r.RevisionToken)); Assert.Contains("autoaprobación", e.Message);
    }
    [Fact]
    public async Task StaleVersionOrControlCannotBeApprovedAndAlreadyApprovedCannotBeRewritten()
    {
        var r = await ReadyAsync(); await Assert.ThrowsAsync<DocumentWorkflowException>(() => documents.UpdateStatusAsync(docId, DocumentStatus.APPROVED, "Aprobar", quality.Id, "spoof", Password, Guid.NewGuid(), r.RevisionToken));
        await Assert.ThrowsAsync<DocumentWorkflowException>(() => ApproveAsync(Guid.NewGuid())); await ApproveAsync(r.RevisionToken); var before = (await CurrentDocumentAsync()).Versions.Single().ApprovalDate;
        await Assert.ThrowsAsync<DocumentWorkflowException>(() => ApproveAsync(r.RevisionToken)); Assert.Equal(before, (await CurrentDocumentAsync()).Versions.Single().ApprovalDate);
    }
    [Theory]
    [InlineData("title")]
    [InlineData("hash")]
    [InlineData("review-date")]
    public async Task SourceChangesInvalidateAPreviousControl(string change)
    {
        var r = await ReadyAsync(); await using (var db = new QmsDbContext(options)) { var d = await db.Documents.SingleAsync(); if (change == "title") d.Title = "Título modificado"; if (change == "review-date") d.NextReviewDue = DateTime.Today.AddMonths(1); if (change == "hash") (await db.DocumentVersions.SingleAsync()).Sha256 = new string('b', 64); await db.SaveChangesAsync(); }
        await Assert.ThrowsAsync<DocumentWorkflowException>(() => ApproveAsync(r.RevisionToken)); Assert.Equal(DocumentStatus.REVIEW, (await CurrentDocumentAsync()).Status);
    }
    [Fact]
    public async Task FileBytesAreVerifiedNotOnlyTheHashColumn()
    {
        var r = await ReadyAsync(); storage.Content = new byte[] { 1, 2, 3 };
        var e = await Assert.ThrowsAsync<DocumentWorkflowException>(() => ApproveAsync(r.RevisionToken)); Assert.Contains("huella", e.Message); Assert.Equal(DocumentReviewStatus.READY_FOR_APPROVAL, (await service.GetAsync(qualityPrincipal, r.Id)).Status);
    }
    [Fact]
    public async Task FailedOrMissingChecksAndUnsupportedNoApplicationBlockConfirmation()
    {
        foreach (var outcome in new[] { DocumentReviewOutcome.FAIL, DocumentReviewOutcome.NOT_CHECKED, DocumentReviewOutcome.NOT_APPLICABLE })
        {
            var p = Form(); p.Checks[0].Outcome = outcome; p.Checks[0].Notes = "Justificación QA"; var r = await DraftAsync(p);
            await Assert.ThrowsAsync<DocumentWorkflowException>(() => service.TechnicalAsync(techPrincipal, r.Id, r.RevisionToken, "Confirmar", Password));
            await service.EndAsync(qualityPrincipal, r.Id, r.RevisionToken, false, "Corregir antes de usar", Password);
        }
    }
    [Fact]
    public async Task DuplicateChecklistAndDatesBeyondConfiguredIntervalAreRejected()
    {
        var p = Form(); p.Checks[1].Kind = p.Checks[0].Kind; await Assert.ThrowsAsync<DocumentWorkflowException>(() => DraftAsync(p)); p = Form(); p.NextReviewOn = DateTime.Today.AddMonths(13); var r = await DraftAsync(p);
        await Assert.ThrowsAsync<DocumentWorkflowException>(() => service.TechnicalAsync(techPrincipal, r.Id, r.RevisionToken, "Confirmar", Password));
    }
    [Fact]
    public async Task TrainingAndSpecialistReviewsRequireControlledEvidence()
    {
        var p = Form(); p.TrainingRequired = p.SpecialistReviewRequired = true; var r = await DraftAsync(p);
        await Assert.ThrowsAsync<DocumentWorkflowException>(() => service.TechnicalAsync(techPrincipal, r.Id, r.RevisionToken, "Falta evidencia", Password));
        p.TrainingEvidence = Evidence(); p.SpecialistEvidence = Evidence(); await service.SaveAsync(authorPrincipal, r.Id, r.RevisionToken, versionId, r.Kind, p); r = await service.GetAsync(authorPrincipal, r.Id);
        await service.TechnicalAsync(techPrincipal, r.Id, r.RevisionToken, "Evidencias comprobadas", Password);
    }
    [Fact]
    public async Task OnlyOneOpenRecordPerVersionAndStaleEditsAreRefused()
    {
        var r = await DraftAsync(); await Assert.ThrowsAsync<DocumentWorkflowException>(() => DraftAsync()); await service.SaveAsync(authorPrincipal, r.Id, r.RevisionToken, versionId, r.Kind, Form());
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => service.SaveAsync(authorPrincipal, r.Id, r.RevisionToken, versionId, r.Kind, Form()));
    }
    [Fact]
    public async Task ReturningToDraftKeepsPreviousFormAndDecisionsAndInvalidatesOldApprovalToken()
    {
        var r = await ReadyAsync(); var old = r.FormJson; await service.ReturnToDraftAsync(qualityPrincipal, r.Id, r.RevisionToken, "Nueva comprobación necesaria", Password); r = await service.GetAsync(authorPrincipal, r.Id); var p = Form(); p.Conclusion = "Conclusión corregida y verificada";
        await service.SaveAsync(authorPrincipal, r.Id, r.RevisionToken, versionId, r.Kind, p); r = await service.GetAsync(authorPrincipal, r.Id);
        Assert.Null(r.TechnicalReviewedAt); Assert.Null(r.QualityReviewedAt); Assert.Contains(r.Actions, a => a.Action == "TECHNICAL_REVIEW" && a.FormSnapshot == old); Assert.Contains(r.Actions, a => a.Action == "RETURN_DRAFT");
        await Assert.ThrowsAsync<DocumentWorkflowException>(() => ApproveAsync(Guid.NewGuid()));
    }
    [Fact]
    public async Task PeriodicReviewRenewsDeadlineButNeverRewritesVersionOrApproval()
    {
        await MakeApprovedAsync(); var before = await CurrentDocumentAsync(); var versionBefore = System.Text.Json.JsonSerializer.Serialize(before.Versions.Single()); var r = await DraftAsync(kind: DocumentReviewKind.PERIODIC_NO_CHANGE);
        await service.TechnicalAsync(techPrincipal, r.Id, r.RevisionToken, "Vigencia y práctica real comprobadas sin cambios", Password); r = await service.GetAsync(techPrincipal, r.Id);
        await service.QualityAsync(qualityPrincipal, r.Id, r.RevisionToken, "Conservar edición y renovar revisión", Password); var after = await CurrentDocumentAsync(); r = await service.GetAsync(qualityPrincipal, r.Id);
        Assert.Equal(Form().NextReviewOn, after.NextReviewDue); Assert.Equal(versionBefore, System.Text.Json.JsonSerializer.Serialize(after.Versions.Single())); Assert.Single(after.Versions); Assert.Equal(DocumentReviewStatus.COMPLETED, r.Status);
        Assert.Contains(r.Actions, a => a.Action == "CONFIRM_NO_CHANGE");
    }
    [Fact]
    public async Task PeriodicReviewCannotFabricateLegacyApprovalAndRejectionDoesNotExtendDeadline()
    {
        await Assert.ThrowsAsync<DocumentWorkflowException>(() => DraftAsync(kind: DocumentReviewKind.PERIODIC_NO_CHANGE)); await MakeApprovedAsync(); var previous = (await CurrentDocumentAsync()).NextReviewDue;
        var r = await DraftAsync(kind: DocumentReviewKind.PERIODIC_NO_CHANGE); await service.EndAsync(qualityPrincipal, r.Id, r.RevisionToken, false, "Requiere nueva versión y actualización de referencias", Password); Assert.Equal(previous, (await CurrentDocumentAsync()).NextReviewDue);
    }
    [Fact]
    public async Task ApprovedMetadataCannotBeChangedToBypassDocumentReview()
    {
        await MakeApprovedAsync(); var d = await CurrentDocumentAsync(); var request = new QMSFlowDoc.Shared.DTOs.CreateDocumentRequest(d.DocCode, "Cambio sin revisión", null, null, null, null, 24, null);
        await Assert.ThrowsAsync<DocumentWorkflowException>(() => documents.UpdateDocumentAsync(docId, request, quality.Id, "Calidad QA")); Assert.Equal(d.Title, (await CurrentDocumentAsync()).Title);
    }
    [Fact]
    public async Task InactiveReviewerAndRevokedQualityPermissionAreEnforced()
    {
        var r = await DraftAsync(); await using (var db = new QmsDbContext(options)) { (await db.StaffProfiles.SingleAsync(s => s.UserId == technical.Id)).IsActive = false; await db.SaveChangesAsync(); }
        await Assert.ThrowsAsync<DocumentWorkflowException>(() => service.TechnicalAsync(techPrincipal, r.Id, r.RevisionToken, "Confirmar", Password));
        await using (var db = new QmsDbContext(options)) { (await db.StaffProfiles.SingleAsync(s => s.UserId == technical.Id)).IsActive = true; await db.SaveChangesAsync(); }
        await service.TechnicalAsync(techPrincipal, r.Id, r.RevisionToken, "Confirmar", Password); r = await service.GetAsync(qualityPrincipal, r.Id);
        await using (var db = new QmsDbContext(options)) { (await db.RolePermissions.SingleAsync(p => p.RoleId == qualityRoleId && p.Section == "DocumentReviews")).CanApprove = false; await db.SaveChangesAsync(); }
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.QualityAsync(qualityPrincipal, r.Id, r.RevisionToken, "Confirmar", Password));
    }
    [Fact]
    public async Task FinalApprovalDoesNotTrustRoleClaimsOrCachedPermissions()
    {
        var r = await ReadyAsync(); await using (var db = new QmsDbContext(options)) { (await db.RolePermissions.SingleAsync(p => p.RoleId == qualityRoleId && p.Section == "Documents")).CanApprove = false; await db.SaveChangesAsync(); }
        await Assert.ThrowsAsync<DocumentWorkflowException>(() => ApproveAsync(r.RevisionToken));
    }
    [Fact]
    public async Task WrongPasswordAndChangedCredentialDoNotApprove()
    {
        var r = await ReadyAsync(); await Assert.ThrowsAsync<DocumentWorkflowException>(() => documents.UpdateStatusAsync(docId, DocumentStatus.APPROVED, "Confirmar", quality.Id, "spoof", "incorrecta", versionId, r.RevisionToken));
        await using var db = new QmsDbContext(options); var u = await db.Users.SingleAsync(u => u.Id == quality.Id); u.PasswordHash = users.PasswordHasher.HashPassword(u, "QA-New-123!"); await db.SaveChangesAsync();
        await Assert.ThrowsAsync<DocumentWorkflowException>(() => ApproveAsync(r.RevisionToken));
    }
    [Fact]
    public async Task PdfExportsRequireBothPrintPermissionsAndAreAudited()
    {
        var r = await DraftAsync(); await using (var db = new QmsDbContext(options)) { var role = await db.UserRoles.SingleAsync(m => m.UserId == technical.Id); (await db.RolePermissions.SingleAsync(p => p.RoleId == role.RoleId && p.Section == "Documents")).CanPrint = false; await db.SaveChangesAsync(); }
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.GetAsync(techPrincipal, r.Id, true)); await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.LogExportAsync(techPrincipal, r.Id, new byte[] { 1 }));
        await service.LogExportAsync(qualityPrincipal, r.Id, new byte[] { 1 }); await using var auditDb = new QmsDbContext(options); Assert.Contains(await auditDb.AuditLogs.ToListAsync(), a => a.Action == "PRINT" && a.EntityId == r.Id);
    }
    [Fact]
    public async Task PdfRecordAndIndexPreserveDecisionHistoryWithoutModifyingSource()
    {
        var r = await ReadyAsync(); await service.ReturnToDraftAsync(qualityPrincipal, r.Id, r.RevisionToken, "SIMULACRO PDF: aclarar conclusión conservando dictámenes previos", Password); r = await service.GetAsync(authorPrincipal, r.Id);
        var corrected = Form(); corrected.Conclusion = "Conclusión corregida PDF QA: alcance aclarado, sin alterar archivo original";
        await service.SaveAsync(authorPrincipal, r.Id, r.RevisionToken, versionId, r.Kind, corrected); r = await service.GetAsync(techPrincipal, r.Id);
        await service.TechnicalAsync(techPrincipal, r.Id, r.RevisionToken, "Revisión técnica repetida tras aclaración QA", Password); r = await service.GetAsync(qualityPrincipal, r.Id);
        await service.QualityAsync(qualityPrincipal, r.Id, r.RevisionToken, "Calidad confirma aclaración QA y condiciones", Password); r = await service.GetAsync(qualityPrincipal, r.Id);
        await ApproveAsync(r.RevisionToken); r = await service.GetAsync(qualityPrincipal, r.Id); var pdf = new DocumentReviewPdfService();
        var outputs = new Dictionary<string, byte[]> { ["revision-documental-expediente.pdf"] = pdf.Record(r, "Citometría SIMULACRO"), ["revision-documental-listado.pdf"] = pdf.List(new[] { r }, "Citometría SIMULACRO", "Solo registro QA ficticio") };
        foreach (var file in outputs) { using var stream = new MemoryStream(file.Value); using var parsed = PdfReader.Open(stream, PdfDocumentOpenMode.Import); Assert.True(parsed.PageCount > 0); var dir = Environment.GetEnvironmentVariable("QMSFLOWDOC_REVIEW_QA_DIR"); if (!string.IsNullOrWhiteSpace(dir)) await File.WriteAllBytesAsync(Path.Combine(dir, file.Key), file.Value); }
        Assert.NotEmpty(storage.Content);
    }
    private DocumentReviewForm Form() => new() { Reason = "SIMULACRO: revisar versión antes de implantar / confirmar vigencia", PracticeAndScope = "Alcance y práctica real QA coherentes, sin duplicidades", Responsibilities = "Facultativo designado para revisión técnica; Calidad para revisión del sistema", RecordsAndRepositories = "Registro QA en módulo autorizado; fuentes recuperables", ReferencesAndSources = "Fuentes ficticias QA v1 comprobadas; referencias cruzadas concordantes", ImpactAssessment = "Sin cambio de desempeño clínico en el simulacro; impacto técnico y de riesgos evaluado", TrainingAssessmentAndAudience = "No requiere nueva formación en el simulacro; personal informado por circuito QA", PublicationAndWithdrawalReadiness = "Índice y comunicación QA comprobados; procedimiento de retirada de copias previas referenciado; implantación inmediata segura", Conclusion = "Contenido conforme y aplicable, fuentes y condiciones comprobadas", Checks = Enum.GetValues<DocumentReviewCheck>().Select(k => new DocumentReviewCheckResult { Kind = k, Outcome = DocumentReviewOutcome.PASS, Notes = "Evidencia QA comprobada" }).ToList() };
    [Fact]
    public async Task ArchivedDocumentRetainsReviewHistoryButCannotStartAnotherReview()
    {
        var review = await DraftAsync();
        await using (var db = new QmsDbContext(options))
        {
            (await db.Documents.SingleAsync(d => d.Id == docId)).IsDeleted = true;
            await db.SaveChangesAsync();
        }
        Assert.Equal(review.Id, (await service.GetAsync(qualityPrincipal, review.Id)).Id);
        await Assert.ThrowsAnyAsync<Exception>(async () => { await DraftAsync(); });
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.GetAsync(new ClaimsPrincipal(), review.Id));
    }
    private async Task<DocumentReviewRecord> DraftAsync(DocumentReviewForm? form = null, DocumentReviewKind kind = DocumentReviewKind.VERSION_APPROVAL) => await service.GetAsync(authorPrincipal, await service.SaveAsync(authorPrincipal, Guid.Empty, Guid.Empty, versionId, kind, form ?? Form()));
    private async Task<DocumentReviewRecord> ReadyAsync() { var r = await DraftAsync(); await service.TechnicalAsync(techPrincipal, r.Id, r.RevisionToken, "Dictamen técnico QA conforme", Password); r = await service.GetAsync(qualityPrincipal, r.Id); await service.QualityAsync(qualityPrincipal, r.Id, r.RevisionToken, "Dictamen de Calidad QA conforme", Password); return await service.GetAsync(qualityPrincipal, r.Id); }
    private Task<bool> ApproveAsync(Guid? token) => documents.UpdateStatusAsync(docId, DocumentStatus.APPROVED, "Aprobación final QA con condiciones comprobadas", quality.Id, "NOMBRE NO FIABLE", Password, versionId, token);
    private async Task<Document> CurrentDocumentAsync() { await using var db = new QmsDbContext(options); return await db.Documents.AsNoTracking().Include(d => d.Versions).SingleAsync(d => d.Id == docId); }
    private async Task MakeApprovedAsync() { await using var db = new QmsDbContext(options); var d = await db.Documents.SingleAsync(); d.Status = DocumentStatus.APPROVED; var v = await db.DocumentVersions.SingleAsync(); v.ApprovedByUserId = quality.Id; v.ApprovalDate = DateTime.UtcNow.AddDays(-3); v.EffectiveFrom = DateTime.UtcNow.AddDays(-2); await db.SaveChangesAsync(); }
    private static RestrictedEvidenceReference Evidence() => new() { Code = "EV-QA", Version = "1", RepositoryReference = "Custodia institucional QA; referencia ficticia", ApprovedBy = "Responsable QA", ApprovedOn = DateTime.Today, Sha256 = new string('a', 64) };
    private static ApplicationUser Account(string userName, string name) => new() { Id = Guid.NewGuid(), UserName = userName, FullName = name };
    private static ClaimsPrincipal Principal(ApplicationUser user) => new(new ClaimsIdentity(new[] { new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()), new Claim(ClaimTypes.Name, user.UserName!) }, "test"));
    public void Dispose() { users.Dispose(); identityDb.Dispose(); connection.Dispose(); }
    private sealed class Factory(DbContextOptions<QmsDbContext> options) : IDbContextFactory<QmsDbContext> { public QmsDbContext CreateDbContext() => new(options); }
    private sealed class Storage(byte[] bytes) : IDocumentStorageService
    {
        public byte[] Content = bytes;
        public Task<Stream> ReadFileAsync(string path, CancellationToken ct = default) => Task.FromResult<Stream>(new MemoryStream(Content));
        public Task<DocumentStorageResult> SaveFileAsync(Stream s, string f, string sub, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<bool> FileExistsAsync(string path, CancellationToken ct = default) => Task.FromResult(true);
        public Task<bool> ArchiveFileAsync(string path, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<string> CopyToLocalTempAsync(string path, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<string> CalculateHashAsync(string path, CancellationToken ct = default) => Task.FromResult(Convert.ToHexString(SHA256.HashData(Content)));
        public Task<FileMetadata?> GetMetadataAsync(string path, CancellationToken ct = default) => throw new NotSupportedException();
        public Task CreateFolderStructureAsync(CancellationToken ct = default) => Task.CompletedTask;
    }
}

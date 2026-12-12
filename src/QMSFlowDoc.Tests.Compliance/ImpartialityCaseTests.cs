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

public sealed class ImpartialityCaseTests : IDisposable
{
    private const string Password = "QA-Only-NotARealCredential123!";
    private readonly SqliteConnection connection = new("Data Source=:memory:");
    private readonly DbContextOptions<QmsDbContext> options;
    private readonly QmsDbContext identityDb;
    private readonly UserManager<ApplicationUser> users;
    private readonly ApplicationUser declarant = new() { Id = Guid.NewGuid(), UserName = "declarant.qa", FullName = "Profesional QA" };
    private readonly ApplicationUser reviewer = new() { Id = Guid.NewGuid(), UserName = "reviewer.qa", FullName = "Calidad QA" };
    private readonly ApplicationUser stranger = new() { Id = Guid.NewGuid(), UserName = "stranger.qa", FullName = "Otra persona QA" };
    private readonly ClaimsPrincipal own, custody, other;
    private readonly Permissions permissions;
    private readonly ImpartialityCaseService service;
    private readonly Guid declarantStaff = Guid.NewGuid(), reviewerStaff = Guid.NewGuid(), otherStaff = Guid.NewGuid(), proof = Guid.NewGuid();

    public ImpartialityCaseTests()
    {
        connection.Open(); options = new DbContextOptionsBuilder<QmsDbContext>().UseSqlite(connection).Options;
        identityDb = new(options); identityDb.Database.EnsureCreated();
        users = new(new UserStore<ApplicationUser, ApplicationRole, QmsDbContext, Guid>(identityDb), Options.Create(new IdentityOptions()),
            new PasswordHasher<ApplicationUser>(), [], [], new UpperInvariantLookupNormalizer(), new IdentityErrorDescriber(), null!, NullLogger<UserManager<ApplicationUser>>.Instance);
        foreach (var account in new[] { declarant, reviewer, stranger }) Assert.True(users.CreateAsync(account, Password).GetAwaiter().GetResult().Succeeded);
        var quality = new ApplicationRole("Responsable calidad") { Id = Guid.NewGuid(), NormalizedName = "RESPONSABLE CALIDAD" };
        identityDb.Roles.Add(quality); identityDb.UserRoles.Add(new IdentityUserRole<Guid> { RoleId = quality.Id, UserId = reviewer.Id });
        identityDb.StaffProfiles.AddRange(new StaffProfile { Id = declarantStaff, UserId = declarant.Id, PositionTitle = "Facultativo", Department = "Citometría" },
            new StaffProfile { Id = reviewerStaff, UserId = reviewer.Id, PositionTitle = "Responsable Calidad", Department = "Citometría" },
            new StaffProfile { Id = otherStaff, UserId = stranger.Id, PositionTitle = "Técnico", Department = "Citometría" });
        var document = new Document { Id = Guid.NewGuid(), DocCode = "REG-QA-ETICA", Title = "Resolución institucional y evidencias - SIMULACRO", Status = DocumentStatus.APPROVED };
        document.Versions.Add(new DocumentVersion { Id = proof, DocumentId = document.Id, VersionLabel = "1.0", IsCurrent = true, MimeType = "application/pdf", FileName = "resolucion-qa.pdf", Sha256 = new string('d', 64) });
        identityDb.Documents.Add(document); identityDb.ImpartialityDeclarations.Add(new ImpartialityDeclaration { Id = Guid.NewGuid(), DeclarantName = "Histórico QA", Scope = "Proveedor", Description = "Registro ficticio anterior", Decision = "Revisión anterior sin completar metadatos nuevos" });
        identityDb.SaveChanges(); own = Principal(declarant.Id); custody = Principal(reviewer.Id); other = Principal(stranger.Id);
        permissions = new(reviewer.Id); var factory = new Factory(options); service = new(factory, new ControlledRecordAccessService(factory, permissions), users);
    }

    [Fact]
    public async Task PageLoadQueriesExecuteOnSqliteAndSeparateCustody()
    {
        Assert.NotNull(await service.AccessAsync(own)); Assert.Empty(await service.ListAsync(own));
        Assert.Equal(new[] { "Calidad QA", "Otra persona QA", "Profesional QA" }, (await service.StaffAsync(own)).Select(s => s.Name));
        Assert.Empty(await service.DocumentsAsync(own)); Assert.Single(await service.DocumentsAsync(custody)); Assert.Single(await service.LegacyAsync(custody));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.LegacyAsync(own));
    }

    [Fact]
    public async Task NegativeAnnualDeclarationIsNominalAndCannotBeOverwritten()
    {
        var c = await SubmittedAsync(); var p = ImpartialityData.Statement(c);
        Assert.False(p.HasConflict); Assert.True(c.SubmittedByDeclarant); Assert.Equal(declarant.Id, c.DeclarantUserId);
        Assert.Equal("Profesional QA", c.DeclarantName); Assert.Equal("Facultativo", c.DeclarantPosition); Assert.NotNull(c.SubmittedAt);
        await Assert.ThrowsAsync<ControlledRecordValidationException>(() => service.SaveDraftAsync(own, c.Id, c.RevisionToken, p, "Sobrescribir"));
    }

    [Fact]
    public async Task AnotherUserCannotReadWriteOrExportNominalCase()
    {
        var c = await SubmittedAsync(); Assert.Empty(await service.ListAsync(other));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.GetAsync(other, c.Id));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.LogExportAsync(other, c.Id, false, "hash", "expediente"));
        var p = Statement(); p.DeclarantStaffId = otherStaff;
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.SaveDraftAsync(other, c.Id, c.RevisionToken, p, "Intento ajeno"));
    }

    [Fact]
    public async Task OwnPrintPermissionIsCheckedIndependentlyOfRead()
    {
        var c = await SubmittedAsync(); permissions.OwnPrint = false;
        Assert.NotNull(await service.GetAsync(own, c.Id));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.GetAsync(own, c.Id, true));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.LogExportAsync(own, null, false, "hash", "lista"));
    }

    [Fact]
    public async Task NominalConfirmationRequiresPasswordAcknowledgmentAndAnnualDates()
    {
        var p = Statement(); p.TruthfulnessAcknowledged = false; var c = await DraftAsync(p);
        await Assert.ThrowsAsync<ControlledRecordValidationException>(() => service.SubmitAsync(own, c.Id, c.RevisionToken, Password));
        p.TruthfulnessAcknowledged = true; p.NextDeclarationDate = DateTime.Today.AddYears(2);
        await service.SaveDraftAsync(own, c.Id, c.RevisionToken, p, "Completar"); c = await service.GetAsync(own, c.Id);
        await Assert.ThrowsAsync<ControlledRecordValidationException>(() => service.SubmitAsync(own, c.Id, c.RevisionToken, Password));
        await Assert.ThrowsAsync<ControlledRecordValidationException>(() => service.SubmitAsync(own, c.Id, c.RevisionToken, "wrong"));
    }

    [Fact]
    public async Task PositionAndUnitMustExistInPersonnel()
    {
        var c = await DraftAsync(); await using var db = new QmsDbContext(options); var person = await db.StaffProfiles.SingleAsync(s => s.Id == declarantStaff); person.PositionTitle = ""; await db.SaveChangesAsync();
        await Assert.ThrowsAsync<ControlledRecordValidationException>(() => service.SubmitAsync(own, c.Id, c.RevisionToken, Password));
    }

    [Fact]
    public async Task AnnualDuplicateIsRejectedButChangedCircumstancesAreAllowed()
    {
        await SubmittedAsync(); var c = await DraftAsync();
        await Assert.ThrowsAsync<ControlledRecordValidationException>(() => service.SubmitAsync(own, c.Id, c.RevisionToken, Password));
        var p = ImpartialityData.Statement(c); p.Reason = DeclarationReason.CHANGE;
        await service.SaveDraftAsync(own, c.Id, c.RevisionToken, p, "Cambio sobrevenido"); c = await service.GetAsync(own, c.Id);
        await service.SubmitAsync(own, c.Id, c.RevisionToken, Password);
        Assert.Equal(2, (await service.ListAsync(own)).Count);
    }

    [Fact]
    public async Task RegistrationForAnotherPersonRequiresApprovedSignedPdf()
    {
        var c = await DraftAsync(user: custody);
        await Assert.ThrowsAsync<ControlledRecordValidationException>(() => service.SubmitAsync(custody, c.Id, c.RevisionToken, Password));
        var p = Statement(); p.SignedEvidenceVersionId = proof;
        await service.SaveDraftAsync(custody, c.Id, c.RevisionToken, p, "Incorporar PDF firmado"); c = await service.GetAsync(custody, c.Id);
        await service.SubmitAsync(custody, c.Id, c.RevisionToken, Password); c = await service.GetAsync(own, c.Id);
        Assert.False(c.SubmittedByDeclarant); Assert.Contains(new string('d', 64), c.SignedEvidenceSnapshot);
    }

    [Fact]
    public async Task SelfAssessmentIsRejectedEvenForAdministrator()
    {
        var p = Statement(); p.DeclarantStaffId = reviewerStaff; var c = await DraftAsync(p, custody);
        await service.SubmitAsync(custody, c.Id, c.RevisionToken, Password); c = await service.GetAsync(custody, c.Id);
        await AddAdminAsync(reviewer.Id);
        await Assert.ThrowsAsync<ControlledRecordValidationException>(() => service.AssessAsync(custody, c.Id, c.RevisionToken, Assessment(), Password));
    }

    [Fact]
    public async Task SignedPdfMayRemainInRestrictedInstitutionalCustody()
    {
        var p = Statement(); p.ExternalSignedEvidence = External("FIRMA-QA-001"); var c = await DraftAsync(p, custody);
        await service.SubmitAsync(custody, c.Id, c.RevisionToken, Password); c = await service.GetAsync(own, c.Id);
        Assert.Contains("FIRMA-QA-001", c.SignedEvidenceSnapshot); Assert.Contains("QMS no accede al archivo", c.SignedEvidenceSnapshot);
        Assert.False(c.SubmittedByDeclarant); Assert.Null(ImpartialityData.Statement(c).SignedEvidenceVersionId);
    }

    [Fact]
    public async Task RestrictedEvidenceNeedsRecoverableReferenceApprovalAndValidHash()
    {
        var p = Statement(); p.ExternalSignedEvidence = External("FIRMA-QA-002"); p.ExternalSignedEvidence.Sha256 = "No es una huella válida";
        var c = await DraftAsync(p, custody);
        await Assert.ThrowsAsync<ControlledRecordValidationException>(() => service.SubmitAsync(custody, c.Id, c.RevisionToken, Password));
        p.ExternalSignedEvidence = External("FIRMA-QA-002"); p.ExternalSignedEvidence.ApprovedOn = DateTime.Today.AddDays(1);
        await service.SaveDraftAsync(custody, c.Id, c.RevisionToken, p, "Completar referencia"); c = await service.GetAsync(custody, c.Id);
        await Assert.ThrowsAsync<ControlledRecordValidationException>(() => service.SubmitAsync(custody, c.Id, c.RevisionToken, Password));
    }

    [Fact]
    public async Task InstitutionalDecisionAndEffectivenessCanUseOnlyRestrictedEvidence()
    {
        var p = Statement(); p.AffectsLeadership = true; var c = await SubmittedAsync(p);
        var a = Assessment(true); a.EvidenceVersionIds.Clear(); a.InstitutionalAuthority = "Dirección independiente QA"; a.ExternalInstitutionalEvidence = External("RES-QA-003");
        await service.AssessAsync(custody, c.Id, c.RevisionToken, a, Password); c = await service.GetAsync(own, c.Id); var r = c.Reviews.Single();
        Assert.Contains("RES-QA-003", r.EvidenceSnapshot);
        var close = Closure(true); close.EvidenceVersionIds.Clear(); close.ExternalEvidence.Add(External("EFIC-QA-003"));
        await service.CloseReviewAsync(custody, r.Id, r.RevisionToken, close, Password); r = (await service.GetAsync(own, c.Id)).Reviews.Single();
        Assert.Contains("EFIC-QA-003", r.ClosureEvidenceSnapshot);
        await service.EndMeasureAsync(custody, r.Id, r.RevisionToken, "Relación finalizada y riesgo inexistente comprobado", new(), ImpartialityRiskLevel.NONE, Password, new() { External("FIN-QA-003") });
        Assert.False(ImpartialityData.ActiveMeasure((await service.GetAsync(own, c.Id)).Reviews.Single()));
    }

    [Fact]
    public async Task ImplicatedReviewerCannotEvaluateCase()
    {
        var p = Statement(); p.InvolvedStaffIds.Add(reviewerStaff); var c = await SubmittedAsync(p);
        await Assert.ThrowsAsync<ControlledRecordValidationException>(() => service.AssessAsync(custody, c.Id, c.RevisionToken, Assessment(), Password));
    }

    [Fact]
    public async Task LeadershipRequiresInstitutionalIndependentEvidence()
    {
        var p = Statement(); p.AffectsLeadership = true; var c = await SubmittedAsync(p);
        Assert.True(c.RequiresInstitutionalReview);
        await Assert.ThrowsAsync<ControlledRecordValidationException>(() => service.AssessAsync(custody, c.Id, c.RevisionToken, Assessment(), Password));
        var a = Assessment(); a.InstitutionalAuthority = "Dirección institucional QA, independiente del caso"; a.InstitutionalEvidenceVersionId = proof;
        await service.AssessAsync(custody, c.Id, c.RevisionToken, a, Password);
        Assert.Contains("REG-QA-ETICA", (await service.GetAsync(custody, c.Id)).Reviews.Single().EvidenceSnapshot);
    }

    [Fact]
    public async Task ModerateRiskNeedsMitigationAndHighRiskNeedsWithdrawalAndEscalation()
    {
        var c = await SubmittedAsync(); var a = Assessment(); a.InitialRisk = ImpartialityRiskLevel.MODERATE;
        await Assert.ThrowsAsync<ControlledRecordValidationException>(() => service.AssessAsync(custody, c.Id, c.RevisionToken, a, Password));
        a.InitialRisk = ImpartialityRiskLevel.HIGH; a.Measure = ImpartialityMeasure.WITHDRAWAL;
        await Assert.ThrowsAsync<ControlledRecordValidationException>(() => service.AssessAsync(custody, c.Id, c.RevisionToken, a, Password));
        a.WithdrawalConfirmed = true; a.InstitutionalAuthority = "Dirección QA"; a.InstitutionalEvidenceVersionId = proof;
        await service.AssessAsync(custody, c.Id, c.RevisionToken, a, Password);
    }

    [Fact]
    public async Task LeadershipAppointedAfterDeclarationStillRequiresInstitutionalEvidence()
    {
        var c = await SubmittedAsync(); Assert.False(c.RequiresInstitutionalReview);
        await using var db = new QmsDbContext(options); var roleId = await db.Roles.Where(r => r.Name == "Responsable calidad").Select(r => r.Id).SingleAsync();
        db.UserRoles.Add(new IdentityUserRole<Guid> { UserId = declarant.Id, RoleId = roleId }); await db.SaveChangesAsync();
        await Assert.ThrowsAsync<ControlledRecordValidationException>(() => service.AssessAsync(custody, c.Id, c.RevisionToken, Assessment(), Password));
    }

    [Fact]
    public async Task CustodyRevocationTakesEffectInExistingCircuit()
    {
        var c = await SubmittedAsync(); Assert.NotNull(await service.GetAsync(custody, c.Id)); permissions.CustodyEnabled = false;
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.GetAsync(custody, c.Id));
        Assert.Empty(await service.DocumentsAsync(custody));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.AssessAsync(custody, c.Id, c.RevisionToken, Assessment(), Password));
    }

    [Fact]
    public async Task NegativeReviewClosesOnlyAfterExplicitEffectivenessVerification()
    {
        var c = await AssessedAsync(); var r = c.Reviews.Single(); var close = Closure(); close.Effectiveness = "";
        await Assert.ThrowsAsync<ControlledRecordValidationException>(() => service.CloseReviewAsync(custody, r.Id, r.RevisionToken, close, Password));
        var original = r.AssessmentJson; await service.CloseReviewAsync(custody, r.Id, r.RevisionToken, Closure(), Password);
        c = await service.GetAsync(own, c.Id); r = c.Reviews.Single();
        Assert.Equal(ImpartialityCaseStatus.REVIEW_CLOSED, c.Status); Assert.Equal(original, r.AssessmentJson); Assert.False(r.MeasuresContinue);
        Assert.Equal(ImpartialityRiskLevel.NONE, r.ActualResidualRisk);
    }

    [Fact]
    public async Task ClosingReviewDoesNotExtinguishContinuingMeasures()
    {
        var c = await AssessedAsync(mitigated: true); var r = c.Reviews.Single(); var close = Closure(continuing: true); close.ActualResidualRisk = ImpartialityRiskLevel.MODERATE;
        await service.CloseReviewAsync(custody, r.Id, r.RevisionToken, close, Password); c = await service.GetAsync(own, c.Id); r = c.Reviews.Single();
        Assert.Equal(ImpartialityCaseStatus.REVIEW_CLOSED, c.Status); Assert.True(ImpartialityData.ActiveMeasure(r)); Assert.NotNull(r.MeasureReviewDate);
        var review = Assessment(); await service.AssessAsync(custody, c.Id, c.RevisionToken, review, Password);
        Assert.True(ImpartialityData.ActiveMeasure((await service.GetAsync(own, c.Id)).Reviews.Single(x => x.Id == r.Id)));
    }

    [Fact]
    public async Task ResidualRiskCannotBeHiddenByClosingWithoutMeasures()
    {
        var c = await AssessedAsync(mitigated: true); var r = c.Reviews.Single(); var close = Closure(); close.ActualResidualRisk = ImpartialityRiskLevel.MODERATE;
        await Assert.ThrowsAsync<ControlledRecordValidationException>(() => service.CloseReviewAsync(custody, r.Id, r.RevisionToken, close, Password));
        close.ActualResidualRisk = ImpartialityRiskLevel.LOW; close.EvidenceVersionIds.Clear();
        await Assert.ThrowsAsync<ControlledRecordValidationException>(() => service.CloseReviewAsync(custody, r.Id, r.RevisionToken, close, Password));
    }

    [Fact]
    public async Task EndingMeasureNeedsIndependentResolutionLowRiskAndEvidence()
    {
        var c = await AssessedAsync(mitigated: true); var r = c.Reviews.Single(); await service.CloseReviewAsync(custody, r.Id, r.RevisionToken, Closure(true), Password);
        r = (await service.GetAsync(own, c.Id)).Reviews.Single();
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.EndMeasureAsync(own, r.Id, r.RevisionToken, "Finalizar", new() { proof }, ImpartialityRiskLevel.NONE, Password));
        await Assert.ThrowsAsync<ControlledRecordValidationException>(() => service.EndMeasureAsync(custody, r.Id, r.RevisionToken, "Finalizar", new(), ImpartialityRiskLevel.NONE, Password));
        await Assert.ThrowsAsync<ControlledRecordValidationException>(() => service.EndMeasureAsync(custody, r.Id, r.RevisionToken, "Finalizar", new() { proof }, ImpartialityRiskLevel.HIGH, Password));
        await service.EndMeasureAsync(custody, r.Id, r.RevisionToken, "Finalizó la relación comercial y se verificó ausencia de influencia", new() { proof }, ImpartialityRiskLevel.NONE, Password);
        var final = (await service.GetAsync(own, c.Id)).Reviews.Single(); Assert.False(ImpartialityData.ActiveMeasure(final)); Assert.True(final.MeasuresContinue); Assert.NotNull(final.MeasuresEndedAt);
        Assert.Equal(r.EffectivenessVerification, final.EffectivenessVerification);
    }

    [Fact]
    public async Task StaleRevisionsPreventDuplicateAssessments()
    {
        var c = await SubmittedAsync(); await service.AssessAsync(custody, c.Id, c.RevisionToken, Assessment(), Password);
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => service.AssessAsync(custody, c.Id, c.RevisionToken, Assessment(), Password));
        Assert.Single((await service.GetAsync(own, c.Id)).Reviews);
    }

    [Fact]
    public async Task AdminCannotAnnulEvaluatedCasesOrEraseMeasures()
    {
        var c = await AssessedAsync(); await AddAdminAsync(reviewer.Id);
        await Assert.ThrowsAsync<ControlledRecordValidationException>(() => service.AnnulAsync(custody, c.Id, c.RevisionToken, "Eliminar", Password));
        var draft = await DraftAsync(); await service.AnnulAsync(custody, draft.Id, draft.RevisionToken, "Borrador creado por error", Password);
        Assert.Equal(ImpartialityCaseStatus.ANNULLED, (await service.GetAsync(own, draft.Id)).Status);
    }

    [Fact]
    public async Task ChangedPasswordAndInactiveAccountsCannotConfirmFromOldCircuit()
    {
        var c = await DraftAsync(); await using var db = new QmsDbContext(options); var user = await db.Users.SingleAsync(u => u.Id == declarant.Id);
        user.PasswordHash = users.PasswordHasher.HashPassword(user, "QA-Changed-123!"); await db.SaveChangesAsync();
        await Assert.ThrowsAsync<ControlledRecordValidationException>(() => service.SubmitAsync(own, c.Id, c.RevisionToken, Password));
        user.IsActive = false; await db.SaveChangesAsync(); await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.GetAsync(own, c.Id));
    }

    [Fact]
    public async Task HistoricalRecordsRemainUnchangedAndRequireCustodyToExport()
    {
        var legacy = Assert.Single(await service.LegacyAsync(custody)); await SubmittedAsync();
        var after = Assert.Single(await service.LegacyAsync(custody)); Assert.Equal(legacy.Decision, after.Decision); Assert.Null(after.ReviewerName);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.LogExportAsync(own, legacy.Id, true, "hash", "histórico"));
    }

    [Fact]
    public async Task AuditKeepsAssessmentAndClosureSnapshots()
    {
        var c = await AssessedAsync(); var r = c.Reviews.Single(); await service.CloseReviewAsync(custody, r.Id, r.RevisionToken, Closure(), Password);
        await using var db = new QmsDbContext(options); var log = await db.AuditLogs.SingleAsync(a => a.EntityId == c.Id && a.Action == "CLOSE_REVIEW");
        Assert.NotNull(log.BeforeSnapshot); Assert.NotNull(log.AfterSnapshot);
        var childLog = await db.AuditLogs.SingleAsync(a => a.EntityId == r.Id && a.Action == "CLOSE_ASSESSMENT");
        Assert.Contains("EffectivenessVerification", childLog.AfterSnapshot); Assert.NotNull(childLog.BeforeSnapshot);
    }

    [Fact]
    public async Task PdfsCoverNegativeConflictLegacyAndFilteredList()
    {
        var negative = await AssessedAsync(); var nr = negative.Reviews.Single(); await service.CloseReviewAsync(custody, nr.Id, nr.RevisionToken, Closure(), Password); negative = await service.GetAsync(own, negative.Id);
        var changed = Statement(); changed.Reason = DeclarationReason.CHANGE; changed.HasConflict = true; changed.Description = "Relación comercial aparente en proveedor QA";
        var conflict = await AssessedAsync(mitigated: true, statement: changed); var cr = conflict.Reviews.Single(); await service.CloseReviewAsync(custody, cr.Id, cr.RevisionToken, Closure(true), Password); conflict = await service.GetAsync(own, conflict.Id);
        var old = Assert.Single(await service.LegacyAsync(custody)); var pdf = new ImpartialityPdfService(); var files = new Dictionary<string, byte[]>
        {
            ["imparcialidad-negativa.pdf"] = pdf.Case(negative, "Citometría - SIMULACRO"), ["imparcialidad-conflicto.pdf"] = pdf.Case(conflict, "Citometría - SIMULACRO"),
            ["imparcialidad-historico.pdf"] = pdf.Legacy(old, "Citometría - SIMULACRO"), ["imparcialidad-listado.pdf"] = pdf.List(new[] { negative, conflict }, "Citometría - SIMULACRO", "Custodia QA, datos ficticios")
        };
        foreach (var file in files) { using var stream = new MemoryStream(file.Value); using var parsed = PdfReader.Open(stream, PdfDocumentOpenMode.Import); Assert.True(parsed.PageCount > 0);
            var directory = Environment.GetEnvironmentVariable("QMSFLOWDOC_IMPARTIALITY_QA_DIR"); if (!string.IsNullOrWhiteSpace(directory)) await File.WriteAllBytesAsync(Path.Combine(directory, file.Key), file.Value); }
    }

    private ImpartialityStatement Statement() => new() { DeclarantStaffId = declarantStaff, Scope = "Actividad asistencial, proveedores, docencia e investigación", Description = "Declaro no identificar conflictos de interés en el ámbito indicado", TruthfulnessAcknowledged = true };
    private static RestrictedEvidenceReference External(string code) => new() { Code = code, Version = "1", RepositoryReference = "Repositorio institucional restringido; expediente QA, anexo " + code,
        Sha256 = new string('e', 64), ApprovedBy = "Custodio institucional QA", ApprovedOn = DateTime.Today };
    private ImpartialityAssessment Assessment(bool mitigated = false) => new() { InitialRisk = mitigated ? ImpartialityRiskLevel.MODERATE : ImpartialityRiskLevel.NONE, PlannedResidualRisk = mitigated ? ImpartialityRiskLevel.LOW : ImpartialityRiskLevel.NONE,
        ImpactRationale = "Valoradas relaciones e impacto en decisiones del ámbito QA", Measure = mitigated ? ImpartialityMeasure.SUPERVISION : ImpartialityMeasure.DECLARATION_ONLY,
        Measures = mitigated ? "Supervisión independiente de compras; no participar en la decisión final" : "Sin medidas adicionales; comunicar cambios y revisar anualmente",
        OwnerStaffId = reviewerStaff, ActionDueDate = DateTime.Today.AddDays(15), IndependenceStatement = "No tengo relación ni interés en el caso; independiente del declarante", EvidenceVersionIds = new() { proof } };
    private ImpartialityClosure Closure(bool continuing = false) => new() { ActualResidualRisk = continuing ? ImpartialityRiskLevel.LOW : ImpartialityRiskLevel.NONE,
        Effectiveness = "Comprobadas relaciones y decisiones; supervisión eficaz según evidencia QA", MeasuresContinue = continuing, MeasureReviewDate = continuing ? DateTime.Today.AddMonths(6) : null, EvidenceVersionIds = new() { proof } };
    private async Task<ImpartialityCase> DraftAsync(ImpartialityStatement? p = null, ClaimsPrincipal? user = null) { user ??= own; var id = await service.SaveDraftAsync(user, Guid.Empty, Guid.Empty, p ?? Statement(), "Alta de declaración QA"); return await service.GetAsync(user, id); }
    private async Task<ImpartialityCase> SubmittedAsync(ImpartialityStatement? p = null) { var c = await DraftAsync(p); await service.SubmitAsync(own, c.Id, c.RevisionToken, Password); return await service.GetAsync(own, c.Id); }
    private async Task<ImpartialityCase> AssessedAsync(bool mitigated = false, ImpartialityStatement? statement = null) { var c = await SubmittedAsync(statement); await service.AssessAsync(custody, c.Id, c.RevisionToken, Assessment(mitigated), Password); return await service.GetAsync(own, c.Id); }
    private async Task AddAdminAsync(Guid userId) { await using var db = new QmsDbContext(options); var role = new ApplicationRole("Administrador") { Id = Guid.NewGuid(), NormalizedName = "ADMINISTRADOR" }; db.Roles.Add(role); db.UserRoles.Add(new IdentityUserRole<Guid> { RoleId = role.Id, UserId = userId }); await db.SaveChangesAsync(); }
    private static ClaimsPrincipal Principal(Guid id) => new(new ClaimsIdentity(new[] { new Claim(ClaimTypes.NameIdentifier, id.ToString()) }, "test"));
    public void Dispose() { users.Dispose(); identityDb.Dispose(); connection.Dispose(); }
    private sealed class Factory(DbContextOptions<QmsDbContext> options) : IDbContextFactory<QmsDbContext> { public QmsDbContext CreateDbContext() => new(options); }
    private sealed class Permissions(Guid custodianId) : IPermissionService
    {
        public bool OwnPrint { get; set; } = true;
        public bool CustodyEnabled { get; set; } = true;
        public Task<PermissionSettingDto> GetPermissionsForUserAsync(ClaimsPrincipal principal, string section) => Task.FromResult(section == "Impartiality" ? new PermissionSettingDto(true, true, true, false, OwnPrint, false) :
            CustodyEnabled && principal.FindFirstValue(ClaimTypes.NameIdentifier) == custodianId.ToString() ? new PermissionSettingDto(true, true, true, true, true, true) : new PermissionSettingDto(false, false, false, false, false, false));
        public Task<List<RolePermissionDto>> GetRolePermissionsAsync() => throw new NotSupportedException();
        public Task SaveRolePermissionsAsync(List<RolePermissionDto> value) => throw new NotSupportedException();
    }
}

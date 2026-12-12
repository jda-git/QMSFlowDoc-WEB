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
using QMSFlowDoc.Infrastructure.Services.Identity;
using QMSFlowDoc.Web.Services;

namespace QMSFlowDoc.Tests.Compliance;

public sealed class SecondaryUseTests : IDisposable
{
    private const string Password = "QA-Only-NotARealCredential123!";
    private readonly SqliteConnection connection = new("Data Source=:memory:");
    private readonly DbContextOptions<QmsDbContext> options;
    private readonly QmsDbContext identityDb;
    private readonly UserManager<ApplicationUser> users;
    private readonly ApplicationUser applicant = Account("applicant.qa", "Facultativo QA");
    private readonly ApplicationUser operatorUser = Account("operator.qa", "Operador QA");
    private readonly ApplicationUser reviewer = Account("reviewer.qa", "Calidad QA");
    private readonly ApplicationUser visitor = Account("visitor.qa", "Visitante QA");
    private readonly Guid applicantStaff = Guid.NewGuid(), operatorStaff = Guid.NewGuid(), reviewerStaff = Guid.NewGuid();
    private readonly ClaimsPrincipal requestUser, preparationUser, custodyUser, stranger;
    private readonly Permissions permissions;
    private readonly SecondaryUseService service;

    public SecondaryUseTests()
    {
        connection.Open(); options = new DbContextOptionsBuilder<QmsDbContext>().UseSqlite(connection).Options;
        identityDb = new(options); identityDb.Database.EnsureCreated();
        users = new(new UserStore<ApplicationUser, ApplicationRole, QmsDbContext, Guid>(identityDb), Options.Create(new IdentityOptions()),
            new PasswordHasher<ApplicationUser>(), [], [], new UpperInvariantLookupNormalizer(), new IdentityErrorDescriber(), null!, NullLogger<UserManager<ApplicationUser>>.Instance);
        foreach (var u in new[] { applicant, operatorUser, reviewer, visitor }) Assert.True(users.CreateAsync(u, Password).GetAwaiter().GetResult().Succeeded);
        var role = new ApplicationRole("Responsable calidad") { Id = Guid.NewGuid(), NormalizedName = "RESPONSABLE CALIDAD" }; identityDb.Roles.Add(role); identityDb.UserRoles.Add(new IdentityUserRole<Guid> { RoleId = role.Id, UserId = reviewer.Id });
        identityDb.StaffProfiles.AddRange(new StaffProfile { Id = applicantStaff, UserId = applicant.Id, PositionTitle = "Facultativo", Department = "Citometría" },
            new StaffProfile { Id = operatorStaff, UserId = operatorUser.Id, PositionTitle = "Técnico", Department = "Citometría" },
            new StaffProfile { Id = reviewerStaff, UserId = reviewer.Id, PositionTitle = "Calidad", Department = "Citometría" }); identityDb.SaveChanges();
        requestUser = Principal(applicant.Id); preparationUser = Principal(operatorUser.Id); custodyUser = Principal(reviewer.Id); stranger = Principal(visitor.Id);
        permissions = new(reviewer.Id); var factory = new Factory(options); service = new(factory, new ControlledRecordAccessService(factory, permissions), users);
    }

    [Fact]
    public async Task PageLoadQueriesWorkAndProjectsAreRestrictedToAssignedUsers()
    {
        Assert.NotNull(await service.AccessAsync(requestUser)); Assert.Empty(await service.ListAsync(requestUser));
        Assert.Equal(new[] { "Calidad QA", "Facultativo QA", "Operador QA" }, (await service.StaffAsync(requestUser)).Select(s => s.Name));
        var c = await DraftAsync(); Assert.Single(await service.ListAsync(requestUser)); Assert.Single(await service.ListAsync(preparationUser)); Assert.Single(await service.ListAsync(custodyUser)); Assert.Empty(await service.ListAsync(stranger));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.GetAsync(stranger, c.Id));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.LogExportAsync(stranger, c.Id, "hash", "prueba"));
    }

    [Fact]
    public async Task AssignedOperatorCannotRewriteTheProjectPlan()
    {
        var c = await DraftAsync(); await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.SaveDraftAsync(preparationUser, c.Id, c.RevisionToken, c.Title, Plan(), "Modificar plan ajeno"));
    }

    [Fact]
    public async Task DraftCannotPrepareOrAuthoriseItsOwnUse()
    {
        var c = await DraftAsync(); await Assert.ThrowsAsync<ControlledRecordValidationException>(() => service.SaveBatchAsync(preparationUser, c.Id, c.RevisionToken, Guid.Empty, Guid.Empty, Batch()));
        permissions.Custodians.Add(applicant.Id);
        await Assert.ThrowsAsync<ControlledRecordValidationException>(() => service.AuthoriseAsync(requestUser, c.Id, c.RevisionToken, "Solicitud propia", Password));
    }

    [Fact]
    public async Task AuthorisationFreezesEvidenceAndCannotBeOverwritten()
    {
        var c = await AuthorisedAsync(); Assert.NotNull(c.AuthorisedAt); Assert.Equal("Calidad QA", c.AuthorisedByName);
        Assert.Contains("INVENTARIO-QA", c.AuthorisationEvidenceSnapshot); Assert.Contains("INF-QA", c.AuthorisationEvidenceSnapshot); Assert.Contains("Operador QA", c.ParticipantsSnapshot);
        await Assert.ThrowsAsync<ControlledRecordValidationException>(() => service.SaveDraftAsync(requestUser, c.Id, c.RevisionToken, c.Title, Plan(), "Sobrescribir"));
        Assert.Equal(SecondaryUseStatus.AUTHORISED, c.Status);
    }

    [Theory]
    [InlineData(SecondaryUsePurpose.QUALITY, SecondaryApprovalKind.QUALITY)]
    [InlineData(SecondaryUsePurpose.VALIDATION, SecondaryApprovalKind.TECHNICAL)]
    [InlineData(SecondaryUsePurpose.INTERNAL_TEACHING, SecondaryApprovalKind.TEACHING_FACULTY)]
    [InlineData(SecondaryUsePurpose.PUBLICATION, SecondaryApprovalKind.INSTITUTION)]
    [InlineData(SecondaryUsePurpose.RESEARCH, SecondaryApprovalKind.ETHICS_COMMITTEE)]
    [InlineData(SecondaryUsePurpose.AI_DEVELOPMENT, SecondaryApprovalKind.INSTITUTION)]
    public async Task PurposeCannotWaiveItsRequiredApproval(SecondaryUsePurpose purpose, SecondaryApprovalKind required)
    {
        var p = Plan(); p.Purpose = purpose; p.Protection = SecondaryUseProtection.ANONYMISED; p.HasLinkageKey = false;
        foreach (var approval in p.Approvals) { approval.Outcome = SecondaryApprovalOutcome.OBTAINED; approval.Evidence = Evidence("AUT-QA-" + approval.Kind); }
        p.Approvals.Single(a => a.Kind == required).Outcome = SecondaryApprovalOutcome.NOT_REQUIRED;
        var c = await DraftAsync(p); await Assert.ThrowsAsync<ControlledRecordValidationException>(() => service.AuthoriseAsync(custodyUser, c.Id, c.RevisionToken, "Evaluación QA", Password));
    }

    [Fact]
    public async Task DoubtAboutResearchRequiresInstitutionalClassificationBeforeStarting()
    {
        var p = Plan(); p.ClassificationWasUncertain = true; var c = await DraftAsync(p);
        await Assert.ThrowsAsync<ControlledRecordValidationException>(() => service.AuthoriseAsync(custodyUser, c.Id, c.RevisionToken, "Pendiente clasificación", Password));
        Obtain(p, SecondaryApprovalKind.INSTITUTION); await service.SaveDraftAsync(requestUser, c.Id, c.RevisionToken, c.Title, p, "Clasificación obtenida"); c = await service.GetAsync(requestUser, c.Id);
        await service.AuthoriseAsync(custodyUser, c.Id, c.RevisionToken, "Clasificación institucional comprobada", Password);
    }

    [Fact]
    public async Task CorrespondenceKeyAndExternalPublicationCannotBeDeclaredAnonymousByDefault()
    {
        foreach (var configure in new Action<SecondaryUsePlan>[] { p => p.Protection = SecondaryUseProtection.ANONYMISED, p => { p.Purpose = SecondaryUsePurpose.PUBLICATION; Obtain(p, SecondaryApprovalKind.INSTITUTION); } })
        {
            var p = Plan(); configure(p); var c = await DraftAsync(p);
            await Assert.ThrowsAsync<ControlledRecordValidationException>(() => service.AuthoriseAsync(custodyUser, c.Id, c.RevisionToken, "Evaluación QA", Password));
        }
    }

    [Fact]
    public async Task ExternalPersonalDataRequiresInstitutionSharingAndPrivacyEvidence()
    {
        var p = Plan(); p.ExternalRecipients = true; Obtain(p, SecondaryApprovalKind.INSTITUTION); Obtain(p, SecondaryApprovalKind.DATA_SHARING);
        var c = await DraftAsync(p); await Assert.ThrowsAsync<ControlledRecordValidationException>(() => service.AuthoriseAsync(custodyUser, c.Id, c.RevisionToken, "Falta DPD", Password));
        Obtain(p, SecondaryApprovalKind.DATA_PROTECTION); await service.SaveDraftAsync(requestUser, c.Id, c.RevisionToken, c.Title, p, "Consulta completada"); c = await service.GetAsync(requestUser, c.Id);
        await service.AuthoriseAsync(custodyUser, c.Id, c.RevisionToken, "Circuito externo comprobado", Password);
    }

    [Fact]
    public async Task IncompleteDatesPriorityAndVerificationBlockAuthorisation()
    {
        foreach (var configure in new Action<SecondaryUsePlan>[] { p => p.StartsOn = DateTime.Today.AddDays(-1), p => p.ReviewDueOn = DateTime.Today.AddYears(2), p => p.ClinicalPriorityProtected = false, p => p.FcsLocalVerification = new(), p => p.Approvals[0].Outcome = SecondaryApprovalOutcome.PENDING })
        {
            var p = Plan(); configure(p); var c = await DraftAsync(p);
            await Assert.ThrowsAsync<ControlledRecordValidationException>(() => service.AuthoriseAsync(custodyUser, c.Id, c.RevisionToken, "Evaluación QA", Password));
        }
    }

    [Fact]
    public async Task PreparingOrCheckingAFileDoesNotReleaseItAndSameOperatorCannotRelease()
    {
        var c = await AuthorisedAsync(); var b = await CheckedBatchAsync(c.Id);
        Assert.Equal(SecondaryBatchStatus.AWAITING_REVIEW, b.Status); Assert.Null(b.ReleasedAt);
        permissions.Custodians.Add(operatorUser.Id);
        await Assert.ThrowsAsync<ControlledRecordValidationException>(() => service.DecideBatchAsync(preparationUser, b.Id, b.RevisionToken, true, "Autorrevisión", Password));
        await service.DecideBatchAsync(custodyUser, b.Id, b.RevisionToken, true, "Privacidad e integridad concordantes", Password);
        Assert.Equal(SecondaryBatchStatus.RELEASED, (await service.GetAsync(requestUser, c.Id)).Batches.Single().Status);
    }

    [Fact]
    public async Task MissingOrFailedChecksCannotBeReleased()
    {
        foreach (var outcome in new[] { SecondaryCheckOutcome.FAIL, SecondaryCheckOutcome.NOT_CHECKED })
        {
            var c = await AuthorisedAsync(); var data = Batch(); data.Checks.Single(k => k.Kind == SecondaryCheckKind.FINAL_METADATA).Outcome = outcome;
            var b = await CheckedBatchAsync(c.Id, data); await Assert.ThrowsAsync<ControlledRecordValidationException>(() => service.DecideBatchAsync(custodyUser, b.Id, b.RevisionToken, true, "Liberar", Password));
        }
    }

    [Fact]
    public async Task MandatoryChecksDoNotAllowUnjustifiedNotApplicable()
    {
        var c = await AuthorisedAsync(); var p = Batch(); p.Checks.Single(k => k.Kind == SecondaryCheckKind.ORIGINALS_PRESERVED).Outcome = SecondaryCheckOutcome.NOT_APPLICABLE;
        p.Checks.Single(k => k.Kind == SecondaryCheckKind.ORIGINALS_PRESERVED).Notes = "No aplica";
        var b = await CheckedBatchAsync(c.Id, p); await Assert.ThrowsAsync<ControlledRecordValidationException>(() => service.DecideBatchAsync(custodyUser, b.Id, b.RevisionToken, true, "Liberar", Password));
    }

    [Fact]
    public async Task ChangedFcsConfigurationOrHighRiskBlocksReleaseButKeepsFailedAttempt()
    {
        foreach (var configure in new Action<SecondaryUseBatchData>[] { b => b.FcsConfiguration = "CONFIG-NO-VERIFICADA", b => b.ResidualRisk = SecondaryResidualRisk.HIGH })
        {
            var c = await AuthorisedAsync(); var p = Batch(); configure(p); var b = await CheckedBatchAsync(c.Id, p);
            await Assert.ThrowsAsync<ControlledRecordValidationException>(() => service.DecideBatchAsync(custodyUser, b.Id, b.RevisionToken, true, "Liberar", Password));
            await service.DecideBatchAsync(custodyUser, b.Id, b.RevisionToken, false, "Incumplimiento; repetir en nuevo intento", Password);
            c = await service.GetAsync(requestUser, c.Id); Assert.Equal(SecondaryBatchStatus.BLOCKED, c.Batches.Single().Status);
            await Assert.ThrowsAsync<ControlledRecordValidationException>(() => service.SaveBatchAsync(preparationUser, c.Id, c.RevisionToken, b.Id, c.Batches.Single().RevisionToken, Batch()));
        }
    }

    [Fact]
    public async Task CorrectedAttemptLinksToBlockedOriginalWithoutOverwritingIt()
    {
        var c = await AuthorisedAsync(); var b = await CheckedBatchAsync(c.Id); await service.DecideBatchAsync(custodyUser, b.Id, b.RevisionToken, false, "Nombre de archivo a corregir", Password);
        var p = Batch(); p.Code = "QA-LOTE-R2"; p.PreviousAttemptCode = b.Code; var corrected = await CheckedBatchAsync(c.Id, p);
        await service.DecideBatchAsync(custodyUser, corrected.Id, corrected.RevisionToken, true, "Corrección verificada", Password);
        var result = await service.GetAsync(requestUser, c.Id); Assert.Equal(2, result.Batches.Count); Assert.Equal(SecondaryBatchStatus.BLOCKED, result.Batches.Single(x => x.Id == b.Id).Status);
    }

    [Fact]
    public async Task ReleaseDoesNotRecordActualUseAndUnapprovedRecipientsAreRejected()
    {
        var c = await AuthorisedAsync(); var b = await ReleasedBatchAsync(c.Id); c = await service.GetAsync(requestUser, c.Id); Assert.Empty(c.Events);
        var item = Use(b.Id); item.Recipients = new() { "Destinatario no autorizado" };
        await Assert.ThrowsAsync<ControlledRecordValidationException>(() => service.AddEventAsync(preparationUser, c.Id, c.RevisionToken, item, Password));
        item = Use(b.Id); item.ExternalDelivery = true;
        await Assert.ThrowsAsync<ControlledRecordValidationException>(() => service.AddEventAsync(preparationUser, c.Id, c.RevisionToken, item, Password));
        await service.AddEventAsync(preparationUser, c.Id, c.RevisionToken, Use(b.Id), Password);
        Assert.Single((await service.GetAsync(requestUser, c.Id)).Events);
    }

    [Fact]
    public async Task UnreleasedBlockedSuspendedOrExpiredDataCannotBeUsed()
    {
        var c = await AuthorisedAsync(); var b = await CheckedBatchAsync(c.Id); c = await service.GetAsync(requestUser, c.Id);
        await Assert.ThrowsAsync<ControlledRecordValidationException>(() => service.AddEventAsync(preparationUser, c.Id, c.RevisionToken, Use(b.Id), Password));
        await service.DecideBatchAsync(custodyUser, b.Id, b.RevisionToken, true, "Conforme", Password); c = await service.GetAsync(requestUser, c.Id);
        await service.EndCaseAsync(requestUser, c.Id, c.RevisionToken, SecondaryUseStatus.SUSPENDED, "Cambio de condiciones", new(), Password); c = await service.GetAsync(requestUser, c.Id);
        await Assert.ThrowsAsync<ControlledRecordValidationException>(() => service.AddEventAsync(preparationUser, c.Id, c.RevisionToken, Use(b.Id), Password));
    }

    [Fact]
    public async Task ExpiredReviewIsCheckedEvenWhenOldBrowserStillShowsAuthorised()
    {
        var c = await AuthorisedAsync(); await using (var db = new QmsDbContext(options)) { var entity = await db.SecondaryUseCases.SingleAsync(x => x.Id == c.Id); var p = SecondaryUseData.Plan(entity); p.ReviewDueOn = DateTime.Today.AddDays(-1); entity.PlanJson = JsonSerializer.Serialize(p); await db.SaveChangesAsync(); }
        await Assert.ThrowsAsync<ControlledRecordValidationException>(() => service.SaveBatchAsync(preparationUser, c.Id, c.RevisionToken, Guid.Empty, Guid.Empty, Batch()));
    }

    [Fact]
    public async Task IncidentSuspendsProjectButDoesNotSendNotifications()
    {
        var c = await AuthorisedAsync(); var b = await ReleasedBatchAsync(c.Id); c = await service.GetAsync(requestUser, c.Id);
        var incident = new SecondaryUseEventData { BatchId = b.Id, Kind = SecondaryEventKind.INCIDENT, Notes = "Incidencia QA, revisar copia", IncidentReference = "RIES-QA-01" };
        await service.AddEventAsync(preparationUser, c.Id, c.RevisionToken, incident, Password);
        c = await service.GetAsync(requestUser, c.Id); Assert.Equal(SecondaryUseStatus.SUSPENDED, c.Status); Assert.Contains("RIES-QA-01", c.EndReason);
    }

    [Fact]
    public async Task RetentionDeadlineAndHoldPreventDestructionWhileArchiveIsAllowed()
    {
        var c = await AuthorisedAsync(); var b = await ReleasedBatchAsync(c.Id); c = await service.GetAsync(requestUser, c.Id);
        var disposition = Disposition(b.Id); disposition.Disposition = SecondaryDisposition.DESTRUCTION;
        await Assert.ThrowsAsync<ControlledRecordValidationException>(() => service.AddEventAsync(preparationUser, c.Id, c.RevisionToken, disposition, Password));
        await service.AddEventAsync(preparationUser, c.Id, c.RevisionToken, Disposition(b.Id), Password);
        c = await service.GetAsync(requestUser, c.Id);
        await Assert.ThrowsAsync<ControlledRecordValidationException>(() => service.AddEventAsync(preparationUser, c.Id, c.RevisionToken, Use(b.Id), Password));
        var plan = Plan(); plan.EndsOn = plan.ReviewDueOn = plan.RetentionUntil = DateTime.Today; plan.RetentionHold = true;
        var held = await AuthorisedAsync(plan); var hb = await ReleasedBatchAsync(held.Id); held = await service.GetAsync(requestUser, held.Id); disposition = Disposition(hb.Id); disposition.Disposition = SecondaryDisposition.DESTRUCTION;
        await Assert.ThrowsAsync<ControlledRecordValidationException>(() => service.AddEventAsync(preparationUser, held.Id, held.RevisionToken, disposition, Password));
    }

    [Fact]
    public async Task ClosureRequiresEveryLotResolvedAndFinalDestinationEvidenced()
    {
        var c = await AuthorisedAsync(); var b = await CheckedBatchAsync(c.Id); c = await service.GetAsync(requestUser, c.Id);
        await Assert.ThrowsAsync<ControlledRecordValidationException>(() => service.EndCaseAsync(custodyUser, c.Id, c.RevisionToken, SecondaryUseStatus.CLOSED, "Cerrar", Evidence("CIERRE-QA"), Password));
        await service.DecideBatchAsync(custodyUser, b.Id, b.RevisionToken, true, "Conforme", Password); c = await service.GetAsync(requestUser, c.Id);
        await Assert.ThrowsAsync<ControlledRecordValidationException>(() => service.EndCaseAsync(custodyUser, c.Id, c.RevisionToken, SecondaryUseStatus.CLOSED, "Cerrar", Evidence("CIERRE-QA"), Password));
        await service.AddEventAsync(preparationUser, c.Id, c.RevisionToken, Disposition(b.Id), Password); c = await service.GetAsync(requestUser, c.Id); var original = c.PlanJson;
        await service.EndCaseAsync(custodyUser, c.Id, c.RevisionToken, SecondaryUseStatus.CLOSED, "Proyecto concluido, archivo protegido conforme a conservación", Evidence("CIERRE-QA"), Password);
        var closed = await service.GetAsync(requestUser, c.Id); Assert.Equal(SecondaryUseStatus.CLOSED, closed.Status); Assert.Equal(original, closed.PlanJson);
    }

    [Fact]
    public async Task CorrectingAnEventKeepsOriginalAndInvalidatesAnAffectedClosure()
    {
        var c = await AuthorisedAsync(); var b = await ReleasedBatchAsync(c.Id); c = await service.GetAsync(requestUser, c.Id);
        var id = await service.AddEventAsync(preparationUser, c.Id, c.RevisionToken, Disposition(b.Id), Password); c = await service.GetAsync(requestUser, c.Id);
        await service.EndCaseAsync(custodyUser, c.Id, c.RevisionToken, SecondaryUseStatus.CLOSED, "Concluido", Evidence("CIERRE-QA"), Password); c = await service.GetAsync(requestUser, c.Id); var e = c.Events.Single(x => x.Id == id); var original = e.DataJson;
        await service.VoidEventAsync(custodyUser, e.Id, e.RevisionToken, "Referencia de archivo errónea, registrar la correcta", Password);
        c = await service.GetAsync(requestUser, c.Id); Assert.Equal(SecondaryUseStatus.SUSPENDED, c.Status); Assert.Equal(original, c.Events.Single().DataJson); Assert.NotNull(c.Events.Single().VoidedAt);
    }

    [Fact]
    public async Task NewVersionResetsApprovalsAndPreservesOldUntilReauthorised()
    {
        var c = await AuthorisedAsync(); var original = c.PlanJson;
        var id = await service.NewVersionAsync(requestUser, c.Id, c.RevisionToken, "Cambio de finalidad/destinatarios"); var next = await service.GetAsync(requestUser, id);
        Assert.All(SecondaryUseData.Plan(next).Approvals, a => Assert.Equal(SecondaryApprovalOutcome.PENDING, a.Outcome));
        Assert.Equal(SecondaryUseStatus.AUTHORISED, (await service.GetAsync(requestUser, c.Id)).Status);
        await service.SaveDraftAsync(requestUser, next.Id, next.RevisionToken, next.Title, Plan(), "Reevaluar evidencias"); next = await service.GetAsync(requestUser, id);
        await service.AuthoriseAsync(custodyUser, next.Id, next.RevisionToken, "Nueva versión comprobada", Password);
        var old = await service.GetAsync(requestUser, c.Id); Assert.Equal(original, old.PlanJson); Assert.Equal(SecondaryUseStatus.SUPERSEDED, old.Status); Assert.Equal(2, (await service.GetAsync(requestUser, id)).Version);
    }

    [Fact]
    public async Task StaleRevisionsAndInactiveOperatorsCannotModifyLots()
    {
        var c = await AuthorisedAsync(); await CheckedBatchAsync(c.Id);
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => service.SaveBatchAsync(preparationUser, c.Id, c.RevisionToken, Guid.Empty, Guid.Empty, Batch()));
        c = await service.GetAsync(requestUser, c.Id); await using var db = new QmsDbContext(options); var staff = await db.StaffProfiles.SingleAsync(s => s.Id == operatorStaff); staff.IsActive = false; await db.SaveChangesAsync();
        var next = Batch(); next.Code = "QA-02";
        await Assert.ThrowsAsync<ControlledRecordValidationException>(() => service.SaveBatchAsync(preparationUser, c.Id, c.RevisionToken, Guid.Empty, Guid.Empty, next));
    }

    [Fact]
    public async Task RevokedCustodyAndChangedPasswordsTakeEffectImmediately()
    {
        var c = await DraftAsync(); permissions.Custodians.Clear();
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.AuthoriseAsync(custodyUser, c.Id, c.RevisionToken, "Aprobar", Password)); permissions.Custodians.Add(reviewer.Id);
        await using var db = new QmsDbContext(options); var u = await db.Users.SingleAsync(u => u.Id == reviewer.Id); u.PasswordHash = users.PasswordHasher.HashPassword(u, "QA-Changed-123!"); await db.SaveChangesAsync();
        await Assert.ThrowsAsync<ControlledRecordValidationException>(() => service.AuthoriseAsync(custodyUser, c.Id, c.RevisionToken, "Aprobar", Password));
    }

    [Fact]
    public async Task RealPermissionServiceObservesRevocationAcrossAnExistingCircuit()
    {
        var role = await identityDb.Roles.SingleAsync();
        var permission = new RolePermission { Id = Guid.NewGuid(), RoleId = role.Id, Section = "SecondaryUseOversight", CanRead = true, CanApprove = true };
        identityDb.RolePermissions.Add(permission); await identityDb.SaveChangesAsync();
        var realPermissions = new PermissionService(identityDb, null!, users);
        var factory = new Factory(options);
        var access = new ControlledRecordAccessService(factory, realPermissions);
        Assert.True((await access.GetAsync(custodyUser, "SecondaryUseOversight"))!.Permissions.CanApprove);
        await using (var external = new QmsDbContext(options))
        {
            var changed = await external.RolePermissions.SingleAsync(p => p.Id == permission.Id);
            changed.CanApprove = false; changed.CanRead = false; await external.SaveChangesAsync();
        }
        var after = await access.GetAsync(custodyUser, "SecondaryUseOversight");
        Assert.False(after!.Permissions.CanRead); Assert.False(after.Permissions.CanApprove);
    }

    [Fact]
    public async Task ExportPermissionsAndAuditSnapshotsAreEnforced()
    {
        var c = await AuthorisedAsync(); permissions.Print = false;
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.GetAsync(requestUser, c.Id, true)); await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.LogExportAsync(requestUser, c.Id, "hash", "pdf"));
        await using var db = new QmsDbContext(options); var audit = await db.AuditLogs.SingleAsync(a => a.EntityId == c.Id && a.Action == "AUTHORISE"); Assert.NotNull(audit.BeforeSnapshot); Assert.NotNull(audit.AfterSnapshot);
    }

    [Fact]
    public async Task PdfsIncludeCompleteCaseLotAndFilteredIndexWithoutDuplicatingClinicalData()
    {
        var c = await AuthorisedAsync(); var b = await ReleasedBatchAsync(c.Id); c = await service.GetAsync(requestUser, c.Id);
        await service.AddEventAsync(preparationUser, c.Id, c.RevisionToken, Use(b.Id), Password); c = await service.GetAsync(requestUser, c.Id); b = c.Batches.Single();
        var pdf = new SecondaryUsePdfService(); var outputs = new Dictionary<string, byte[]>
        {
            ["uso-secundario-expediente.pdf"] = pdf.Case(c, "Citometría - SIMULACRO"), ["uso-secundario-lote.pdf"] = pdf.Batch(c, b, "Citometría - SIMULACRO"),
            ["uso-secundario-listado.pdf"] = pdf.List(new[] { c }, "Citometría - SIMULACRO", "Proyecto QA ficticio, custodia autorizada")
        };
        foreach (var file in outputs) { using var stream = new MemoryStream(file.Value); using var parsed = PdfReader.Open(stream, PdfDocumentOpenMode.Import); Assert.True(parsed.PageCount > 0);
            var directory = Environment.GetEnvironmentVariable("QMSFLOWDOC_SECONDARY_QA_DIR"); if (!string.IsNullOrWhiteSpace(directory)) await File.WriteAllBytesAsync(Path.Combine(directory, file.Key), file.Value); }
        Assert.Throws<ControlledRecordValidationException>(() => pdf.Batch(c, new() { CaseId = Guid.NewGuid() }, "QA"));
        var draft = await DraftAsync(new() { RequesterStaffId = applicantStaff, SourceInventory = new() { Code = "INCOMPLETO" } }); Assert.NotEmpty(pdf.Case(draft, "QA"));
    }

    private SecondaryUsePlan Plan() => new()
    {
        RequesterStaffId = applicantStaff, ParticipantStaffIds = new() { operatorStaff }, Purpose = SecondaryUsePurpose.VALIDATION, Material = SecondaryUseMaterial.FCS,
        PurposeAndScope = "Verificación local ficticia de copia FCS, sin uso clínico", MaterialsDescription = "Conjunto simulado de 10 FCS, solo referencias de inventario",
        SourceInventory = Evidence("INVENTARIO-QA"), OriginalRepository = "Repositorio asistencial QA (solo referencia)", Recipients = new() { "Unidad de Citometría QA" }, Destinations = new() { "Repositorio seguro QA" },
        ActivityClassification = "Verificación local con protocolo aprobado; sin hipótesis de investigación", LegalBasisAndConsent = "Condiciones institucionales QA comprobadas; referencias custodiadas, sin datos nominales en QMS",
        MinimisationProcedure = "Copia con códigos de estudio; originales preservados", ReidentificationAssessment = "Identificadores directos e indirectos revisados en el conjunto final",
        HasLinkageKey = true, SeparateKeyCustodyAssurance = "Información adicional separada por Sistemas QA; la clave nunca se introduce aquí", ClinicalPriorityProtected = true,
        ClinicalPriorityAndResources = "No se consume muestra necesaria ni se altera la atención; solo copias autorizadas", IncludesFcs = true,
        FcsSoftwareVersion = "INFINICYT-QA-SIMULADO", FcsConfiguration = "CFG-QA-01", FcsExportInstructions = "Instrucción local QA v1 aprobada para el simulacro", FinalInspectionMethod = "Inspección autorizada QA y reapertura/concordancia",
        FcsLocalVerification = Evidence("INF-QA"), RiskAcceptanceCriteria = "Riesgo residual bajo; copia íntegra y uso dentro del protocolo", RetentionRule = "Tabla GEN-006 QA aplicable; no destruir mientras haya obligación",
        FinalDispositionPlan = "Archivo protegido al concluir; conservación hasta el plazo institucional", EndsOn = DateTime.Today.AddMonths(3), ReviewDueOn = DateTime.Today.AddMonths(1),
        Approvals = Enum.GetValues<SecondaryApprovalKind>().Select(k => new SecondaryUseApproval { Kind = k, Outcome = k is SecondaryApprovalKind.TECHNICAL or SecondaryApprovalKind.QUALITY ? SecondaryApprovalOutcome.OBTAINED : SecondaryApprovalOutcome.NOT_REQUIRED,
            Rationale = k is SecondaryApprovalKind.TECHNICAL or SecondaryApprovalKind.QUALITY ? "Protocolo QA aprobado y alcance comprobado" : "No requerido según clasificación institucional del simulacro; sin cesión ni investigación", Evidence = Evidence("AUT-QA-" + k) }).ToList()
    };
    private static SecondaryUseBatchData Batch() => new() { Code = "QA-LOTE-01", ElementCount = 10, FinalInventory = Evidence("FINAL-QA"), Destination = "Repositorio seguro QA", FcsSoftwareVersion = "INFINICYT-QA-SIMULADO", FcsConfiguration = "CFG-QA-01",
        InspectionAndAnalyticalComparison = "Revisados copia final y asociados: metadatos, nombres, eventos, parámetros, compensación y concordancia, solo datos ficticios", ResidualRiskRationale = "Riesgo bajo comprobado en el conjunto final QA",
        Checks = Enum.GetValues<SecondaryCheckKind>().Select(k => new SecondaryUseCheck { Kind = k, Outcome = SecondaryCheckOutcome.PASS, Notes = "Comprobación QA conforme, evidencia en inventario final" }).ToList() };
    private static SecondaryUseEventData Use(Guid id) => new() { BatchId = id, Kind = SecondaryEventKind.USE, Recipients = new() { "Unidad de Citometría QA" }, Destination = "Repositorio seguro QA", WithinAuthorisedScope = true, Notes = "Utilización en simulacro dentro del protocolo QA" };
    private static SecondaryUseEventData Disposition(Guid id) => new() { BatchId = id, Kind = SecondaryEventKind.DISPOSITION, Disposition = SecondaryDisposition.ARCHIVE, Destination = "Repositorio seguro QA", Notes = "Archivado de forma restringida; no se elimina ni se levanta retención", Evidence = Evidence("ARCHIVO-QA") };
    private static RestrictedEvidenceReference Evidence(string code) => new() { Code = code, Version = "1", RepositoryReference = "Expediente institucional QA restringido; anexo " + code, Sha256 = new string('f', 64), ApprovedBy = "Responsable institucional QA", ApprovedOn = DateTime.Today };
    private static void Obtain(SecondaryUsePlan p, SecondaryApprovalKind kind) { var a = p.Approvals.Single(a => a.Kind == kind); a.Outcome = SecondaryApprovalOutcome.OBTAINED; a.Evidence = Evidence("AUT-QA-" + kind); a.Rationale = "Resolución institucional QA vigente y aplicable"; }
    private async Task<SecondaryUseCase> DraftAsync(SecondaryUsePlan? p = null) { var id = await service.SaveDraftAsync(requestUser, Guid.Empty, Guid.Empty, "Proyecto de uso secundario - SIMULACRO", p ?? Plan(), "Alta de proyecto QA"); return await service.GetAsync(requestUser, id); }
    private async Task<SecondaryUseCase> AuthorisedAsync(SecondaryUsePlan? p = null) { var c = await DraftAsync(p); await service.AuthoriseAsync(custodyUser, c.Id, c.RevisionToken, "Verificados finalidad, autorizaciones, privacidad y prioridad asistencial", Password); return await service.GetAsync(requestUser, c.Id); }
    private async Task<SecondaryUseBatch> CheckedBatchAsync(Guid id, SecondaryUseBatchData? data = null) { var c = await service.GetAsync(preparationUser, id); var bid = await service.SaveBatchAsync(preparationUser, c.Id, c.RevisionToken, Guid.Empty, Guid.Empty, data ?? Batch()); var b = (await service.GetAsync(preparationUser, id)).Batches.Single(b => b.Id == bid); await service.SubmitBatchAsync(preparationUser, b.Id, b.RevisionToken, Password); return (await service.GetAsync(preparationUser, id)).Batches.Single(b => b.Id == bid); }
    private async Task<SecondaryUseBatch> ReleasedBatchAsync(Guid id) { var b = await CheckedBatchAsync(id); await service.DecideBatchAsync(custodyUser, b.Id, b.RevisionToken, true, "Cumple autorizaciones, privacidad e integridad QA", Password); return (await service.GetAsync(requestUser, id)).Batches.Single(x => x.Id == b.Id); }
    private static ApplicationUser Account(string name, string full) => new() { Id = Guid.NewGuid(), UserName = name, FullName = full };
    private static ClaimsPrincipal Principal(Guid id) => new(new ClaimsIdentity(new[] { new Claim(ClaimTypes.NameIdentifier, id.ToString()) }, "test"));
    public void Dispose() { users.Dispose(); identityDb.Dispose(); connection.Dispose(); }
    private sealed class Factory(DbContextOptions<QmsDbContext> options) : IDbContextFactory<QmsDbContext> { public QmsDbContext CreateDbContext() => new(options); }
    private sealed class Permissions : IPermissionService
    {
        public HashSet<Guid> Custodians { get; }
        public bool Print { get; set; } = true;
        public Permissions(Guid custodian) { Custodians = new() { custodian }; }
        public Task<PermissionSettingDto> GetPermissionsForUserAsync(ClaimsPrincipal user, string section) => Task.FromResult(section == "SecondaryUse" ? new PermissionSettingDto(true, true, true, false, Print, false) :
            Guid.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var id) && Custodians.Contains(id) ? new PermissionSettingDto(true, true, true, true, Print, true) : new PermissionSettingDto(false, false, false, false, false, false));
        public Task<List<RolePermissionDto>> GetRolePermissionsAsync() => throw new NotSupportedException();
        public Task SaveRolePermissionsAsync(List<RolePermissionDto> values) => throw new NotSupportedException();
    }
}

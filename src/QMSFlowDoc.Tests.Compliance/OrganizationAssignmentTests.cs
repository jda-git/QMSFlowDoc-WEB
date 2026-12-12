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

public sealed class OrganizationAssignmentTests : IDisposable
{
    private const string Password = "QA-Only-NotARealCredential123!";
    private readonly SqliteConnection connection = new("Data Source=:memory:");
    private readonly DbContextOptions<QmsDbContext> options;
    private readonly QmsDbContext identityDb;
    private readonly UserManager<ApplicationUser> users;
    private readonly ApplicationUser account = new() { Id = Guid.NewGuid(), UserName = "org.qa", FullName = "Revisor QA" };
    private readonly ClaimsPrincipal principal;
    private readonly StubPermissions permission = new();
    private readonly OrganizationAssignmentService service;
    private readonly Guid holderId = Guid.NewGuid(), substituteId = Guid.NewGuid(), evidenceId = Guid.NewGuid();

    public OrganizationAssignmentTests()
    {
        connection.Open(); options = new DbContextOptionsBuilder<QmsDbContext>().UseSqlite(connection).Options;
        identityDb = new(options); identityDb.Database.EnsureCreated();
        users = new(new UserStore<ApplicationUser, ApplicationRole, QmsDbContext, Guid>(identityDb),
            Options.Create(new IdentityOptions()), new PasswordHasher<ApplicationUser>(), [], [], new UpperInvariantLookupNormalizer(),
            new IdentityErrorDescriber(), null!, NullLogger<UserManager<ApplicationUser>>.Instance);
        Assert.True(users.CreateAsync(account, Password).GetAwaiter().GetResult().Succeeded);
        var holder = new ApplicationUser { Id = Guid.NewGuid(), UserName = "holder.qa", FullName = "Titular QA" };
        var substitute = new ApplicationUser { Id = Guid.NewGuid(), UserName = "substitute.qa", FullName = "Suplente QA" };
        identityDb.Users.AddRange(holder, substitute);
        identityDb.StaffProfiles.AddRange(new StaffProfile { Id = holderId, UserId = holder.Id }, new StaffProfile { Id = substituteId, UserId = substitute.Id });
        var document = new Document { Id = Guid.NewGuid(), DocCode = "ANX-QA-ORG-001", Title = "Nombramiento y aceptaciones - SIMULACRO", Status = DocumentStatus.APPROVED };
        document.Versions.Add(new DocumentVersion { Id = evidenceId, DocumentId = document.Id, VersionLabel = "1.0", IsCurrent = true, MimeType = "application/pdf", FileName = "firmas-qa.pdf", Sha256 = new string('a', 64) });
        identityDb.Documents.Add(document); identityDb.SaveChanges();
        principal = new(new ClaimsIdentity(new[] { new Claim(ClaimTypes.NameIdentifier, account.Id.ToString()), new Claim(ClaimTypes.Name, account.UserName!) }, "test"));
        var factory = new Factory(options);
        service = new(factory, new ControlledRecordAccessService(factory, permission), users);
    }

    [Fact]
    public async Task PageLoadQueriesExecuteOnSqlite()
    {
        Assert.NotNull(await service.AccessAsync(principal));
        Assert.Empty(await service.ListAsync(principal));
        Assert.Equal(new[] { "Suplente QA", "Titular QA" }, (await service.StaffAsync(principal)).Select(s => s.Name));
        Assert.Single(await service.EvidenceAsync(principal));
    }

    [Fact]
    public async Task DraftUsesRealStaffNamesAndDoesNotCreateTechnicalAuthorizations()
    {
        var input = Input(); input.Status = OrganizationAssignmentStatus.APPROVED; input.HolderName = "spoofed";
        var id = await service.SaveDraftAsync(principal, input, "Alta de función crítica");
        var saved = await service.GetAsync(principal, id);
        Assert.Equal("Titular QA", saved.HolderName); Assert.Equal("Suplente QA", saved.SubstituteName);
        Assert.Equal(OrganizationAssignmentStatus.DRAFT, saved.Status); Assert.Equal(1, saved.Version);
        Assert.Equal("Revisor QA", saved.CreatedByName);
        await using var db = new QmsDbContext(options);
        Assert.Empty(await db.StaffAuthorizations.ToListAsync());
        Assert.Single(await db.AuditLogs.Where(a => a.EntityId == id).ToListAsync());
    }

    [Fact]
    public async Task ReadOnlyProfilesCannotWriteOrApprove()
    {
        permission.Value = new(true, false, false, false, false, false);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.SaveDraftAsync(principal, Input(), "Alta"));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ApproveAsync(principal, Guid.NewGuid(), Guid.NewGuid(), Password, "Aprobar"));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.GetAsync(principal, Guid.NewGuid(), export: true));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.LogListExportAsync(principal, "hash", "sin filtro"));
    }

    [Fact]
    public async Task HolderAndSubstituteMustDiffer()
    {
        var input = Input(); input.SubstituteStaffId = input.HolderStaffId;
        await Assert.ThrowsAsync<ControlledRecordValidationException>(() => service.SaveDraftAsync(principal, input, "Alta"));
    }

    [Fact]
    public async Task InactiveStaffCannotBeDesignated()
    {
        await using (var db = new QmsDbContext(options)) { var staff = await db.StaffProfiles.FindAsync(holderId); staff!.IsActive = false; await db.SaveChangesAsync(); }
        await Assert.ThrowsAsync<ControlledRecordValidationException>(() => service.SaveDraftAsync(principal, Input(), "Alta"));
    }

    [Fact]
    public async Task TemporarySubstitutionNeedsEndDateAndReason()
    {
        var input = Input(); input.Type = OrganizationAssignmentType.TEMPORARY;
        await Assert.ThrowsAsync<ControlledRecordValidationException>(() => service.SaveDraftAsync(principal, input, "Alta"));
        input.EffectiveUntil = DateTime.Today.AddDays(10); input.SubstitutionReason = "Indisponibilidad simultánea de titular y suplente";
        var id = await service.SaveDraftAsync(principal, input, "Cobertura temporal autorizada");
        Assert.Equal(OrganizationAssignmentType.TEMPORARY, (await service.GetAsync(principal, id)).Type);
    }

    [Fact]
    public async Task ApprovalRequiresAcceptanceDatesAndApprovedPdfEvidence()
    {
        var input = Input(); input.HolderAcceptedOn = null;
        var id = await service.SaveDraftAsync(principal, input, "Alta"); var saved = await service.GetAsync(principal, id);
        await Assert.ThrowsAsync<ControlledRecordValidationException>(() => service.ApproveAsync(principal, id, saved.RevisionToken, Password, "Conforme"));
        input = saved; input.HolderAcceptedOn = DateTime.Today; input.HolderAcceptanceVersionId = null;
        await service.SaveDraftAsync(principal, input, "Completar fechas"); saved = await service.GetAsync(principal, id);
        await Assert.ThrowsAsync<ControlledRecordValidationException>(() => service.ApproveAsync(principal, id, saved.RevisionToken, Password, "Conforme"));
    }

    [Fact]
    public async Task SupersededDocumentVersionCannotBeUsedForNewApproval()
    {
        var id = await service.SaveDraftAsync(principal, Input(), "Alta"); var saved = await service.GetAsync(principal, id);
        await using (var db = new QmsDbContext(options)) { var evidence = await db.DocumentVersions.FindAsync(evidenceId); evidence!.IsCurrent = false; await db.SaveChangesAsync(); }
        await Assert.ThrowsAsync<ControlledRecordValidationException>(() => service.ApproveAsync(principal, id, saved.RevisionToken, Password, "Conforme"));
    }

    [Fact]
    public async Task ApprovalFreezesEvidenceAndBlocksDirectEdits()
    {
        var saved = await ApprovedAsync();
        Assert.Equal(account.Id, saved.ApprovedByUserId); Assert.Contains(new string('a', 64), saved.EvidenceSnapshot);
        Assert.Contains("ANX-QA-ORG-001", saved.EvidenceSnapshot); Assert.Contains(evidenceId.ToString(), saved.EvidenceSnapshot);
        saved.AuthorityScope = "Cambio no autorizado";
        await Assert.ThrowsAsync<ControlledRecordValidationException>(() => service.SaveDraftAsync(principal, saved, "Cambio"));
        Assert.NotEqual(saved.AuthorityScope, (await service.GetAsync(principal, saved.Id)).AuthorityScope);
        await using var db = new QmsDbContext(options);
        Assert.NotNull((await db.AuditLogs.SingleAsync(a => a.EntityId == saved.Id && a.Action == "APPROVE")).BeforeSnapshot);
    }

    [Fact]
    public async Task TwoOverlappingDesignationsForSameFunctionCannotBeApproved()
    {
        await ApprovedAsync();
        var id = await service.SaveDraftAsync(principal, Input(), "Duplicado accidental");
        var duplicate = await service.GetAsync(principal, id);
        await Assert.ThrowsAsync<ControlledRecordValidationException>(() => service.ApproveAsync(principal, id, duplicate.RevisionToken, Password, "Conforme"));
    }

    [Fact]
    public async Task NewRevisionKeepsPreviousApprovedUntilReplacementIsApproved()
    {
        var previous = await ApprovedAsync();
        var id = await service.NewRevisionAsync(principal, previous.Id, previous.RevisionToken, "Cambio de alcance");
        Assert.Equal(OrganizationAssignmentStatus.APPROVED, (await service.GetAsync(principal, previous.Id)).Status);
        var next = await service.GetAsync(principal, id);
        Assert.Equal(2, next.Version); Assert.Equal(previous.RecordNumber, next.RecordNumber); Assert.Null(next.HolderAcceptanceVersionId);
        await Assert.ThrowsAsync<ControlledRecordValidationException>(() => service.NewRevisionAsync(principal, previous.Id, previous.RevisionToken, "Duplicada"));
        next.HolderAcceptedOn = next.SubstituteAcceptedOn = DateTime.Today;
        next.AppointmentEvidenceVersionId = next.HolderAcceptanceVersionId = next.SubstituteAcceptanceVersionId = evidenceId;
        next.AuthorityScope = "Nuevo ámbito de autoridad autorizado";
        await service.SaveDraftAsync(principal, next, "Nueva evidencia comprobada"); next = await service.GetAsync(principal, id);
        await service.ApproveAsync(principal, id, next.RevisionToken, Password, "Conforme al nombramiento");
        Assert.Equal(OrganizationAssignmentStatus.SUPERSEDED, (await service.GetAsync(principal, previous.Id)).Status);
        Assert.Equal(previous.AuthorityScope, (await service.GetAsync(principal, previous.Id)).AuthorityScope);
        Assert.Equal(OrganizationAssignmentStatus.APPROVED, (await service.GetAsync(principal, id)).Status);
    }

    [Fact]
    public async Task ForgedAdminClaimCannotAnnulAndRealAdminCan()
    {
        var saved = await ApprovedAsync();
        var forged = new ClaimsPrincipal(new ClaimsIdentity(principal.Claims.Append(new Claim(ClaimTypes.Role, "Administrador")), "test"));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.EndAsync(forged, saved.Id, saved.RevisionToken, true, "Alta errónea", Password));
        await using (var db = new QmsDbContext(options))
        {
            var role = new ApplicationRole("Administrador") { Id = Guid.NewGuid(), NormalizedName = "ADMINISTRADOR" };
            db.Roles.Add(role); db.UserRoles.Add(new IdentityUserRole<Guid> { RoleId = role.Id, UserId = account.Id }); await db.SaveChangesAsync();
        }
        await service.EndAsync(principal, saved.Id, saved.RevisionToken, true, "Alta errónea documentada", Password);
        var ended = await service.GetAsync(principal, saved.Id);
        Assert.Equal(OrganizationAssignmentStatus.ANNULLED, ended.Status); Assert.NotNull(ended.EvidenceSnapshot);
        Assert.Equal("Alta errónea documentada", ended.EndReason);
    }

    [Fact]
    public async Task WrongPasswordAndStaleRevisionDoNotChangeApprovedState()
    {
        var id = await service.SaveDraftAsync(principal, Input(), "Alta"); var saved = await service.GetAsync(principal, id);
        await Assert.ThrowsAsync<ControlledRecordValidationException>(() => service.ApproveAsync(principal, id, saved.RevisionToken, "bad", "Conforme"));
        Assert.Equal(OrganizationAssignmentStatus.DRAFT, (await service.GetAsync(principal, id)).Status);
        await service.SaveDraftAsync(principal, saved, "Revisión documental");
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => service.SaveDraftAsync(principal, saved, "Ficha desactualizada"));
    }

    [Fact]
    public async Task RevocationPreservesApprovalAndEvidence()
    {
        var saved = await ApprovedAsync();
        await service.EndAsync(principal, saved.Id, saved.RevisionToken, false, "Fin de responsabilidad", Password);
        var ended = await service.GetAsync(principal, saved.Id);
        Assert.Equal(OrganizationAssignmentStatus.REVOKED, ended.Status); Assert.Equal(saved.ApprovedAt, ended.ApprovedAt);
        Assert.Equal(saved.EvidenceSnapshot, ended.EvidenceSnapshot); Assert.NotNull(ended.EndedAt);
    }

    [Fact]
    public async Task PdfRetainsOriginalEvidenceAfterDocumentIsRevised()
    {
        var saved = await ApprovedAsync();
        await using (var db = new QmsDbContext(options)) { var version = await db.DocumentVersions.FindAsync(evidenceId); version!.IsCurrent = false; version.VersionLabel = "2.0"; await db.SaveChangesAsync(); }
        saved = await service.GetAsync(principal, saved.Id);
        Assert.Contains("versión 1.0", saved.EvidenceSnapshot);
        var pdf = new OrganizationAssignmentPdfService().Create(saved, "Citometría - SIMULACRO SIN VALIDEZ OPERATIVA");
        using var stream = new MemoryStream(pdf); using var document = PdfReader.Open(stream, PdfDocumentOpenMode.Import);
        Assert.True(document.PageCount >= 2);
        var path = Environment.GetEnvironmentVariable("QMSFLOWDOC_ORG_QA_PDF");
        if (!string.IsNullOrWhiteSpace(path)) await File.WriteAllBytesAsync(path, pdf);
    }

    private OrganizationAssignment Input() => new()
    {
        FunctionName = "Responsable Técnico", AuthorityScope = "Responsabilidad técnica de citometría hematológica",
        Duties = "Supervisión técnica, validación de métodos y decisiones de calidad de adquisición",
        HolderStaffId = holderId, SubstituteStaffId = substituteId, AppointmentReference = "Acto institucional QA-2026-001",
        HolderAcceptedOn = DateTime.Today, SubstituteAcceptedOn = DateTime.Today,
        AppointmentEvidenceVersionId = evidenceId, HolderAcceptanceVersionId = evidenceId, SubstituteAcceptanceVersionId = evidenceId
    };
    private async Task<OrganizationAssignment> ApprovedAsync()
    {
        var id = await service.SaveDraftAsync(principal, Input(), "Alta de designación QA"); var saved = await service.GetAsync(principal, id);
        await service.ApproveAsync(principal, id, saved.RevisionToken, Password, "Nombramiento y firmas contrastados con el anexo");
        return await service.GetAsync(principal, id);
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

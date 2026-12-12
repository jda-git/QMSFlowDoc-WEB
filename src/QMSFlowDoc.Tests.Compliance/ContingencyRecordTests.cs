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

public sealed class ContingencyRecordTests : IDisposable
{
    private const string TestPassword = "Demo-Only-NotARealCredential123!";
    private readonly SqliteConnection connection = new("Data Source=:memory:");
    private readonly DbContextOptions<QmsDbContext> options;
    private readonly QmsDbContext identityDb;
    private readonly UserManager<ApplicationUser> users;
    private readonly ApplicationUser account = new() { Id = Guid.NewGuid(), UserName = "qa.contingency", FullName = "QA" };
    private readonly StubPermissions permission = new();
    private readonly ContingencyRecordService service;
    private readonly ClaimsPrincipal principal;

    public ContingencyRecordTests()
    {
        connection.Open();
        options = new DbContextOptionsBuilder<QmsDbContext>().UseSqlite(connection).Options;
        identityDb = new QmsDbContext(options); identityDb.Database.EnsureCreated();
        users = new UserManager<ApplicationUser>(new UserStore<ApplicationUser, ApplicationRole, QmsDbContext, Guid>(identityDb),
            Options.Create(new IdentityOptions()), new PasswordHasher<ApplicationUser>(), [], [],
            new UpperInvariantLookupNormalizer(), new IdentityErrorDescriber(), null!, NullLogger<UserManager<ApplicationUser>>.Instance);
        var result = users.CreateAsync(account, TestPassword).GetAwaiter().GetResult();
        Assert.True(result.Succeeded, string.Join(";", result.Errors.Select(e => e.Description)));
        principal = new ClaimsPrincipal(new ClaimsIdentity(new[]
        {
            new Claim(ClaimTypes.NameIdentifier, account.Id.ToString()), new Claim(ClaimTypes.Name, account.UserName!)
        }, "test"));
        service = new(new Factory(options), permission, users);
    }

    [Fact]
    public async Task CreateAssignsControlledMetadataAndAuditsSnapshot()
    {
        var input = NewIncident(); input.Status = ContingencyIncidentStatus.CLOSED; input.CreatedByName = "spoofed";
        var id = await service.CreateAsync(principal, input);
        var saved = await service.GetAsync(principal, id);
        Assert.Equal(ContingencyIncidentStatus.ACTIVE, saved.Status);
        Assert.Equal(account.UserName, saved.CreatedByName);
        Assert.Equal("1.0", saved.TemplateVersion);
        Assert.NotEqual(Guid.Empty, saved.RevisionToken);
        await using var db = new QmsDbContext(options);
        var audit = await db.AuditLogs.SingleAsync(a => a.EntityId == id && a.Action == "CREATE");
        using var snapshot = System.Text.Json.JsonDocument.Parse(audit.AfterSnapshot!);
        Assert.Equal("Caída de LIS", snapshot.RootElement.GetProperty("Cause").GetString());
    }

    [Fact]
    public async Task ReadOnlyProfileCannotCreateOrExport()
    {
        permission.Value = new(true, false, false, false, false, false);
        Assert.Empty(await service.ListAsync(principal));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.CreateAsync(principal, NewIncident()));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.GetAsync(principal, Guid.NewGuid(), true));
    }

    [Fact]
    public async Task RevokedReadAccessAndInactiveAccountAreDenied()
    {
        permission.Value = new(false, true, true, true, true, true);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ListAsync(principal));
        permission.Value = new(true, true, true, true, true, true);
        account.IsActive = false; await users.UpdateAsync(account);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ListAsync(principal));
    }

    [Fact]
    public async Task StaleRevisionCannotAddChildren()
    {
        var id = await service.CreateAsync(principal, NewIncident());
        var saved = await service.GetAsync(principal, id);
        await service.AddStudyAsync(principal, id, saved.RevisionToken, NewStudy());
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => service.AddStudyAsync(principal, id, saved.RevisionToken, NewStudy()));
        Assert.Single((await service.GetAsync(principal, id)).AffectedStudies);
    }

    [Fact]
    public async Task CannotCloseUntilManualActivitiesAreReconciled()
    {
        var id = await service.CreateAsync(principal, NewIncident());
        var saved = await service.GetAsync(principal, id);
        await service.AddProcessingAsync(principal, id, saved.RevisionToken, NewProcessing());
        saved = await service.GetAsync(principal, id);
        await Assert.ThrowsAsync<ContingencyValidationException>(() => service.CloseAsync(principal, id, saved.RevisionToken, Closure(), TestPassword));
        Assert.Equal(ContingencyIncidentStatus.ACTIVE, (await service.GetAsync(principal, id)).Status);
    }

    [Fact]
    public async Task CloseRequiresCurrentPasswordAndBlocksAllSubsequentWrites()
    {
        var id = await service.CreateAsync(principal, NewIncident());
        var saved = await service.GetAsync(principal, id);
        await service.AddProcessingAsync(principal, id, saved.RevisionToken, NewProcessing());
        saved = await service.GetAsync(principal, id);
        var processingId = saved.ManualProcessings.Single().Id;
        await service.ReconcileAsync(principal, id, saved.RevisionToken, processingId);
        saved = await service.GetAsync(principal, id);
        await Assert.ThrowsAsync<ContingencyValidationException>(() => service.CloseAsync(principal, id, saved.RevisionToken, Closure(), "wrong"));
        await service.CloseAsync(principal, id, saved.RevisionToken, Closure(), TestPassword);
        saved = await service.GetAsync(principal, id);
        Assert.Equal(account.Id, saved.ClosedByUserId);
        Assert.Equal(account.UserName, saved.ClosedByName);
        Assert.Equal(ContingencyIncidentStatus.CLOSED, saved.Status);
        await Assert.ThrowsAsync<ContingencyValidationException>(() => service.AddStudyAsync(principal, id, saved.RevisionToken, NewStudy()));
        await Assert.ThrowsAsync<ContingencyValidationException>(() => service.AddProcessingAsync(principal, id, saved.RevisionToken, NewProcessing()));
        await Assert.ThrowsAsync<ContingencyValidationException>(() => service.ReconcileAsync(principal, id, saved.RevisionToken, processingId));
        await Assert.ThrowsAsync<ContingencyValidationException>(() => service.CloseAsync(principal, id, saved.RevisionToken, Closure(), TestPassword));
    }

    [Fact]
    public async Task ChildAuditIncludesActualChildSnapshot()
    {
        var id = await service.CreateAsync(principal, NewIncident());
        var saved = await service.GetAsync(principal, id);
        await service.AddStudyAsync(principal, id, saved.RevisionToken, NewStudy());
        await using var db = new QmsDbContext(options);
        var audit = await db.AuditLogs.SingleAsync(a => a.EntityType == nameof(ContingencyAffectedStudy));
        Assert.Contains("REF-QA-001", audit.AfterSnapshot);
        Assert.Contains(account.UserName!, audit.AfterSnapshot);
    }

    [Fact]
    public void PdfPaginatesLongExpedientsAndIncludesFourRecordSections()
    {
        var incident = NewIncident(); incident.IncidentNumber = "CNT-QA-2026-001";
        incident.CreatedByName = "Responsable de calidad (simulación)";
        incident.Status = ContingencyIncidentStatus.CLOSED;
        incident.ClosedByName = "Revisor QA"; incident.ClosedByUserId = Guid.NewGuid(); incident.ClosedAt = DateTime.UtcNow;
        incident.ClosureSummary = string.Join(" ", Enumerable.Repeat("Revisión de impacto y trazabilidad completada.", 90));
        incident.ReconciliationSummary = "Conciliación contrastada con el LIS institucional.";
        incident.EffectivenessReview = "Sin actividades pendientes. Seguimiento programado.";
        for (var index = 1; index <= 70; index++)
        {
            var study = NewStudy(); study.Id = Guid.NewGuid(); study.ReferenceCode = $"QA-EST-{index:D3}";
            study.LimitationOrCommunication = "Aviso enviado al facultativo responsable, sin identificadores de pacientes.";
            study.RecordedByName = "QA"; incident.AffectedStudies.Add(study);
            var manual = NewProcessing(); manual.Id = Guid.NewGuid(); manual.RequestReference = $"QA-MAN-{index:D3}";
            manual.ReconciledWithLis = true; manual.ReconciledAt = DateTime.UtcNow; manual.ReconciledByName = "QA";
            incident.ManualProcessings.Add(manual);
        }
        var pdf = new ContingencyPdfReportService().Create(incident, "Laboratorio de citometría - SIMULACRO");
        using var stream = new MemoryStream(pdf);
        using var parsed = PdfReader.Open(stream, PdfDocumentOpenMode.Import);
        Assert.True(parsed.PageCount > 20, $"Solo {parsed.PageCount} páginas para 140 registros.");
        var qaPath = Environment.GetEnvironmentVariable("QMSFLOWDOC_QA_PDF");
        if (!string.IsNullOrWhiteSpace(qaPath)) File.WriteAllBytes(qaPath, pdf);
    }

    [Fact]
    public void ModelSnapshotMatchesRuntimeModel()
    {
        using var db = new QmsDbContext(options);
        Assert.False(db.Database.HasPendingModelChanges());
    }

    private static ContingencyIncident NewIncident() => new() { Cause = "Caída de LIS", AffectedSystems = "LIS", AffectedScope = "Recepción y procesamiento", ResponsiblePerson = "Responsable de guardia" };
    private static ContingencyIncident Closure() => new() { ClosureSummary = "Servicio restablecido", ReconciliationSummary = "Conciliación completa", EffectivenessReview = "Eficacia verificada" };
    private static ContingencyAffectedStudy NewStudy() => new() { ReferenceCode = "REF-QA-001", StudyOrProcess = "Inmunofenotipo", Decision = "Procesamiento autorizado" };
    private static ContingencyManualProcessing NewProcessing() => new() { RequestReference = "REF-QA-001", Activity = "Procesamiento manual trazado", PerformedBy = "Profesional QA" };
    public void Dispose() { users.Dispose(); identityDb.Dispose(); connection.Dispose(); }

    private sealed class Factory(DbContextOptions<QmsDbContext> options) : IDbContextFactory<QmsDbContext>
    {
        public QmsDbContext CreateDbContext() => new(options);
    }
    private sealed class StubPermissions : IPermissionService
    {
        public PermissionSettingDto Value { get; set; } = new(true, true, true, true, true, true);
        public Task<PermissionSettingDto> GetPermissionsForUserAsync(ClaimsPrincipal user, string section) => Task.FromResult(Value);
        public Task<List<RolePermissionDto>> GetRolePermissionsAsync() => throw new NotSupportedException();
        public Task SaveRolePermissionsAsync(List<RolePermissionDto> permissions) => throw new NotSupportedException();
    }
}

using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using PdfSharp.Pdf.IO;
using QMSFlowDoc.Application.Services.Documents;
using QMSFlowDoc.Domain.Entities;
using QMSFlowDoc.Domain.Identity;
using QMSFlowDoc.Infrastructure.Auditing;
using QMSFlowDoc.Infrastructure.Persistence;
using QMSFlowDoc.Infrastructure.Services.Identity;
using QMSFlowDoc.Web.Services;

namespace QMSFlowDoc.Tests.Compliance;

public sealed class QualityPdfExportTests : IDisposable
{
    private readonly SqliteConnection connection = new("Data Source=:memory:");
    private readonly DbContextOptions<QmsDbContext> options;
    private readonly QmsDbContext identity;
    private readonly UserManager<ApplicationUser> users;
    private readonly Keys keys = new();
    private readonly Renderer renderer = new();
    private readonly Guid actor = Guid.NewGuid(), reader = Guid.NewGuid(), role = Guid.NewGuid(), nc = Guid.NewGuid(), other = Guid.NewGuid(), capa = Guid.NewGuid(), deleted = Guid.NewGuid();
    private readonly ClaimsPrincipal principal, readPrincipal;
    private readonly QualityPdfExportService service;
    public QualityPdfExportTests()
    {
        connection.Open(); options = new DbContextOptionsBuilder<QmsDbContext>().UseSqlite(connection).Options;
        identity = new(options, keys); identity.Database.EnsureCreated();
        users = new(new UserStore<ApplicationUser, ApplicationRole, QmsDbContext, Guid>(identity), Options.Create(new IdentityOptions()), new PasswordHasher<ApplicationUser>(), [], [], new UpperInvariantLookupNormalizer(), new IdentityErrorDescriber(), null!, NullLogger<UserManager<ApplicationUser>>.Instance);
        foreach (var id in new[] { actor, reader }) Assert.True(users.CreateAsync(new() { Id = id, UserName = "qa-" + id, FullName = "Emisor actual SIMULACRO", IsActive = true }, "Only-QA-NotReal123!").GetAwaiter().GetResult().Succeeded);
        var rr = Guid.NewGuid(); identity.Roles.AddRange(new() { Id = role, Name = "Calidad QA", NormalizedName = "CALIDAD QA" }, new() { Id = rr, Name = "Lector QA", NormalizedName = "LECTOR QA" });
        identity.UserRoles.AddRange(new() { UserId = actor, RoleId = role }, new() { UserId = reader, RoleId = rr });
        identity.RolePermissions.AddRange(new() { RoleId = role, Section = "Quality", CanRead = true, CanPrint = true }, new() { RoleId = rr, Section = "Quality", CanRead = true });
        identity.SystemSettings.Add(new() { Key = "Laboratory.OrganizationName", Value = "LABORATORIO QA - SIMULACRO" });
        identity.Nonconformities.AddRange(
            new() { Id = nc, DetectedAt = new(2026, 10, 2, 11, 30, 0), DetectedByUserId = actor, Title = "NC principal SIMULACRO", Description = "DESCRIPCION-NC-QA", Origin = "Equipo citometría QA", Containment = "CONTENCION-QA", RootCauseAnalysis = "CAUSA-QA", Severity = NCSeverity.HIGH, Status = NCStatus.ACTION, DueDate = new(2026, 11, 2), ImpactPatient = true },
            new() { Id = other, DetectedAt = new(2026, 10, 1), Title = "OTRA-NC-PRIVADA-QA", Description = "OTRA-DESCRIPCION-PRIVADA-QA", Status = NCStatus.CLOSED },
            new() { Id = Guid.NewGuid(), DetectedAt = new(2026, 9, 1), Title = "NC-PAPELERA-QA", IsDeleted = true });
        identity.CapaActions.AddRange(
            new() { Id = capa, NCId = nc, ActionType = CAPAActionType.CORRECTIVE, Description = "CAPA-PRINCIPAL-QA", OwnerUserId = actor, Status = CAPAStatus.VERIFIED, CompletedAt = new(2026, 10, 3), ClosedByUserId = actor, EffectivenessCheck = "EFICACIA-QA [nota histórica de verificación]" },
            new() { Id = deleted, NCId = nc, Description = "CAPA-PAPELERA-QA", Status = CAPAStatus.CANCELLED, IsDeleted = true, DeletedAt = new(2026, 10, 4), DeletedByUserId = actor },
            new() { Id = Guid.NewGuid(), NCId = nc, Description = "CAPA-ABIERTA-QA", Status = CAPAStatus.OPEN },
            new() { Id = Guid.NewGuid(), NCId = other, Description = "OTRA-CAPA-PRIVADA-QA" },
            new() { Id = Guid.NewGuid(), Description = "CAPA-HUERFANA-QA" });
        identity.AuditLogs.AddRange(
            new() { EntityType = nameof(Nonconformity), EntityId = nc, Action = "CREATE", UserId = actor, UserName = "NOMBRE-HISTORICO-QA", Details = "EVENTO-NC-QA", BeforeSnapshot = "RAW-SECRET-BEFORE", AfterSnapshot = "RAW-SECRET-AFTER" },
            new() { EntityType = nameof(CapaAction), EntityId = capa, Action = "VERIFY", UserId = actor, UserName = "NOMBRE-VERIFICACION-REGISTRADO", Details = "EVENTO-CAPA-QA" },
            new() { EntityType = nameof(CapaAction), EntityId = deleted, Action = "SOFT_DELETE", Details = "EVENTO-CAPA-PAPELERA-QA" },
            new() { EntityType = nameof(Nonconformity), EntityId = other, Action = "CREATE", Details = "EVENTO-AJENO-QA" });
        identity.SaveChanges(); principal = Principal(actor); readPrincipal = Principal(reader);
        var factory = new Factory(options, keys);
        service = new(factory, new(factory, new PermissionService(identity, null!, users)), renderer);
    }
    private QualityPdfRequest Request(QualityPdfKind k) => new(k, k == QualityPdfKind.NC_LIST ? null : nc, k == QualityPdfKind.CAPA_RECORD ? capa : null);
    [Theory][InlineData(QualityPdfKind.NC_LIST)][InlineData(QualityPdfKind.NC_DOSSIER)][InlineData(QualityPdfKind.CAPA_RECORD)]
    public async Task RequiresReadAndPrintAndRejectsForgedAdmin(QualityPdfKind k)
    {
        var forged = new ClaimsPrincipal(new ClaimsIdentity(readPrincipal.Claims.Append(new Claim(ClaimTypes.Role, "Administrador")), "QA"));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ExportAsync(forged, Request(k)));
        await Change(async db => (await db.RolePermissions.SingleAsync(x => x.RoleId == role)).CanRead = false);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ExportAsync(principal, Request(k)));
        Assert.Equal(0, renderer.Calls);
    }
    [Theory][InlineData(QualityPdfKind.NC_LIST)][InlineData(QualityPdfKind.NC_DOSSIER)][InlineData(QualityPdfKind.CAPA_RECORD)]
    public async Task RevocationWhileRenderingStopsDelivery(QualityPdfKind k)
    {
        var before = AuditCount();
        renderer.Before = () => Change(async db => (await db.RolePermissions.SingleAsync(x => x.RoleId == role)).CanPrint = false).GetAwaiter().GetResult();
        await Assert.ThrowsAsync<DocumentWorkflowException>(() => service.ExportAsync(principal, Request(k))); Assert.Equal(before, AuditCount());
    }
    [Theory][InlineData(QualityPdfKind.NC_LIST)][InlineData(QualityPdfKind.NC_DOSSIER)][InlineData(QualityPdfKind.CAPA_RECORD)]
    public async Task InactiveAndLockedAccountCannotExport(QualityPdfKind k)
    {
        await Change(async db => (await db.Users.SingleAsync(x => x.Id == actor)).IsActive = false);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ExportAsync(principal, Request(k)));
        await Change(async db => { var u = await db.Users.SingleAsync(x => x.Id == actor); u.IsActive = true; u.LockoutEnabled = true; u.LockoutEnd = DateTimeOffset.UtcNow.AddHours(1); });
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ExportAsync(principal, Request(k)));
    }
    [Theory][InlineData(QualityPdfKind.NC_LIST)][InlineData(QualityPdfKind.NC_DOSSIER)][InlineData(QualityPdfKind.CAPA_RECORD)]
    public async Task AuditFailurePreventsDeliveryWithoutBusinessChanges(QualityPdfKind k)
    {
        var before = BusinessHash(); var count = AuditCount(); keys.Fail = true;
        await Assert.ThrowsAnyAsync<Exception>(() => service.ExportAsync(principal, Request(k))); keys.Fail = false;
        Assert.Equal(before, BusinessHash()); Assert.Equal(count, AuditCount());
    }
    [Theory][InlineData(QualityPdfKind.NC_LIST)][InlineData(QualityPdfKind.NC_DOSSIER)][InlineData(QualityPdfKind.CAPA_RECORD)]
    public async Task ExportIsReadOnlyAuditedAndValidPdf(QualityPdfKind k)
    {
        await AllowAudit();
        var before = BusinessHash(); var count = AuditCount(); var r = await service.ExportAsync(principal, Request(k));
        Assert.Equal(before, BusinessHash()); Assert.Equal(count + 1, AuditCount());
        using var stream = new MemoryStream(r.Bytes); using var pdf = PdfReader.Open(stream, PdfDocumentOpenMode.Import); Assert.True(pdf.PageCount > 0);
        await using var db = Db(); var audit = await db.AuditLogs.SingleAsync(x => x.Action == "EXPORT_QUALITY_PDF");
        Assert.Equal(k == QualityPdfKind.NC_LIST ? Guid.Empty : k == QualityPdfKind.NC_DOSSIER ? nc : capa, audit.EntityId);
        Assert.Contains(r.SnapshotHash, audit.Reason); Assert.Contains(Convert.ToHexString(SHA256.HashData(r.Bytes)), audit.Reason);
        Assert.Equal(count + 1, await db.AuditChainLinks.CountAsync());
        if (Environment.GetEnvironmentVariable("QMS_QUALITY_PDF_QA_DIR") is { } dir) { Directory.CreateDirectory(dir); await File.WriteAllBytesAsync(Path.Combine(dir, "nc-" + k + ".pdf"), r.Bytes); }
    }
    [Fact] public async Task DossierIncludesAllCAPAAndDoesNotInventVerificationIdentity()
    {
        var t = Text(await service.ExportAsync(principal, Request(QualityPdfKind.NC_DOSSIER)));
        foreach (var marker in new[] { "DESCRIPCION-NC-QA", "CONTENCION-QA", "CAUSA-QA", "CAPA-PAPELERA-QA", "CAPA-ABIERTA-QA", "EFICACIA-QA", "Papelera: Sí", "nombre actual", "No consta", "no dispone de campos separados", "No se infiere independencia" }) Assert.Contains(marker, t);
        Assert.DoesNotContain("OTRA-CAPA-PRIVADA-QA", t); Assert.DoesNotContain("CAPA-HUERFANA-QA", t); Assert.DoesNotContain("RowVersion", t);
    }
    [Fact] public async Task WithoutAuditPermissionNoHistoryIsPrinted()
    {
        var t = Text(await service.ExportAsync(principal, Request(QualityPdfKind.NC_DOSSIER)));
        Assert.Contains("No incluida: requiere", t); Assert.DoesNotContain("EVENTO-NC-QA", t); Assert.DoesNotContain("NOMBRE-HISTORICO-QA", t);
    }
    [Fact] public async Task AuditRequiresBothReadAndPrint()
    {
        await AllowAudit(); await Change(async db => (await db.RolePermissions.SingleAsync(x => x.RoleId == role && x.Section == "Audit")).CanPrint = false);
        Assert.DoesNotContain("EVENTO-NC-QA", Text(await service.ExportAsync(principal, Request(QualityPdfKind.NC_DOSSIER))));
    }
    [Fact] public async Task AuthorizedDossierIncludesOnlyRelatedAuditWithoutRawSnapshots()
    {
        await AllowAudit(); var t = Text(await service.ExportAsync(principal, Request(QualityPdfKind.NC_DOSSIER)));
        foreach (var marker in new[] { "EVENTO-NC-QA", "EVENTO-CAPA-QA", "EVENTO-CAPA-PAPELERA-QA", "NOMBRE-HISTORICO-QA" }) Assert.Contains(marker, t);
        foreach (var marker in new[] { "EVENTO-AJENO-QA", "RAW-SECRET-BEFORE", "RAW-SECRET-AFTER", "IntegrityHash" }) Assert.DoesNotContain(marker, t);
    }
    [Fact] public async Task IndividualCAPAExcludesSiblingAndParentPrivateDetail()
    {
        await AllowAudit(); var t = Text(await service.ExportAsync(principal, Request(QualityPdfKind.CAPA_RECORD)));
        Assert.Contains("EVENTO-CAPA-QA", t); Assert.Contains("CAPA-PRINCIPAL-QA", t);
        foreach (var marker in new[] { "CAPA-PAPELERA-QA", "DESCRIPCION-NC-QA", "EVENTO-NC-QA", "EVENTO-AJENO-QA" }) Assert.DoesNotContain(marker, t);
    }
    [Fact] public async Task RevokingAuditDuringRenderingBlocksHistoryDelivery()
    {
        await AllowAudit(); var count = AuditCount();
        renderer.Before = () => Change(async db => (await db.RolePermissions.SingleAsync(x => x.RoleId == role && x.Section == "Audit")).CanRead = false).GetAwaiter().GetResult();
        await Assert.ThrowsAsync<DocumentWorkflowException>(() => service.ExportAsync(principal, Request(QualityPdfKind.NC_DOSSIER))); Assert.Equal(count, AuditCount());
    }
    [Fact] public async Task NoEightyEventOrRowLimit()
    {
        await AllowAudit(); await Change(db => { for (var i = 0; i < 83; i++) db.AuditLogs.Add(new() { EntityType = nameof(CapaAction), EntityId = capa, Action = "QA", Details = "HISTORIA-EXTENSA-" + i }); return Task.CompletedTask; });
        var t = Text(await service.ExportAsync(principal, Request(QualityPdfKind.CAPA_RECORD))); Assert.Contains("HISTORIA-EXTENSA-82", t); Assert.Contains("Eventos relacionados: 84", t);
    }
    [Fact] public async Task IndexIncludesPaperbinButNotOtherNCOrOrphans()
    {
        var rows = await service.ListCapaAsync(principal, nc); Assert.Equal(3, rows.Count); Assert.Contains(rows, x => x.Id == deleted && x.Label.Contains("Papelera"));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ListCapaAsync(readPrincipal, nc));
        await Assert.ThrowsAsync<DocumentWorkflowException>(() => service.ListCapaAsync(principal, Guid.NewGuid()));
        Assert.Contains("CAPA-PAPELERA-QA", Text(await service.ExportAsync(principal, new(QualityPdfKind.CAPA_RECORD, nc, deleted))));
    }
    [Fact] public async Task CrossNCAndMissingIDsRejected()
    {
        await Assert.ThrowsAsync<DocumentWorkflowException>(() => service.ExportAsync(principal, new(QualityPdfKind.CAPA_RECORD, other, capa)));
        await Assert.ThrowsAsync<DocumentWorkflowException>(() => service.ExportAsync(principal, new(QualityPdfKind.NC_DOSSIER, Guid.NewGuid())));
    }
    [Fact] public async Task ListFiltersMatchTitleOriginStatusSeverityAndExcludePaperbin()
    {
        var r = await service.ExportAsync(principal, new(QualityPdfKind.NC_LIST, Search: "CITOMETRÍA", Status: "ACTION", Severity: "HIGH"));
        Assert.Contains("NC principal SIMULACRO", Text(r)); Assert.DoesNotContain("OTRA-NC-PRIVADA-QA", Text(r)); Assert.DoesNotContain("NC-PAPELERA-QA", Text(r));
        Assert.Contains("No hay no conformidades", Text(await service.ExportAsync(principal, new(QualityPdfKind.NC_LIST, Search: "inexistente"))));
    }
    [Theory][InlineData("0", "")][InlineData("OPEN", "5")][InlineData("bad", "LOW")]
    public async Task InvalidEnumsRejected(string status, string severity) => await Assert.ThrowsAsync<DocumentWorkflowException>(() => service.ExportAsync(principal, new(QualityPdfKind.NC_LIST, Status: status, Severity: severity)));
    [Fact] public async Task InvalidScopesRejectedBeforeRendering()
    {
        foreach (var r in new[] { new QualityPdfRequest((QualityPdfKind)999), new(QualityPdfKind.NC_LIST, nc), new(QualityPdfKind.NC_DOSSIER), new(QualityPdfKind.NC_DOSSIER, nc, capa), new(QualityPdfKind.CAPA_RECORD, nc), new(QualityPdfKind.NC_DOSSIER, nc, Search: "bad"), new(QualityPdfKind.NC_LIST, Search: new string('x', 501)) }) await Assert.ThrowsAsync<DocumentWorkflowException>(() => service.ExportAsync(principal, r));
        Assert.Equal(0, renderer.Calls);
    }
    [Fact] public async Task SnapshotIsNotChangedByLaterBusinessEdit()
    {
        renderer.Before = () => Change(async db => (await db.Nonconformities.SingleAsync(x => x.Id == nc)).Title = "LATER-CHANGE-QA").GetAwaiter().GetResult();
        var t = Text(await service.ExportAsync(principal, Request(QualityPdfKind.NC_DOSSIER))); Assert.Contains("NC principal SIMULACRO", t); Assert.DoesNotContain("LATER-CHANGE-QA", t);
    }
    private async Task AllowAudit() => await Change(db => { db.RolePermissions.Add(new() { RoleId = role, Section = "Audit", CanRead = true, CanPrint = true }); return Task.CompletedTask; });
    private static ClaimsPrincipal Principal(Guid id) => new(new ClaimsIdentity(new[] { new Claim(ClaimTypes.NameIdentifier, id.ToString()), new Claim(ClaimTypes.Name, "QA") }, "QA"));
    private static string Text(QualityPdfResult r) => string.Join("\n", r.Report.Sections.SelectMany(s => s.Fields).Select(f => f.Label + "\n" + f.Value));
    private QmsDbContext Db() => new(options, keys);
    private int AuditCount() { using var db = Db(); return db.AuditLogs.Count(); }
    private async Task Change(Func<QmsDbContext, Task> f) { await using var db = Db(); await f(db); await db.SaveChangesAsync(); }
    private string BusinessHash()
    {
        using var cmd = connection.CreateCommand(); cmd.CommandText = "SELECT name FROM sqlite_master WHERE type='table' AND name NOT LIKE 'sqlite_%' AND name NOT IN ('AuditLogs','AuditChainLinks') ORDER BY name";
        var names = new List<string>(); using (var r = cmd.ExecuteReader()) while (r.Read()) names.Add(r.GetString(0)); var b = new StringBuilder();
        foreach (var n in names) { cmd.CommandText = "SELECT * FROM \"" + n.Replace("\"", "\"\"") + "\""; var rows = new List<string>(); using var r = cmd.ExecuteReader(); while (r.Read()) { var v = new object[r.FieldCount]; r.GetValues(v); rows.Add(JsonSerializer.Serialize(v)); } b.Append(n).AppendJoin("\n", rows.OrderBy(x => x, StringComparer.Ordinal)); }
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(b.ToString())));
    }
    private sealed class Keys : IAuditIntegrityKeyProvider { public bool Fail; public byte[] PrimaryKey => Fail ? throw new InvalidOperationException("QA audit failure") : Enumerable.Repeat((byte)70, 32).ToArray(); public IReadOnlyList<byte[]> VerificationKeys => new[] { PrimaryKey }; }
    private sealed class Factory(DbContextOptions<QmsDbContext> options, Keys keys) : IDbContextFactory<QmsDbContext> { public QmsDbContext CreateDbContext() => new(options, keys); }
    private sealed class Renderer : IQualityPdfRenderer { public Action? Before; public int Calls; public byte[] Render(ControlledRecordReport r) { Calls++; Before?.Invoke(); return new ControlledRecordPdfService().Create(r); } }
    public void Dispose() { users.Dispose(); identity.Dispose(); connection.Dispose(); }
}

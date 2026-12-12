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

public sealed class AuditExportTests : IDisposable
{
    private readonly SqliteConnection connection = new("Data Source=:memory:");
    private readonly DbContextOptions<QmsDbContext> options;
    private readonly QmsDbContext identity;
    private readonly UserManager<ApplicationUser> users;
    private readonly Keys keys = new(); private readonly Renderer renderer = new();
    private readonly Guid actor = Guid.NewGuid(), reader = Guid.NewGuid(), qualityOnly = Guid.NewGuid(), role = Guid.NewGuid(), selected = Guid.NewGuid(), tail = Guid.NewGuid();
    private readonly ClaimsPrincipal principal, readPrincipal, qualityPrincipal;
    private readonly AuditExportService service;
    private readonly HashSet<Guid> originals;
    public AuditExportTests()
    {
        connection.Open(); options = new DbContextOptionsBuilder<QmsDbContext>().UseSqlite(connection).Options;
        identity = new(options, keys); identity.Database.EnsureCreated();
        users = new(new UserStore<ApplicationUser, ApplicationRole, QmsDbContext, Guid>(identity), Options.Create(new IdentityOptions()), new PasswordHasher<ApplicationUser>(), [], [], new UpperInvariantLookupNormalizer(), new IdentityErrorDescriber(), null!, NullLogger<UserManager<ApplicationUser>>.Instance);
        foreach (var id in new[] { actor, reader, qualityOnly }) Assert.True(users.CreateAsync(new() { Id = id, UserName = "qa-" + id, FullName = "Emisor actual SIMULACRO", IsActive = true }, "Only-QA-NotReal123!").GetAwaiter().GetResult().Succeeded);
        var rr = Guid.NewGuid(); var qr = Guid.NewGuid(); identity.Roles.AddRange(new() { Id = role, Name = "Auditoría QA", NormalizedName = "AUDITORIA QA" }, new() { Id = rr, Name = "Lector QA", NormalizedName = "LECTOR QA" }, new() { Id = qr, Name = "Calidad QA", NormalizedName = "CALIDAD QA" });
        identity.UserRoles.AddRange(new() { UserId = actor, RoleId = role }, new() { UserId = reader, RoleId = rr }, new() { UserId = qualityOnly, RoleId = qr });
        identity.RolePermissions.AddRange(new() { RoleId = role, Section = "Audit", CanRead = true, CanPrint = true }, new() { RoleId = rr, Section = "Audit", CanRead = true }, new() { RoleId = qr, Section = "Quality", CanRead = true, CanPrint = true });
        identity.SystemSettings.Add(new() { Key = "Laboratory.OrganizationName", Value = "LABORATORIO QA - SIMULACRO" });
        identity.AuditLogs.AddRange(
            new() { Id = selected, Timestamp = new(2026, 10, 28, 12, 0, 0, DateTimeKind.Utc), EntityType = "Documento QA", EntityId = Guid.NewGuid(), UserId = actor, UserName = "ACTOR-HISTORICO-QA", Action = "CREATE", Details = "DETALLE-SELECCIONADO-QA", Reason = "MOTIVO-QA", Result = "Success", MachineName = "PC-QA", BeforeSnapshot = "RAW-SECRET-BEFORE", AfterSnapshot = "RAW-SECRET-AFTER" },
            new() { Timestamp = new(2026, 10, 29, 12, 0, 0, DateTimeKind.Utc), EntityType = "Otra entidad QA", Action = "EDIT", Details = "DETALLE-OTRO-QA", UserName = "OTRO-ACTOR-QA" });
        identity.SaveChanges();
        // Later persistence with an earlier activity time: tail must not be inferred by timestamp.
        identity.AuditLogs.Add(new() { Id = tail, Timestamp = new(2026, 9, 1, 12, 0, 0, DateTimeKind.Utc), Action = "VIEW", Details = "COLA-PERSISTIDA-QA", UserName = "ACTOR-COLA-QA" }); identity.SaveChanges();
        originals = identity.AuditLogs.AsNoTracking().Select(x => x.Id).ToHashSet();
        principal = Principal(actor); readPrincipal = Principal(reader); qualityPrincipal = Principal(qualityOnly);
        var factory = new Factory(options, keys);
        service = new(factory, new(factory, new PermissionService(identity, null!, users)), keys, renderer, Madrid());
    }
    private static TimeZoneInfo Madrid() => TimeZoneInfo.FindSystemTimeZoneById("Romance Standard Time");
    private Task<AuditExportResult> Export(int kind, ClaimsPrincipal? p = null) => kind == 2 ? service.CsvAsync(p ?? principal, new()) : service.PdfAsync(p ?? principal, kind == 1 ? new(EventId: selected) : new());
    [Theory][InlineData(0)][InlineData(1)][InlineData(2)] public async Task RequiresAuditReadPrintNotQualityOrForgedAdmin(int kind)
    {
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => Export(kind, readPrincipal));
        var forged = new ClaimsPrincipal(new ClaimsIdentity(qualityPrincipal.Claims.Append(new Claim(ClaimTypes.Role, "Administrador")), "QA"));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => Export(kind, forged));
        await Change(async db => (await db.RolePermissions.SingleAsync(x => x.RoleId == role)).CanRead = false);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => Export(kind)); Assert.Equal(0, renderer.Calls);
    }
    [Fact] public async Task ReadRequiresAuditAndAllowsReaderWithoutPrinting()
    {
        var before = OriginalHash(); var s = await service.ReadAsync(readPrincipal); Assert.False(s.CanPrint); Assert.Equal(3, s.Rows.Count); Assert.True(s.Verification.IsValid);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ReadAsync(qualityPrincipal)); Assert.Equal(before, OriginalHash()); Assert.Equal(3, Count());
    }
    [Theory][InlineData(0)][InlineData(1)][InlineData(2)] public async Task RevocationDuringRenderingPreventsDelivery(int kind)
    {
        renderer.Before = () => Change(async db => (await db.RolePermissions.SingleAsync(x => x.RoleId == role)).CanPrint = false).GetAwaiter().GetResult();
        await Assert.ThrowsAsync<DocumentWorkflowException>(() => Export(kind)); Assert.Equal(3, Count());
    }
    [Theory][InlineData(0)][InlineData(1)][InlineData(2)] public async Task InactiveAndLockedAccountsAreBlocked(int kind)
    {
        await Change(async db => (await db.Users.SingleAsync(x => x.Id == actor)).IsActive = false);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => Export(kind));
        await Change(async db => { var u = await db.Users.SingleAsync(x => x.Id == actor); u.IsActive = true; u.LockoutEnabled = true; u.LockoutEnd = DateTimeOffset.UtcNow.AddHours(1); });
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => Export(kind)); await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ReadAsync(principal));
    }
    [Theory][InlineData(0)][InlineData(1)][InlineData(2)] public async Task FailureToAuditDoesNotDeliverOrChangeOriginals(int kind)
    {
        var before = OriginalHash(); renderer.Before = () => keys.Fail = true;
        await Assert.ThrowsAnyAsync<Exception>(() => Export(kind)); keys.Fail = false;
        Assert.Equal(before, OriginalHash()); Assert.Equal(3, Count());
    }
    [Theory][InlineData(0)][InlineData(1)][InlineData(2)] public async Task ExportPreservesOriginalsAuditsAndVerifies(int kind)
    {
        var before = OriginalHash(); var r = await Export(kind); Assert.Equal(before, OriginalHash()); Assert.Equal(4, Count());
        await using var db = Db(); var a = await db.AuditLogs.SingleAsync(x => x.Action == (kind == 2 ? "EXPORT_AUDIT_CSV" : "EXPORT_AUDIT_PDF"));
        Assert.Equal("AuditExport", a.EntityType); Assert.Contains(r.SnapshotHash, a.Reason); Assert.Contains(Convert.ToHexString(SHA256.HashData(r.Bytes)), a.Reason); Assert.True((await AuditChainIntegrityService.VerifyAsync(db, keys)).IsValid);
        if (kind < 2) { using var stream = new MemoryStream(r.Bytes); using var pdf = PdfReader.Open(stream, PdfDocumentOpenMode.Import); Assert.True(pdf.PageCount >= 2); }
        if (kind < 2 && Environment.GetEnvironmentVariable("QMS_AUDIT_PDF_QA_DIR") is { } dir) { Directory.CreateDirectory(dir); await File.WriteAllBytesAsync(Path.Combine(dir, kind == 0 ? "auditoria-listado.pdf" : "auditoria-evento.pdf"), r.Bytes); }
    }
    [Fact] public async Task ScopePrivacyAndHistoricalNamesAreExplicit()
    {
        var r = await service.PdfAsync(principal, new(EventId: selected)); var t = Text(r);
        foreach (var s in new[] { "DETALLE-SELECCIONADO-QA", "MOTIVO-QA", "ACTOR-HISTORICO-QA", "PC-QA", "Secuencia de persistencia: 1", "no firma digital", "no contiene claves" }) Assert.Contains(s, t);
        foreach (var s in new[] { "RAW-SECRET-BEFORE", "RAW-SECRET-AFTER", "DETALLE-OTRO-QA", "COLA-PERSISTIDA-QA", "PasswordHash", "SecurityStamp" }) Assert.DoesNotContain(s, t);
        Assert.Equal(2, r.Report.Sections.Count); Assert.Single(r.Report.Sections[1].Fields);
    }
    [Fact] public async Task TailUsesSequenceNotActivityTimestamp()
    {
        var s = await service.ReadAsync(principal); Assert.Equal(3, s.LastSequence); Assert.Equal(tail, s.LastPersistedEventId);
        var t = Text(await service.PdfAsync(principal, new())); Assert.Contains("Última secuencia persistida: 3", t); Assert.Contains("Evento de esa secuencia: " + tail, t); Assert.DoesNotContain("Evidencia de inalterabilidad", t);
    }
    [Theory][InlineData(0)][InlineData(1)][InlineData(2)] public async Task TamperedUnselectedEventBlocksAllExports(int kind)
    {
        await using (var db = Db()) Assert.Equal(1, await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE AuditLogs SET Details = {"TAMPER-QA"} WHERE Id = {tail.ToString()}") );
        Assert.False((await service.ReadAsync(principal)).Verification.IsValid);
        await Assert.ThrowsAsync<DocumentWorkflowException>(() => Export(kind)); Assert.Equal(0, renderer.Calls); Assert.Equal(3, Count());
    }
    [Fact] public async Task MissingLinkBlocksExportWithoutRepair()
    {
        await using (var db = Db()) Assert.Equal(1, await db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM AuditChainLinks WHERE AuditLogId = {selected.ToString()}") );
        await Assert.ThrowsAsync<DocumentWorkflowException>(() => service.PdfAsync(principal, new())); await using var check = Db(); Assert.Equal(2, await check.AuditChainLinks.CountAsync()); Assert.Equal(3, await check.AuditLogs.CountAsync());
    }
    [Fact] public async Task FilterUsesSameFieldsAndEmptyIsExplicit()
    {
        foreach (var search in new[] { "actor-historico", "seleccionado", "documento qa", "create" }) {
            var r = await service.PdfAsync(principal, new(Action: "create", Search: search)); Assert.Single(r.Report.Sections[1].Fields); Assert.Contains("DETALLE-SELECCIONADO-QA", Text(r)); Assert.DoesNotContain("DETALLE-OTRO-QA", Text(r));
        }
        Assert.Contains("No hay eventos con estos filtros", Text(await service.PdfAsync(principal, new(Search: "inexistente"))));
    }
    [Theory][InlineData(2026,3,29,23)][InlineData(2026,10,25,25)] public void LocalDatesCoverDstDayNotFixedTwentyFourHours(int year, int month, int day, int hours)
    {
        var date = new DateOnly(year, month, day); var z = Madrid();
        var start = TimeZoneInfo.ConvertTimeToUtc(date.ToDateTime(TimeOnly.MinValue), z);
        var end = TimeZoneInfo.ConvertTimeToUtc(date.AddDays(1).ToDateTime(TimeOnly.MinValue), z); Assert.Equal(hours, (end - start).TotalHours);
        var rows = new[] { Row(start.AddTicks(-1)), Row(start), Row(end.AddTicks(-1)), Row(end) };
        var result = AuditExportService.Select(rows, new(date, date), z); Assert.Equal(2, result.Count); Assert.Contains(result, x => x.Timestamp == start); Assert.Contains(result, x => x.Timestamp == end.AddTicks(-1));
    }
    [Fact] public void UnspecifiedTimestampIsTreatedAsUtcLikeAuditIntegrity()
    {
        var d = new DateTime(2026, 10, 28, 12, 0, 0); Assert.Equal(DateTimeKind.Utc, AuditExportService.Utc(d).Kind); Assert.Equal("28/10/2026 13:00:00", AuditExportService.LocalTime(d, Madrid()));
    }
    [Fact] public async Task InvalidFiltersAndMissingEventAreRejected()
    {
        foreach (var q in new[] { new AuditExportQuery(new(2026, 10, 3), new(2026, 10, 2)), new(To: DateOnly.MaxValue), new(From: DateOnly.MaxValue), new(EventId: Guid.Empty), new(EventId: selected, Search: "bad"), new(EventId: selected, From: new(2026, 1, 1)), new(Search: new string('x', 501)), new(Action: new string('x', 101)) }) await Assert.ThrowsAsync<DocumentWorkflowException>(() => service.PdfAsync(principal, q));
        await Assert.ThrowsAsync<DocumentWorkflowException>(() => service.PdfAsync(principal, new(EventId: Guid.NewGuid())));
        await Assert.ThrowsAsync<DocumentWorkflowException>(() => service.CsvAsync(principal, new(EventId: selected))); Assert.Equal(0, renderer.Calls);
    }
    [Theory][InlineData("=1+1")][InlineData(" +SUM(A1)")][InlineData("-2+3")][InlineData("@SUM(1)")][InlineData("\tformula")][InlineData("\ntext")]
    public void CsvFormulaCellsAreNeutralized(string s) => Assert.StartsWith("\"'", AuditExportRenderer.Cell(s));
    [Fact] public void CsvEscapesQuotesSeparatorsAndNewlines() => Assert.Equal("\"dato;\"\"citado\"\"\nsegunda línea\"", AuditExportRenderer.Cell("dato;\"citado\"\nsegunda línea"));
    [Fact] public async Task CsvUsesBomMetadataAndDoesNotExposeSnapshots()
    {
        var r = await service.CsvAsync(principal, new()); Assert.Equal(new byte[] { 239,187,191 }, r.Bytes.Take(3)); var t = Encoding.UTF8.GetString(r.Bytes);
        foreach (var s in new[] { "Secuencia persistencia", "METADATOS DE CONSULTA - NO SON EVENTOS", "sin recorte", "ACTOR-HISTORICO-QA", "MOTIVO-QA", "no firma digital" }) Assert.Contains(s, t);
        Assert.DoesNotContain("RAW-SECRET", t); Assert.DoesNotContain("Evidencia de inalterabilidad", t);
    }
    [Fact] public async Task DoesNotSilentlyLimitToEightyOrFiveHundredEvents()
    {
        await Change(db => { for (var i = 0; i < 502; i++) db.AuditLogs.Add(new() { Action = "BULK-QA", Details = "FILA-QA-" + i }); return Task.CompletedTask; });
        var r = await service.CsvAsync(principal, new(Action: "BULK-QA")); Assert.Equal(502, r.Report.Sections[1].Fields.Count); Assert.Contains("FILA-QA-501", Encoding.UTF8.GetString(r.Bytes));
    }
    [Fact] public async Task LaterAppendDoesNotRewriteCapturedSnapshot()
    {
        renderer.Before = () => Change(db => { db.AuditLogs.Add(new() { Action = "LATER-QA", Details = "POSTERIOR-QA" }); return Task.CompletedTask; }).GetAwaiter().GetResult();
        var r = await service.PdfAsync(principal, new()); Assert.DoesNotContain("POSTERIOR-QA", Text(r)); Assert.Contains("eventos disponibles: 3", Text(r)); Assert.Equal(5, Count());
    }
    private static AuditExportRow Row(DateTime t) => new(Guid.NewGuid(), t, null, "QA", "QA", "QA", null, "QA", null, null, "QA", 3, "QA", null);
    private static ClaimsPrincipal Principal(Guid id) => new(new ClaimsIdentity(new[] { new Claim(ClaimTypes.NameIdentifier, id.ToString()), new Claim(ClaimTypes.Name, "QA") }, "QA"));
    private static string Text(AuditExportResult r) => string.Join("\n", r.Report.Sections.SelectMany(s => s.Fields).Select(f => f.Label + "\n" + f.Value));
    private QmsDbContext Db() => new(options, keys);
    private int Count() { using var db = Db(); return db.AuditLogs.Count(); }
    private async Task Change(Func<QmsDbContext, Task> f) { await using var db = Db(); await f(db); await db.SaveChangesAsync(); }
    private string OriginalHash() { using var db = Db(); return Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new { Events = db.AuditLogs.AsNoTracking().Where(x => originals.Contains(x.Id)).OrderBy(x => x.Id).ToList(), Links = db.AuditChainLinks.AsNoTracking().Where(x => originals.Contains(x.AuditLogId)).OrderBy(x => x.Sequence).ToList(), Settings = db.SystemSettings.AsNoTracking().OrderBy(x => x.Key).ToList() }))); }
    private sealed class Keys : IAuditIntegrityKeyProvider { public bool Fail; public byte[] PrimaryKey => Fail ? throw new InvalidOperationException("QA audit failure") : Enumerable.Repeat((byte)72, 32).ToArray(); public IReadOnlyList<byte[]> VerificationKeys => new[] { PrimaryKey }; }
    private sealed class Factory(DbContextOptions<QmsDbContext> options, Keys keys) : IDbContextFactory<QmsDbContext> { public QmsDbContext CreateDbContext() => new(options, keys); }
    private sealed class Renderer : IAuditExportRenderer { public Action? Before; public int Calls; public byte[] Pdf(ControlledRecordReport r) { Calls++; Before?.Invoke(); return new AuditExportRenderer().Pdf(r); } public byte[] Csv(IReadOnlyList<AuditExportRow> r, IReadOnlyList<ControlledRecordField> m, TimeZoneInfo z) { Calls++; Before?.Invoke(); return new AuditExportRenderer().Csv(r,m,z); } }
    public void Dispose() { users.Dispose(); identity.Dispose(); connection.Dispose(); }
}

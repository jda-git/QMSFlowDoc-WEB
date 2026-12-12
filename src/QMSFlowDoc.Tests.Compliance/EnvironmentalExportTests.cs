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
using QMSFlowDoc.Application.Services.Environmental;
using QMSFlowDoc.Domain.Entities;
using QMSFlowDoc.Domain.Identity;
using QMSFlowDoc.Infrastructure.Auditing;
using QMSFlowDoc.Infrastructure.Persistence;
using QMSFlowDoc.Infrastructure.Services.Identity;
using QMSFlowDoc.Web.Services;

namespace QMSFlowDoc.Tests.Compliance;

public sealed class EnvironmentalExportTests : IDisposable
{
    private readonly SqliteConnection connection = new("Data Source=:memory:");
    private readonly DbContextOptions<QmsDbContext> options;
    private readonly QmsDbContext identity;
    private readonly UserManager<ApplicationUser> users;
    private readonly Keys keys = new();
    private readonly Renderer renderer = new();
    private readonly Guid actor = Guid.NewGuid(), reader = Guid.NewGuid(), role = Guid.NewGuid();
    private readonly ClaimsPrincipal principal, readPrincipal;
    private readonly EnvironmentalExportService service;
    public EnvironmentalExportTests()
    {
        connection.Open(); options = new DbContextOptionsBuilder<QmsDbContext>().UseSqlite(connection).Options;
        identity = new(options, keys); identity.Database.EnsureCreated();
        users = new(new UserStore<ApplicationUser, ApplicationRole, QmsDbContext, Guid>(identity), Options.Create(new IdentityOptions()), new PasswordHasher<ApplicationUser>(), [], [], new UpperInvariantLookupNormalizer(), new IdentityErrorDescriber(), null!, NullLogger<UserManager<ApplicationUser>>.Instance);
        foreach (var id in new[] { actor, reader }) Assert.True(users.CreateAsync(new() { Id = id, UserName = "qa-" + id, FullName = "Emisor ambiental SIMULACRO", IsActive = true }, "Only-QA-NotReal123!").GetAwaiter().GetResult().Succeeded);
        var rr = Guid.NewGuid();
        identity.Roles.AddRange(new() { Id = role, Name = "Ambiental QA", NormalizedName = "AMBIENTAL QA" }, new() { Id = rr, Name = "Lector QA", NormalizedName = "LECTOR QA" });
        identity.UserRoles.AddRange(new() { UserId = actor, RoleId = role }, new() { UserId = reader, RoleId = rr });
        identity.RolePermissions.AddRange(new() { RoleId = role, Section = "Equipment", CanRead = true, CanPrint = true, CanCreate = true }, new() { RoleId = rr, Section = "Equipment", CanRead = true });
        identity.SystemSettings.Add(new() { Key = "Laboratory.OrganizationName", Value = "LABORATORIO AMBIENTAL QA - SIMULACRO" });
        var text = "02/06/2026;09:00:03;NEVERA;6.9;NC\n02/06/2026;09:00:07;HABITACION;19.5;55\n02/06/2026;09:14:30;CENTRAL;NEVERA: EXCURSION_BREVE_NEVERA max 7.8 C durante 14 min\n18/06/2026;22:00:03;NEVERA;10.6;-20.2\n18/06/2026;22:00:07;HABITACION;18.8;65\n18/06/2026;22:21:44;CENTRAL;ALARMA_RECIBIDA_NEVERA\n18/06/2026;22:21:45;CENTRAL;CORREO_ENVIADO\n18/06/2026;22:22:03;CENTRAL;TELEGRAM_ENVIADO\n29/06/2026;23:00:03;NEVERA;4.8;-20.1\n29/06/2026;23:00:07;HABITACION;19.5;57";
        var readings = EnvironmentalLogParser.Parse(text, "lote-junio", "Importador QA");
        foreach (var r in readings) { r.IsOutOfRange = EnvironmentalRangeEvaluator.IsOutOfRange(r, new()); r.RawLine = "RAW-NO-EXPORTAR"; }
        identity.EnvironmentalReadings.AddRange(readings);
        identity.EnvironmentalReadings.Add(new() { Id = Guid.NewGuid(), ImportBatchId = "lote-ajeno", RecordedAt = new(2026, 7, 1), Source = EnvironmentalSource.CENTRAL, Event = "PRIVADO-OTRO-LOTE" });
        identity.SaveChanges(); principal = Principal(actor); readPrincipal = Principal(reader);
        var factory = new Factory(options, keys);
        service = new(factory, new(factory, new PermissionService(identity, null!, users)), renderer);
    }

    [Theory][InlineData(EnvironmentalExportFormat.PDF)][InlineData(EnvironmentalExportFormat.CSV)]
    public async Task CurrentReadAndPrintRequiredWithForgedClaimsRejected(EnvironmentalExportFormat format)
    {
        var forged = new ClaimsPrincipal(new ClaimsIdentity(readPrincipal.Claims.Append(new Claim(ClaimTypes.Role, "Administrador")), "QA"));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ExportAsync(forged, "lote-junio", format));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ExportAsync(new(), "lote-junio", format));
        await Change(async db => (await db.RolePermissions.SingleAsync(p => p.RoleId == role)).CanRead = false);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ExportAsync(principal, "lote-junio", format));
        Assert.Equal(0, renderer.Calls);
    }
    [Theory][InlineData(EnvironmentalExportFormat.PDF)][InlineData(EnvironmentalExportFormat.CSV)]
    public async Task PermissionRevokedDuringRenderingDoesNotDeliver(EnvironmentalExportFormat format)
    {
        renderer.Before = () => Change(async db => (await db.RolePermissions.SingleAsync(p => p.RoleId == role)).CanPrint = false).GetAwaiter().GetResult();
        await Assert.ThrowsAsync<DocumentWorkflowException>(() => service.ExportAsync(principal, "lote-junio", format)); Assert.Equal(0, Count());
    }
    [Theory][InlineData(EnvironmentalExportFormat.PDF)][InlineData(EnvironmentalExportFormat.CSV)]
    public async Task AuditFailureDoesNotDeliverOrChangeReadings(EnvironmentalExportFormat format)
    {
        var before = SourceHash(); keys.Fail = true;
        await Assert.ThrowsAnyAsync<Exception>(() => service.ExportAsync(principal, "lote-junio", format));
        keys.Fail = false; Assert.Equal(before, SourceHash()); Assert.Equal(0, Count());
    }
    [Theory][InlineData(EnvironmentalExportFormat.PDF)][InlineData(EnvironmentalExportFormat.CSV)]
    public async Task InactiveAndLockedAccountsCannotExport(EnvironmentalExportFormat format)
    {
        await Change(async db => (await db.Users.SingleAsync(u => u.Id == actor)).IsActive = false);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ExportAsync(principal, "lote-junio", format));
        await Change(async db => { var u = await db.Users.SingleAsync(u => u.Id == actor); u.IsActive = true; u.LockoutEnabled = true; u.LockoutEnd = DateTimeOffset.UtcNow.AddHours(1); });
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ExportAsync(principal, "lote-junio", format));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.RequirePageAsync(principal));
        Assert.Equal(0, Count());
    }
    [Fact]
    public async Task PageReadAndImportPermissionsAreSeparate()
    {
        Assert.True((await service.RequirePageAsync(readPrincipal)).Permissions.CanRead);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.RequirePageAsync(readPrincipal, true));
        Assert.True((await service.RequirePageAsync(principal, true)).Permissions.CanCreate);
    }
    [Theory][InlineData(EnvironmentalExportFormat.PDF)][InlineData(EnvironmentalExportFormat.CSV)]
    public async Task LockDuringRenderingPreventsDelivery(EnvironmentalExportFormat format)
    {
        renderer.Before = () => Change(async db => { var u = await db.Users.SingleAsync(u => u.Id == actor); u.LockoutEnabled = true; u.LockoutEnd = DateTimeOffset.UtcNow.AddHours(1); }).GetAwaiter().GetResult();
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ExportAsync(principal, "lote-junio", format)); Assert.Equal(0, Count());
    }
    [Theory][InlineData(EnvironmentalExportFormat.PDF)][InlineData(EnvironmentalExportFormat.CSV)]
    public async Task CompleteBatchIsReadOnlyAndAuditBindsExactOutput(EnvironmentalExportFormat format)
    {
        var before = SourceHash(); var result = await service.ExportAsync(principal, "lote-junio", format);
        Assert.Equal(before, SourceHash()); Assert.Equal(4, renderer.Last!.CentralEvents.Count);
        Assert.Equal(new DateTime(2026, 6, 29, 23, 0, 7), renderer.Last.PeriodEnd);
        Assert.DoesNotContain(renderer.Last.Readings, r => r.ImportBatchId != "lote-junio");
        Assert.All(renderer.Last.Readings, r => Assert.Null(r.RawLine));
        var text = Text(result); Assert.Contains("LABORATORIO AMBIENTAL QA - SIMULACRO", text);
        foreach (var expected in new[] { "EXCURSION_BREVE_NEVERA", "ALARMA_RECIBIDA_NEVERA", "CORREO_ENVIADO", "TELEGRAM_ENVIADO", "65 %", "Sonda no conectada", "MKT", "límites actuales", "captura", "reconstrucción" }) Assert.Contains(expected.ToLowerInvariant(), text.ToLowerInvariant());
        Assert.DoesNotContain("RAW-NO-EXPORTAR", text); Assert.DoesNotContain("PRIVADO-OTRO-LOTE", text); Assert.DoesNotContain("PasswordHash", text);
        using var db = Db(); var a = Assert.Single(db.AuditLogs);
        Assert.Equal("EXPORT_ENVIRONMENTAL_" + format, a.Action); Assert.Contains(result.SnapshotHash, a.Reason); Assert.Contains(Convert.ToHexString(SHA256.HashData(result.Bytes)), a.Reason);
        Assert.True((await AuditChainIntegrityService.VerifyAsync(db, keys)).IsValid);
        if (format == EnvironmentalExportFormat.PDF) Assert.True(Pages(result.Bytes) >= 7);
        else { Assert.Equal(new byte[] { 239, 187, 191 }, result.Bytes.Take(3)); var csv = Encoding.UTF8.GetString(result.Bytes); Assert.Contains("29/06/2026", csv); Assert.Contains("Fuera_rango_guardado", csv); Assert.Contains("-20.2", csv); Assert.Contains("Límites configurados capturados", csv); }
        if (Environment.GetEnvironmentVariable("QMS_ENV_EXPORT_QA_DIR") is { } dir) { Directory.CreateDirectory(dir); await File.WriteAllBytesAsync(Path.Combine(dir, "ambiental-mes." + format.ToString().ToLowerInvariant()), result.Bytes); }
    }
    [Theory][InlineData(EnvironmentalExportFormat.PDF)][InlineData(EnvironmentalExportFormat.CSV)]
    public async Task CapturedRangesAreFreshAndStoredFlagsNeverOverwritten(EnvironmentalExportFormat format)
    {
        await Change(db => { db.SystemSettings.Add(new() { Key = "Environmental.Refrigerator.Max", Value = "12" }); return Task.CompletedTask; });
        var before = SourceHash(); var r = await service.ExportAsync(principal, "lote-junio", format);
        Assert.Equal(12m, renderer.Ranges!.RefrigeratorMax); Assert.Equal(before, SourceHash());
        Assert.Contains("Fuera de rango guardado: Sí; evaluación actual: Dentro de límites actuales", Text(r));
        Assert.Contains("Nevera: 2 a 12 °C", Text(r));
    }
    [Fact]
    public async Task AllNcFreezerDoesNotAddAChartOrTemperatureStatistic()
    {
        var original = await service.ExportAsync(principal, "lote-junio", EnvironmentalExportFormat.PDF);
        await Change(async db => { foreach (var r in await db.EnvironmentalReadings.Where(r => r.Source == EnvironmentalSource.FREEZER).ToListAsync()) { r.SensorNotConnected = true; r.TemperatureCelsius = null; } });
        var result = await service.ExportAsync(principal, "lote-junio", EnvironmentalExportFormat.PDF);
        Assert.Equal(Pages(original.Bytes) - 1, Pages(result.Bytes));
        Assert.Equal(0, renderer.Last!.Statistics.Single(s => s.Source == EnvironmentalSource.FREEZER).Readings);
        Assert.Null(renderer.Last.Statistics.Single(s => s.Source == EnvironmentalSource.FREEZER).MeanKineticTemperature);
        if (Environment.GetEnvironmentVariable("QMS_ENV_EXPORT_QA_DIR") is { } dir) { Directory.CreateDirectory(dir); await File.WriteAllBytesAsync(Path.Combine(dir, "ambiental-nc.pdf"), result.Bytes); }
    }
    [Fact]
    public async Task IncidentsAndLongCentralEventsAreCompleteBeyondOldCaps()
    {
        await Change(db => { for (var i = 0; i < 62; i++) { db.EnvironmentalReadings.Add(new() { Id = Guid.NewGuid(), ImportBatchId = "lote-junio", Source = EnvironmentalSource.FREEZER, SensorNotConnected = true, RecordedAt = new DateTime(2026, 6, 5).AddHours(i) }); db.EnvironmentalReadings.Add(new() { Id = Guid.NewGuid(), ImportBatchId = "lote-junio", Source = EnvironmentalSource.CENTRAL, RecordedAt = new DateTime(2026, 6, 5).AddHours(i), Event = "EVENTO-EXTENSO-" + i + "\n" + new string('W', 600) + "\nFIN-EVENTO-" + i }); } return Task.CompletedTask; });
        var r = await service.ExportAsync(principal, "lote-junio", EnvironmentalExportFormat.PDF);
        Assert.Contains("FIN-EVENTO-61", Text(r)); Assert.Equal(66, renderer.Last!.CentralEvents.Count);
        Assert.Equal(65, r.Document.Sections.Single(s => s.Code == "INC").Fields.Count - 1); // 62 NC + original NC, fridge and room.
        Assert.True(Pages(r.Bytes) > 10);
    }
    [Fact]
    public async Task SnapshotRemainsUnchangedIfReadingsOrSettingsChangeDuringRendering()
    {
        renderer.Before = () => Change(async db => { var r = await db.EnvironmentalReadings.FirstAsync(r => r.Event == "CORREO_ENVIADO"); r.Event = "EDICION-POSTERIOR"; db.SystemSettings.Add(new() { Key = "Environmental.Refrigerator.Max", Value = "15" }); }).GetAwaiter().GetResult();
        var r = await service.ExportAsync(principal, "lote-junio", EnvironmentalExportFormat.PDF);
        Assert.Contains("CORREO_ENVIADO", Text(r)); Assert.DoesNotContain("EDICION-POSTERIOR", Text(r)); Assert.Equal(8m, renderer.Ranges!.RefrigeratorMax);
    }
    [Theory][InlineData("=2+2")][InlineData("  @SUM(A1)")][InlineData("+cmd")][InlineData("-cmd")][InlineData("\tformula")][InlineData("\rformula")][InlineData("\nformula")]
    public async Task CsvTextCannotBecomeASpreadsheetFormula(string payload)
    {
        await Change(db => { db.EnvironmentalReadings.Add(new() { Id = Guid.NewGuid(), ImportBatchId = "lote-junio", Source = EnvironmentalSource.CENTRAL, RecordedAt = new(2026, 6, 3), Event = payload }); return Task.CompletedTask; });
        var r = await service.ExportAsync(principal, "lote-junio", EnvironmentalExportFormat.CSV);
        Assert.Contains("\"'" + payload + "\"", Encoding.UTF8.GetString(r.Bytes));
    }
    [Theory][InlineData(null)][InlineData("")][InlineData("lote-inexistente")]
    public async Task InvalidBatchNeverRenders(string? batch)
    { await Assert.ThrowsAsync<ControlledRecordValidationException>(() => service.ExportAsync(principal, batch, EnvironmentalExportFormat.PDF)); Assert.Equal(0, renderer.Calls); }
    [Fact] public async Task InvalidFormatNeverRenders()
    { await Assert.ThrowsAsync<ControlledRecordValidationException>(() => service.ExportAsync(principal, "lote-junio", (EnvironmentalExportFormat)99)); Assert.Equal(0, renderer.Calls); }

    private static ClaimsPrincipal Principal(Guid id) => new(new ClaimsIdentity(new[] { new Claim(ClaimTypes.NameIdentifier, id.ToString()), new Claim(ClaimTypes.Name, "QA") }, "QA"));
    private static string Text(EnvironmentalExportResult r) => string.Join("\n", r.Document.Sections.SelectMany(s => s.Fields).Select(f => f.Label + "\n" + f.Value));
    private static int Pages(byte[] bytes) { using var s = new MemoryStream(bytes); using var pdf = PdfReader.Open(s, PdfDocumentOpenMode.Import); return pdf.PageCount; }
    private QmsDbContext Db() => new(options, keys);
    private int Count() { using var db = Db(); return db.AuditLogs.Count(); }
    private async Task Change(Func<QmsDbContext, Task> action) { await using var db = Db(); await action(db); await db.SaveChangesAsync(); }
    private string SourceHash() { using var db = Db(); return Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(db.EnvironmentalReadings.AsNoTracking().OrderBy(r => r.Id).ToList()))); }
    private sealed class Keys : IAuditIntegrityKeyProvider { public bool Fail; public byte[] PrimaryKey => Fail ? throw new InvalidOperationException("QA audit failure") : Enumerable.Repeat((byte)82, 32).ToArray(); public IReadOnlyList<byte[]> VerificationKeys => new[] { PrimaryKey }; }
    private sealed class Factory(DbContextOptions<QmsDbContext> options, Keys keys) : IDbContextFactory<QmsDbContext> { public QmsDbContext CreateDbContext() => new(options, keys); }
    private sealed class Renderer : IEnvironmentalExportRenderer
    {
        public Action? Before; public int Calls; public EnvironmentalMonthlyReport? Last; public EnvironmentalRanges? Ranges;
        private void Capture(EnvironmentalMonthlyReport r, EnvironmentalRanges ranges) { Calls++; Last = r; Ranges = ranges; Before?.Invoke(); }
        public byte[] Pdf(ControlledRecordReport doc, EnvironmentalMonthlyReport r, EnvironmentalRanges ranges) { Capture(r, ranges); return new EnvironmentalExportRenderer().Pdf(doc, r, ranges); }
        public byte[] Csv(ControlledRecordReport doc, EnvironmentalMonthlyReport r, EnvironmentalRanges ranges) { Capture(r, ranges); return new EnvironmentalExportRenderer().Csv(doc, r, ranges); }
    }
    public void Dispose() { users.Dispose(); identity.Dispose(); connection.Dispose(); }
}

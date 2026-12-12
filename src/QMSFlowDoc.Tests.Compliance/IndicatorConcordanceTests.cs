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

public sealed class IndicatorConcordanceTests : IDisposable
{
    private readonly SqliteConnection connection = new("Data Source=:memory:");
    private readonly DbContextOptions<QmsDbContext> options;
    private readonly QmsDbContext identity;
    private readonly UserManager<ApplicationUser> users;
    private readonly Keys keys = new(); private readonly Renderer renderer = new();
    private readonly Guid actor = Guid.NewGuid(), reader = Guid.NewGuid(), role = Guid.NewGuid();
    private readonly ClaimsPrincipal principal, readPrincipal;
    private readonly IndicatorConcordanceService service;
    public IndicatorConcordanceTests()
    {
        connection.Open(); options = new DbContextOptionsBuilder<QmsDbContext>().UseSqlite(connection).Options; identity = new(options, keys); identity.Database.EnsureCreated();
        users = new(new UserStore<ApplicationUser, ApplicationRole, QmsDbContext, Guid>(identity), Options.Create(new IdentityOptions()), new PasswordHasher<ApplicationUser>(), [], [], new UpperInvariantLookupNormalizer(), new IdentityErrorDescriber(), null!, NullLogger<UserManager<ApplicationUser>>.Instance);
        foreach (var id in new[] { actor, reader }) Assert.True(users.CreateAsync(new() { Id = id, UserName = "qa-" + id, FullName = "Emisor conciliación SIMULACRO", IsActive = true }, "Only-QA-NotReal123!").GetAwaiter().GetResult().Succeeded);
        var rr = Guid.NewGuid(); identity.Roles.AddRange(new() { Id = role, Name = "Concordancia QA", NormalizedName = "CONCORDANCIA QA" }, new() { Id = rr, Name = "Lector QA", NormalizedName = "LECTOR QA" });
        identity.UserRoles.AddRange(new() { UserId = actor, RoleId = role }, new() { UserId = reader, RoleId = rr });
        identity.RolePermissions.AddRange(new() { RoleId = role, Section = "Quality", CanRead = true, CanPrint = true }, new() { RoleId = rr, Section = "Quality", CanRead = true });
        identity.SystemSettings.Add(new() { Key = "Laboratory.OrganizationName", Value = "LABORATORIO CONCORDANCIA - SIMULACRO" });
        identity.IQCResults.Add(new() { Id = Guid.NewGuid(), EquipmentName = "PRIVADO-IQC-NO-CONSULTAR", Date = new(2026, 1, 1) });
        identity.EQAPrograms.Add(new() { Id = Guid.NewGuid(), Name = "PRIVADO-EQA-NO-CONSULTAR", InternalCode = "PRIVADO-EQA" });
        identity.QualityIndicators.Add(new() { Id = Guid.NewGuid(), Name = "PRIVADO-INDICADOR-NO-CONSULTAR", Period = "2026", ActualValue = 99 });
        identity.SaveChanges(); principal = Principal(actor); readPrincipal = Principal(reader);
        var factory = new Factory(options, keys); service = new(factory, new(factory, new PermissionService(identity, null!, users)), renderer);
    }
    [Fact] public async Task TwelveCodesAndSourceStatesAreReadOnlyAndNeverApproved()
    {
        var before = BusinessHash(); var v = await service.ReadAsync(principal);
        Assert.Equal(Enumerable.Range(1, 12).Select(i => "I-" + i.ToString("00")), v.Items.Select(i => i.Code));
        Assert.Equal(4, v.Sources.Count); Assert.Equal(new DateOnly(2026, 10, 29), v.ReviewedOn); Assert.True(v.CanPrint);
        var primary = Assert.Single(v.Sources, s => s.Code == "IND-CIT-EVAL-001"); Assert.Equal("2.1 BORRADOR", primary.Edition); Assert.Contains("pendientes", primary.State);
        foreach (var s in v.Sources) { Assert.Matches("^[0-9A-F]{64}$", s.Sha256); Assert.DoesNotContain(":\\", s.FileName); Assert.DoesNotContain('/', s.FileName); }
        Assert.Equal(before, BusinessHash()); Assert.Equal(0, AuditCount());
        Assert.Throws<NotSupportedException>(() => ((IList<IndicatorConcordanceItem>)v.Items).Clear());
        Assert.Throws<NotSupportedException>(() => ((IList<IndicatorConcordanceSource>)v.Sources).Clear());
    }
    [Fact] public async Task ReadOnlyUserReadsAssessmentButCannotPrint()
    {
        Assert.False((await service.ReadAsync(readPrincipal)).CanPrint);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ExportAsync(readPrincipal)); Assert.Equal(0, renderer.Calls);
    }
    [Fact] public async Task AnonymousAndForgedAdministratorCannotPrint()
    {
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ReadAsync(new())); await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ExportAsync(new()));
        var forged = new ClaimsPrincipal(new ClaimsIdentity(readPrincipal.Claims.Append(new Claim(ClaimTypes.Role, "Administrador")), "QA"));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ExportAsync(forged)); Assert.Equal(0, renderer.Calls);
    }
    [Fact] public async Task PrintWithoutReadCannotSeeOrExport()
    {
        await Change(async db => (await db.RolePermissions.SingleAsync(p => p.RoleId == role)).CanRead = false);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ReadAsync(principal)); await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ExportAsync(principal)); Assert.Equal(0, renderer.Calls);
    }
    [Theory][InlineData(true)][InlineData(false)] public async Task RevokedPermissionDuringRenderBlocksDelivery(bool print)
    {
        renderer.Before = () => Change(async db => { var p = await db.RolePermissions.SingleAsync(p => p.RoleId == role); if (print) p.CanPrint = false; else p.CanRead = false; }).GetAwaiter().GetResult();
        await Assert.ThrowsAsync<DocumentWorkflowException>(() => service.ExportAsync(principal)); Assert.Equal(0, AuditCount());
    }
    [Fact] public async Task InactiveOrBlockedAccountCannotReadOrPrint()
    {
        await Change(async db => (await db.Users.SingleAsync(u => u.Id == actor)).IsActive = false);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ReadAsync(principal)); await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ExportAsync(principal));
        await Change(async db => { var u = await db.Users.SingleAsync(u => u.Id == actor); u.IsActive = true; u.LockoutEnabled = true; u.LockoutEnd = DateTimeOffset.UtcNow.AddHours(1); });
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ReadAsync(principal)); await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ExportAsync(principal)); Assert.Equal(0, AuditCount());
    }
    [Fact] public async Task LockDuringRenderingPreventsDelivery()
    {
        renderer.Before = () => Change(async db => { var u = await db.Users.SingleAsync(u => u.Id == actor); u.LockoutEnabled = true; u.LockoutEnd = DateTimeOffset.UtcNow.AddHours(1); }).GetAwaiter().GetResult();
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ExportAsync(principal)); Assert.Equal(0, AuditCount());
    }
    [Fact] public async Task AuditFailurePreventsDeliveryWithoutBusinessWrites()
    {
        var before = BusinessHash(); keys.Fail = true; await Assert.ThrowsAnyAsync<Exception>(() => service.ExportAsync(principal)); keys.Fail = false;
        Assert.Equal(before, BusinessHash()); Assert.Equal(0, AuditCount());
    }
    [Fact] public async Task PdfContainsCompleteAssessmentAndAuditsExactBytes()
    {
        var before = BusinessHash(); var r = await service.ExportAsync(principal); Assert.Equal(before, BusinessHash());
        var text = Text(r);
        foreach (var row in IndicatorConcordanceCatalog.Items) { Assert.Contains(row.Code + " · " + row.Name, text); Assert.Contains(row.MissingData, text); Assert.Contains(row.NextStep, text); }
        Assert.Contains("no es I-04", text); Assert.Contains("No obtener I-05 como 100 menos", text); Assert.Contains("no calculado como indicador formal", text); Assert.Contains("BORRADOR", text); Assert.Contains("no se verifica ahora", text);
        foreach (var source in IndicatorConcordanceCatalog.Sources) Assert.Contains(source.Sha256, text);
        foreach (var forbidden in new[] { "PRIVADO-IQC-NO-CONSULTAR", "PRIVADO-EQA-NO-CONSULTAR", "PRIVADO-INDICADOR-NO-CONSULTAR", "PasswordHash", "G:\\", "C:\\" }) Assert.DoesNotContain(forbidden, text);
        using var db = Db(); var a = Assert.Single(db.AuditLogs); Assert.Equal("EXPORT_INDICATOR_CONCORDANCE_PDF", a.Action); Assert.Contains(r.SnapshotHash, a.Reason); Assert.Contains(Convert.ToHexString(SHA256.HashData(r.Bytes)), a.Reason); Assert.True((await AuditChainIntegrityService.VerifyAsync(db, keys)).IsValid);
        using var stream = new MemoryStream(r.Bytes); using var pdf = PdfReader.Open(stream, PdfDocumentOpenMode.Import); Assert.True(pdf.PageCount >= 4);
        if (Environment.GetEnvironmentVariable("QMS_CONCORDANCE_QA_DIR") is { } dir) { Directory.CreateDirectory(dir); await File.WriteAllBytesAsync(Path.Combine(dir, "concordancia.pdf"), r.Bytes); }
    }
    [Fact] public void CriticalDenominatorGapsAreExplicitAndNoClinicalSubstitutionIsProposed()
    {
        var rows = IndicatorConcordanceCatalog.Items.ToDictionary(r => r.Code);
        Assert.Contains("Sesiones programadas", rows["I-04"].MissingData); Assert.Contains("fallo", rows["I-04"].NextStep);
        Assert.Contains("Dos componentes", rows["I-05"].MissingData); Assert.Contains("cobertura de métodos", rows["I-05"].NextStep);
        Assert.Contains("objetivo original", rows["I-08"].MissingData);
        Assert.Contains("actividades críticas", rows["I-09"].MissingData); Assert.Contains("solapamientos", rows["I-10"].MissingData);
        Assert.Contains("RTO/RPO", rows["I-11"].MissingData); Assert.Contains("no convertir", rows["I-12"].NextStep);
    }
    private static ClaimsPrincipal Principal(Guid id) => new(new ClaimsIdentity(new[] { new Claim(ClaimTypes.NameIdentifier, id.ToString()), new Claim(ClaimTypes.Name, "QA") }, "QA"));
    private static string Text(IndicatorConcordancePdf r) => string.Join("\n", r.Report.Sections.SelectMany(s => s.Fields).Select(f => f.Label + "\n" + f.Value));
    private QmsDbContext Db() => new(options, keys); private int AuditCount() { using var db = Db(); return db.AuditLogs.Count(); }
    private async Task Change(Func<QmsDbContext, Task> f) { await using var db = Db(); await f(db); await db.SaveChangesAsync(); }
    private string BusinessHash()
    {
        using var cmd = connection.CreateCommand(); cmd.CommandText = "SELECT name FROM sqlite_master WHERE type='table' AND name NOT LIKE 'sqlite_%' AND name NOT IN ('AuditLogs','AuditChainLinks') ORDER BY name";
        var names = new List<string>(); using (var r = cmd.ExecuteReader()) while (r.Read()) names.Add(r.GetString(0)); var b = new StringBuilder();
        foreach (var n in names) { cmd.CommandText = "SELECT * FROM \"" + n.Replace("\"", "\"\"") + "\""; var rows = new List<string>(); using var r = cmd.ExecuteReader(); while (r.Read()) { var v = new object[r.FieldCount]; r.GetValues(v); rows.Add(JsonSerializer.Serialize(v)); } b.Append(n).AppendJoin("\n", rows.OrderBy(x => x, StringComparer.Ordinal)); }
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(b.ToString())));
    }
    private sealed class Keys : IAuditIntegrityKeyProvider { public bool Fail; public byte[] PrimaryKey => Fail ? throw new InvalidOperationException("QA audit failure") : Enumerable.Repeat((byte)89, 32).ToArray(); public IReadOnlyList<byte[]> VerificationKeys => new[] { PrimaryKey }; }
    private sealed class Factory(DbContextOptions<QmsDbContext> options, Keys keys) : IDbContextFactory<QmsDbContext> { public QmsDbContext CreateDbContext() => new(options, keys); }
    private sealed class Renderer : IIndicatorConcordanceRenderer { public Action? Before; public byte[] Render(ControlledRecordReport r) { Calls++; Before?.Invoke(); return new ControlledRecordPdfService().Create(r); } public int Calls; }
    public void Dispose() { users.Dispose(); identity.Dispose(); connection.Dispose(); }
}

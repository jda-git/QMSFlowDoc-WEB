using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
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

public sealed class OperationalMetricsTests : IDisposable
{
    private readonly SqliteConnection connection = new("Data Source=:memory:");
    private readonly DbContextOptions<QmsDbContext> options;
    private readonly QmsDbContext identity;
    private readonly UserManager<ApplicationUser> users;
    private readonly Keys keys = new(); private readonly Renderer renderer = new();
    private readonly Guid actor = Guid.NewGuid(), reader = Guid.NewGuid(), role = Guid.NewGuid(), program = Guid.NewGuid(), hiddenProgram = Guid.NewGuid(), historicalProgram = Guid.NewGuid();
    private readonly ClaimsPrincipal principal, readPrincipal;
    private readonly OperationalMetricsService service;
    private readonly OperationalMetricsQuery both = new(2026, true, true);
    public OperationalMetricsTests()
    {
        connection.Open(); options = new DbContextOptionsBuilder<QmsDbContext>().UseSqlite(connection).Options; identity = new(options, keys); identity.Database.EnsureCreated();
        users = new(new UserStore<ApplicationUser, ApplicationRole, QmsDbContext, Guid>(identity), Options.Create(new IdentityOptions()), new PasswordHasher<ApplicationUser>(), [], [], new UpperInvariantLookupNormalizer(), new IdentityErrorDescriber(), null!, NullLogger<UserManager<ApplicationUser>>.Instance);
        foreach (var id in new[] { actor, reader }) Assert.True(users.CreateAsync(new() { Id = id, UserName = "qa-" + id, FullName = "Emisor resumen operativo SIMULACRO", IsActive = true }, "Only-QA-NotReal123!").GetAwaiter().GetResult().Succeeded);
        var rr = Guid.NewGuid();
        identity.Roles.AddRange(new() { Id = role, Name = "Metrics QA", NormalizedName = "METRICS QA" }, new() { Id = rr, Name = "Lector QA", NormalizedName = "LECTOR QA" });
        identity.UserRoles.AddRange(new() { UserId = actor, RoleId = role }, new() { UserId = reader, RoleId = rr });
        identity.RolePermissions.AddRange(new() { RoleId = role, Section = "Quality", CanRead = true, CanPrint = true }, new() { RoleId = role, Section = "EQA", CanRead = true, CanPrint = true }, new() { RoleId = rr, Section = "Quality", CanRead = true });
        identity.SystemSettings.Add(new() { Key = "Laboratory.OrganizationName", Value = "LABORATORIO RESUMEN - SIMULACRO" });
        void I(DateTime date, IQCStatus status, double sd = 1, double value = 5) => identity.IQCResults.Add(new() { Id = Guid.NewGuid(), Date = date, EquipmentName = "CANTO-QA", AnalyteName = "CD4-QA", Level = "Nivel QA", Status = status, Value = value, Mean = 5, SD = sd, Comments = "COMENTARIO-IQC-NO-INCLUIR" });
        I(new(2026, 1, 1), IQCStatus.OK); I(new(2026, 6, 1), IQCStatus.WARNING, 0); I(new(2026, 12, 31, 23, 59, 59), IQCStatus.REJECTED); I(new(2026, 7, 1), (IQCStatus)99, value: double.PositiveInfinity);
        I(new(2025, 12, 31, 23, 59, 59), IQCStatus.OK); I(new(2027, 1, 1), IQCStatus.REJECTED); I(DateTime.MinValue, IQCStatus.REJECTED);
        identity.EQAPrograms.AddRange(new() { Id = program, Name = "PROGRAMA QA", InternalCode = "EQA-QA", Status = EQAStatus.ACTIVE }, new() { Id = hiddenProgram, Name = "PROGRAMA OCULTO", InternalCode = "PAPELERA-NO-INCLUIR", IsDeleted = true }, new() { Id = historicalProgram, Name = "PROGRAMA HISTORICO", InternalCode = "HISTORICO-QA", Status = EQAStatus.HISTORICAL });
        identity.EQAEnrollments.Add(new() { Id = Guid.NewGuid(), ProgramId = program, Year = 2026, ExternalUser = "CREDENCIAL-NO-INCLUIR" });
        var number = 0;
        void R(EQARoundStatus status, EQAPerformance outcome, DateTime? evaluation, bool action = false, int year = 2026, Guid? parent = null, bool deleted = false) => identity.EQARounds.Add(new() { Id = Guid.NewGuid(), ProgramId = parent ?? program, Year = year, RoundNumber = ++number, Status = status, GlobalOutcome = outcome, InternalEvaluationDate = evaluation, RequiresAction = action, IsDeleted = deleted, RealReceiptDate = new(2027, 1, 1), Notes = "NOTA-EQA-NO-INCLUIR", InternalNotes = "NOTA-INTERNA-NO-INCLUIR", ReportFilePath = "RUTA-NO-INCLUIR" });
        R(EQARoundStatus.CLOSED, EQAPerformance.SATISFACTORY, new(2025, 12, 1)); R(EQARoundStatus.EVALUATED, EQAPerformance.UNSATISFACTORY, new(2026, 4, 1)); R(EQARoundStatus.CLOSED_WITH_ACTIONS, EQAPerformance.ACCEPTABLE_WITH_OBSERVATIONS, new(2026, 5, 1), true);
        R(EQARoundStatus.CANCELLED, EQAPerformance.UNSATISFACTORY, new(2026, 6, 1), true); R(EQARoundStatus.REPORT_RECEIVED, EQAPerformance.UNSATISFACTORY, new(2026, 6, 1)); R(EQARoundStatus.EVALUATED, EQAPerformance.NOT_EVALUABLE, new(2026, 6, 1)); R(EQARoundStatus.EVALUATED, EQAPerformance.SATISFACTORY, null); R((EQARoundStatus)99, (EQAPerformance)99, new(2026, 6, 1));
        R(EQARoundStatus.CLOSED, EQAPerformance.ACCEPTABLE, new(2026, 7, 1), parent: historicalProgram);
        R(EQARoundStatus.EVALUATED, EQAPerformance.UNSATISFACTORY, new(2026, 6, 1), year: 2025); R(EQARoundStatus.EVALUATED, EQAPerformance.UNSATISFACTORY, new(2026, 6, 1), deleted: true); R(EQARoundStatus.EVALUATED, EQAPerformance.UNSATISFACTORY, new(2026, 6, 1), parent: hiddenProgram);
        identity.SaveChanges(); principal = Principal(actor); readPrincipal = Principal(reader);
        var factory = new Factory(options, keys); service = new(factory, new(factory, new PermissionService(identity, null!, users)), renderer);
    }
    [Fact] public async Task ArithmeticHasExplicitCorrectDenominatorsAndNoTargetInference()
    {
        var before = BusinessHash(); var s = await service.ReadAsync(principal, both);
        Assert.Equal(before, BusinessHash()); Assert.Equal(0, AuditCount()); Assert.Equal(0, identity.QualityIndicators.Count());
        Check(s, "IQC_ROWS", 4); Check(s, "IQC_OK", 1); Check(s, "IQC_WARNING", 1); Check(s, "IQC_REJECTED", 1); Check(s, "IQC_UNKNOWN", 1); Check(s, "IQC_NONFINITE", 1); Check(s, "IQC_TARGET_INVALID", 1);
        Check(s, "IQC_REJECTED_SHARE", 1, 4, 25m); Assert.Equal(1, s.UndatedIqc);
        Check(s, "EQA_ROUNDS", 9); Check(s, "EQA_CANCELLED", 1); Check(s, "EQA_EVALUATED", 4); Check(s, "EQA_NOT_COMPUTABLE", 4); Check(s, "EQA_NOT_EVALUABLE", 1); Check(s, "EQA_REQUIRES_ACTION", 1); Check(s, "EQA_UNKNOWN", 1); Check(s, "EQA_UNSATISFACTORY_SHARE", 1, 4, 25m);
        Assert.Equal(4, s.Iqc.Count); Assert.Equal(9, s.Eqa.Count); Assert.True(s.CanPrint);
    }
    [Fact] public async Task EqaYearIsCohortFieldNotReceiptOrEvaluationYear()
    {
        var s = await service.ReadAsync(principal, new(2026, false, true)); Assert.All(s.Eqa, r => Assert.Equal(2026, r.Year));
        Assert.Contains(s.Eqa, r => r.EvaluationDate?.Year == 2025); Assert.All(s.Eqa, r => Assert.Equal(2027, r.ReceiptDate!.Value.Year));
        Assert.Contains(s.Eqa, r => r.ProgramId == historicalProgram); Assert.DoesNotContain(s.Eqa, r => r.ProgramId == hiddenProgram);
        Assert.Empty(s.Iqc); Assert.Equal(0, s.UndatedIqc); Assert.DoesNotContain(s.Metrics, m => m.Code.StartsWith("IQC_"));
    }
    [Fact] public async Task EmptyYearIsNotReportedAsZeroPercentSuccess()
    {
        var s = await service.ReadAsync(principal, new(2024, true, true));
        foreach (var r in s.Metrics.Where(m => m.Denominator.HasValue)) { Assert.Equal(0, r.Denominator); Assert.Null(r.Percent); Assert.Equal("No calculable: denominador cero", OperationalMetricsService.Percent(r.Percent, r.Denominator)); }
        Assert.Empty(s.Iqc); Assert.Empty(s.Eqa); Assert.Equal(1, s.UndatedIqc);
    }
    [Fact] public void PercentIsRoundedWithoutInventingAComparisonTarget()
    {
        var rows = Enumerable.Range(0, 3).Select(i => new OperationalIqcRow(Guid.NewGuid(), new(2026, 1, 1), "QA", "QA", "QA", i == 0 ? IQCStatus.REJECTED : IQCStatus.OK, true, true)).ToList();
        var m = Assert.Single(OperationalMetricsService.Calculate(new(2026), rows, Array.Empty<OperationalEqaRow>()), m => m.Code == "IQC_REJECTED_SHARE");
        Assert.Equal(1, m.Numerator); Assert.Equal(3, m.Denominator); Assert.Equal(33.33m, m.Percent);
    }
    [Fact] public async Task DateMinDoesNotBecomeARealYearOneObservation()
    { var s = await service.ReadAsync(principal, new(1)); Assert.Empty(s.Iqc); Assert.Equal(1, s.UndatedIqc); }
    [Fact] public async Task ZeroStandardDeviationAndUnknownStatusAreNotReclassified()
    {
        var s = await service.ReadAsync(principal, new(2026));
        Assert.Equal(IQCStatus.WARNING, s.Iqc.Single(r => !r.UsableTarget).Status); Assert.Equal((IQCStatus)99, s.Iqc.Single(r => !r.FiniteValue).Status);
        Assert.Empty(s.Eqa); Assert.DoesNotContain(s.Metrics, m => m.Code.StartsWith("EQA_"));
    }
    [Fact] public async Task ReadOnlyUserCannotExportOrReadEqaAndForgedAdminIsIgnored()
    {
        Assert.False((await service.GetOptionsAsync(readPrincipal)).CanReadEqa); Assert.False((await service.ReadAsync(readPrincipal, new(2026))).CanPrint);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ReadAsync(readPrincipal, both));
        var forged = new ClaimsPrincipal(new ClaimsIdentity(readPrincipal.Claims.Append(new Claim(ClaimTypes.Role, "Administrador")), "QA"));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ExportAsync(forged, new(2026)));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ReadAsync(forged, both)); Assert.Equal(0, renderer.Calls);
    }
    [Theory][InlineData("Quality")][InlineData("EQA")]
    public async Task BothModulesNeedPrintBeforeAnyRendering(string section)
    {
        await Change(async db => (await db.RolePermissions.SingleAsync(p => p.RoleId == role && p.Section == section)).CanPrint = false);
        Assert.False((await service.ReadAsync(principal, both)).CanPrint);
        if (section == "Quality") await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ExportAsync(principal, both));
        else await Assert.ThrowsAsync<DocumentWorkflowException>(() => service.ExportAsync(principal, both));
        Assert.Equal(0, renderer.Calls);
    }
    [Theory][InlineData("Quality")][InlineData("EQA")]
    public async Task BothModulesNeedCurrentRead(string section)
    {
        await Change(async db => (await db.RolePermissions.SingleAsync(p => p.RoleId == role && p.Section == section)).CanRead = false);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ReadAsync(principal, both));
        await Assert.ThrowsAnyAsync<Exception>(() => service.ExportAsync(principal, both)); Assert.Equal(0, renderer.Calls);
    }
    [Fact] public async Task IqcOnlyWorksWithoutAnyEqaPermission()
    {
        await Change(async db => (await db.RolePermissions.SingleAsync(p => p.RoleId == role && p.Section == "EQA")).CanRead = false);
        var r = await service.ExportAsync(principal, new(2026)); Assert.Empty(r.Snapshot.Eqa); Assert.DoesNotContain("HISTORICO-QA", Text(r));
        Assert.DoesNotContain(r.Snapshot.Metrics, m => m.Code.StartsWith("EQA_"));
    }
    [Theory][InlineData("Quality")][InlineData("EQA")]
    public async Task PrintRevokedDuringRenderBlocksDelivery(string section)
    {
        renderer.Before = () => Change(async db => (await db.RolePermissions.SingleAsync(p => p.RoleId == role && p.Section == section)).CanPrint = false).GetAwaiter().GetResult();
        await Assert.ThrowsAsync<DocumentWorkflowException>(() => service.ExportAsync(principal, both)); Assert.Equal(0, AuditCount());
    }
    [Theory][InlineData("Quality")][InlineData("EQA")]
    public async Task ReadRevokedDuringRenderBlocksDelivery(string section)
    {
        renderer.Before = () => Change(async db => (await db.RolePermissions.SingleAsync(p => p.RoleId == role && p.Section == section)).CanRead = false).GetAwaiter().GetResult();
        await Assert.ThrowsAsync<DocumentWorkflowException>(() => service.ExportAsync(principal, both)); Assert.Equal(0, AuditCount());
    }
    [Fact] public async Task InactiveLockedAndLockDuringRenderBlockDelivery()
    {
        await Change(async db => (await db.Users.SingleAsync(u => u.Id == actor)).IsActive = false);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.GetOptionsAsync(principal)); await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ExportAsync(principal, both));
        await Change(async db => { var u = await db.Users.SingleAsync(u => u.Id == actor); u.IsActive = true; u.LockoutEnabled = true; u.LockoutEnd = DateTimeOffset.UtcNow.AddHours(1); });
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ReadAsync(principal, both));
        await Change(async db => (await db.Users.SingleAsync(u => u.Id == actor)).LockoutEnd = null);
        renderer.Before = () => Change(async db => (await db.Users.SingleAsync(u => u.Id == actor)).LockoutEnd = DateTimeOffset.UtcNow.AddHours(1)).GetAwaiter().GetResult();
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ExportAsync(principal, both)); Assert.Equal(0, AuditCount());
    }
    [Fact] public async Task AnonymityOrInvalidScopesNeverRender()
    {
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ReadAsync(new(), both));
        foreach (var q in new[] { new OperationalMetricsQuery(0), new(10000), new(2026, false, false) }) await Assert.ThrowsAsync<ControlledRecordValidationException>(() => service.ExportAsync(principal, q));
        Assert.Equal(0, renderer.Calls);
    }
    [Fact] public async Task AuditFailureDoesNotDeliverOrChangeAnyBusinessRow()
    {
        var before = BusinessHash(); keys.Fail = true; await Assert.ThrowsAnyAsync<Exception>(() => service.ExportAsync(principal, both)); keys.Fail = false;
        Assert.Equal(before, BusinessHash()); Assert.Equal(0, AuditCount());
    }
    [Theory][InlineData(true, true)][InlineData(true, false)][InlineData(false, true)]
    public async Task PdfBindsExactSnapshotAndBytesWithoutWritingIndicators(bool iqc, bool eqa)
    {
        var before = BusinessHash(); var r = await service.ExportAsync(principal, new(2026, iqc, eqa)); Assert.Equal(before, BusinessHash());
        using var stream = new MemoryStream(r.Bytes); using var pdf = PdfReader.Open(stream, PdfDocumentOpenMode.Import); Assert.True(pdf.PageCount >= 3);
        using var db = Db(); var a = Assert.Single(db.AuditLogs); Assert.Equal("EXPORT_OPERATIONAL_METRICS_PDF", a.Action); Assert.Equal(r.Snapshot.CaptureId, a.EntityId); Assert.Contains(r.Snapshot.Hash, a.Reason); Assert.Contains(Convert.ToHexString(SHA256.HashData(r.Bytes)), a.Reason); Assert.True((await AuditChainIntegrityService.VerifyAsync(db, keys)).IsValid); Assert.Empty(db.QualityIndicators);
        var t = Text(r); Assert.Contains(IndicatorConcordanceCatalog.OperationalWarning, t); foreach (var secret in new[] { "COMENTARIO-IQC-NO-INCLUIR", "CREDENCIAL-NO-INCLUIR", "PAPELERA-NO-INCLUIR", "NOTA-EQA-NO-INCLUIR", "NOTA-INTERNA-NO-INCLUIR", "RUTA-NO-INCLUIR", "PasswordHash" }) Assert.DoesNotContain(secret, t);
        if (Environment.GetEnvironmentVariable("QMS_METRICS_QA_DIR") is { } dir) { Directory.CreateDirectory(dir); await File.WriteAllBytesAsync(Path.Combine(dir, $"resumen-{(iqc ? "iqc" : "")}{(eqa ? "eqa" : "")}.pdf"), r.Bytes); }
    }
    [Fact] public async Task SourcesChangedDuringRenderingDoNotChangeCapturedCounts()
    {
        renderer.Before = () => Change(async db => { foreach (var r in await db.IQCResults.Where(r => r.Status == IQCStatus.REJECTED).ToListAsync()) r.Status = IQCStatus.OK; }).GetAwaiter().GetResult();
        var r = await service.ExportAsync(principal, both); Check(r.Snapshot, "IQC_REJECTED_SHARE", 1, 4, 25m);
    }
    [Fact] public async Task MoreThanFiveHundredRowsAreNotTruncated()
    {
        await Change(db => { for (var i = 0; i < 501; i++) db.IQCResults.Add(new() { Id = Guid.NewGuid(), Date = new(2026, 2, 1), Status = IQCStatus.OK, EquipmentName = "FILA-QA-" + i, SD = 1 }); return Task.CompletedTask; });
        var r = await service.ExportAsync(principal, new(2026)); Check(r.Snapshot, "IQC_ROWS", 505); Assert.Contains("FILA-QA-500", Text(r)); Assert.Equal(506, r.Document.Sections.Single(s => s.Code == "FUENTE-IQC").Fields.Count);
    }
    [Theory][InlineData(EQARoundStatus.EVALUATED, EQAPerformance.SATISFACTORY, true)][InlineData(EQARoundStatus.CLOSED, EQAPerformance.ACCEPTABLE, true)][InlineData(EQARoundStatus.CLOSED_WITH_ACTIONS, EQAPerformance.UNSATISFACTORY, true)][InlineData(EQARoundStatus.CANCELLED, EQAPerformance.UNSATISFACTORY, false)][InlineData(EQARoundStatus.REPORT_RECEIVED, EQAPerformance.SATISFACTORY, false)][InlineData(EQARoundStatus.EVALUATED, EQAPerformance.NOT_EVALUABLE, false)][InlineData(EQARoundStatus.CLOSED, EQAPerformance.PENDING_REVIEW, false)]
    public void EqaDenominatorUsesAllConditions(EQARoundStatus status, EQAPerformance outcome, bool expected)
    {
        var row = new OperationalEqaRow(Guid.NewGuid(), program, "QA", 2026, status, outcome, new(2026, 1, 1), null, false);
        Assert.Equal(expected, OperationalMetricsService.Evaluated(row)); Assert.False(OperationalMetricsService.Evaluated(row with { EvaluationDate = null })); Assert.False(OperationalMetricsService.Evaluated(row with { EvaluationDate = DateTime.MinValue }));
    }
    private static void Check(OperationalMetricsSnapshot s, string code, int n, int? d = null, decimal? percent = null) { var m = Assert.Single(s.Metrics, m => m.Code == code); Assert.Equal(n, m.Numerator); Assert.Equal(d, m.Denominator); Assert.Equal(percent, m.Percent); }
    private static ClaimsPrincipal Principal(Guid id) => new(new ClaimsIdentity(new[] { new Claim(ClaimTypes.NameIdentifier, id.ToString()), new Claim(ClaimTypes.Name, "QA") }, "QA"));
    private static string Text(OperationalMetricsPdf r) => string.Join("\n", r.Document.Sections.SelectMany(s => s.Fields).Select(f => f.Label + "\n" + f.Value));
    private QmsDbContext Db() => new(options, keys); private int AuditCount() { using var db = Db(); return db.AuditLogs.Count(); }
    private async Task Change(Func<QmsDbContext, Task> f) { await using var db = Db(); await f(db); await db.SaveChangesAsync(); }
    private string BusinessHash()
    {
        using var cmd = connection.CreateCommand(); cmd.CommandText = "SELECT name FROM sqlite_master WHERE type='table' AND name NOT LIKE 'sqlite_%' AND name NOT IN ('AuditLogs','AuditChainLinks') ORDER BY name";
        var names = new List<string>(); using (var r = cmd.ExecuteReader()) while (r.Read()) names.Add(r.GetString(0)); var b = new StringBuilder();
        foreach (var n in names) { cmd.CommandText = "SELECT * FROM \"" + n.Replace("\"", "\"\"") + "\""; var rows = new List<string>(); using var r = cmd.ExecuteReader(); while (r.Read()) { var v = new object[r.FieldCount]; r.GetValues(v); rows.Add(JsonSerializer.Serialize(v, new JsonSerializerOptions { NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals })); } b.Append(n).AppendJoin("\n", rows.OrderBy(x => x, StringComparer.Ordinal)); }
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(b.ToString())));
    }
    private sealed class Keys : IAuditIntegrityKeyProvider { public bool Fail; public byte[] PrimaryKey => Fail ? throw new InvalidOperationException("QA audit failure") : Enumerable.Repeat((byte)87, 32).ToArray(); public IReadOnlyList<byte[]> VerificationKeys => new[] { PrimaryKey }; }
    private sealed class Factory(DbContextOptions<QmsDbContext> options, Keys keys) : IDbContextFactory<QmsDbContext> { public QmsDbContext CreateDbContext() => new(options, keys); }
    private sealed class Renderer : IOperationalMetricsRenderer { public Action? Before; public int Calls; public byte[] Render(ControlledRecordReport r) { Calls++; Before?.Invoke(); return new ControlledRecordPdfService().Create(r); } }
    public void Dispose() { users.Dispose(); identity.Dispose(); connection.Dispose(); }
}

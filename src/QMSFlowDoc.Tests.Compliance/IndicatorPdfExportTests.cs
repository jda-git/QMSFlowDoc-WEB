using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using PdfSharp.Pdf.IO;
using QMSFlowDoc.Application.Services.Documents;
using QMSFlowDoc.Domain.Entities;
using QMSFlowDoc.Domain.Identity;
using QMSFlowDoc.Infrastructure.Auditing;
using QMSFlowDoc.Infrastructure.Persistence;
using QMSFlowDoc.Infrastructure.Services.Identity;
using QMSFlowDoc.Web.Controllers;
using QMSFlowDoc.Web.Services;

namespace QMSFlowDoc.Tests.Compliance;

public sealed class IndicatorPdfExportTests : IDisposable
{
    private readonly SqliteConnection connection = new("Data Source=:memory:");
    private readonly DbContextOptions<QmsDbContext> options;
    private readonly QmsDbContext identity;
    private readonly UserManager<ApplicationUser> users;
    private readonly Keys keys = new(); private readonly Renderer renderer = new();
    private readonly Guid actor = Guid.NewGuid(), reader = Guid.NewGuid(), role = Guid.NewGuid(), indicator = Guid.NewGuid(), other = Guid.NewGuid(), document = Guid.NewGuid();
    private readonly ClaimsPrincipal principal, readPrincipal;
    private readonly IndicatorPdfExportService service;
    private readonly ControlledRecordAccessService access;
    public IndicatorPdfExportTests()
    {
        connection.Open(); options = new DbContextOptionsBuilder<QmsDbContext>().UseSqlite(connection).Options; identity = new(options, keys); identity.Database.EnsureCreated();
        users = new(new UserStore<ApplicationUser, ApplicationRole, QmsDbContext, Guid>(identity), Options.Create(new IdentityOptions()), new PasswordHasher<ApplicationUser>(), [], [], new UpperInvariantLookupNormalizer(), new IdentityErrorDescriber(), null!, NullLogger<UserManager<ApplicationUser>>.Instance);
        foreach (var id in new[] { actor, reader }) Assert.True(users.CreateAsync(new() { Id = id, UserName = "qa-" + id, FullName = "Emisor SIMULACRO", IsActive = true }, "Only-QA-NotReal123!").GetAwaiter().GetResult().Succeeded);
        var rr = Guid.NewGuid(); identity.Roles.AddRange(new() { Id = role, Name = "Calidad QA", NormalizedName = "CALIDAD QA" }, new() { Id = rr, Name = "Lector QA", NormalizedName = "LECTOR QA" });
        identity.UserRoles.AddRange(new() { UserId = actor, RoleId = role }, new() { UserId = reader, RoleId = rr });
        identity.RolePermissions.AddRange(new() { RoleId = role, Section = "Quality", CanRead = true, CanPrint = true }, new() { RoleId = rr, Section = "Quality", CanRead = true });
        identity.SystemSettings.Add(new() { Key = "Laboratory.OrganizationName", Value = "LABORATORIO QA - SIMULACRO" });
        identity.Documents.Add(new() { Id = document, DocCode = "REG-QA-IND-01", Title = "DOCUMENTO-REFERENCIADO-QA", Status = DocumentStatus.OBSOLETE, IsDeleted = true });
        identity.QualityIndicators.AddRange(
            new() { Id = indicator, Name = "Citometría SIMULACRO", Area = "Hematología QA", Period = "2026-T3", TargetValue = 10.123456m, TargetRule = "Minimo", ActualValue = 11.987654321m, Unit = "%", Trend = "Mejora", MeetsTarget = true, Analysis = "ANALISIS-QA", ActionPlan = "PLAN-QA", Responsible = "RESPONSABLE-DECLARADO-QA", DueDate = new(2026, 10, 2), EffectivenessReview = "EFICACIA-QA", EffectivenessReviewDate = new(2026, 10, 3), EvidenceDocumentId = document, ApprovedByName = "APROBADOR-DECLARADO-QA", ApprovedAt = new(2026, 10, 4), ApprovalNotes = "NOTAS-APROBACION-QA", CreatedAt = new(2026, 10, 1) },
            new() { Id = other, Name = "OTRO-INDICADOR-QA", Area = "Otro proceso", Period = "2026-T2", TargetRule = "Maximo", TargetValue = 5, ActualValue = 12, MeetsTarget = false, Unit = "días", ActionPlan = "OTRO-PLAN-QA", CreatedAt = new(2026, 9, 1) },
            new() { Id = Guid.NewGuid(), Name = "REGLA-DESCONOCIDA-QA", Period = "2026-T2", TargetRule = "Rango", MeetsTarget = true, CreatedAt = new(2026, 8, 1) });
        identity.SaveChanges(); principal = Principal(actor); readPrincipal = Principal(reader);
        var factory = new Factory(options, keys); access = new(factory, new PermissionService(identity, null!, users)); service = new(factory, access, renderer);
    }
    private IndicatorPdfRequest Request(bool individual) => new(individual ? indicator : null);
    [Theory][InlineData(false)][InlineData(true)] public async Task RequiresCurrentReadAndPrintAndRejectsForgedAdmin(bool individual)
    {
        var forged = new ClaimsPrincipal(new ClaimsIdentity(readPrincipal.Claims.Append(new Claim(ClaimTypes.Role, "Administrador")), "QA"));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ExportAsync(forged, Request(individual)));
        await Change(async db => (await db.RolePermissions.SingleAsync(x => x.RoleId == role)).CanRead = false);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ExportAsync(principal, Request(individual))); Assert.Equal(0, renderer.Calls);
    }
    [Theory][InlineData(false)][InlineData(true)] public async Task RevocationDuringRenderingPreventsDelivery(bool individual)
    {
        renderer.Before = () => Change(async db => (await db.RolePermissions.SingleAsync(x => x.RoleId == role)).CanPrint = false).GetAwaiter().GetResult();
        await Assert.ThrowsAsync<DocumentWorkflowException>(() => service.ExportAsync(principal, Request(individual))); Assert.Equal(0, Count());
    }
    [Theory][InlineData(false)][InlineData(true)] public async Task InactiveAndLockedAccountsCannotExport(bool individual)
    {
        await Change(async db => (await db.Users.SingleAsync(x => x.Id == actor)).IsActive = false); await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ExportAsync(principal, Request(individual)));
        await Change(async db => { var u = await db.Users.SingleAsync(x => x.Id == actor); u.IsActive = true; u.LockoutEnabled = true; u.LockoutEnd = DateTimeOffset.UtcNow.AddHours(1); }); await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ExportAsync(principal, Request(individual)));
    }
    [Theory][InlineData(false)][InlineData(true)] public async Task AuditFailurePreventsDeliveryWithoutSourceChanges(bool individual)
    {
        var before = BusinessHash(); keys.Fail = true; await Assert.ThrowsAnyAsync<Exception>(() => service.ExportAsync(principal, Request(individual))); keys.Fail = false;
        Assert.Equal(before, BusinessHash()); Assert.Equal(0, Count());
    }
    [Theory][InlineData(false)][InlineData(true)] public async Task ExportIsReadOnlyAuditedAndRenders(bool individual)
    {
        await AllowDocuments(); var before = BusinessHash(); var r = await service.ExportAsync(principal, Request(individual)); Assert.Equal(before, BusinessHash());
        using var stream = new MemoryStream(r.Bytes); using var pdf = PdfReader.Open(stream, PdfDocumentOpenMode.Import); Assert.True(pdf.PageCount > 0);
        await using var db = Db(); var a = await db.AuditLogs.SingleAsync(); Assert.Equal("EXPORT_INDICATOR_PDF", a.Action); Assert.Equal(individual ? indicator : Guid.Empty, a.EntityId); Assert.Contains(r.SnapshotHash, a.Reason); Assert.Contains(Convert.ToHexString(SHA256.HashData(r.Bytes)), a.Reason); Assert.True((await AuditChainIntegrityService.VerifyAsync(db, keys)).IsValid);
        if (Environment.GetEnvironmentVariable("QMS_INDICATOR_PDF_QA_DIR") is { } dir) { Directory.CreateDirectory(dir); await File.WriteAllBytesAsync(Path.Combine(dir, individual ? "indicador-ficha.pdf" : "indicadores-listado.pdf"), r.Bytes); }
    }
    [Fact] public async Task IndividualIncludesEveryStoredFieldWithoutOtherIndicatorsOrRawNavigation()
    {
        var t = Text(await service.ExportAsync(principal, new(indicator)));
        foreach (var s in new[] { "Citometría SIMULACRO", "Hematología QA", "2026-T3", "10.123456", "11.987654321", "ANALISIS-QA", "PLAN-QA", "RESPONSABLE-DECLARADO-QA", "EFICACIA-QA", "APROBADOR-DECLARADO-QA", "NOTAS-APROBACION-QA", "Tendencia declarada: Mejora", "no implica cierre", "03/10/2026", "04/10/2026" }) Assert.Contains(s, t, StringComparison.OrdinalIgnoreCase);
        foreach (var s in new[] { "OTRO-INDICADOR-QA", "OTRO-PLAN-QA", "RowVersion", "PasswordHash", "SecurityStamp", "DOCUMENTO-REFERENCIADO-QA" }) Assert.DoesNotContain(s, t);
    }
    [Theory][InlineData("Maximo", 5, 5, true)][InlineData("Maximo", 6, 5, false)][InlineData("Minimo", 6, 5, true)][InlineData("Minimo", 4, 5, false)][InlineData("Igual", 5, 5, true)][InlineData("Igual", 6, 5, false)]
    public void ArithmeticUsesExplicitRules(string rule, int value, int target, bool expected) => Assert.Equal(expected, IndicatorPdfExportService.Arithmetic(new() { TargetRule = rule, ActualValue = value, TargetValue = target }));
    [Fact] public async Task DiscrepancyAndUnknownRuleAreNotSilentlyRepaired()
    {
        await Change(async db => { var i = await db.QualityIndicators.SingleAsync(x => x.Id == indicator); i.TargetRule = "Maximo"; });
        var before = BusinessHash(); var t = Text(await service.ExportAsync(principal, new(indicator))); Assert.Contains("Cumplimiento almacenado: Sí", t); Assert.Contains("coincide con cumplimiento almacenado: No", t); Assert.Equal(before, BusinessHash());
        Assert.Null(IndicatorPdfExportService.Arithmetic(new() { TargetRule = "Desconocido" })); Assert.Contains("no evaluable", Text(await service.ExportAsync(principal, new())));
    }
    [Fact] public async Task FiltersUseStoredComplianceAndTextPeriodWithoutDateParsing()
    {
        var t = Text(await service.ExportAsync(principal, new(Search: "HEMATOLOGÍA", Period: "2026-t3", TargetFilter: "met"))); Assert.Contains("Citometría SIMULACRO", t); Assert.DoesNotContain("OTRO-INDICADOR-QA", t);
        Assert.Contains("No hay indicadores", Text(await service.ExportAsync(principal, new(Period: "2026-09"))));
        Assert.Contains("OTRO-INDICADOR-QA", Text(await service.ExportAsync(principal, new(TargetFilter: "notmet"))));
    }
    [Fact] public async Task DocumentMetadataRequiresReadAndPrintAndPreservesPaperbinReference()
    {
        Assert.Contains("Metadatos omitidos", Text(await service.ExportAsync(principal, new(indicator))));
        await AllowDocuments(false); Assert.DoesNotContain("REG-QA-IND-01", Text(await service.ExportAsync(principal, new(indicator))));
        await Change(async db => (await db.RolePermissions.SingleAsync(x => x.Section == "Documents")).CanPrint = true);
        var t = Text(await service.ExportAsync(principal, new(indicator))); Assert.Contains("REG-QA-IND-01", t); Assert.Contains("DOCUMENTO-REFERENCIADO-QA", t); Assert.Contains("papelera: Sí", t); Assert.Contains("no versión histórica", t);
    }
    [Fact] public async Task RevokingDocumentMetadataDuringRenderBlocksDelivery()
    {
        await AllowDocuments(); renderer.Before = () => Change(async db => (await db.RolePermissions.SingleAsync(x => x.Section == "Documents")).CanRead = false).GetAwaiter().GetResult();
        await Assert.ThrowsAsync<DocumentWorkflowException>(() => service.ExportAsync(principal, new(indicator))); Assert.Equal(0, Count());
    }
    [Fact] public async Task MissingDocumentIsExplicitAndNotSubstituted()
    {
        await AllowDocuments(); await Change(async db => (await db.QualityIndicators.SingleAsync(x => x.Id == indicator)).EvidenceDocumentId = null);
        Assert.Contains("No consta referencia documental", Text(await service.ExportAsync(principal, new(indicator))));
    }
    [Fact] public void FollowUpDoesNotTreatAnyEfficacyTextAsFormalClosure()
    {
        var i = new QualityIndicator { MeetsTarget = false, DueDate = new(2026, 10, 1) }; var today = new DateOnly(2026, 10, 28);
        Assert.Contains("vencido", IndicatorPdfExportService.FollowUp(i, today)); i.EffectivenessReview = "Texto QA"; Assert.Contains("sin fecha", IndicatorPdfExportService.FollowUp(i, today)); i.EffectivenessReviewDate = new(2026, 10, 4); Assert.Contains("no se infiere", IndicatorPdfExportService.FollowUp(i, today));
        i.EffectivenessReview = null; Assert.Contains("sin revisión en texto", IndicatorPdfExportService.FollowUp(i, today));
        i.EffectivenessReviewDate = null; i.DueDate = new(2026, 10, 28); Assert.Contains("no vencido", IndicatorPdfExportService.FollowUp(i, today));
    }
    [Fact] public async Task MissingApprovalAndDatesAreNotFilledOrRounded()
    {
        var t = Text(await service.ExportAsync(principal, new(other))); Assert.Contains("Nombre declarado: No consta", t); Assert.Contains("Fecha registrada: No consta", t); Assert.DoesNotContain("Sistema", t); Assert.DoesNotContain("01/01/0001", t);
    }
    [Fact] public async Task InvalidFiltersScopesAndMissingIdRejected()
    {
        foreach (var q in new[] { new IndicatorPdfRequest(Guid.Empty), new(indicator, Search: "bad"), new(indicator, Period: "bad"), new(indicator, TargetFilter: "met"), new(TargetFilter: "bad"), new(Search: new string('x',501)), new(Period: new string('x',501)) }) await Assert.ThrowsAsync<DocumentWorkflowException>(() => service.ExportAsync(principal, q));
        await Assert.ThrowsAsync<DocumentWorkflowException>(() => service.ExportAsync(principal, new(Guid.NewGuid()))); Assert.Equal(0, renderer.Calls);
    }
    [Fact] public async Task MoreThanFiveHundredRowsAreNotSilentlyOmitted()
    {
        await Change(db => { for (var n = 0; n < 502; n++) db.QualityIndicators.Add(new() { Id = Guid.NewGuid(), Name = "FILA-QA-" + n, Period = "LOTE-QA" }); return Task.CompletedTask; });
        var r = await service.ExportAsync(principal, new(Period: "LOTE-QA")); Assert.Contains("Registros: 502", Text(r)); Assert.Contains("FILA-QA-501", Text(r));
    }
    [Fact] public async Task SnapshotRemainsStableWhenSourceChangesDuringRendering()
    {
        renderer.Before = () => Change(async db => (await db.QualityIndicators.SingleAsync(x => x.Id == indicator)).Name = "CAMBIO-POSTERIOR-QA").GetAwaiter().GetResult();
        var t = Text(await service.ExportAsync(principal, new(indicator))); Assert.Contains("Citometría SIMULACRO", t); Assert.DoesNotContain("CAMBIO-POSTERIOR-QA", t);
    }
    [Fact] public async Task LegacyDownloadRequiresPrintAndCurrentRolesBeforeLookingForFile()
    {
        var controller = new ExportsController(new ConfigurationBuilder().Build(), new Host(), identity, access);
        var forged = new ClaimsPrincipal(new ClaimsIdentity(readPrincipal.Claims.Append(new Claim(ClaimTypes.Role, "Administrador")), "QA"));
        controller.ControllerContext = new() { HttpContext = new DefaultHttpContext { User = forged } }; Assert.IsType<ForbidResult>(await controller.Download("informe-indicador-qa.html"));
        controller.ControllerContext.HttpContext.User = principal; Assert.IsType<NotFoundObjectResult>(await controller.Download("informe-indicador-no-existe-qa.html")); Assert.IsType<BadRequestObjectResult>(await controller.Download("../qa.html"));
        await Change(async db => { var u = await db.Users.SingleAsync(x => x.Id == actor); u.LockoutEnabled = true; u.LockoutEnd = DateTimeOffset.UtcNow.AddHours(1); }); Assert.IsType<ForbidResult>(await controller.Download("informe-indicador-qa.html"));
    }
    private async Task AllowDocuments(bool print = true) => await Change(db => { db.RolePermissions.Add(new() { RoleId = role, Section = "Documents", CanRead = true, CanPrint = print }); return Task.CompletedTask; });
    private static ClaimsPrincipal Principal(Guid id) => new(new ClaimsIdentity(new[] { new Claim(ClaimTypes.NameIdentifier, id.ToString()), new Claim(ClaimTypes.Name, "QA") }, "QA"));
    private static string Text(IndicatorPdfResult r) => string.Join("\n", r.Report.Sections.SelectMany(s => s.Fields).Select(f => f.Label + "\n" + f.Value));
    private QmsDbContext Db() => new(options, keys);
    private int Count() { using var db = Db(); return db.AuditLogs.Count(); }
    private async Task Change(Func<QmsDbContext, Task> f) { await using var db = Db(); await f(db); await db.SaveChangesAsync(); }
    private string BusinessHash()
    {
        using var cmd = connection.CreateCommand(); cmd.CommandText = "SELECT name FROM sqlite_master WHERE type='table' AND name NOT LIKE 'sqlite_%' AND name NOT IN ('AuditLogs','AuditChainLinks') ORDER BY name";
        var names = new List<string>(); using (var r = cmd.ExecuteReader()) while (r.Read()) names.Add(r.GetString(0)); var b = new StringBuilder();
        foreach (var n in names) { cmd.CommandText = "SELECT * FROM \"" + n.Replace("\"", "\"\"") + "\""; var rows = new List<string>(); using var r = cmd.ExecuteReader(); while (r.Read()) { var v = new object[r.FieldCount]; r.GetValues(v); rows.Add(JsonSerializer.Serialize(v)); } b.Append(n).AppendJoin("\n", rows.OrderBy(x => x, StringComparer.Ordinal)); } return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(b.ToString())));
    }
    private sealed class Keys : IAuditIntegrityKeyProvider { public bool Fail; public byte[] PrimaryKey => Fail ? throw new InvalidOperationException("QA audit failure") : Enumerable.Repeat((byte)73, 32).ToArray(); public IReadOnlyList<byte[]> VerificationKeys => new[] { PrimaryKey }; }
    private sealed class Factory(DbContextOptions<QmsDbContext> options, Keys keys) : IDbContextFactory<QmsDbContext> { public QmsDbContext CreateDbContext() => new(options, keys); }
    private sealed class Renderer : IIndicatorPdfRenderer { public Action? Before; public int Calls; public byte[] Render(ControlledRecordReport r) { Calls++; Before?.Invoke(); return new ControlledRecordPdfService().Create(r); } }
    private sealed class Host : IWebHostEnvironment { public string ApplicationName { get; set; } = "QA"; public string EnvironmentName { get; set; } = "QA"; public string ContentRootPath { get; set; } = AppContext.BaseDirectory; public string WebRootPath { get; set; } = AppContext.BaseDirectory; public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider(); public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider(); }
    public void Dispose() { users.Dispose(); identity.Dispose(); connection.Dispose(); }
}

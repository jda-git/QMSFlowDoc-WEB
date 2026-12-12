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

public sealed class ManagementReviewPdfExportTests : IDisposable
{
    private readonly SqliteConnection connection = new("Data Source=:memory:");
    private readonly DbContextOptions<QmsDbContext> options;
    private readonly QmsDbContext identity;
    private readonly UserManager<ApplicationUser> users;
    private readonly Keys keys = new(); private readonly Renderer renderer = new();
    private readonly Guid actor = Guid.NewGuid(), reader = Guid.NewGuid(), role = Guid.NewGuid(), review = Guid.NewGuid(), other = Guid.NewGuid(), document = Guid.NewGuid();
    private readonly ClaimsPrincipal principal, readPrincipal;
    private readonly ManagementReviewPdfExportService service;
    public ManagementReviewPdfExportTests()
    {
        connection.Open(); options = new DbContextOptionsBuilder<QmsDbContext>().UseSqlite(connection).Options; identity = new(options, keys); identity.Database.EnsureCreated();
        users = new(new UserStore<ApplicationUser, ApplicationRole, QmsDbContext, Guid>(identity), Options.Create(new IdentityOptions()), new PasswordHasher<ApplicationUser>(), [], [], new UpperInvariantLookupNormalizer(), new IdentityErrorDescriber(), null!, NullLogger<UserManager<ApplicationUser>>.Instance);
        foreach (var id in new[] { actor, reader }) Assert.True(users.CreateAsync(new() { Id = id, UserName = "qa-" + id, FullName = "Emisor actual SIMULACRO", IsActive = true }, "Only-QA-NotReal123!").GetAwaiter().GetResult().Succeeded);
        var rr = Guid.NewGuid(); identity.Roles.AddRange(new() { Id = role, Name = "Calidad QA", NormalizedName = "CALIDAD QA" }, new() { Id = rr, Name = "Lector QA", NormalizedName = "LECTOR QA" });
        identity.UserRoles.AddRange(new() { UserId = actor, RoleId = role }, new() { UserId = reader, RoleId = rr });
        identity.RolePermissions.AddRange(new() { RoleId = role, Section = "Quality", CanRead = true, CanPrint = true }, new() { RoleId = rr, Section = "Quality", CanRead = true });
        identity.SystemSettings.Add(new() { Key = "Laboratory.OrganizationName", Value = "LABORATORIO QA - SIMULACRO" });
        identity.Documents.Add(new() { Id = document, DocCode = "ACTA-RD-QA", Title = "DOCUMENTO-ACTA-QA", IsDeleted = true, Status = DocumentStatus.OBSOLETE });
        identity.ManagementReviews.AddRange(
            new() { Id = review, ReviewDate = new(2026, 10, 1), Participants = "PARTICIPANTES-DECLARADOS-SIMULACRO", Agenda = "AGENDA-GUARDADA-QA", PreviousActionsReview = "ACCIONES-PREVIAS-QA", ChangesAffectingQms = "CAMBIOS-SGC-QA", ResourceNeeds = "RECURSOS-QA", QualityIndicatorsReview = "INDICADORES-GUARDADOS-QA", ExternalProviderPerformance = "PROVEEDORES-GUARDADOS-QA", Summary = "RESUMEN-QA", Decisions = "DECISIONES-QA", ImprovementOpportunities = "OPORTUNIDADES-QA", Actions = "ACCIONES-QA", ActionOwner = "RESPONSABLE-TEXTO-QA", ActionDueDate = new(2026, 11, 2), EffectivenessReview = "EFICACIA-TEXTO-QA", ApprovedByName = "APROBADOR-DECLARADO-QA", ApprovedAt = new(2026, 10, 3), ApprovalNotes = "NOTAS-APROBACION-QA", MinutesDocumentId = document },
            new() { Id = other, ReviewDate = DateTime.MinValue, Participants = "OTRA-REVISION-QA", Agenda = "AGENDA-PRIVADA-AJENA-QA", Summary = "OTRO-RESUMEN-QA" });
        identity.QualityIndicators.Add(new() { Id = Guid.NewGuid(), Name = "INDICADOR-LIVE-NO-EXPORTAR", Period = "LIVE-QA", ActualValue = 999 });
        identity.Risks.Add(new() { Id = Guid.NewGuid(), Title = "RIESGO-LIVE-NO-EXPORTAR", Likelihood = RiskLikelihood.RARE, Impact = RiskImpact.MINOR });
        identity.SaveChanges(); principal = Principal(actor); readPrincipal = Principal(reader);
        var factory = new Factory(options, keys); service = new(factory, new(factory, new PermissionService(identity, null!, users)), renderer);
    }
    [Theory][InlineData(false)][InlineData(true)] public async Task RequiresReadPrintAndRejectsForgedAdmin(bool single)
    {
        var forged = new ClaimsPrincipal(new ClaimsIdentity(readPrincipal.Claims.Append(new Claim(ClaimTypes.Role, "Administrador")), "QA")); await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ExportAsync(forged, single ? review : null));
        await Change(async db => (await db.RolePermissions.SingleAsync(x => x.RoleId == role)).CanRead = false); await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ExportAsync(principal, single ? review : null)); Assert.Equal(0, renderer.Calls);
    }
    [Theory][InlineData(false)][InlineData(true)] public async Task RevocationDuringRenderBlocksDelivery(bool single)
    {
        renderer.Before = () => Change(async db => (await db.RolePermissions.SingleAsync(x => x.RoleId == role)).CanPrint = false).GetAwaiter().GetResult(); await Assert.ThrowsAsync<DocumentWorkflowException>(() => service.ExportAsync(principal, single ? review : null)); Assert.Equal(0, Count());
    }
    [Theory][InlineData(false)][InlineData(true)] public async Task InactiveAndLockedAccountsBlocked(bool single)
    {
        await Change(async db => (await db.Users.SingleAsync(x => x.Id == actor)).IsActive = false); await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ExportAsync(principal, single ? review : null));
        await Change(async db => { var u = await db.Users.SingleAsync(x => x.Id == actor); u.IsActive = true; u.LockoutEnabled = true; u.LockoutEnd = DateTimeOffset.UtcNow.AddHours(1); }); await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ExportAsync(principal, single ? review : null));
    }
    [Theory][InlineData(false)][InlineData(true)] public async Task AuditFailureDoesNotDeliverOrChangeSource(bool single)
    {
        var before = BusinessHash(); keys.Fail = true; await Assert.ThrowsAnyAsync<Exception>(() => service.ExportAsync(principal, single ? review : null)); keys.Fail = false; Assert.Equal(before, BusinessHash()); Assert.Equal(0, Count());
    }
    [Theory][InlineData(false)][InlineData(true)] public async Task ExportIsReadOnlyAuditedAndRenders(bool single)
    {
        await AllowDocuments(); var before = BusinessHash(); var r = await service.ExportAsync(principal, single ? review : null); Assert.Equal(before, BusinessHash());
        using var stream = new MemoryStream(r.Bytes); using var pdf = PdfReader.Open(stream, PdfDocumentOpenMode.Import); Assert.True(pdf.PageCount > 0);
        await using var db = Db(); var a = await db.AuditLogs.SingleAsync(); Assert.Equal("EXPORT_MANAGEMENT_REVIEW_PDF", a.Action); Assert.Equal(single ? review : Guid.Empty, a.EntityId); Assert.Contains(r.SnapshotHash, a.Reason); Assert.Contains(Convert.ToHexString(SHA256.HashData(r.Bytes)), a.Reason); Assert.True((await AuditChainIntegrityService.VerifyAsync(db, keys)).IsValid);
        if (Environment.GetEnvironmentVariable("QMS_MANAGEMENT_REVIEW_PDF_QA_DIR") is { } dir) { Directory.CreateDirectory(dir); await File.WriteAllBytesAsync(Path.Combine(dir, single ? "revision-direccion-acta.pdf" : "revision-direccion-listado.pdf"), r.Bytes); }
    }
    [Fact] public async Task MinutesPreserveEveryStoredFunctionalField()
    {
        var t = Text(await service.ExportAsync(principal, review));
        foreach (var s in new[] { "PARTICIPANTES-DECLARADOS-SIMULACRO", "AGENDA-GUARDADA-QA", "ACCIONES-PREVIAS-QA", "CAMBIOS-SGC-QA", "RECURSOS-QA", "INDICADORES-GUARDADOS-QA", "PROVEEDORES-GUARDADOS-QA", "RESUMEN-QA", "DECISIONES-QA", "OPORTUNIDADES-QA", "ACCIONES-QA", "RESPONSABLE-TEXTO-QA", "EFICACIA-TEXTO-QA", "APROBADOR-DECLARADO-QA", "NOTAS-APROBACION-QA", "01/10/2026", "02/11/2026", "03/10/2026", document.ToString() }) Assert.Contains(s, t);
        foreach (var s in new[] { "OTRA-REVISION-QA", "AGENDA-PRIVADA-AJENA-QA", "INDICADOR-LIVE-NO-EXPORTAR", "RIESGO-LIVE-NO-EXPORTAR", "RowVersion", "PasswordHash", "SecurityStamp" }) Assert.DoesNotContain(s, t);
    }
    [Fact] public async Task LiveDataIsNotInjectedIntoSavedMeetingInputs()
    {
        var first = await service.ExportAsync(principal, review);
        await Change(async db => { (await db.QualityIndicators.SingleAsync()).ActualValue = 10000; (await db.Risks.SingleAsync()).Title = "OTRO-DATO-LIVE-QA"; });
        var second = await service.ExportAsync(principal, review);
        Assert.Equal(first.Report.Sections[0].Fields.Single(f => f.Label == "Entradas de la revisión registradas").Value, second.Report.Sections[0].Fields.Single(f => f.Label == "Entradas de la revisión registradas").Value);
        Assert.Contains("INDICADORES-GUARDADOS-QA", Text(second)); Assert.DoesNotContain("INDICADOR-LIVE-NO-EXPORTAR", Text(second)); Assert.DoesNotContain("OTRO-DATO-LIVE-QA", Text(second));
    }
    [Fact] public async Task EfficacyTextIsNotInterpretedAsClosureOrIndependentVerification()
    {
        var t = Text(await service.ExportAsync(principal, review)); Assert.Contains("El texto de eficacia no acredita cierre formal", t); Assert.Contains("no guarda una lista de acciones", t); Assert.Contains("no existe aquí una versión aprobada inmutable", t);
        t = Text(await service.ExportAsync(principal)); Assert.Contains("Texto registrado, no cierre confirmado", t); Assert.DoesNotContain("Acción cerrada", t);
    }
    [Fact] public async Task DocumentsRequireReadPrintAndPreserveObsoletePaperbinReference()
    {
        Assert.Contains("Metadatos omitidos", Text(await service.ExportAsync(principal, review))); await AllowDocuments(false); Assert.DoesNotContain("DOCUMENTO-ACTA-QA", Text(await service.ExportAsync(principal, review)));
        await Change(async db => (await db.RolePermissions.SingleAsync(x => x.Section == "Documents")).CanPrint = true); var t = Text(await service.ExportAsync(principal, review)); Assert.Contains("ACTA-RD-QA", t); Assert.Contains("DOCUMENTO-ACTA-QA", t); Assert.Contains("papelera: Sí", t); Assert.Contains("OBSOLETE", t);
    }
    [Fact] public async Task DocumentPermissionRevokedDuringRenderBlocksDelivery()
    {
        await AllowDocuments(); renderer.Before = () => Change(async db => (await db.RolePermissions.SingleAsync(x => x.Section == "Documents")).CanRead = false).GetAwaiter().GetResult(); await Assert.ThrowsAsync<DocumentWorkflowException>(() => service.ExportAsync(principal, review)); Assert.Equal(0, Count());
    }
    [Fact] public async Task MissingDatesApprovalAndEmptyListAreExplicit()
    {
        var t = Text(await service.ExportAsync(principal, other)); Assert.Contains("No consta (fecha sin informar)", t); Assert.Contains("Nombre declarado: No consta", t); Assert.Contains("No consta referencia documental al acta", t); Assert.DoesNotContain("01/01/0001", t); Assert.DoesNotContain("Sistema", t);
        await Change(async db => db.ManagementReviews.RemoveRange(await db.ManagementReviews.ToListAsync())); Assert.Contains("No constan revisiones por dirección", Text(await service.ExportAsync(principal)));
    }
    [Fact] public async Task InvalidAndMissingIdsRejectedBeforeRendering()
    {
        await Assert.ThrowsAsync<DocumentWorkflowException>(() => service.ExportAsync(principal, Guid.Empty)); await Assert.ThrowsAsync<DocumentWorkflowException>(() => service.ExportAsync(principal, Guid.NewGuid())); Assert.Equal(0, renderer.Calls);
    }
    [Fact] public async Task MoreThanFiveHundredReviewsAreNotOmitted()
    {
        await Change(db => { for (var i = 0; i < 502; i++) db.ManagementReviews.Add(new() { Id = Guid.NewGuid(), Participants = "FILA-RD-QA-" + i, Summary = "RESUMEN", ReviewDate = new(2026, 1, 1) }); return Task.CompletedTask; });
        var t = Text(await service.ExportAsync(principal)); Assert.Contains("registros: 504", t); Assert.Contains("FILA-RD-QA-501", t);
    }
    [Fact] public async Task LongUnicodeNarrativeIsNotTruncated()
    {
        await Change(async db => (await db.ManagementReviews.SingleAsync(x => x.Id == review)).PreviousActionsReview = string.Join("\n", Enumerable.Repeat("Revisión de acciones y recursos del simulacro de citometría.",60)) + "\nFIN-NARRATIVA-RD-QA");
        var r = await service.ExportAsync(principal, review); Assert.Contains("FIN-NARRATIVA-RD-QA", Text(r)); using var stream = new MemoryStream(r.Bytes); using var pdf = PdfReader.Open(stream,PdfDocumentOpenMode.Import); Assert.True(pdf.PageCount > 2);
    }
    [Fact] public async Task SnapshotStableWhenReviewChangesDuringRendering()
    {
        renderer.Before = () => Change(async db => (await db.ManagementReviews.SingleAsync(x => x.Id == review)).Decisions = "DECISION-POSTERIOR-QA").GetAwaiter().GetResult(); var t = Text(await service.ExportAsync(principal, review)); Assert.Contains("DECISIONES-QA", t); Assert.DoesNotContain("DECISION-POSTERIOR-QA", t);
    }
    private async Task AllowDocuments(bool print = true) => await Change(db => { db.RolePermissions.Add(new() { RoleId = role, Section = "Documents", CanRead = true, CanPrint = print }); return Task.CompletedTask; });
    private static ClaimsPrincipal Principal(Guid id) => new(new ClaimsIdentity(new[] { new Claim(ClaimTypes.NameIdentifier, id.ToString()), new Claim(ClaimTypes.Name,"QA") }, "QA"));
    private static string Text(ManagementReviewPdfResult r) => string.Join("\n", r.Report.Sections.SelectMany(s => s.Fields).Select(f => f.Label + "\n" + f.Value));
    private QmsDbContext Db() => new(options,keys);
    private int Count() { using var db = Db(); return db.AuditLogs.Count(); }
    private async Task Change(Func<QmsDbContext,Task> f) { await using var db = Db(); await f(db); await db.SaveChangesAsync(); }
    private string BusinessHash()
    {
        using var cmd = connection.CreateCommand(); cmd.CommandText = "SELECT name FROM sqlite_master WHERE type='table' AND name NOT LIKE 'sqlite_%' AND name NOT IN ('AuditLogs','AuditChainLinks') ORDER BY name"; var names = new List<string>(); using(var r = cmd.ExecuteReader()) while(r.Read()) names.Add(r.GetString(0)); var b = new StringBuilder();
        foreach(var n in names) { cmd.CommandText = "SELECT * FROM \"" + n.Replace("\"","\"\"") + "\""; var rows = new List<string>(); using var r = cmd.ExecuteReader(); while(r.Read()) { var v = new object[r.FieldCount]; r.GetValues(v); rows.Add(JsonSerializer.Serialize(v)); } b.Append(n).AppendJoin("\n",rows.OrderBy(x => x,StringComparer.Ordinal)); } return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(b.ToString())));
    }
    private sealed class Keys : IAuditIntegrityKeyProvider { public bool Fail; public byte[] PrimaryKey => Fail ? throw new InvalidOperationException("QA audit failure") : Enumerable.Repeat((byte)76,32).ToArray(); public IReadOnlyList<byte[]> VerificationKeys => new[] { PrimaryKey }; }
    private sealed class Factory(DbContextOptions<QmsDbContext> options, Keys keys) : IDbContextFactory<QmsDbContext> { public QmsDbContext CreateDbContext() => new(options,keys); }
    private sealed class Renderer : IManagementReviewPdfRenderer { public Action? Before; public int Calls; public byte[] Render(ControlledRecordReport r) { Calls++; Before?.Invoke(); return new ControlledRecordPdfService().Create(r); } }
    public void Dispose() { users.Dispose(); identity.Dispose(); connection.Dispose(); }
}

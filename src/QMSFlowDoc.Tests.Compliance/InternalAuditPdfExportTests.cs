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

public sealed class InternalAuditPdfExportTests : IDisposable
{
    private readonly SqliteConnection connection = new("Data Source=:memory:");
    private readonly DbContextOptions<QmsDbContext> options;
    private readonly QmsDbContext identity;
    private readonly UserManager<ApplicationUser> users;
    private readonly Keys keys = new(); private readonly Renderer renderer = new();
    private readonly Guid actor = Guid.NewGuid(), reader = Guid.NewGuid(), role = Guid.NewGuid(), audit = Guid.NewGuid(), other = Guid.NewGuid(), unknown = Guid.NewGuid(), finding = Guid.NewGuid(), sibling = Guid.NewGuid(), document = Guid.NewGuid(), findingDoc = Guid.NewGuid(), nc = Guid.NewGuid();
    private readonly ClaimsPrincipal principal, readPrincipal;
    private readonly InternalAuditPdfExportService service;
    public InternalAuditPdfExportTests()
    {
        connection.Open(); options = new DbContextOptionsBuilder<QmsDbContext>().UseSqlite(connection).Options; identity = new(options, keys); identity.Database.EnsureCreated();
        users = new(new UserStore<ApplicationUser, ApplicationRole, QmsDbContext, Guid>(identity), Options.Create(new IdentityOptions()), new PasswordHasher<ApplicationUser>(), [], [], new UpperInvariantLookupNormalizer(), new IdentityErrorDescriber(), null!, NullLogger<UserManager<ApplicationUser>>.Instance);
        foreach (var id in new[] { actor, reader }) Assert.True(users.CreateAsync(new() { Id = id, UserName = "qa-" + id, FullName = "Emisor actual SIMULACRO", IsActive = true }, "Only-QA-NotReal123!").GetAwaiter().GetResult().Succeeded);
        var rr = Guid.NewGuid(); identity.Roles.AddRange(new() { Id = role, Name = "Calidad QA", NormalizedName = "CALIDAD QA" }, new() { Id = rr, Name = "Lector QA", NormalizedName = "LECTOR QA" });
        identity.UserRoles.AddRange(new() { UserId = actor, RoleId = role }, new() { UserId = reader, RoleId = rr });
        identity.RolePermissions.AddRange(new() { RoleId = role, Section = "Quality", CanRead = true, CanPrint = true }, new() { RoleId = rr, Section = "Quality", CanRead = true });
        identity.SystemSettings.Add(new() { Key = "Laboratory.OrganizationName", Value = "LABORATORIO QA - SIMULACRO" });
        identity.Documents.AddRange(new() { Id = document, DocCode = "INF-AUDITORIA-QA", Title = "DOCUMENTO-DEL-PADRE-QA", IsDeleted = true, Status = DocumentStatus.OBSOLETE }, new() { Id = findingDoc, DocCode = "EVI-HALLAZGO-QA", Title = "DOCUMENTO-DEL-HALLAZGO-QA", Status = DocumentStatus.APPROVED });
        identity.Nonconformities.Add(new() { Id = nc, Title = "NC-PRIVADA-NO-EXPORTAR", Description = "DATOS-NC-NO-EXPORTAR", DetectedAt = new(2026, 10, 1) });
        identity.AuditPlans.AddRange(
            new() { Id = audit, Title = "Auditoría interna SIMULACRO", ProgramYear = 2026, ScheduledDate = new(2027, 1, 5), Scope = "ALCANCE-QA", Objectives = "OBJETIVOS-QA", Criteria = "CRITERIOS-QA", LeadAuditor = "LIDER-DECLARADO-QA", InternalAuditors = "EQUIPO-DECLARADO-QA", AuditorIndependenceStatement = "INDEPENDENCIA-DECLARADA-QA", Status = AuditStatus.COMPLETED, ChecklistJson = "{\"punto\":\"CHECKLIST-ULTIMO-QA\",\"hecho\":false}", SummaryReport = "RESUMEN-QA", Conclusions = "CONCLUSIONES-QA", FollowUpActions = "SEGUIMIENTO-QA", CompletedAt = new(2027, 1, 6), ApprovedByName = "APROBADOR-DECLARADO-QA", ApprovedAt = new(2027, 1, 7), ApprovalNotes = "NOTAS-APROBACION-QA", ReportDocumentId = document },
            new() { Id = other, Title = "AUDITORIA-CANCELADA-QA", Scope = "ALCANCE-AJENO-QA", ProgramYear = 2025, ScheduledDate = new(2026, 2, 1), Status = AuditStatus.CANCELLED },
            new() { Id = unknown, Title = "AUDITORIA-SIN-ANIO-QA", ProgramYear = 0, ScheduledDate = DateTime.MinValue });
        identity.AuditFindings.AddRange(
            new() { Id = finding, AuditPlanId = audit, Type = FindingType.MAJOR_NC, Description = "HALLAZGO-PRINCIPAL-QA", IsoRequirement = "REQUISITO-REFERENCIADO-QA", Responsible = "RESPONSABLE-HALLAZGO-QA", DueDate = new(2027, 2, 1), EffectivenessReview = "EFICACIA-HALLAZGO-QA", EvidenceDocumentId = findingDoc, RelatedNCId = nc },
            new() { Id = sibling, AuditPlanId = audit, Type = FindingType.MINOR_NC, Description = "HALLAZGO-HERMANO-QA" },
            new() { Id = Guid.NewGuid(), AuditPlanId = other, Type = FindingType.OBSERVATION, Description = "HALLAZGO-AJENO-QA" });
        identity.SaveChanges(); principal = Principal(actor); readPrincipal = Principal(reader);
        var factory = new Factory(options, keys); service = new(factory, new(factory, new PermissionService(identity, null!, users)), renderer);
    }
    private InternalAuditPdfRequest Request(InternalAuditPdfKind kind) => new(kind, kind == InternalAuditPdfKind.PROGRAM ? null : audit, kind == InternalAuditPdfKind.FINDING ? finding : null);
    [Theory][InlineData(InternalAuditPdfKind.PROGRAM)][InlineData(InternalAuditPdfKind.DOSSIER)][InlineData(InternalAuditPdfKind.FINDING)] public async Task RequiresCurrentReadPrintAndRejectsForgedAdmin(InternalAuditPdfKind kind)
    {
        var forged = new ClaimsPrincipal(new ClaimsIdentity(readPrincipal.Claims.Append(new Claim(ClaimTypes.Role, "Administrador")), "QA")); await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ExportAsync(forged, Request(kind)));
        await Change(async db => (await db.RolePermissions.SingleAsync(x => x.RoleId == role)).CanRead = false); await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ExportAsync(principal, Request(kind))); Assert.Equal(0, renderer.Calls);
    }
    [Theory][InlineData(InternalAuditPdfKind.PROGRAM)][InlineData(InternalAuditPdfKind.DOSSIER)][InlineData(InternalAuditPdfKind.FINDING)] public async Task RevocationDuringRenderingPreventsDelivery(InternalAuditPdfKind kind)
    {
        renderer.Before = () => Change(async db => (await db.RolePermissions.SingleAsync(x => x.RoleId == role)).CanPrint = false).GetAwaiter().GetResult(); await Assert.ThrowsAsync<DocumentWorkflowException>(() => service.ExportAsync(principal, Request(kind))); Assert.Equal(0, Count());
    }
    [Theory][InlineData(InternalAuditPdfKind.PROGRAM)][InlineData(InternalAuditPdfKind.DOSSIER)][InlineData(InternalAuditPdfKind.FINDING)] public async Task InactiveAndLockedAccountsBlocked(InternalAuditPdfKind kind)
    {
        await Change(async db => (await db.Users.SingleAsync(x => x.Id == actor)).IsActive = false); await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ExportAsync(principal, Request(kind)));
        await Change(async db => { var u = await db.Users.SingleAsync(x => x.Id == actor); u.IsActive = true; u.LockoutEnabled = true; u.LockoutEnd = DateTimeOffset.UtcNow.AddHours(1); }); await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ExportAsync(principal, Request(kind)));
    }
    [Theory][InlineData(InternalAuditPdfKind.PROGRAM)][InlineData(InternalAuditPdfKind.DOSSIER)][InlineData(InternalAuditPdfKind.FINDING)] public async Task AuditFailureDoesNotDeliverOrChangeSource(InternalAuditPdfKind kind)
    {
        var before = BusinessHash(); keys.Fail = true; await Assert.ThrowsAnyAsync<Exception>(() => service.ExportAsync(principal, Request(kind))); keys.Fail = false; Assert.Equal(before, BusinessHash()); Assert.Equal(0, Count());
    }
    [Theory][InlineData(InternalAuditPdfKind.PROGRAM)][InlineData(InternalAuditPdfKind.DOSSIER)][InlineData(InternalAuditPdfKind.FINDING)] public async Task ExportIsReadOnlyAuditedAndRenders(InternalAuditPdfKind kind)
    {
        await AllowDocuments(); var before = BusinessHash(); var r = await service.ExportAsync(principal, Request(kind)); Assert.Equal(before, BusinessHash());
        using var stream = new MemoryStream(r.Bytes); using var pdf = PdfReader.Open(stream, PdfDocumentOpenMode.Import); Assert.True(pdf.PageCount > 0);
        await using var db = Db(); var a = await db.AuditLogs.SingleAsync(); Assert.Equal("EXPORT_INTERNAL_AUDIT_PDF", a.Action); Assert.Equal(kind == InternalAuditPdfKind.PROGRAM ? Guid.Empty : kind == InternalAuditPdfKind.DOSSIER ? audit : finding, a.EntityId); Assert.Contains(r.SnapshotHash, a.Reason); Assert.Contains(Convert.ToHexString(SHA256.HashData(r.Bytes)), a.Reason); Assert.True((await AuditChainIntegrityService.VerifyAsync(db, keys)).IsValid);
        if (Environment.GetEnvironmentVariable("QMS_INTERNAL_AUDIT_PDF_QA_DIR") is { } dir) { Directory.CreateDirectory(dir); await File.WriteAllBytesAsync(Path.Combine(dir, "auditoria-interna-" + kind + ".pdf"), r.Bytes); }
    }
    [Fact] public async Task DossierIncludesAllFieldsAndAllOwnFindingsNotOtherAuditOrNCContents()
    {
        var t = Text(await service.ExportAsync(principal, Request(InternalAuditPdfKind.DOSSIER)));
        foreach (var s in new[] { "ALCANCE-QA", "OBJETIVOS-QA", "CRITERIOS-QA", "LIDER-DECLARADO-QA", "EQUIPO-DECLARADO-QA", "INDEPENDENCIA-DECLARADA-QA", "CHECKLIST-ULTIMO-QA", "RESUMEN-QA", "CONCLUSIONES-QA", "SEGUIMIENTO-QA", "APROBADOR-DECLARADO-QA", "NOTAS-APROBACION-QA", "HALLAZGO-PRINCIPAL-QA", "HALLAZGO-HERMANO-QA", "REQUISITO-REFERENCIADO-QA", "RESPONSABLE-HALLAZGO-QA", "EFICACIA-HALLAZGO-QA", nc.ToString(), "06/01/2027", "07/01/2027" }) Assert.Contains(s, t);
        foreach (var s in new[] { "ALCANCE-AJENO-QA", "HALLAZGO-AJENO-QA", "NC-PRIVADA-NO-EXPORTAR", "DATOS-NC-NO-EXPORTAR", "RowVersion", "PasswordHash", "SecurityStamp" }) Assert.DoesNotContain(s, t);
    }
    [Fact] public async Task IndividualFindingMinimizesParentAndSiblingDataAndDocumentScope()
    {
        await AllowDocuments(); var t = Text(await service.ExportAsync(principal, Request(InternalAuditPdfKind.FINDING)));
        Assert.Contains("HALLAZGO-PRINCIPAL-QA", t); Assert.Contains("EVI-HALLAZGO-QA", t); Assert.Contains("DOCUMENTO-DEL-HALLAZGO-QA", t);
        foreach (var s in new[] { "Auditoría interna SIMULACRO", "ALCANCE-QA", "CHECKLIST-ULTIMO-QA", "HALLAZGO-HERMANO-QA", "RESUMEN-QA", "INF-AUDITORIA-QA", "DOCUMENTO-DEL-PADRE-QA", "DATOS-NC-NO-EXPORTAR" }) Assert.DoesNotContain(s, t);
    }
    [Fact] public async Task YearFilterUsesStoredProgramYearNotScheduledDateAndAllKeepsCancelledUnknown()
    {
        var t = Text(await service.ExportAsync(principal, new(InternalAuditPdfKind.PROGRAM, ProgramYear: 2026))); Assert.Contains("Auditoría interna SIMULACRO", t); Assert.Contains("05/01/2027", t); Assert.DoesNotContain("AUDITORIA-CANCELADA-QA", t); Assert.Contains("distinto al de la fecha", t);
        t = Text(await service.ExportAsync(principal, new(InternalAuditPdfKind.PROGRAM))); Assert.Contains("AUDITORIA-CANCELADA-QA", t); Assert.Contains("CANCELLED", t); Assert.Contains("AUDITORIA-SIN-ANIO-QA", t); Assert.Contains("Año de programa ausente/atípico", t); Assert.DoesNotContain("01/01/0001", t);
        Assert.Contains("No constan auditorías internas", Text(await service.ExportAsync(principal, new(InternalAuditPdfKind.PROGRAM, ProgramYear: 2040))));
    }
    [Fact] public async Task ChecklistIsPreservedAsTextEvenWhenNotValidJson()
    {
        await Change(async db => (await db.AuditPlans.SingleAsync(x => x.Id == audit)).ChecklistJson = "Texto libre no JSON\nÚLTIMO-PUNTO-CHECKLIST-QA");
        var t = Text(await service.ExportAsync(principal, Request(InternalAuditPdfKind.DOSSIER))); Assert.Contains("ÚLTIMO-PUNTO-CHECKLIST-QA", t); Assert.Contains("ni se valida su esquema", t);
    }
    [Fact] public async Task EfficacyAndNcLinkAreNotPresentedAsFormalClosureOrVerifiedNc()
    {
        var t = Text(await service.ExportAsync(principal, Request(InternalAuditPdfKind.DOSSIER))); Assert.Contains("no prueba cierre formal", t); Assert.Contains("no aporta estado/fecha/actor", t); Assert.Contains("sin referencia a una NC vinculada", t); Assert.Contains("no se consulta su existencia", t); Assert.Contains("no verifica", t, StringComparison.OrdinalIgnoreCase);
    }
    [Fact] public async Task DocumentMetadataRequiresBothReadAndPrintAndPreservesPaperbinReference()
    {
        Assert.Contains("Metadatos omitidos", Text(await service.ExportAsync(principal, Request(InternalAuditPdfKind.DOSSIER)))); await AllowDocuments(false); Assert.DoesNotContain("INF-AUDITORIA-QA", Text(await service.ExportAsync(principal, Request(InternalAuditPdfKind.DOSSIER))));
        await Change(async db => (await db.RolePermissions.SingleAsync(x => x.Section == "Documents")).CanPrint = true); var t = Text(await service.ExportAsync(principal, Request(InternalAuditPdfKind.DOSSIER))); Assert.Contains("INF-AUDITORIA-QA", t); Assert.Contains("papelera: Sí", t); Assert.Contains("OBSOLETE", t);
    }
    [Fact] public async Task DocumentPermissionRevokedDuringRenderBlocksDelivery()
    {
        await AllowDocuments(); renderer.Before = () => Change(async db => (await db.RolePermissions.SingleAsync(x => x.Section == "Documents")).CanRead = false).GetAwaiter().GetResult(); await Assert.ThrowsAsync<DocumentWorkflowException>(() => service.ExportAsync(principal, Request(InternalAuditPdfKind.FINDING))); Assert.Equal(0, Count());
    }
    [Fact] public async Task MissingDatesApprovalAndEmptyFindingsAreExplicit()
    {
        var t = Text(await service.ExportAsync(principal, new(InternalAuditPdfKind.DOSSIER, unknown))); Assert.Contains("Nombre declarado: No consta", t); Assert.Contains("Finalización registrada: No consta", t); Assert.Contains("No constan hallazgos estructurados", t); Assert.DoesNotContain("Sistema", t); Assert.DoesNotContain("01/01/0001", t);
    }
    [Fact] public async Task CrossAuditMissingIdsAndMixedScopesRejectedBeforeRendering()
    {
        foreach (var q in new[] { new InternalAuditPdfRequest((InternalAuditPdfKind)999), new(InternalAuditPdfKind.PROGRAM, audit), new(InternalAuditPdfKind.PROGRAM, FindingId: finding), new(InternalAuditPdfKind.PROGRAM, ProgramYear: 0), new(InternalAuditPdfKind.PROGRAM, ProgramYear: 10000), new(InternalAuditPdfKind.DOSSIER), new(InternalAuditPdfKind.DOSSIER, Guid.Empty), new(InternalAuditPdfKind.DOSSIER, audit, finding), new(InternalAuditPdfKind.DOSSIER, audit, ProgramYear: 2026), new(InternalAuditPdfKind.FINDING, audit), new(InternalAuditPdfKind.FINDING, audit, Guid.Empty), new(InternalAuditPdfKind.FINDING, other, finding), new(InternalAuditPdfKind.DOSSIER, Guid.NewGuid()) }) await Assert.ThrowsAsync<DocumentWorkflowException>(() => service.ExportAsync(principal, q)); Assert.Equal(0, renderer.Calls);
    }
    [Fact] public async Task MoreThanFiveHundredFindingsAreNotSilentlyOmitted()
    {
        await Change(db => { for (var i = 0; i < 502; i++) db.AuditFindings.Add(new() { Id = Guid.NewGuid(), AuditPlanId = audit, Description = "HALLAZGO-FILA-QA-" + i }); return Task.CompletedTask; });
        var t = Text(await service.ExportAsync(principal, Request(InternalAuditPdfKind.DOSSIER))); Assert.Contains("Registros estructurados: 504", t); Assert.Contains("HALLAZGO-FILA-QA-501", t);
    }
    [Fact] public async Task SnapshotStableWhenAuditChangesDuringRendering()
    {
        renderer.Before = () => Change(async db => (await db.AuditPlans.SingleAsync(x => x.Id == audit)).Scope = "CAMBIO-POSTERIOR-QA").GetAwaiter().GetResult(); var t = Text(await service.ExportAsync(principal, Request(InternalAuditPdfKind.DOSSIER))); Assert.Contains("ALCANCE-QA", t); Assert.DoesNotContain("CAMBIO-POSTERIOR-QA", t);
    }
    private async Task AllowDocuments(bool print = true) => await Change(db => { db.RolePermissions.Add(new() { RoleId = role, Section = "Documents", CanRead = true, CanPrint = print }); return Task.CompletedTask; });
    private static ClaimsPrincipal Principal(Guid id) => new(new ClaimsIdentity(new[] { new Claim(ClaimTypes.NameIdentifier, id.ToString()), new Claim(ClaimTypes.Name, "QA") }, "QA"));
    private static string Text(InternalAuditPdfResult r) => string.Join("\n", r.Report.Sections.SelectMany(s => s.Fields).Select(f => f.Label + "\n" + f.Value));
    private QmsDbContext Db() => new(options, keys);
    private int Count() { using var db = Db(); return db.AuditLogs.Count(); }
    private async Task Change(Func<QmsDbContext, Task> f) { await using var db = Db(); await f(db); await db.SaveChangesAsync(); }
    private string BusinessHash()
    {
        using var cmd = connection.CreateCommand(); cmd.CommandText = "SELECT name FROM sqlite_master WHERE type='table' AND name NOT LIKE 'sqlite_%' AND name NOT IN ('AuditLogs','AuditChainLinks') ORDER BY name"; var names = new List<string>(); using (var r = cmd.ExecuteReader()) while (r.Read()) names.Add(r.GetString(0)); var b = new StringBuilder();
        foreach (var n in names) { cmd.CommandText = "SELECT * FROM \"" + n.Replace("\"", "\"\"") + "\""; var rows = new List<string>(); using var r = cmd.ExecuteReader(); while (r.Read()) { var v = new object[r.FieldCount]; r.GetValues(v); rows.Add(JsonSerializer.Serialize(v)); } b.Append(n).AppendJoin("\n", rows.OrderBy(x => x,StringComparer.Ordinal)); } return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(b.ToString())));
    }
    private sealed class Keys : IAuditIntegrityKeyProvider { public bool Fail; public byte[] PrimaryKey => Fail ? throw new InvalidOperationException("QA audit failure") : Enumerable.Repeat((byte)75,32).ToArray(); public IReadOnlyList<byte[]> VerificationKeys => new[] { PrimaryKey }; }
    private sealed class Factory(DbContextOptions<QmsDbContext> options, Keys keys) : IDbContextFactory<QmsDbContext> { public QmsDbContext CreateDbContext() => new(options,keys); }
    private sealed class Renderer : IInternalAuditPdfRenderer { public Action? Before; public int Calls; public byte[] Render(ControlledRecordReport r) { Calls++; Before?.Invoke(); return new ControlledRecordPdfService().Create(r); } }
    public void Dispose() { users.Dispose(); identity.Dispose(); connection.Dispose(); }
}

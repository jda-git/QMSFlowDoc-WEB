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

public sealed class ComplaintPdfExportTests : IDisposable
{
    private readonly SqliteConnection connection = new("Data Source=:memory:");
    private readonly DbContextOptions<QmsDbContext> options;
    private readonly QmsDbContext identity;
    private readonly UserManager<ApplicationUser> users;
    private readonly Keys keys = new();
    private readonly Renderer renderer = new();
    private readonly Guid actor = Guid.NewGuid(), reader = Guid.NewGuid(), role = Guid.NewGuid(), complaint = Guid.NewGuid(), other = Guid.NewGuid(), action = Guid.NewGuid(), sibling = Guid.NewGuid(), nc = Guid.NewGuid();
    private readonly ClaimsPrincipal principal, readPrincipal;
    private readonly ComplaintPdfExportService service;
    public ComplaintPdfExportTests()
    {
        connection.Open(); options = new DbContextOptionsBuilder<QmsDbContext>().UseSqlite(connection).Options;
        identity = new(options, keys); identity.Database.EnsureCreated();
        users = new(new UserStore<ApplicationUser, ApplicationRole, QmsDbContext, Guid>(identity), Options.Create(new IdentityOptions()), new PasswordHasher<ApplicationUser>(), [], [], new UpperInvariantLookupNormalizer(), new IdentityErrorDescriber(), null!, NullLogger<UserManager<ApplicationUser>>.Instance);
        foreach (var id in new[] { actor, reader }) Assert.True(users.CreateAsync(new() { Id = id, UserName = "qa-" + id, FullName = "Emisor actual SIMULACRO", IsActive = true }, "Only-QA-NotReal123!").GetAwaiter().GetResult().Succeeded);
        var rr = Guid.NewGuid(); identity.Roles.AddRange(new() { Id = role, Name = "Quejas QA", NormalizedName = "QUEJAS QA" }, new() { Id = rr, Name = "Lector QA", NormalizedName = "LECTOR QA" });
        identity.UserRoles.AddRange(new() { UserId = actor, RoleId = role }, new() { UserId = reader, RoleId = rr });
        identity.RolePermissions.AddRange(new() { RoleId = role, Section = "Quality", CanRead = true, CanPrint = true }, new() { RoleId = rr, Section = "Quality", CanRead = true });
        identity.SystemSettings.Add(new() { Key = "Laboratory.OrganizationName", Value = "LABORATORIO QA - SIMULACRO" });
        identity.Nonconformities.Add(new() { Id = nc, DetectedAt = new(2026, 10, 1), Title = "NC-REFERENCIADA-NO-EXPORTAR", Description = "DATOS-NC-AJENOS" });
        identity.Complaints.AddRange(
            new() { Id = complaint, Date = new(2026, 10, 2, 11, 30, 0), Source = "RECLAMANTE-PRINCIPAL-SIMULACRO", Description = "Retraso citometría SIMULACRO", Category = ComplaintCategory.TURNAROUND, ClaimantType = ClaimantType.CLINICIAN, IsSubstantiated = true, ReceiptDate = new(2026, 10, 2, 12, 0, 0), ReceiptMethod = "CORREO-RECEPCION-QA", ClinicalImpact = ClinicalImpact.HIGH, RelatedNCId = nc, InvestigationResult = "INVESTIGACION-QA", CorrectiveAction = "MEDIDA-TEXTO-LIBRE-QA", ResolutionEvidence = "COMUNICACION-QA (referencia, no entrega verificada)", EffectivenessDate = new(2026, 10, 8), EffectivenessVerifiedBy = "VERIFICADOR-DECLARADO-QA", EffectivenessNotes = "NOTAS-EFICACIA-QA", Status = ComplaintStatus.CLOSED, ClosedAt = new(2026, 10, 9), ClosedByUserId = actor },
            new() { Id = other, Date = new(2026, 10, 1), Source = "RECLAMANTE-AJENO-QA", Description = "DESCRIPCION-AJENA-QA", Status = ComplaintStatus.OPEN },
            new() { Id = Guid.NewGuid(), Date = new(2026, 9, 1), Source = "QUEJA-PAPELERA-QA", Description = "HISTORICA-QA", IsDeleted = true });
        identity.ComplaintActions.AddRange(
            new() { Id = action, ComplaintId = complaint, ActionType = ComplaintActionType.CORRECTIVE, Description = "ACCION-PRINCIPAL-QA", OwnerUserId = actor, DueDate = new(2026, 10, 6), CompletedDate = new(2026, 10, 5), Status = ActionStatus.VERIFIED },
            new() { Id = sibling, ComplaintId = complaint, ActionType = ComplaintActionType.ROOT_CAUSE_ANALYSIS, Description = "ACCION-HERMANA-QA", Status = ActionStatus.DONE },
            new() { Id = Guid.NewGuid(), ComplaintId = complaint, Description = "ACCION-PENDIENTE-QA", Status = ActionStatus.PENDING },
            new() { Id = Guid.NewGuid(), ComplaintId = other, Description = "ACCION-AJENA-QA" });
        identity.AuditLogs.AddRange(
            new() { EntityType = nameof(Complaint), EntityId = complaint, Action = "CREATE", UserId = actor, UserName = "NOMBRE-HISTORICO-QUEJA-QA", Details = "EVENTO-QUEJA-QA", BeforeSnapshot = "RAW-SECRET-BEFORE", AfterSnapshot = "RAW-SECRET-AFTER" },
            new() { EntityType = nameof(ComplaintAction), EntityId = action, Action = "VERIFY", UserId = actor, UserName = "ACTOR-REGISTRADO-ACCION-QA", Details = "EVENTO-ACCION-QA" },
            new() { EntityType = nameof(ComplaintAction), EntityId = sibling, Action = "UPDATE", Details = "EVENTO-ACCION-HERMANA-QA" },
            new() { EntityType = nameof(Complaint), EntityId = other, Action = "CREATE", Details = "EVENTO-AJENO-QA" },
            new() { EntityType = nameof(Nonconformity), EntityId = nc, Action = "CREATE", Details = "EVENTO-NC-AJENO-QA" });
        identity.SaveChanges(); principal = Principal(actor); readPrincipal = Principal(reader);
        var factory = new Factory(options, keys);
        service = new(factory, new(factory, new PermissionService(identity, null!, users)), renderer);
    }
    private ComplaintPdfRequest Request(ComplaintPdfKind kind) => new(kind, kind == ComplaintPdfKind.LIST ? null : complaint, kind == ComplaintPdfKind.ACTION ? action : null);
    [Theory][InlineData(ComplaintPdfKind.LIST)][InlineData(ComplaintPdfKind.DOSSIER)][InlineData(ComplaintPdfKind.ACTION)]
    public async Task RequiresCurrentReadAndPrintRejectsForgedAdmin(ComplaintPdfKind kind)
    {
        var forged = new ClaimsPrincipal(new ClaimsIdentity(readPrincipal.Claims.Append(new Claim(ClaimTypes.Role, "Administrador")), "QA"));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ExportAsync(forged, Request(kind)));
        await Change(async db => (await db.RolePermissions.SingleAsync(x => x.RoleId == role)).CanRead = false);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ExportAsync(principal, Request(kind))); Assert.Equal(0, renderer.Calls);
    }
    [Theory][InlineData(ComplaintPdfKind.LIST)][InlineData(ComplaintPdfKind.DOSSIER)][InlineData(ComplaintPdfKind.ACTION)]
    public async Task RevocationDuringRenderPreventsDelivery(ComplaintPdfKind kind)
    {
        var count = AuditCount(); renderer.Before = () => Change(async db => (await db.RolePermissions.SingleAsync(x => x.RoleId == role)).CanPrint = false).GetAwaiter().GetResult();
        await Assert.ThrowsAsync<DocumentWorkflowException>(() => service.ExportAsync(principal, Request(kind))); Assert.Equal(count, AuditCount());
    }
    [Theory][InlineData(ComplaintPdfKind.LIST)][InlineData(ComplaintPdfKind.DOSSIER)][InlineData(ComplaintPdfKind.ACTION)]
    public async Task InactiveAndLockedAccountsAreBlocked(ComplaintPdfKind kind)
    {
        await Change(async db => (await db.Users.SingleAsync(x => x.Id == actor)).IsActive = false);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ExportAsync(principal, Request(kind)));
        await Change(async db => { var u = await db.Users.SingleAsync(x => x.Id == actor); u.IsActive = true; u.LockoutEnabled = true; u.LockoutEnd = DateTimeOffset.UtcNow.AddHours(1); });
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ExportAsync(principal, Request(kind)));
    }
    [Theory][InlineData(ComplaintPdfKind.LIST)][InlineData(ComplaintPdfKind.DOSSIER)][InlineData(ComplaintPdfKind.ACTION)]
    public async Task AuditFailurePreventsDeliveryAndBusinessChanges(ComplaintPdfKind kind)
    {
        var before = BusinessHash(); var count = AuditCount(); keys.Fail = true;
        await Assert.ThrowsAnyAsync<Exception>(() => service.ExportAsync(principal, Request(kind))); keys.Fail = false;
        Assert.Equal(before, BusinessHash()); Assert.Equal(count, AuditCount());
    }
    [Theory][InlineData(ComplaintPdfKind.LIST)][InlineData(ComplaintPdfKind.DOSSIER)][InlineData(ComplaintPdfKind.ACTION)]
    public async Task ExportIsReadOnlyAuditedAndValidPdf(ComplaintPdfKind kind)
    {
        await AllowAudit(); var before = BusinessHash(); var count = AuditCount(); var r = await service.ExportAsync(principal, Request(kind));
        Assert.Equal(before, BusinessHash()); Assert.Equal(count + 1, AuditCount());
        using var stream = new MemoryStream(r.Bytes); using var pdf = PdfReader.Open(stream, PdfDocumentOpenMode.Import); Assert.True(pdf.PageCount > 0);
        await using var db = Db(); var audit = await db.AuditLogs.SingleAsync(x => x.Action == "EXPORT_COMPLAINT_PDF");
        Assert.Equal(kind == ComplaintPdfKind.LIST ? Guid.Empty : kind == ComplaintPdfKind.DOSSIER ? complaint : action, audit.EntityId);
        Assert.Equal(kind == ComplaintPdfKind.LIST ? "ComplaintPdf" : kind == ComplaintPdfKind.DOSSIER ? nameof(Complaint) : nameof(ComplaintAction), audit.EntityType);
        Assert.Contains(r.SnapshotHash, audit.Reason); Assert.Contains(Convert.ToHexString(SHA256.HashData(r.Bytes)), audit.Reason); Assert.Equal(count + 1, await db.AuditChainLinks.CountAsync());
        if (Environment.GetEnvironmentVariable("QMS_COMPLAINT_PDF_QA_DIR") is { } dir) { Directory.CreateDirectory(dir); await File.WriteAllBytesAsync(Path.Combine(dir, "queja-" + kind + ".pdf"), r.Bytes); }
    }
    [Fact] public async Task DossierContainsAllStoredFieldsAndActionsWithoutLinkedNC()
    {
        var t = Text(await service.ExportAsync(principal, Request(ComplaintPdfKind.DOSSIER)));
        foreach (var s in new[] { "RECLAMANTE-PRINCIPAL-SIMULACRO", "CORREO-RECEPCION-QA", "INVESTIGACION-QA", "MEDIDA-TEXTO-LIBRE-QA", "COMUNICACION-QA", "VERIFICADOR-DECLARADO-QA", "NOTAS-EFICACIA-QA", "ACCION-PRINCIPAL-QA", "ACCION-HERMANA-QA", "ACCION-PENDIENTE-QA", nc.ToString(), "Fundamentada (indicador almacenado): Sí", "nombre actual", "texto libre, no cuenta autenticada", "No se infieren identidad", "no las guarda" }) Assert.Contains(s, t);
        foreach (var s in new[] { "ACCION-AJENA-QA", "DESCRIPCION-AJENA-QA", "DATOS-NC-AJENOS", "NC-REFERENCIADA-NO-EXPORTAR", "RowVersion", "PasswordHash", "SecurityStamp" }) Assert.DoesNotContain(s, t);
    }
    [Fact] public async Task IndividualActionDoesNotDiscloseParentOrSiblings()
    {
        await AllowAudit(); var t = Text(await service.ExportAsync(principal, Request(ComplaintPdfKind.ACTION)));
        Assert.Contains("ACCION-PRINCIPAL-QA", t); Assert.Contains("EVENTO-ACCION-QA", t);
        foreach (var s in new[] { "RECLAMANTE-PRINCIPAL-SIMULACRO", "Retraso citometría SIMULACRO", "INVESTIGACION-QA", "ACCION-HERMANA-QA", "EVENTO-QUEJA-QA", "EVENTO-ACCION-HERMANA-QA", "EVENTO-NC-AJENO-QA" }) Assert.DoesNotContain(s, t);
    }
    [Fact] public async Task WithoutAuditRightsNoEventOrCountIsDisclosed()
    {
        var t = Text(await service.ExportAsync(principal, Request(ComplaintPdfKind.DOSSIER))); Assert.Contains("No incluida: requiere", t); Assert.DoesNotContain("Eventos relacionados:", t); Assert.DoesNotContain("NOMBRE-HISTORICO-QUEJA-QA", t); Assert.DoesNotContain("EVENTO-QUEJA-QA", t);
    }
    [Theory][InlineData(true, false)][InlineData(false, true)] public async Task AuditNeedsReadAndPrint(bool read, bool print)
    {
        await Change(db => { db.RolePermissions.Add(new() { RoleId = role, Section = "Audit", CanRead = read, CanPrint = print }); return Task.CompletedTask; });
        Assert.DoesNotContain("EVENTO-QUEJA-QA", Text(await service.ExportAsync(principal, Request(ComplaintPdfKind.DOSSIER))));
    }
    [Fact] public async Task AuthorizedHistoryIsRelatedAndExcludesRawSnapshots()
    {
        await AllowAudit(); var t = Text(await service.ExportAsync(principal, Request(ComplaintPdfKind.DOSSIER)));
        foreach (var s in new[] { "EVENTO-QUEJA-QA", "EVENTO-ACCION-QA", "EVENTO-ACCION-HERMANA-QA", "NOMBRE-HISTORICO-QUEJA-QA" }) Assert.Contains(s, t);
        foreach (var s in new[] { "RAW-SECRET-BEFORE", "RAW-SECRET-AFTER", "EVENTO-AJENO-QA", "EVENTO-NC-AJENO-QA", "IntegrityHash" }) Assert.DoesNotContain(s, t);
    }
    [Theory][InlineData(ComplaintPdfKind.DOSSIER)][InlineData(ComplaintPdfKind.ACTION)] public async Task AuditRevocationDuringRenderPreventsDelivery(ComplaintPdfKind kind)
    {
        await AllowAudit(); var count = AuditCount(); renderer.Before = () => Change(async db => (await db.RolePermissions.SingleAsync(x => x.RoleId == role && x.Section == "Audit")).CanRead = false).GetAwaiter().GetResult();
        await Assert.ThrowsAsync<DocumentWorkflowException>(() => service.ExportAsync(principal, Request(kind))); Assert.Equal(count, AuditCount());
    }
    [Fact] public async Task LockingAccountDuringRenderPreventsDelivery()
    {
        renderer.Before = () => Change(async db => { var u = await db.Users.SingleAsync(x => x.Id == actor); u.LockoutEnabled = true; u.LockoutEnd = DateTimeOffset.UtcNow.AddHours(1); }).GetAwaiter().GetResult();
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ExportAsync(principal, Request(ComplaintPdfKind.DOSSIER)));
    }
    [Fact] public async Task ListMatchesCaseInsensitiveSourceAndDescriptionAndExcludesPaperbin()
    {
        foreach (var search in new[] { "citometría", "reclamante-principal" }) {
            var t = Text(await service.ExportAsync(principal, new(ComplaintPdfKind.LIST, Search: search))); Assert.Contains("RECLAMANTE-PRINCIPAL-SIMULACRO", t); Assert.DoesNotContain("RECLAMANTE-AJENO-QA", t); Assert.DoesNotContain("QUEJA-PAPELERA-QA", t);
        }
        Assert.Contains("No hay quejas", Text(await service.ExportAsync(principal, new(ComplaintPdfKind.LIST, Search: "inexistente"))));
    }
    [Fact] public async Task PaperbinDossierIsIdentifiedWithoutRestoringIt()
    {
        await Change(async db => { var c = await db.Complaints.SingleAsync(x => x.Id == complaint); c.IsDeleted = true; c.DeletedAt = new(2026, 10, 10); c.DeletedByUserId = actor; });
        var before = BusinessHash(); Assert.Contains("Papelera: Sí", Text(await service.ExportAsync(principal, Request(ComplaintPdfKind.DOSSIER)))); Assert.Equal(before, BusinessHash());
        Assert.DoesNotContain("RECLAMANTE-PRINCIPAL-SIMULACRO", Text(await service.ExportAsync(principal, new(ComplaintPdfKind.LIST))));
    }
    [Fact] public async Task NoEightyEventOrFiveActionLimit()
    {
        await AllowAudit(); await Change(db => { for (var i = 0; i < 83; i++) { db.AuditLogs.Add(new() { EntityType = nameof(ComplaintAction), EntityId = action, Action = "QA", Details = "HISTORIA-EXTENSA-" + i }); db.ComplaintActions.Add(new() { Id = Guid.NewGuid(), ComplaintId = complaint, Description = "ACCION-EXTENSA-" + i }); } return Task.CompletedTask; });
        var t = Text(await service.ExportAsync(principal, Request(ComplaintPdfKind.DOSSIER))); Assert.Contains("HISTORIA-EXTENSA-82", t); Assert.Contains("Eventos relacionados: 86", t); Assert.Contains("ACCION-EXTENSA-82", t); Assert.Contains("Acciones incluidas: 86", t);
    }
    [Fact] public async Task MissingDatesNamesAndActionsAreExplicitNotInvented()
    {
        await Change(async db => { var c = await db.Complaints.SingleAsync(x => x.Id == other); c.Date = DateTime.MinValue; c.Status = ComplaintStatus.CLOSED; c.ClosedByUserId = Guid.NewGuid(); db.ComplaintActions.RemoveRange(await db.ComplaintActions.Where(x => x.ComplaintId == other).ToListAsync()); });
        var t = Text(await service.ExportAsync(principal, new(ComplaintPdfKind.DOSSIER, other)));
        Assert.Contains("No consta (fecha sin informar)", t); Assert.Contains("Cuenta no localizada", t); Assert.Contains("No constan acciones estructuradas", t); Assert.Contains("Cierre registrado: No consta", t); Assert.DoesNotContain("01/01/0001", t); Assert.DoesNotContain("Sistema", t);
    }
    [Fact] public async Task CrossComplaintAndMissingRecordsAreRejected()
    {
        await Assert.ThrowsAsync<DocumentWorkflowException>(() => service.ExportAsync(principal, new(ComplaintPdfKind.ACTION, other, action)));
        await Assert.ThrowsAsync<DocumentWorkflowException>(() => service.ExportAsync(principal, new(ComplaintPdfKind.DOSSIER, Guid.NewGuid())));
        await Assert.ThrowsAsync<DocumentWorkflowException>(() => service.ExportAsync(principal, new(ComplaintPdfKind.ACTION, complaint, Guid.NewGuid())));
    }
    [Fact] public async Task InvalidScopesRejectedBeforeRendering()
    {
        foreach (var r in new[] { new ComplaintPdfRequest((ComplaintPdfKind)999), new(ComplaintPdfKind.LIST, complaint), new(ComplaintPdfKind.LIST, ActionId: action), new(ComplaintPdfKind.DOSSIER), new(ComplaintPdfKind.DOSSIER, Guid.Empty), new(ComplaintPdfKind.DOSSIER, complaint, action), new(ComplaintPdfKind.ACTION, complaint), new(ComplaintPdfKind.ACTION, complaint, Guid.Empty), new(ComplaintPdfKind.DOSSIER, complaint, Search: "bad"), new(ComplaintPdfKind.LIST, Search: new string('x', 501)) }) await Assert.ThrowsAsync<DocumentWorkflowException>(() => service.ExportAsync(principal, r));
        Assert.Equal(0, renderer.Calls);
    }
    [Fact] public async Task SnapshotDoesNotChangeDuringRendering()
    {
        renderer.Before = () => Change(async db => (await db.Complaints.SingleAsync(x => x.Id == complaint)).Description = "LATER-CHANGE-QA").GetAwaiter().GetResult();
        var t = Text(await service.ExportAsync(principal, Request(ComplaintPdfKind.DOSSIER))); Assert.Contains("Retraso citometría SIMULACRO", t); Assert.DoesNotContain("LATER-CHANGE-QA", t);
    }
    [Fact] public async Task LongUnicodeTextAndInstitutionAreNotTruncated()
    {
        var longText = string.Join("\n", Enumerable.Repeat("Análisis de citometría: investigación y comunicación del simulacro.", 55)) + " FIN-NARRATIVA-QA";
        await Change(async db => { (await db.Complaints.SingleAsync(x => x.Id == complaint)).Description = longText; (await db.SystemSettings.SingleAsync(x => x.Key == "Laboratory.OrganizationName")).Value = new string('L', 300) + " FIN-CENTRO-QA"; });
        var r = await service.ExportAsync(principal, Request(ComplaintPdfKind.DOSSIER)); Assert.Contains("FIN-NARRATIVA-QA", Text(r)); Assert.Contains("FIN-CENTRO-QA", Text(r)); using var stream = new MemoryStream(r.Bytes); using var pdf = PdfReader.Open(stream, PdfDocumentOpenMode.Import); Assert.True(pdf.PageCount >= 4);
    }
    private async Task AllowAudit() => await Change(db => { db.RolePermissions.Add(new() { RoleId = role, Section = "Audit", CanRead = true, CanPrint = true }); return Task.CompletedTask; });
    private static ClaimsPrincipal Principal(Guid id) => new(new ClaimsIdentity(new[] { new Claim(ClaimTypes.NameIdentifier, id.ToString()), new Claim(ClaimTypes.Name, "QA") }, "QA"));
    private static string Text(ComplaintPdfResult r) => string.Join("\n", r.Report.Sections.SelectMany(s => s.Fields).Select(f => f.Label + "\n" + f.Value));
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
    private sealed class Keys : IAuditIntegrityKeyProvider { public bool Fail; public byte[] PrimaryKey => Fail ? throw new InvalidOperationException("QA audit failure") : Enumerable.Repeat((byte)71, 32).ToArray(); public IReadOnlyList<byte[]> VerificationKeys => new[] { PrimaryKey }; }
    private sealed class Factory(DbContextOptions<QmsDbContext> options, Keys keys) : IDbContextFactory<QmsDbContext> { public QmsDbContext CreateDbContext() => new(options, keys); }
    private sealed class Renderer : IComplaintPdfRenderer { public Action? Before; public int Calls; public byte[] Render(ControlledRecordReport r) { Calls++; Before?.Invoke(); return new ControlledRecordPdfService().Create(r); } }
    public void Dispose() { users.Dispose(); identity.Dispose(); connection.Dispose(); }
}

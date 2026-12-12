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

public sealed class DocumentCataloguePdfExportTests : IDisposable
{
    private readonly SqliteConnection connection = new("Data Source=:memory:");
    private readonly DbContextOptions<QmsDbContext> options;
    private readonly QmsDbContext identity;
    private readonly UserManager<ApplicationUser> users;
    private readonly Keys keys = new(); private readonly Renderer renderer = new();
    private readonly Guid actor = Guid.NewGuid(), reader = Guid.NewGuid(), role = Guid.NewGuid();
    private readonly Guid document = Guid.NewGuid(), obsolete = Guid.NewGuid(), retired = Guid.NewGuid(), deleted = Guid.NewGuid(), childDoc = Guid.NewGuid(), version = Guid.NewGuid(), oldVersion = Guid.NewGuid(), candidate = Guid.NewGuid(), folder = Guid.NewGuid(), childFolder = Guid.NewGuid(), type = Guid.NewGuid();
    private readonly ClaimsPrincipal principal, readPrincipal;
    private readonly DocumentCataloguePdfExportService service;
    public DocumentCataloguePdfExportTests()
    {
        connection.Open(); options = new DbContextOptionsBuilder<QmsDbContext>().UseSqlite(connection).Options; identity = new(options, keys); identity.Database.EnsureCreated();
        users = new(new UserStore<ApplicationUser, ApplicationRole, QmsDbContext, Guid>(identity), Options.Create(new IdentityOptions()), new PasswordHasher<ApplicationUser>(), [], [], new UpperInvariantLookupNormalizer(), new IdentityErrorDescriber(), null!, NullLogger<UserManager<ApplicationUser>>.Instance);
        foreach (var id in new[] { actor, reader }) Assert.True(users.CreateAsync(new() { Id = id, UserName = "qa-" + id, FullName = "Emisor QA - SIMULACRO", IsActive = true }, "Only-QA-NotReal123!").GetAwaiter().GetResult().Succeeded);
        var rr = Guid.NewGuid(); identity.Roles.AddRange(new() { Id = role, Name = "Documental QA", NormalizedName = "DOCUMENTAL QA" }, new() { Id = rr, Name = "Lector QA", NormalizedName = "LECTOR QA" });
        identity.UserRoles.AddRange(new() { UserId = actor, RoleId = role }, new() { UserId = reader, RoleId = rr });
        identity.RolePermissions.AddRange(new() { RoleId = role, Section = "Documents", CanRead = true, CanPrint = true }, new() { RoleId = rr, Section = "Documents", CanRead = true });
        identity.SystemSettings.Add(new() { Key = "Laboratory.OrganizationName", Value = "LABORATORIO QA - SIMULACRO" });
        identity.Folders.AddRange(new() { Id = folder, Name = "CARPETA-EXACTA-QA" }, new() { Id = childFolder, Name = "SUBCARPETA-QA", ParentFolderId = folder });
        identity.DocumentTypes.Add(new() { Id = type, TypeCode = "INF-VAL-QA", Name = "Informe de validación/verificación QA" });
        identity.Documents.AddRange(
            new() { Id = document, DocCode = "DOC-CITO-QA", Title = "Estudio citométrico SIMULACRO", DocumentTypeId = type, FolderId = folder, Area = "AREA-QA", Process = "PROCESO-QA", OwnerUserId = actor, Status = DocumentStatus.APPROVED, ReviewIntervalMonths = 6, NextReviewDue = new(2027, 1, 1), CreatedAt = new(2026, 1, 1), UpdatedAt = new(2026, 9, 1) },
            new() { Id = obsolete, DocCode = "OBSOLETO-QA", Title = "TITULO-OBSOLETO-QA", FolderId = folder, Status = DocumentStatus.OBSOLETE },
            new() { Id = retired, DocCode = "RETIRADO-QA", Title = "TITULO-RETIRADO-QA", Status = DocumentStatus.RETIRED },
            new() { Id = deleted, DocCode = "PAPELERA-PRIVADA-QA", Title = "TITULO-PAPELERA-QA", IsDeleted = true },
            new() { Id = childDoc, DocCode = "DOC-HIJO-QA", Title = "TITULO-HIJO-QA", FolderId = childFolder });
        identity.DocumentVersions.AddRange(
            new() { Id = version, DocumentId = document, VersionLabel = "2.1", VersionMajor = 2, VersionMinor = 1, ChangeSummary = "CAMBIO-ACTUAL-QA", CreatedByUserId = actor, CreatedAt = new(2026, 9, 1), EffectiveFrom = new(2026, 10, 1), UrgentValidUntil = new(2026, 10, 15), ApprovedByUserId = reader, ApprovalDate = new(2026, 9, 15), Sha256 = new('A', 64), MimeType = "application/pdf", IsCurrent = true, LocalFilePath = "C:\\RUTA-PRIVADA-NO-EXISTENTE\\archivo.pdf", CloudFileId = "CLOUD-SECRETO-QA", CloudEtag = "ETAG-SECRETO-QA", FileName = "FILENAME-PRIVADO-QA" },
            new() { Id = oldVersion, DocumentId = document, VersionLabel = "1.0", CreatedAt = new(2026, 1, 1), ChangeSummary = "CAMBIO-HISTORICO-QA" },
            new() { Id = candidate, DocumentId = document, VersionLabel = "3.0", IsCandidate = true, CreatedAt = new(2026, 10, 20), ChangeSummary = "CAMBIO-CANDIDATO-QA" },
            new() { Id = Guid.NewGuid(), DocumentId = childDoc, VersionLabel = "HIJO-VERSION-PRIVADA-QA", ChangeSummary = "CAMBIO-AJENO-QA" });
        identity.SaveChanges(); principal = Principal(actor); readPrincipal = Principal(reader);
        var factory = new Factory(options, keys); service = new(factory, new(factory, new PermissionService(identity, null!, users)), renderer);
    }
    [Theory][InlineData(false)][InlineData(true)] public async Task RequiresReadPrintAndRejectsForgedAdmin(bool single)
    {
        var forged = new ClaimsPrincipal(new ClaimsIdentity(readPrincipal.Claims.Append(new Claim(ClaimTypes.Role,"Administrador")),"QA"));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ExportAsync(forged, documentId: single ? document : null));
        await Change(async db => (await db.RolePermissions.SingleAsync(p => p.RoleId == role)).CanRead = false);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ExportAsync(principal, documentId: single ? document : null)); Assert.Equal(0,renderer.Calls);
    }
    [Theory][InlineData(false)][InlineData(true)] public async Task AnonymousInactiveAndLockedAccountsBlocked(bool single)
    {
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ExportAsync(new ClaimsPrincipal(), documentId: single ? document : null));
        await Change(async db => (await db.Users.SingleAsync(u => u.Id == actor)).IsActive = false);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ExportAsync(principal, documentId: single ? document : null));
        await Change(async db => { var u = await db.Users.SingleAsync(u => u.Id == actor); u.IsActive = true; u.LockoutEnabled = true; u.LockoutEnd = DateTimeOffset.UtcNow.AddHours(1); });
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ExportAsync(principal, documentId: single ? document : null)); Assert.Equal(0,renderer.Calls);
    }
    [Theory][InlineData(false)][InlineData(true)] public async Task RevocationDuringRenderBlocksDelivery(bool single)
    {
        renderer.Before = () => Change(async db => (await db.RolePermissions.SingleAsync(p => p.RoleId == role)).CanPrint = false).GetAwaiter().GetResult();
        await Assert.ThrowsAsync<DocumentWorkflowException>(() => service.ExportAsync(principal, documentId: single ? document : null)); Assert.Equal(0,Count());
    }
    [Theory][InlineData(false)][InlineData(true)] public async Task LockDuringRenderBlocksDelivery(bool single)
    {
        renderer.Before = () => Change(async db => { var u = await db.Users.SingleAsync(u => u.Id == actor); u.LockoutEnabled = true; u.LockoutEnd = DateTimeOffset.UtcNow.AddHours(1); }).GetAwaiter().GetResult();
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ExportAsync(principal, documentId: single ? document : null)); Assert.Equal(0,Count());
    }
    [Theory][InlineData(false)][InlineData(true)] public async Task AuditFailureDoesNotDeliverOrChangeSource(bool single)
    {
        var before = BusinessHash(); keys.Fail = true; await Assert.ThrowsAnyAsync<Exception>(() => service.ExportAsync(principal, documentId: single ? document : null)); keys.Fail = false; Assert.Equal(before,BusinessHash()); Assert.Equal(0,Count());
    }
    [Theory][InlineData(false)][InlineData(true)] public async Task ExportIsReadOnlyAuditedAndRenders(bool single)
    {
        var before = BusinessHash(); var result = await service.ExportAsync(principal, documentId: single ? document : null); Assert.Equal(before,BusinessHash());
        using var stream = new MemoryStream(result.Bytes); using var pdf = PdfReader.Open(stream,PdfDocumentOpenMode.Import); Assert.True(pdf.PageCount > 0);
        await using var db = Db(); var a = await db.AuditLogs.SingleAsync(); Assert.Equal("EXPORT_DOCUMENT_CATALOGUE_PDF",a.Action); Assert.Equal(single ? document : Guid.Empty,a.EntityId);
        Assert.Contains(result.SnapshotHash,a.Reason); Assert.Contains(Convert.ToHexString(SHA256.HashData(result.Bytes)),a.Reason); Assert.True((await AuditChainIntegrityService.VerifyAsync(db,keys)).IsValid);
        if (Environment.GetEnvironmentVariable("QMS_DOCUMENT_CATALOGUE_PDF_QA_DIR") is { } dir) { Directory.CreateDirectory(dir); await File.WriteAllBytesAsync(Path.Combine(dir,single ? "catalogo-ficha.pdf" : "catalogo-listado.pdf"),result.Bytes); }
    }
    [Fact] public async Task IndividualIncludesAllFunctionalMetadataAndAllVersionsButNoStorageSecrets()
    {
        var t = Text(await service.ExportAsync(principal,documentId:document));
        foreach (var s in new[] { "DOC-CITO-QA", "Estudio citométrico SIMULACRO", "Informe de validación/verificación QA", "CARPETA-EXACTA-QA", "AREA-QA", "PROCESO-QA", "APPROVED", "meses): 6", "01/01/2027", "01/01/2026", "01/09/2026", "01/10/2026", "15/10/2026", "15/09/2026", "CAMBIO-ACTUAL-QA", "CAMBIO-HISTORICO-QA", "CAMBIO-CANDIDATO-QA", "mayor/menor: 2/1", "Actual: Sí; candidata: No", "Actual: No; candidata: Sí", "application/pdf", new string('A',64), reader.ToString(), version.ToString(), oldVersion.ToString(), candidate.ToString() }) Assert.Contains(s,t);
        foreach (var s in new[] { "RUTA-PRIVADA", "CLOUD-SECRETO", "ETAG-SECRETO", "FILENAME-PRIVADO", "PasswordHash", "SecurityStamp", "RowVersion", "CAMBIO-AJENO-QA", "HIJO-VERSION-PRIVADA-QA", "TITULO-PAPELERA-QA" }) Assert.DoesNotContain(s,t);
        Assert.Contains("SHA-256 registrado, NO verificado",t); Assert.Contains("No abre ni verifica archivos",t);
    }
    [Fact] public async Task FiltersUseExactFolderNoDescendantsAndCaseInsensitiveSearch()
    {
        var t = Text(await service.ExportAsync(principal,new(folder,"cItOmÉTrIcO"))); Assert.Contains("DOC-CITO-QA",t); Assert.DoesNotContain("DOC-HIJO-QA",t); Assert.DoesNotContain("OBSOLETO-QA",t); Assert.Contains("Registros: 1",t);
        t = Text(await service.ExportAsync(principal,new(folder,"doc-cito"))); Assert.Contains("Registros: 1",t);
        t = Text(await service.ExportAsync(principal,new(childFolder))); Assert.Contains("DOC-HIJO-QA",t); Assert.DoesNotContain("DOC-CITO-QA",t);
    }
    [Fact] public async Task ObsoleteToggleDoesNotExcludeRetiredOrIncludePaperbin()
    {
        var t = Text(await service.ExportAsync(principal)); Assert.DoesNotContain("TITULO-OBSOLETO-QA",t); Assert.Contains("TITULO-RETIRADO-QA",t); Assert.Contains("Registros: 3",t);
        t = Text(await service.ExportAsync(principal,new(IncludeObsolete:true))); Assert.Contains("TITULO-OBSOLETO-QA",t); Assert.Contains("Registros: 4",t); Assert.DoesNotContain("TITULO-PAPELERA-QA",t);
        t = Text(await service.ExportAsync(principal,documentId:obsolete)); Assert.Contains("OBSOLETE",t);
    }
    [Fact] public async Task ListDoesNotDiscloseNonCurrentVersionMetadata()
    {
        var t = Text(await service.ExportAsync(principal)); Assert.Contains(version.ToString(),t); Assert.DoesNotContain("CAMBIO-HISTORICO-QA",t); Assert.DoesNotContain(oldVersion.ToString(),t); Assert.DoesNotContain(candidate.ToString(),t); Assert.DoesNotContain("CAMBIO-ACTUAL-QA",t);
    }
    [Fact] public async Task MultipleCurrentAndCurrentCandidateFlagsAreExplicitNotRepaired()
    {
        await Change(async db => { var v = await db.DocumentVersions.SingleAsync(v => v.Id == candidate); v.IsCurrent = true; });
        var before = BusinessHash(); var t = Text(await service.ExportAsync(principal,documentId:document)); Assert.Contains("varias versiones marcadas actuales",t); Assert.Contains("actual y candidata",t); Assert.Contains("Etiqueta: 3.0",t); Assert.Equal(before,BusinessHash());
    }
    [Fact] public async Task NoCurrentDoesNotFallbackToNewestVersion()
    {
        await Change(async db => (await db.DocumentVersions.SingleAsync(v => v.Id == version)).IsCurrent = false);
        var t = Text(await service.ExportAsync(principal,documentId:document)); Assert.Contains("Sin versión marcada actual",t); Assert.Contains("CAMBIO-CANDIDATO-QA",t);
        t = Text(await service.ExportAsync(principal)); Assert.DoesNotContain(candidate.ToString(),t);
    }
    [Fact] public async Task NullsDatesAndEmptySelectionAreExplicit()
    {
        await Change(async db => { var d = await db.Documents.SingleAsync(d => d.Id == retired); d.CreatedAt = DateTime.MinValue; d.UpdatedAt = DateTime.MinValue; });
        var t = Text(await service.ExportAsync(principal,documentId:retired)); Assert.Contains("No constan versiones",t); Assert.Contains("Intervalo de revisión guardado (meses): No consta",t); Assert.Contains("No consta (fecha sin informar)",t); Assert.DoesNotContain("01/01/0001",t);
        t = Text(await service.ExportAsync(principal,new(Search:"NO-COINCIDE-123"))); Assert.Contains("Registros: 0",t); Assert.Contains("No constan documentos con el filtro",t);
    }
    [Fact] public async Task InvalidMixedMissingAndPaperbinScopesRejected()
    {
        await Assert.ThrowsAsync<DocumentWorkflowException>(() => service.ExportAsync(principal,documentId:Guid.Empty));
        await Assert.ThrowsAsync<DocumentWorkflowException>(() => service.ExportAsync(principal,new(Guid.Empty)));
        await Assert.ThrowsAsync<DocumentWorkflowException>(() => service.ExportAsync(principal,new(Guid.NewGuid())));
        await Assert.ThrowsAsync<DocumentWorkflowException>(() => service.ExportAsync(principal,documentId:Guid.NewGuid()));
        await Assert.ThrowsAsync<DocumentWorkflowException>(() => service.ExportAsync(principal,documentId:deleted));
        await Assert.ThrowsAsync<DocumentWorkflowException>(() => service.ExportAsync(principal,new(Search:"x"),document)); Assert.Equal(0,renderer.Calls);
    }
    [Fact] public async Task SnapshotStableIfMetadataChangesDuringRendering()
    {
        renderer.Before = () => Change(async db => { (await db.Documents.SingleAsync(d => d.Id == document)).Title = "TITULO-POSTERIOR-QA"; (await db.DocumentVersions.SingleAsync(v => v.Id == version)).ChangeSummary = "CAMBIO-POSTERIOR-QA"; }).GetAwaiter().GetResult();
        var t = Text(await service.ExportAsync(principal,documentId:document)); Assert.Contains("Estudio citométrico SIMULACRO",t); Assert.Contains("CAMBIO-ACTUAL-QA",t); Assert.DoesNotContain("POSTERIOR-QA",t);
    }
    [Fact] public async Task MoreThanFiveHundredDocumentsAndVersionsAreNotTruncated()
    {
        await Change(db => { for (var i = 0; i < 502; i++) { db.Documents.Add(new() { Id = Guid.NewGuid(), DocCode = "FILA-CATALOGO-QA-" + i, Title = "Titulo" }); db.DocumentVersions.Add(new() { Id = Guid.NewGuid(), DocumentId = document, VersionLabel = "HISTORICA-QA-"+i, ChangeSummary = "HISTORIAL-QA-"+i }); } return Task.CompletedTask; });
        var list = await service.ExportAsync(principal); Assert.Contains("Registros: 505",Text(list)); Assert.Contains("FILA-CATALOGO-QA-501",Text(list));
        var item = await service.ExportAsync(principal,documentId:document); Assert.Contains("HISTORIAL-QA-501",Text(item));
    }
    [Fact] public async Task LongUnicodeChangeSummaryIsPreservedAndPaginates()
    {
        await Change(async db => (await db.DocumentVersions.SingleAsync(v => v.Id == version)).ChangeSummary = string.Join("\n",Enumerable.Repeat("Cambio de documentación y verificación citométrica del simulacro.",70)) + "\nFIN-HISTORIAL-LARGO-QA");
        var r = await service.ExportAsync(principal,documentId:document); Assert.Contains("FIN-HISTORIAL-LARGO-QA",Text(r)); using var stream = new MemoryStream(r.Bytes); using var pdf = PdfReader.Open(stream,PdfDocumentOpenMode.Import); Assert.True(pdf.PageCount > 2);
    }
    private static ClaimsPrincipal Principal(Guid id) => new(new ClaimsIdentity(new[] { new Claim(ClaimTypes.NameIdentifier,id.ToString()),new Claim(ClaimTypes.Name,"QA") },"QA"));
    private static string Text(DocumentCataloguePdfResult r) => string.Join("\n",r.Report.Sections.SelectMany(s => s.Fields).Select(f => f.Label + "\n" + f.Value));
    private QmsDbContext Db() => new(options,keys);
    private int Count() { using var db = Db(); return db.AuditLogs.Count(); }
    private async Task Change(Func<QmsDbContext,Task> f) { await using var db = Db(); await f(db); await db.SaveChangesAsync(); }
    private string BusinessHash()
    {
        using var cmd = connection.CreateCommand(); cmd.CommandText = "SELECT name FROM sqlite_master WHERE type='table' AND name NOT LIKE 'sqlite_%' AND name NOT IN ('AuditLogs','AuditChainLinks') ORDER BY name"; var names = new List<string>(); using(var r = cmd.ExecuteReader()) while(r.Read()) names.Add(r.GetString(0)); var b = new StringBuilder();
        foreach(var n in names) { cmd.CommandText = "SELECT * FROM \""+n.Replace("\"","\"\"")+"\""; var rows = new List<string>(); using var r = cmd.ExecuteReader(); while(r.Read()) { var v = new object[r.FieldCount]; r.GetValues(v); rows.Add(JsonSerializer.Serialize(v)); } b.Append(n).AppendJoin("\n",rows.OrderBy(x => x,StringComparer.Ordinal)); } return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(b.ToString())));
    }
    private sealed class Keys : IAuditIntegrityKeyProvider { public bool Fail; public byte[] PrimaryKey => Fail ? throw new InvalidOperationException("QA audit failure") : Enumerable.Repeat((byte)77,32).ToArray(); public IReadOnlyList<byte[]> VerificationKeys => new[] { PrimaryKey }; }
    private sealed class Factory(DbContextOptions<QmsDbContext> options, Keys keys) : IDbContextFactory<QmsDbContext> { public QmsDbContext CreateDbContext() => new(options,keys); }
    private sealed class Renderer : IDocumentCataloguePdfRenderer { public Action? Before; public int Calls; public byte[] Render(ControlledRecordReport report) { Calls++; Before?.Invoke(); return new ControlledRecordPdfService().Create(report); } }
    public void Dispose() { users.Dispose(); identity.Dispose(); connection.Dispose(); }
}

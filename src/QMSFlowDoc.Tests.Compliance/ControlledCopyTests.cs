using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using PdfSharp.Pdf.IO;
using QMSFlowDoc.Application.Services.Identity;
using QMSFlowDoc.DocumentStorage;
using QMSFlowDoc.Domain.Entities;
using QMSFlowDoc.Domain.Identity;
using QMSFlowDoc.Infrastructure.Persistence;
using QMSFlowDoc.Web.Controllers;
using QMSFlowDoc.Web.Services;

namespace QMSFlowDoc.Tests.Compliance;

public sealed class ControlledCopyTests : IDisposable
{
    private const string Password = "QA-Only-NotARealCredential123!";
    private readonly SqliteConnection connection = new("Data Source=:memory:");
    private readonly DbContextOptions<QmsDbContext> options;
    private readonly QmsDbContext identityDb;
    private readonly UserManager<ApplicationUser> users;
    private readonly ApplicationUser quality = Account("quality.qa", "Calidad QA"), custodian = Account("custodian.qa", "Custodio QA"), visitor = Account("visitor.qa", "Visitante QA");
    private readonly Guid staffId = Guid.NewGuid(), docId = Guid.NewGuid(), versionId = Guid.NewGuid();
    private readonly ClaimsPrincipal manager, holder, stranger;
    private readonly Permissions permissions;
    private readonly Storage storage;
    private readonly ControlledCopyService service;
    private readonly ControlledRecordAccessService access;
    private readonly ControlledCopyPdfService pdf = new();
    public ControlledCopyTests()
    {
        connection.Open(); options = new DbContextOptionsBuilder<QmsDbContext>().UseSqlite(connection).Options; identityDb = new(options); identityDb.Database.EnsureCreated();
        users = new(new UserStore<ApplicationUser, ApplicationRole, QmsDbContext, Guid>(identityDb), Options.Create(new IdentityOptions()), new PasswordHasher<ApplicationUser>(), [], [], new UpperInvariantLookupNormalizer(), new IdentityErrorDescriber(), null!, NullLogger<UserManager<ApplicationUser>>.Instance);
        foreach (var u in new[] { quality, custodian, visitor }) Assert.True(users.CreateAsync(u, Password).GetAwaiter().GetResult().Succeeded);
        identityDb.StaffProfiles.Add(new() { Id = staffId, UserId = custodian.Id, Department = "Citometría", PositionTitle = "TEL" });
        var original = new ControlledRecordPdfService().Create(new("SIMULACRO", "FUENTE-QA", "Fuente original de prueba", "Vigente QA", "1.0", "QA", new[] { new ControlledRecordSection("QA", "Contenido original", new[] { new ControlledRecordField("Texto sin pérdida", "FUENTE ORIGINAL QA · CONTENIDO FINAL PRESERVADO") }) }));
        storage = new(original);
        var doc = new Document { Id = docId, DocCode = "PNT-QA-001", Title = "Fuente de copias - SIMULACRO", Status = DocumentStatus.APPROVED, NextReviewDue = DateTime.Today.AddYears(1) };
        doc.Versions.Add(new() { Id = versionId, DocumentId = docId, VersionLabel = "1.0", IsCurrent = true, MimeType = "application/pdf", FileName = "fuente-qa.pdf", LocalFilePath = "solo-memoria/fuente-qa.pdf", Sha256 = Convert.ToHexString(SHA256.HashData(original)), ApprovedByUserId = quality.Id, ApprovalDate = DateTime.UtcNow.AddDays(-1), EffectiveFrom = DateTime.UtcNow.AddHours(-1) });
        identityDb.Documents.Add(doc); identityDb.SaveChanges(); manager = Principal(quality); holder = Principal(custodian); stranger = Principal(visitor);
        permissions = new(quality.Id); var factory = new Factory(options); access = new(factory, permissions); service = new(factory, access, users, storage, pdf);
    }
    [Fact]
    public async Task UrgentCopiesNeedEndDateWithinSourceValidityAndExpiredSourceBlocksIssue()
    {
        await using (var db=new QmsDbContext(options)) { (await db.DocumentVersions.SingleAsync()).UrgentValidUntil=DateTime.Today.AddMonths(2); await db.SaveChangesAsync(); }
        await Assert.ThrowsAsync<ControlledRecordValidationException>(()=>service.SaveAsync(holder,Guid.Empty,Guid.Empty,Request()));
        var p=Request(); p.ValidUntil=DateTime.Today.AddMonths(3); await Assert.ThrowsAsync<ControlledRecordValidationException>(()=>service.SaveAsync(holder,Guid.Empty,Guid.Empty,p));
        p.ValidUntil=DateTime.Today.AddMonths(2); var c=await service.GetAsync(holder,await service.SaveAsync(holder,Guid.Empty,Guid.Empty,p));
        await service.AuthoriseAsync(manager,c.Id,c.RevisionToken,"QA autorización temporal dentro de vigencia",Password); c=await service.GetAsync(holder,c.Id);
        await using (var db=new QmsDbContext(options)) { (await db.DocumentVersions.SingleAsync()).UrgentValidUntil=DateTime.Today.AddDays(-1); await db.SaveChangesAsync(); }
        Assert.Contains("urgente",(await service.WarningsAsync(holder))[c.Id]); await Assert.ThrowsAsync<ControlledRecordValidationException>(()=>service.GenerateCopyAsync(holder,c.Id,c.RevisionToken,Password));
        await Assert.ThrowsAsync<ControlledRecordValidationException>(()=>service.SaveAsync(holder,Guid.Empty,Guid.Empty,p));
    }
    [Fact]
    public async Task PageLoadQueriesWorkAndNewRequestsDoNotIssuePaper()
    {
        Assert.Empty(await service.ListAsync(holder)); Assert.Single(await service.DocumentsAsync(holder)); Assert.Equal("Custodio QA", Assert.Single(await service.StaffAsync(holder)).Label);
        var c = await RequestAsync(); Assert.Equal(ControlledCopyStatus.REQUESTED, c.Status); Assert.Null(c.GeneratedAt); Assert.StartsWith("CC-", c.CopyNumber); Assert.Equal("Custodio QA", c.CustodianName);
        await Assert.ThrowsAsync<ControlledRecordValidationException>(() => service.GenerateCopyAsync(holder, c.Id, c.RevisionToken, Password));
    }
    [Fact]
    public async Task OnlyRequesterOrCustodyCanEditPendingRequests()
    {
        var c = await RequestAsync(); await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.SaveAsync(stranger, c.Id, c.RevisionToken, Request()));
        await service.SaveAsync(manager, c.Id, c.RevisionToken, Request()); c = await service.GetAsync(holder, c.Id);
        await service.AuthoriseAsync(manager, c.Id, c.RevisionToken, "Necesidad y ubicación comprobadas", Password); c = await service.GetAsync(holder, c.Id);
        await Assert.ThrowsAsync<ControlledRecordValidationException>(() => service.SaveAsync(holder, c.Id, c.RevisionToken, Request()));
    }
    [Fact]
    public async Task AuthorisationNeedsCurrentPermissionsAndValidPassword()
    {
        var c = await RequestAsync(); await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.AuthoriseAsync(holder, c.Id, c.RevisionToken, "Autorizar", Password));
        await Assert.ThrowsAsync<ControlledRecordValidationException>(() => service.AuthoriseAsync(manager, c.Id, c.RevisionToken, "Autorizar", "incorrecta"));
        permissions.Manage = false; await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.AuthoriseAsync(manager, c.Id, c.RevisionToken, "Autorizar", Password));
    }
    [Theory]
    [InlineData("draft")]
    [InlineData("obsolete")]
    [InlineData("deleted")]
    [InlineData("future")]
    [InlineData("unapproved")]
    [InlineData("overdue")]
    [InlineData("future-approval")]
    [InlineData("effect-before-approval")]
    public async Task InvalidSourcesCannotBeAuthorised(string kind)
    {
        var c = await RequestAsync(); await using (var db = new QmsDbContext(options))
        {
            var d = await db.Documents.SingleAsync(); var v = await db.DocumentVersions.SingleAsync();
            if (kind == "draft") d.Status = DocumentStatus.DRAFT; if (kind == "obsolete") d.Status = DocumentStatus.OBSOLETE; if (kind == "deleted") d.IsDeleted = true;
            if (kind == "future") v.EffectiveFrom = DateTime.UtcNow.AddDays(1); if (kind == "unapproved") v.ApprovalDate = null; if (kind == "overdue") d.NextReviewDue = DateTime.Today.AddDays(-1); await db.SaveChangesAsync();
            if (kind == "future-approval") v.ApprovalDate = DateTime.UtcNow.AddDays(1);
            if (kind == "effect-before-approval") v.EffectiveFrom = v.ApprovalDate!.Value.AddHours(-1);
            await db.SaveChangesAsync();
        }
        await Assert.ThrowsAsync<ControlledRecordValidationException>(() => service.AuthoriseAsync(manager, c.Id, c.RevisionToken, "Comprobar", Password));
    }
    [Fact]
    public async Task TemporaryCopiesNeedConsistentDatesAndActiveCustodian()
    {
        var p = Request(); p.ValidUntil = DateTime.Today.AddDays(1); await Assert.ThrowsAsync<ControlledRecordValidationException>(() => service.SaveAsync(holder, Guid.Empty, Guid.Empty, p));
        await using var db = new QmsDbContext(options); (await db.StaffProfiles.SingleAsync()).IsActive = false; await db.SaveChangesAsync();
        await Assert.ThrowsAsync<ControlledRecordValidationException>(() => service.SaveAsync(holder, Guid.Empty, Guid.Empty, Request()));
    }
    [Fact]
    public async Task SourceFileHashIsCheckedBeforeIssuingAndFailureDoesNotChangeState()
    {
        var c = await AuthorisedAsync(); storage.Content = new byte[] { 1, 2, 3 };
        await Assert.ThrowsAsync<ControlledRecordValidationException>(() => service.GenerateCopyAsync(holder, c.Id, c.RevisionToken, Password));
        c = await service.GetAsync(holder, c.Id); Assert.Equal(ControlledCopyStatus.AUTHORISED, c.Status); Assert.Null(c.GeneratedAt);
    }
    [Fact]
    public async Task IssueRequiresBothPrintPermissionsAndCustodyAndOnlyHappensOnce()
    {
        var c = await AuthorisedAsync(); permissions.DocumentPrint = false;
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.GenerateCopyAsync(holder, c.Id, c.RevisionToken, Password)); permissions.DocumentPrint = true; permissions.ControlPrint = false;
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.GenerateCopyAsync(holder, c.Id, c.RevisionToken, Password)); permissions.ControlPrint = true;
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.GenerateCopyAsync(stranger, c.Id, c.RevisionToken, Password));
        var bytes = await service.GenerateCopyAsync(holder, c.Id, c.RevisionToken, Password); Assert.NotEmpty(bytes); var next = await service.GetAsync(holder, c.Id);
        Assert.Equal(ControlledCopyStatus.AWAITING_PLACEMENT, next.Status); Assert.Null(next.PrintedOn); Assert.Equal(Convert.ToHexString(SHA256.HashData(bytes)), next.GeneratedPdfSha256);
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => service.GenerateCopyAsync(holder, c.Id, c.RevisionToken, Password));
        await Assert.ThrowsAsync<ControlledRecordValidationException>(() => service.GenerateCopyAsync(holder, next.Id, next.RevisionToken, Password));
    }
    [Fact]
    public async Task PlacementIsSeparateAndRequiresActualPrintDateAndCurrentSource()
    {
        var c = await IssuedAsync(); await Assert.ThrowsAsync<ControlledRecordValidationException>(() => service.ConfirmPlacementAsync(holder, c.Id, c.RevisionToken, DateTime.Today.AddDays(1), "Colocada", Password));
        await service.ConfirmPlacementAsync(holder, c.Id, c.RevisionToken, DateTime.Today, "Impresión única y ubicación/custodia comprobadas", Password);
        c = await service.GetAsync(holder, c.Id); Assert.Equal(ControlledCopyStatus.ACTIVE, c.Status); Assert.NotNull(c.PlacedAt); Assert.NotNull(c.PrintedOn);
    }
    [Fact]
    public async Task ChangingDocumentIdentityOrVersionWarnsAndBlocksPlacement()
    {
        var c = await IssuedAsync(); await using (var db = new QmsDbContext(options)) { (await db.Documents.SingleAsync()).Title = "Otra identidad"; await db.SaveChangesAsync(); }
        Assert.Contains(c.Id, (await service.WarningsAsync(holder)).Keys);
        await Assert.ThrowsAsync<ControlledRecordValidationException>(() => service.ConfirmPlacementAsync(holder, c.Id, c.RevisionToken, DateTime.Today, "Colocar", Password));
    }
    [Fact]
    public async Task ReviewsAreAppendOnlyAndFailedCopyCannotBeRehabilitated()
    {
        var c = await ActiveAsync(); var p = Review(); p.Checks[0].Passed = false; p.Checks[0].Notes = "No está en el puesto autorizado";
        await service.ReviewAsync(holder, c.Id, c.RevisionToken, p, Password); c = await service.GetAsync(holder, c.Id); var original = c.Reviews.Single().DataJson;
        Assert.Equal(ControlledCopyStatus.WITHDRAWAL_REQUIRED, c.Status); Assert.False(c.Reviews.Single().Accepted);
        await service.ReviewAsync(manager, c.Id, c.RevisionToken, Review(), Password); c = await service.GetAsync(holder, c.Id);
        Assert.Equal(2, c.Reviews.Count); Assert.All(c.Reviews, r => Assert.False(r.Accepted)); Assert.Contains(c.Reviews, r => r.DataJson == original);
    }
    [Fact]
    public async Task ReviewCannotAssertConformityAfterSourceWasReplaced()
    {
        var c = await ActiveAsync(); await using (var db = new QmsDbContext(options)) { (await db.DocumentVersions.SingleAsync()).IsCurrent = false; await db.SaveChangesAsync(); }
        await service.ReviewAsync(holder, c.Id, c.RevisionToken, Review(), Password); c = await service.GetAsync(holder, c.Id);
        Assert.False(c.Reviews.Single().Accepted); Assert.Contains("NO USAR", c.Reviews.Single().SourceStateSnapshot);
    }
    [Fact]
    public async Task OverduePhysicalReviewCanBeRenewedWithoutHidingTheOldDeadline()
    {
        var c = await ActiveAsync(); await using (var db = new QmsDbContext(options)) { (await db.ControlledCopies.SingleAsync()).NextReviewOn = DateTime.Today.AddDays(-1); await db.SaveChangesAsync(); }
        Assert.Contains(c.Id, (await service.WarningsAsync(holder)).Keys); c = await service.GetAsync(holder, c.Id);
        await service.ReviewAsync(holder, c.Id, c.RevisionToken, Review(), Password); c = await service.GetAsync(holder, c.Id);
        Assert.True(c.Reviews.Single().Accepted); Assert.Empty(await service.WarningsAsync(holder));
    }
    [Fact]
    public async Task IncompleteChecklistAndBackdatedReviewAreRejected()
    {
        var c = await ActiveAsync(); var p = Review(); p.Checks.RemoveAt(0);
        await Assert.ThrowsAsync<ControlledRecordValidationException>(() => service.ReviewAsync(holder, c.Id, c.RevisionToken, p, Password)); p = Review(); p.OnDate = DateTime.Today.AddDays(-1);
        await Assert.ThrowsAsync<ControlledRecordValidationException>(() => service.ReviewAsync(holder, c.Id, c.RevisionToken, p, Password));
    }
    [Fact]
    public async Task WithdrawalRequiresEvidenceAndDoesNotEraseTheSourceOrHistory()
    {
        var c = await ActiveAsync(); await service.ReviewAsync(holder, c.Id, c.RevisionToken, Review(), Password); c = await service.GetAsync(holder, c.Id);
        await Assert.ThrowsAsync<ControlledRecordValidationException>(() => service.EndAsync(holder, c.Id, c.RevisionToken, ControlledCopyStatus.WITHDRAWN, "Recogida", new(), Password));
        await service.EndAsync(holder, c.Id, c.RevisionToken, ControlledCopyStatus.WITHDRAWN, "Retirada física verificada y archivada como obsoleta", Evidence(), Password); c = await service.GetAsync(holder, c.Id);
        Assert.Equal(ControlledCopyStatus.WITHDRAWN, c.Status); Assert.Single(c.Reviews); Assert.NotNull(c.GeneratedPdfSha256); Assert.NotEmpty(storage.Content);
        await using var db = new QmsDbContext(options); Assert.Single(await db.Documents.ToListAsync()); Assert.NotNull((await db.AuditLogs.SingleAsync(a => a.EntityId == c.Id && a.Action == "WITHDRAWN")).BeforeSnapshot);
    }
    [Fact]
    public async Task AnnulmentNeedsRealAdminAndOnlyAppliesToRequests()
    {
        var c = await RequestAsync(); await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.EndAsync(manager, c.Id, c.RevisionToken, ControlledCopyStatus.ANNULLED, "Errónea", new(), Password));
        var role = new ApplicationRole("Administrador") { Id = Guid.NewGuid(), NormalizedName = "ADMINISTRADOR" }; identityDb.Roles.Add(role); identityDb.UserRoles.Add(new IdentityUserRole<Guid> { RoleId = role.Id, UserId = quality.Id }); await identityDb.SaveChangesAsync();
        await service.EndAsync(manager, c.Id, c.RevisionToken, ControlledCopyStatus.ANNULLED, "Solicitud errónea, conservar historial", new(), Password); Assert.Equal(ControlledCopyStatus.ANNULLED, (await service.GetAsync(holder, c.Id)).Status);
    }
    [Fact]
    public async Task PrintEndpointNoLongerTreatsReadingAsPrintingAndChecksActiveAccount()
    {
        permissions.DocumentPrint = false;
        var controller = new DocumentsController(null!, null!, access, null!, NullLogger<DocumentsController>.Instance) { ControllerContext = new() { HttpContext = new DefaultHttpContext { User = holder } } };
        Assert.IsType<ForbidResult>(await controller.PrintDocument(docId));
        permissions.DocumentPrint = true; await using var db = new QmsDbContext(options); (await db.Users.SingleAsync(u => u.Id == custodian.Id)).IsActive = false; await db.SaveChangesAsync();
        Assert.IsType<ForbidResult>(await controller.PrintDocument(docId)); Assert.IsType<ForbidResult>(await controller.ViewDocument(docId));
    }
    [Fact]
    public async Task RevokedExportAndChangedPasswordAreNotAcceptedFromOldSessions()
    {
        var c = await AuthorisedAsync(); permissions.ControlPrint = false;
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.GetAsync(holder, c.Id, true)); await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.LogExportAsync(holder, c.Id, new byte[] { 1 })); permissions.ControlPrint = true;
        await using var db = new QmsDbContext(options); var u = await db.Users.SingleAsync(u => u.Id == custodian.Id); u.PasswordHash = users.PasswordHasher.HashPassword(u, "QA-New-123!"); await db.SaveChangesAsync();
        await Assert.ThrowsAsync<ControlledRecordValidationException>(() => service.GenerateCopyAsync(holder, c.Id, c.RevisionToken, Password));
    }
    [Fact]
    public async Task PdfWithAnnotationsIsRefusedRatherThanLosingApprovedContent()
    {
        var c = await AuthorisedAsync(); using var source = new MemoryStream(storage.Content); using var document = PdfReader.Open(source, PdfDocumentOpenMode.Modify);
        document.Pages[0].Annotations.Add(new PdfSharp.Pdf.Annotations.PdfTextAnnotation { Contents = "NOTA QA QUE NO DEBE PERDERSE", Rectangle = new PdfSharp.Pdf.PdfRectangle(new PdfSharp.Drawing.XRect(30, 30, 100, 40)) });
        using var output = new MemoryStream(); document.Save(output, false);
        Assert.Throws<ControlledRecordValidationException>(() => pdf.OperationalCopy(c, output.ToArray(), "SIMULACRO"));
    }

    [Fact]
    public async Task OperationalPdfAndRecordAndListAreSeparateAndPrintable()
    {
        var c = await AuthorisedAsync(); var operational = await service.GenerateCopyAsync(holder, c.Id, c.RevisionToken, Password); c = await service.GetAsync(holder, c.Id);
        await service.ConfirmPlacementAsync(holder, c.Id, c.RevisionToken, DateTime.Today, "SIMULACRO: impresión y ubicación verificadas", Password); c = await service.GetAsync(holder, c.Id); await service.ReviewAsync(holder, c.Id, c.RevisionToken, Review(), Password); c = await service.GetAsync(holder, c.Id);
        var outputs = new Dictionary<string, byte[]> { ["copia-operativa.pdf"] = operational, ["copia-seguimiento.pdf"] = pdf.Record(c, "SIMULACRO"), ["copias-listado.pdf"] = pdf.List(new[] { c }, "SIMULACRO", "Solo copia QA ficticia", new Dictionary<Guid, string>()) };
        foreach (var output in outputs) { using var stream = new MemoryStream(output.Value); using var parsed = PdfReader.Open(stream, PdfDocumentOpenMode.Import); Assert.True(parsed.PageCount > 0); var directory = Environment.GetEnvironmentVariable("QMSFLOWDOC_COPIES_QA_DIR"); if (!string.IsNullOrWhiteSpace(directory)) await File.WriteAllBytesAsync(Path.Combine(directory, output.Key), output.Value); }
        await service.LogExportAsync(holder, c.Id, outputs["copia-seguimiento.pdf"]); await using var db = new QmsDbContext(options); Assert.Contains(await db.AuditLogs.ToListAsync(), a => a.Action == "ISSUE_COPY" && a.EntityId == c.Id);
    }
    private ControlledCopyRequest Request() => new() { DocumentVersionId = versionId, CustodianStaffId = staffId, Location = "Puesto QA 1 · carpeta controlada", Reason = "SIMULACRO: acceso de contingencia a la instrucción vigente", WithdrawalProcedure = "Calidad comprueba versión, recoge el ejemplar y documenta retirada", ReviewDueOn = DateTime.Today.AddMonths(1) };
    private static ControlledCopyReviewData Review() => new() { Conclusion = "SIMULACRO: copia verificada físicamente y registro actualizado", Checks = Enum.GetValues<ControlledCopyCheck>().Select(k => new ControlledCopyCheckResult { Kind = k, Passed = true, Notes = "Comprobación QA" }).ToList() };
    private static RestrictedEvidenceReference Evidence() => new() { Code = "EV-RETIRADA-QA", Version = "1", RepositoryReference = "Custodia QA, evidencia ficticia", ApprovedBy = "Calidad QA", ApprovedOn = DateTime.Today, Sha256 = new string('a', 64) };
    [Fact]
    public async Task ArchivedDocumentPreservesCopyHistoryButCannotAuthoriseOrExposeToAnonymous()
    {
        var copy = await RequestAsync();
        await using (var db = new QmsDbContext(options))
        {
            (await db.Documents.SingleAsync(d => d.Id == docId)).IsDeleted = true;
            await db.SaveChangesAsync();
        }
        Assert.Equal(copy.Id, (await service.GetAsync(holder, copy.Id)).Id);
        Assert.Contains(await service.ListAsync(manager), c => c.Id == copy.Id);
        // Section readers may consult the register; authentication and custody checks remain distinct.
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.GetAsync(new ClaimsPrincipal(), copy.Id));
        Assert.Empty(await service.DocumentsAsync(holder));
        await Assert.ThrowsAnyAsync<Exception>(() => service.AuthoriseAsync(manager, copy.Id, copy.RevisionToken, "No debe autorizar fuente archivada", Password));
    }
    private async Task<ControlledCopy> RequestAsync() => await service.GetAsync(holder, await service.SaveAsync(holder, Guid.Empty, Guid.Empty, Request()));
    private async Task<ControlledCopy> AuthorisedAsync() { var c = await RequestAsync(); await service.AuthoriseAsync(manager, c.Id, c.RevisionToken, "SIMULACRO: necesidad, ubicación, custodio y retirada adecuados", Password); return await service.GetAsync(holder, c.Id); }
    private async Task<ControlledCopy> IssuedAsync() { var c = await AuthorisedAsync(); await service.GenerateCopyAsync(holder, c.Id, c.RevisionToken, Password); return await service.GetAsync(holder, c.Id); }
    private async Task<ControlledCopy> ActiveAsync() { var c = await IssuedAsync(); await service.ConfirmPlacementAsync(holder, c.Id, c.RevisionToken, DateTime.Today, "SIMULACRO: impresión y ubicación", Password); return await service.GetAsync(holder, c.Id); }
    private static ApplicationUser Account(string name, string fullName) => new() { Id = Guid.NewGuid(), UserName = name, FullName = fullName };
    private static ClaimsPrincipal Principal(ApplicationUser user) => new(new ClaimsIdentity(new[] { new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()), new Claim(ClaimTypes.Name, user.UserName!) }, "test"));
    public void Dispose() { users.Dispose(); identityDb.Dispose(); connection.Dispose(); }
    private sealed class Factory(DbContextOptions<QmsDbContext> options) : IDbContextFactory<QmsDbContext> { public QmsDbContext CreateDbContext() => new(options); }
    private sealed class Permissions(Guid manager) : IPermissionService
    {
        public bool Manage = true, DocumentPrint = true, ControlPrint = true;
        public Task<PermissionSettingDto> GetPermissionsForUserAsync(ClaimsPrincipal user, string section) => Task.FromResult(new PermissionSettingDto(true, true, true, true, section == "Documents" ? DocumentPrint : ControlPrint, Manage && user.FindFirstValue(ClaimTypes.NameIdentifier) == manager.ToString()));
        public Task<List<RolePermissionDto>> GetRolePermissionsAsync() => throw new NotSupportedException(); public Task SaveRolePermissionsAsync(List<RolePermissionDto> values) => throw new NotSupportedException();
    }
    private sealed class Storage(byte[] content) : IDocumentStorageService
    {
        public byte[] Content = content;
        public Task<Stream> ReadFileAsync(string path, CancellationToken ct = default) => Task.FromResult<Stream>(new MemoryStream(Content));
        public Task<DocumentStorageResult> SaveFileAsync(Stream s, string f, string sub, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<bool> FileExistsAsync(string path, CancellationToken ct = default) => Task.FromResult(true);
        public Task<bool> ArchiveFileAsync(string path, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<string> CopyToLocalTempAsync(string path, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<string> CalculateHashAsync(string path, CancellationToken ct = default) => Task.FromResult(Convert.ToHexString(SHA256.HashData(Content)));
        public Task<FileMetadata?> GetMetadataAsync(string path, CancellationToken ct = default) => throw new NotSupportedException();
        public Task CreateFolderStructureAsync(CancellationToken ct = default) => Task.CompletedTask;
    }
}

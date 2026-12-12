using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using PdfSharp.Pdf.IO;
using QMSFlowDoc.Application.Services.Documents;
using QMSFlowDoc.DocumentStorage;
using QMSFlowDoc.Domain.Entities;
using QMSFlowDoc.Domain.Identity;
using QMSFlowDoc.Infrastructure.Auditing;
using QMSFlowDoc.Infrastructure.Persistence;
using QMSFlowDoc.Infrastructure.Services.Identity;
using QMSFlowDoc.Web.Services;

namespace QMSFlowDoc.Tests.Compliance;

public sealed class DocumentReadingTests : IDisposable
{
    private const string Password = "QA-Only-NotARealPassword123!";
    private readonly SqliteConnection connection = new("Data Source=:memory:");
    private readonly DbContextOptions<QmsDbContext> options;
    private readonly QmsDbContext identityDb;
    private readonly UserManager<ApplicationUser> users;
    private readonly ApplicationUser reader = Account("reader.qa"), other = Account("other.qa"), quality = Account("quality.qa");
    private readonly Guid readerStaff = Guid.NewGuid(), otherStaff = Guid.NewGuid(), documentId = Guid.NewGuid(), versionId = Guid.NewGuid(), managerRole = Guid.NewGuid(), readerRole = Guid.NewGuid();
    private readonly ClaimsPrincipal rp, op, qp;
    private readonly DocumentReadingService service;
    private readonly Storage storage = new();
    public DocumentReadingTests()
    {
        connection.Open(); options = new DbContextOptionsBuilder<QmsDbContext>().UseSqlite(connection).Options; identityDb = new(options, new Keys()); identityDb.Database.EnsureCreated();
        users = new(new UserStore<ApplicationUser, ApplicationRole, QmsDbContext, Guid>(identityDb), Options.Create(new IdentityOptions()), new PasswordHasher<ApplicationUser>(), [], [], new UpperInvariantLookupNormalizer(), new IdentityErrorDescriber(), null!, NullLogger<UserManager<ApplicationUser>>.Instance);
        foreach (var user in new[] { reader, other, quality }) Assert.True(users.CreateAsync(user, Password).GetAwaiter().GetResult().Succeeded);
        identityDb.Roles.AddRange(new ApplicationRole("Técnico") { Id = readerRole, NormalizedName = "TÉCNICO" }, new ApplicationRole("Responsable calidad") { Id = managerRole, NormalizedName = "RESPONSABLE CALIDAD" });
        foreach (var user in new[] { reader, other, quality }) identityDb.UserRoles.Add(new IdentityUserRole<Guid> { UserId = user.Id, RoleId = user == quality ? managerRole : readerRole });
        identityDb.StaffProfiles.AddRange(new StaffProfile { Id = readerStaff, UserId = reader.Id, PositionTitle = "Técnico QA" }, new StaffProfile { Id = otherStaff, UserId = other.Id, PositionTitle = "Facultativo QA" });
        foreach (var role in new[] { readerRole, managerRole }) foreach (var section in new[] { "Documents", "DocumentReadings" }) identityDb.RolePermissions.Add(new() { RoleId = role, Section = section, CanRead = true, CanPrint = true, CanEdit = role == managerRole, CanCreate = role == managerRole });
        identityDb.Documents.Add(new Document { Id = documentId, DocCode = "PNT-QA-LN-001", Title = "Documento para lectura SIMULACRO", Status = DocumentStatus.APPROVED, NextReviewDue = DateTime.Today.AddYears(1), Versions = new() { new() { Id = versionId, IsCurrent = true, VersionLabel = "1.0", CreatedAt = DateTime.UtcNow.AddDays(-4), ApprovedByUserId = quality.Id, ApprovalDate = DateTime.UtcNow.AddDays(-2), EffectiveFrom = DateTime.UtcNow.AddDays(-1), LocalFilePath = "qa/memory.pdf", FileName = "source.pdf", MimeType = "application/pdf", Sha256 = Convert.ToHexString(SHA256.HashData(storage.Content)) } } });
        identityDb.SaveChanges(); rp = Principal(reader); op = Principal(other); qp = Principal(quality);
        var factory = new Factory(options); service = new(factory, new ControlledRecordAccessService(factory, new PermissionService(identityDb, null!, users)), users, storage);
    }
    [Fact]
    public async Task QueriesLoadSourcesReadersAndScopeOwnRecordsOnly()
    {
        Assert.Single(await service.SourcesAsync(qp)); Assert.Equal(2, (await service.ReadersAsync(qp)).Count);
        await AssignAsync(); Assert.Single(await service.ListAsync(rp)); Assert.Empty(await service.ListAsync(op)); Assert.Single(await service.ListAsync(qp));
        Assert.False((await service.AccessAsync(rp))!.Manage); await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ReadersAsync(rp));
    }
    [Fact]
    public async Task PersonalAcknowledgementIsAuditedAndFinalRecordCannotBeRewritten()
    {
        var r = await AssignAsync(); await service.DecideAsync(rp, r.Id, r.RevisionToken, "ACKNOWLEDGE_READING", "He comprendido el PNT exacto y su alcance.", Password, true);
        var item = await service.GetAsync(rp, r.Id); Assert.Equal(DocumentReadingStatus.ACKNOWLEDGED, item.Record.Status); Assert.NotNull(item.Record.AcknowledgedAt); Assert.Null(item.Record.OpenSlot);
        Assert.Contains(item.Record.Actions, a => a.Action == "ACKNOWLEDGE_READING" && a.UserId == reader.Id); Assert.Equal(r.SourceFingerprint, item.Record.SourceFingerprint);
        await Assert.ThrowsAsync<DocumentWorkflowException>(() => service.DecideAsync(qp, r.Id, item.Record.RevisionToken, "CANCEL_READING", "No se sobrescribe", Password));
        await using var db = new QmsDbContext(options, new Keys()); Assert.True((await AuditChainIntegrityService.VerifyAsync(db, new Keys())).IsValid);
        Assert.NotNull((await db.AuditLogs.SingleAsync(a => a.Action == "ACKNOWLEDGE_READING")).BeforeSnapshot);
    }
    [Fact]
    public async Task ManagerCannotAcknowledgeForAnotherPerson()
    {
        var r = await AssignAsync(); await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.DecideAsync(qp, r.Id, r.RevisionToken, "ACKNOWLEDGE_READING", "Gestor no suplanta", Password, true));
        Assert.Equal(DocumentReadingStatus.PENDING, (await service.GetAsync(rp, r.Id)).Record.Status);
    }
    [Fact]
    public async Task ExplicitDeclarationAndCurrentPasswordAreRequired()
    {
        var r = await AssignAsync(); await Assert.ThrowsAsync<DocumentWorkflowException>(() => service.DecideAsync(rp, r.Id, r.RevisionToken, "ACKNOWLEDGE_READING", "Declaración", Password));
        await Assert.ThrowsAsync<DocumentWorkflowException>(() => service.DecideAsync(rp, r.Id, r.RevisionToken, "ACKNOWLEDGE_READING", "Declaración", "incorrect", true));
        Assert.Equal(DocumentReadingStatus.PENDING, (await service.GetAsync(rp, r.Id)).Record.Status);
    }
    [Fact]
    public async Task ClarificationRequiresResponseAndKeepsAllActions()
    {
        var r = await AssignAsync(); await service.DecideAsync(rp, r.Id, r.RevisionToken, "ASK_CLARIFICATION", "Duda sobre condiciones de conservación", Password); r = (await service.GetAsync(rp, r.Id)).Record;
        await Assert.ThrowsAsync<DocumentWorkflowException>(() => service.DecideAsync(rp, r.Id, r.RevisionToken, "ACKNOWLEDGE_READING", "No sin respuesta", Password, true));
        await service.DecideAsync(qp, r.Id, r.RevisionToken, "RESOLVE_CLARIFICATION", "Se explica el apartado de conservación; comprobar comprensión antes de confirmar", Password); r = (await service.GetAsync(rp, r.Id)).Record;
        await service.DecideAsync(rp, r.Id, r.RevisionToken, "ACKNOWLEDGE_READING", "Comprendida la respuesta", Password, true);
        Assert.Equal(4, (await service.GetAsync(rp, r.Id)).Record.Actions.Count);
    }
    [Fact]
    public async Task CancellationPreservesHistoryAndAllowsNewCorrectedAssignment()
    {
        var r = await AssignAsync(); await service.DecideAsync(qp, r.Id, r.RevisionToken, "CANCEL_READING", "Destinatario seleccionado por error", Password);
        var next = await AssignAsync(); Assert.NotEqual(r.Id, next.Id); Assert.Equal(2, (await service.ListAsync(qp)).Count); Assert.Equal(DocumentReadingStatus.CANCELLED, (await service.GetAsync(qp, r.Id)).Record.Status);
    }
    [Fact]
    public async Task DuplicateInABatchPreventsEveryNewAssignmentInThatBatch()
    {
        await AssignAsync(); await Assert.ThrowsAsync<DocumentWorkflowException>(() => service.AssignAsync(qp, versionId, new[] { readerStaff, otherStaff }, DateTime.Today, "Lote duplicado QA"));
        Assert.Single(await service.ListAsync(qp)); Assert.Empty(await service.ListAsync(op));
    }
    [Theory]
    [InlineData(-1)] [InlineData(2000)]
    public async Task InvalidDueDatesAreRejected(int days) => await Assert.ThrowsAsync<DocumentWorkflowException>(() => service.AssignAsync(qp, versionId, new[] { readerStaff }, DateTime.Today.AddDays(days), "Fecha inválida QA"));
    [Fact]
    public async Task InactiveOrUnlinkedStaffCannotBeAssignedOrAcknowledge()
    {
        var r = await AssignAsync(); await MutateAsync(async db => (await db.StaffProfiles.SingleAsync(s => s.Id == readerStaff)).IsActive = false);
        Assert.False((await service.GetAsync(rp, r.Id)).ReaderActive); await Assert.ThrowsAsync<DocumentWorkflowException>(() => service.DecideAsync(rp, r.Id, r.RevisionToken, "ACKNOWLEDGE_READING", "Perfil inactivo", Password, true));
        await Assert.ThrowsAsync<DocumentWorkflowException>(() => service.AssignAsync(qp, versionId, new[] { readerStaff }, DateTime.Today, "Inactivo QA"));
    }
    [Fact]
    public async Task StaleRevisionCannotOverwriteAnotherDecision()
    {
        var r = await AssignAsync(); await service.DecideAsync(rp, r.Id, r.RevisionToken, "ASK_CLARIFICATION", "Consulta QA", Password);
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => service.DecideAsync(qp, r.Id, r.RevisionToken, "CANCEL_READING", "Modal antiguo", Password));
    }
    [Fact]
    public async Task TamperedSourceBlocksAssignmentAcknowledgementAndViewing()
    {
        var r = await AssignAsync(); storage.Content = new byte[] { 1, 2, 3 };
        await Assert.ThrowsAsync<DocumentWorkflowException>(() => service.DecideAsync(rp, r.Id, r.RevisionToken, "ACKNOWLEDGE_READING", "No aceptar archivo cambiado", Password, true));
        await Assert.ThrowsAsync<DocumentWorkflowException>(() => service.SourceFileAsync(rp, r.Id));
        await Assert.ThrowsAsync<DocumentWorkflowException>(() => service.AssignAsync(qp, versionId, new[] { otherStaff }, DateTime.Today, "Archivo cambiado"));
    }
    [Theory]
    [InlineData("metadata")] [InlineData("current")] [InlineData("obsolete")] [InlineData("expired")] [InlineData("future")]
    public async Task ChangedOrNonEffectiveSourceCannotBeAcknowledged(string change)
    {
        var r = await AssignAsync(); await MutateAsync(async db => { var d = await db.Documents.Include(d => d.Versions).SingleAsync(); var v = d.Versions.Single(); if (change == "metadata") d.Title = "Otro título"; if (change == "current") v.IsCurrent = false; if (change == "obsolete") d.Status = DocumentStatus.OBSOLETE; if (change == "expired") d.NextReviewDue = DateTime.Today.AddDays(-1); if (change == "future") v.EffectiveFrom = DateTime.UtcNow.AddDays(1); });
        Assert.NotNull((await service.GetAsync(rp, r.Id)).SourceWarning); await Assert.ThrowsAsync<DocumentWorkflowException>(() => service.DecideAsync(rp, r.Id, r.RevisionToken, "ACKNOWLEDGE_READING", "Fuente no aplicable", Password, true));
    }
    [Fact]
    public async Task PeriodicReviewDateChangeDoesNotInvalidateSameApprovedFile()
    {
        var r = await AssignAsync(); await MutateAsync(async db => (await db.Documents.SingleAsync()).NextReviewDue = DateTime.Today.AddYears(2));
        Assert.Null((await service.GetAsync(rp, r.Id)).SourceWarning); await service.DecideAsync(rp, r.Id, r.RevisionToken, "ACKNOWLEDGE_READING", "Mismo documento revisado sin cambios", Password, true);
    }
    [Fact]
    public async Task ViewIsScopedAndDoesNotAcknowledgeOrChangeItsRevision()
    {
        var r = await AssignAsync(); Assert.Equal(storage.Content, await service.SourceFileAsync(rp, r.Id)); await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.SourceFileAsync(op, r.Id));
        var after = (await service.GetAsync(rp, r.Id)).Record; Assert.Equal(DocumentReadingStatus.PENDING, after.Status); Assert.Equal(r.RevisionToken, after.RevisionToken);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.GetAsync(op, r.Id, true));
    }
    [Fact]
    public async Task RevokedPermissionsApplyToOldCircuitAndPrintingRequiresBothPermissions()
    {
        var r = await AssignAsync(); await MutateAsync(async db => (await db.RolePermissions.SingleAsync(p => p.RoleId == managerRole && p.Section == "DocumentReadings")).CanEdit = false);
        Assert.Empty(await service.ListAsync(qp)); await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.AssignAsync(qp, versionId, new[] { otherStaff }, DateTime.Today, "Revocado"));
        await MutateAsync(async db => (await db.RolePermissions.SingleAsync(p => p.RoleId == readerRole && p.Section == "Documents")).CanPrint = false);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.GetAsync(rp, r.Id, true));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.LogExportAsync(rp, r.Id, new byte[] { 1 }));
    }
    [Fact]
    public async Task FailedWriteRollsBackStateActionAndAuditTogether()
    {
        var r = await AssignAsync(); await identityDb.Database.ExecuteSqlRawAsync("CREATE TRIGGER QA_FailReading BEFORE UPDATE ON DocumentReadingAssignments BEGIN SELECT RAISE(ABORT, 'QA failure'); END;");
        await Assert.ThrowsAsync<DbUpdateException>(() => service.DecideAsync(rp, r.Id, r.RevisionToken, "ACKNOWLEDGE_READING", "Ensayo de fallo", Password, true));
        Assert.Single((await service.GetAsync(rp, r.Id)).Record.Actions); Assert.Equal(DocumentReadingStatus.PENDING, (await service.GetAsync(rp, r.Id)).Record.Status);
        Assert.False(await identityDb.AuditLogs.AnyAsync(l => l.Action == "ACKNOWLEDGE_READING"));
    }
    [Fact]
    public async Task PdfContainsIdentityVersionHistoryAndPaginationAndCanBeExported()
    {
        var r = await AssignAsync(); await service.DecideAsync(rp, r.Id, r.RevisionToken, "ASK_CLARIFICATION", string.Join("\n", Enumerable.Repeat("SIMULACRO: consulta documentada sobre alcance, condiciones y limitaciones del procedimiento.", 42)), Password); r = (await service.GetAsync(rp, r.Id)).Record;
        await service.DecideAsync(qp, r.Id, r.RevisionToken, "RESOLVE_CLARIFICATION", "SIMULACRO: respuesta conservada sin atribuir competencia técnica", Password); r = (await service.GetAsync(rp, r.Id)).Record;
        await service.DecideAsync(rp, r.Id, r.RevisionToken, "ACKNOWLEDGE_READING", "SIMULACRO: lectura comprendida, sin dudas", Password, true);
        var item = await service.GetAsync(rp, r.Id, true); var report = new DocumentReadingPdfService(); var pdf = report.Record(item, "LABORATORIO QA - SIMULACRO");
        using var parsed = PdfReader.Open(new MemoryStream(pdf), PdfDocumentOpenMode.Import); Assert.True(parsed.PageCount >= 3); await service.LogExportAsync(rp, r.Id, pdf);
        var list = report.List(Enumerable.Repeat(item, 12).ToList(), "LABORATORIO QA - SIMULACRO", "Doce entradas ficticias para comprobar paginación; no datos reales");
        var output = Environment.GetEnvironmentVariable("QMS_READINGS_QA_DIR"); if (!string.IsNullOrWhiteSpace(output)) { Directory.CreateDirectory(output); await File.WriteAllBytesAsync(Path.Combine(output, "lectura-nominal-simulacro.pdf"), pdf); await File.WriteAllBytesAsync(Path.Combine(output, "lecturas-listado-simulacro.pdf"), list); }
    }
    [Fact]
    public async Task ArchivedDocumentRetainsOwnReadingHistoryWithoutMakingSourceAssignable()
    {
        var reading = await AssignAsync();
        await MutateAsync(async db => (await db.Documents.SingleAsync(d => d.Id == documentId)).IsDeleted = true);
        Assert.Equal(reading.Id, (await service.GetAsync(rp, reading.Id)).Record.Id);
        Assert.Single(await service.ListAsync(qp));
        Assert.Empty(await service.ListAsync(op));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.GetAsync(op, reading.Id));
        Assert.Empty(await service.SourcesAsync(qp));
        await Assert.ThrowsAnyAsync<Exception>(async () => { await AssignAsync(); });
    }
    private async Task<DocumentReadingAssignment> AssignAsync() { var ids = await service.AssignAsync(qp, versionId, new[] { readerStaff }, DateTime.Today.AddDays(7), "SIMULACRO: leer alcance y cambios, consultar las dudas antes de confirmar"); return (await service.GetAsync(qp, ids.Single())).Record; }
    private async Task MutateAsync(Func<QmsDbContext, Task> action) { await using var db = new QmsDbContext(options, new Keys()); await action(db); await db.SaveChangesAsync(); }
    private static ApplicationUser Account(string name) => new() { Id = Guid.NewGuid(), UserName = name, FullName = name + " SIMULACRO", Email = name + "@example.invalid", IsActive = true, EmailConfirmed = true };
    private static ClaimsPrincipal Principal(ApplicationUser user) => new(new ClaimsIdentity(new[] { new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()), new Claim(ClaimTypes.Name, user.UserName!) }, "QA"));
    private sealed class Keys : IAuditIntegrityKeyProvider { public byte[] PrimaryKey => Enumerable.Repeat((byte)71, 32).ToArray(); public IReadOnlyList<byte[]> VerificationKeys => new[] { PrimaryKey }; }
    private sealed class Factory(DbContextOptions<QmsDbContext> options) : IDbContextFactory<QmsDbContext> { public QmsDbContext CreateDbContext() => new(options, new Keys()); }
    private sealed class Storage : IDocumentStorageService
    {
        public byte[] Content { get; set; } = new ControlledRecordPdfService().Create(new("QA - SIMULACRO", "PNT-QA", "Fuente de lectura", "Aprobada ficticia", "1.0", "QA", new[] { new ControlledRecordSection("QA", "Contenido", new[] { new ControlledRecordField("Alcance", "Documento ficticio sin datos clínicos") }) }));
        public Task<Stream> ReadFileAsync(string path, CancellationToken ct = default) => Task.FromResult<Stream>(new MemoryStream(Content));
        public Task<DocumentStorageResult> SaveFileAsync(Stream fileStream, string fileName, string subfolder, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<bool> FileExistsAsync(string path, CancellationToken ct = default) => Task.FromResult(true);
        public Task<bool> ArchiveFileAsync(string path, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<string> CopyToLocalTempAsync(string path, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<string> CalculateHashAsync(string path, CancellationToken ct = default) => Task.FromResult(Convert.ToHexString(SHA256.HashData(Content)));
        public Task<FileMetadata?> GetMetadataAsync(string path, CancellationToken ct = default) => Task.FromResult<FileMetadata?>(null);
        public Task CreateFolderStructureAsync(CancellationToken ct = default) => Task.CompletedTask;
    }
    public void Dispose() { users.Dispose(); identityDb.Dispose(); connection.Dispose(); }
}

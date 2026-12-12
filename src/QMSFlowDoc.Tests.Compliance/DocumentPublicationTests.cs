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

public sealed partial class DocumentPublicationTests : IDisposable
{
    private const string Password = "QA-Only-NoRealCredential123!";
    private readonly SqliteConnection connection = new("Data Source=:memory:");
    private readonly DbContextOptions<QmsDbContext> options;
    private readonly QmsDbContext identityDb;
    private readonly UserManager<ApplicationUser> users;
    private readonly ApplicationUser uploader = Account("author.qa"), quality = Account("quality.qa"), reader = Account("reader.qa");
    private readonly Guid documentId = Guid.NewGuid(), baseVersionId = Guid.NewGuid(), readerStaff = Guid.NewGuid(), qualityRole = Guid.NewGuid();
    private readonly ClaimsPrincipal ap, qp, rp;
    private readonly DocumentPublicationService service;
    private readonly DocumentReviewService reviews;
    private readonly DocumentReadingService readings;
    private readonly QMSFlowDoc.Infrastructure.Services.Documents.DocumentService documents;
    private readonly Storage storage = new();
    private readonly Clock clock = new();
    public DocumentPublicationTests()
    {
        connection.Open(); options = new DbContextOptionsBuilder<QmsDbContext>().UseSqlite(connection).Options; identityDb = new(options, new Keys()); identityDb.Database.EnsureCreated();
        users = new(new UserStore<ApplicationUser, ApplicationRole, QmsDbContext, Guid>(identityDb), Options.Create(new IdentityOptions()), new PasswordHasher<ApplicationUser>(), [], [], new UpperInvariantLookupNormalizer(), new IdentityErrorDescriber(), null!, NullLogger<UserManager<ApplicationUser>>.Instance);
        foreach (var u in new[] { uploader, quality, reader }) Assert.True(users.CreateAsync(u, Password).GetAwaiter().GetResult().Succeeded);
        var faculty = new ApplicationRole("Facultativo") { Id = Guid.NewGuid(), NormalizedName = "FACULTATIVO" }; var qr = new ApplicationRole("Responsable calidad") { Id = qualityRole, NormalizedName = "RESPONSABLE CALIDAD" }; var technician = new ApplicationRole("Técnico") { Id = Guid.NewGuid(), NormalizedName = "TÉCNICO" }; identityDb.Roles.AddRange(faculty, qr, technician);
        foreach (var pair in new[] { (uploader,faculty), (quality,qr), (reader,technician) }) { identityDb.UserRoles.Add(new IdentityUserRole<Guid> { UserId = pair.Item1.Id, RoleId = pair.Item2.Id }); identityDb.StaffProfiles.Add(new() { Id = pair.Item1 == reader ? readerStaff : Guid.NewGuid(), UserId = pair.Item1.Id, PositionTitle = pair.Item2.Name }); }
        foreach (var role in new[] { faculty,qr,technician }) foreach (var section in new[] { "Documents", "DocumentReviews", "DocumentReadings", "DocumentPublications" }) identityDb.RolePermissions.Add(new() { RoleId = role.Id, Section = section, CanRead = true, CanPrint = true, CanCreate = role.Id != technician.Id, CanEdit = role.Id != technician.Id, CanApprove = role.Id == qr.Id });
        identityDb.Documents.Add(new Document { Id = documentId, DocCode = "PNT-QA-PUB-001", Title = "Documento SIMULACRO de publicación", Status = DocumentStatus.APPROVED, ReviewIntervalMonths = 12, NextReviewDue = DateTime.Today.AddMonths(6), Versions = new() { new DocumentVersion { Id = baseVersionId, IsCurrent = true, VersionMajor = 1, VersionMinor = 0, VersionLabel = "1.0", CreatedByUserId = uploader.Id, CreatedAt = DateTime.UtcNow.AddDays(-10), ApprovalDate = DateTime.UtcNow.AddDays(-9), ApprovedByUserId = quality.Id, EffectiveFrom = DateTime.UtcNow.AddDays(-8), LocalFilePath = "base.pdf", FileName = "base.pdf", MimeType = "application/pdf", Sha256 = Hash(storage.Files["base.pdf"]) } } }); identityDb.SaveChanges();
        ap = Principal(uploader); qp = Principal(quality); rp = Principal(reader); var factory = new Factory(options); var access = new ControlledRecordAccessService(factory, new PermissionService(identityDb, null!, users)); service = new(factory,access,users,storage,clock); reviews = new(factory,access,users,storage); readings = new(factory,access,users,storage); documents = new(identityDb,storage,users);
    }
    [Fact]
    public async Task PreparationPreservesOperationalFileAndIsAvailableForTechnicalReview()
    {
        Assert.Single(await service.SourcesAsync(ap)); var p = await PrepareAsync(); var d = await documents.GetDocumentByIdAsync(documentId); Assert.Equal(DocumentStatus.APPROVED,d!.Status); Assert.Equal(baseVersionId, d.Versions.Single(v=>v.IsCurrent).Id); Assert.True(d.Versions.Single(v=>v.Id==p.CandidateVersionId).IsCandidate); Assert.Equal(storage.Files["base.pdf"],await documents.GetFileContentAsync(documentId));
        var candidate = (await reviews.SourcesAsync(qp)).Single(v=>v.Id==p.CandidateVersionId); Assert.True(candidate.IsCandidate); Assert.Equal(DocumentStatus.DRAFT,candidate.Status); Assert.NotEqual(storage.Successor,await service.CandidateFileAsync(qp,p.Id));
    }
    [Fact]
    public async Task OrdinaryUploadAndStatusChangeCannotRetireBaseBypassingPublication()
    {
        await Assert.ThrowsAsync<DocumentWorkflowException>(()=>documents.UploadFileAsync(documentId,storage.Successor,"new.pdf","application/pdf","2.0","QA",uploader.Id,"QA"));
        await PrepareAsync(); await Assert.ThrowsAsync<DocumentWorkflowException>(()=>documents.UpdateStatusAsync(documentId,DocumentStatus.OBSOLETE,"No retirar con expediente abierto",quality.Id,"QA")); Assert.Equal(DocumentStatus.APPROVED,(await documents.GetDocumentByIdAsync(documentId))!.Status);
    }
    [Fact]
    public async Task DuplicatePreparationAndReusedEditionAreBlocked()
    {
        var p = await PrepareAsync(); await Assert.ThrowsAsync<DocumentWorkflowException>(()=>PrepareAsync("3.0")); await service.CancelAsync(qp,p.Id,p.RevisionToken,"Duplicado QA",Password); await Assert.ThrowsAsync<DocumentWorkflowException>(()=>PrepareAsync("2.0")); Assert.Single(await service.ListAsync(qp));
    }
    [Fact]
    public async Task ApprovalRequiresReviewedControlAndIndependentUploader()
    {
        var p = await PrepareAsync(); await Assert.ThrowsAsync<DocumentWorkflowException>(()=>service.ApproveAsync(qp,p.Id,p.RevisionToken,Guid.NewGuid(),DateTime.Today.AddDays(1),new[]{readerStaff},"QA: alcance",Password));
        var token = await ReviewAsync(p); await MutateAsync(async db => { var role = new ApplicationRole("Administrador") { Id=Guid.NewGuid(),NormalizedName="ADMINISTRADOR" }; db.Roles.Add(role); db.UserRoles.Add(new(){RoleId=role.Id,UserId=uploader.Id}); await Task.CompletedTask; });
        await Assert.ThrowsAsync<DocumentWorkflowException>(()=>service.ApproveAsync(ap,p.Id,p.RevisionToken,token,DateTime.Today.AddDays(1),new[]{readerStaff},"QA: no autoaprobación",Password));
    }
    [Fact]
    public async Task ApprovalDoesNotPublishAndAssignsClearlyIdentifiedPreviousReading()
    {
        var p = await ApprovedAsync(); Assert.Equal(DocumentPublicationStatus.APPROVED_PENDING,p.Status); var d=await documents.GetDocumentByIdAsync(documentId); Assert.Equal(baseVersionId,d!.Versions.Single(v=>v.IsCurrent).Id); var v=d.Versions.Single(v=>v.Id==p.CandidateVersionId); Assert.NotNull(v.ApprovalDate); Assert.Null(v.EffectiveFrom);
        var item=(await readings.ListAsync(rp)).Single(); Assert.Equal(p.Id,item.Record.PreparationPublicationId); Assert.Contains("NO VIGENTE",item.Record.SourceLabel); Assert.Null(item.SourceWarning); var viewed=await readings.SourceFileAsync(rp,item.Record.Id); Assert.NotEqual(storage.Successor,viewed); Assert.Equal(DocumentReadingStatus.PENDING,(await readings.GetAsync(rp,item.Record.Id)).Record.Status);
    }
    [Fact]
    public async Task PublicationIsBlockedUntilScheduledDateEvenWithAllReadings()
    {
        var p=await ApprovedAsync(); await AcknowledgeAsync(); await Assert.ThrowsAsync<DocumentWorkflowException>(()=>PublishAsync(p)); Assert.Equal(baseVersionId,(await documents.GetDocumentByIdAsync(documentId))!.Versions.Single(v=>v.IsCurrent).Id);
    }
    [Fact]
    public async Task ReachingDateAloneDoesNotPublishAndPendingReadingBlocks()
    {
        var p=await ApprovedAsync(); clock.Days=1; Assert.Equal(DocumentPublicationStatus.APPROVED_PENDING,(await service.GetAsync(qp,p.Id)).Status); await Assert.ThrowsAsync<DocumentWorkflowException>(()=>PublishAsync(p)); Assert.Equal(storage.Files["base.pdf"],await documents.GetFileContentAsync(documentId));
    }
    [Fact]
    public async Task ClarificationAndInactiveReaderBlockPublicationWithoutSilentlyReducingScope()
    {
        var p=await ApprovedAsync(); var r=(await readings.ListAsync(rp)).Single().Record; await readings.DecideAsync(rp,r.Id,r.RevisionToken,"ASK_CLARIFICATION","QA: duda previa",Password); clock.Days=1; await Assert.ThrowsAsync<DocumentWorkflowException>(()=>PublishAsync(p));
        r=(await readings.GetAsync(qp,r.Id)).Record; await Assert.ThrowsAsync<DocumentWorkflowException>(()=>readings.DecideAsync(qp,r.Id,r.RevisionToken,"CANCEL_READING","No excluir lector",Password)); await readings.DecideAsync(qp,r.Id,r.RevisionToken,"RESOLVE_CLARIFICATION","QA: respuesta explicada",Password); await AcknowledgeAsync(); await MutateAsync(async db=>(await db.StaffProfiles.SingleAsync(s=>s.Id==readerStaff)).IsActive=false); await Assert.ThrowsAsync<DocumentWorkflowException>(()=>PublishAsync(p));
    }
    [Fact]
    public async Task ControlledPublicationSwitchesExactlyOneCurrentVersionAndPreservesApproval()
    {
        var p=await ApprovedAsync(); var originalApproval=p.ApprovedAt; await AcknowledgeAsync(); clock.Days=1; await PublishAsync(p); p=await service.GetAsync(qp,p.Id); Assert.Equal(DocumentPublicationStatus.PUBLISHED,p.Status); Assert.Null(p.OpenSlot); var d=await documents.GetDocumentByIdAsync(documentId); var v=d!.Versions.Single(v=>v.IsCurrent); Assert.Equal(p.CandidateVersionId,v.Id); Assert.False(v.IsCandidate); Assert.Equal(originalApproval,v.ApprovalDate); Assert.Equal(p.PublishedAt,v.EffectiveFrom); Assert.Equal(storage.Successor,await documents.GetFileContentAsync(documentId)); Assert.False(d.Versions.Single(v=>v.Id==baseVersionId).IsCurrent); Assert.NotNull(d.Versions.Single(v=>v.Id==baseVersionId).ApprovalDate);
        await using var db=new QmsDbContext(options,new Keys()); Assert.True((await AuditChainIntegrityService.VerifyAsync(db,new Keys())).IsValid); Assert.Contains(p.Actions,a=>a.Action=="PUBLISH_SUCCESSOR"); await Assert.ThrowsAsync<DocumentWorkflowException>(()=>service.CancelAsync(qp,p.Id,p.RevisionToken,"No reescribir",Password));
    }
    [Theory]
    [InlineData("base")] [InlineData("candidate")] [InlineData("metadata")]
    public async Task ChangedSourceOrMetadataPreventsPublication(string change)
    {
        var p=await ApprovedAsync(); await AcknowledgeAsync(); clock.Days=1;
        if(change=="base") storage.Files["base.pdf"]=new byte[]{1,2}; else if(change=="candidate") { var path=(await documents.GetDocumentByIdAsync(documentId))!.Versions.Single(v=>v.Id==p.CandidateVersionId).LocalFilePath!; storage.Files[path]=new byte[]{1,2}; } else await MutateAsync(async db=>(await db.Documents.SingleAsync()).Title="QA cambiado");
        await Assert.ThrowsAsync<DocumentWorkflowException>(()=>PublishAsync(p)); Assert.Equal(baseVersionId,(await documents.GetDocumentByIdAsync(documentId))!.Versions.Single(v=>v.IsCurrent).Id);
    }
    [Fact]
    public async Task ReadinessAndPasswordAndCurrentPermissionsAreRequired()
    {
        var p=await ApprovedAsync(); await AcknowledgeAsync(); clock.Days=1; await Assert.ThrowsAsync<DocumentWorkflowException>(()=>service.PublishAsync(qp,p.Id,p.RevisionToken,"QA evidencia",Password,false)); await Assert.ThrowsAsync<DocumentWorkflowException>(()=>service.PublishAsync(qp,p.Id,p.RevisionToken,"QA evidencia","wrong",true));
        await MutateAsync(async db=>(await db.RolePermissions.SingleAsync(r=>r.RoleId==qualityRole&&r.Section=="DocumentPublications")).CanApprove=false); await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>PublishAsync(p));
    }
    [Fact]
    public async Task StaleRevisionAndControlTokenAreRejected()
    {
        var p=await PrepareAsync(); await ReviewAsync(p); await Assert.ThrowsAsync<DocumentWorkflowException>(()=>service.ApproveAsync(qp,p.Id,p.RevisionToken,Guid.NewGuid(),DateTime.Today.AddDays(1),new[]{readerStaff},"QA token antiguo",Password)); await Assert.ThrowsAsync<DbUpdateConcurrencyException>(()=>service.CancelAsync(qp,p.Id,Guid.NewGuid(),"QA revisión antigua",Password));
    }
    [Fact]
    public async Task RequiredNominalReadingCannotBeRemovedBySelectingNoReaders()
    {
        var p=await PrepareAsync(); var token=await ReviewAsync(p); await Assert.ThrowsAsync<DocumentWorkflowException>(()=>service.ApproveAsync(qp,p.Id,p.RevisionToken,token,DateTime.Today.AddDays(1),Array.Empty<Guid>(),"QA no eliminar la condición nominal",Password)); Assert.Equal(DocumentPublicationStatus.PREPARING,(await service.GetAsync(qp,p.Id)).Status);
    }
    [Fact]
    public async Task CancellationKeepsCompletedReadingsAndCancelsOnlyOpenOnes()
    {
        var p=await ApprovedAsync(); await AcknowledgeAsync(); await service.CancelAsync(qp,p.Id,p.RevisionToken,"QA: cambio de plan sin borrar lectura previa",Password); Assert.Equal(DocumentReadingStatus.ACKNOWLEDGED,(await readings.ListAsync(rp)).Single().Record.Status); Assert.NotNull((await readings.ListAsync(rp)).Single().SourceWarning); Assert.Equal(baseVersionId,(await documents.GetDocumentByIdAsync(documentId))!.Versions.Single(v=>v.IsCurrent).Id);
    }
    [Fact]
    public async Task CancellationOfPendingReadingPreservesItsHistory()
    {
        var p=await ApprovedAsync(); await service.CancelAsync(qp,p.Id,p.RevisionToken,"QA: cancelar plan",Password); var r=(await readings.ListAsync(rp)).Single().Record; Assert.Equal(DocumentReadingStatus.CANCELLED,r.Status); Assert.Equal(2,r.Actions.Count); Assert.Null(r.OpenSlot);
    }
    [Fact]
    public async Task FailedPublicationRollsBackBothVersionsAndAudit()
    {
        var p=await ApprovedAsync(); await AcknowledgeAsync(); clock.Days=1; await identityDb.Database.ExecuteSqlRawAsync("CREATE TRIGGER QA_FailPublication BEFORE UPDATE ON DocumentPublications WHEN NEW.Status=2 BEGIN SELECT RAISE(ABORT,'QA failure'); END;"); await Assert.ThrowsAsync<DbUpdateException>(()=>PublishAsync(p)); Assert.Equal(baseVersionId,(await documents.GetDocumentByIdAsync(documentId))!.Versions.Single(v=>v.IsCurrent).Id); Assert.False(await identityDb.AuditLogs.AnyAsync(a=>a.Action=="PUBLISH_SUCCESSOR")); Assert.Equal(DocumentPublicationStatus.APPROVED_PENDING,(await service.GetAsync(qp,p.Id)).Status);
    }
    [Fact]
    public async Task ZeroReaderDecisionRemainsExplicitAndCanBePublishedAfterDate()
    {
        var p=await PrepareAsync(); var token=await ReviewAsync(p, false); await service.ApproveAsync(qp,p.Id,p.RevisionToken,token,DateTime.Today.AddDays(1),Array.Empty<Guid>(),"QA: sin lectores obligatorios porque no afecta a tareas del personal; evaluación expresamente documentada",Password); p=await service.GetAsync(qp,p.Id); Assert.Empty(DocumentPublicationService.Readers(p)); clock.Days=1; await PublishAsync(p);
    }
    [Fact]
    public async Task PdfReportsAndPreviousReadingRecordAreGeneratedForVisualReview()
    {
        var p=await ApprovedAsync(); var reading=(await readings.ListAsync(rp)).Single(); var record=new DocumentPublicationPdfService().Record(p,"LABORATORIO QA - SIMULACRO"); var list=new DocumentPublicationPdfService().List(new[]{p},"LABORATORIO QA - SIMULACRO","Expediente ficticio pendiente de efecto"); var previous=new DocumentReadingPdfService().Record(reading,"LABORATORIO QA - SIMULACRO");
        foreach(var bytes in new[]{record,list,previous}) { using var pdf=PdfReader.Open(new MemoryStream(bytes),PdfDocumentOpenMode.Import); Assert.True(pdf.PageCount>0); }
        var dir=Environment.GetEnvironmentVariable("QMS_PUBLICATION_QA_DIR"); if(!string.IsNullOrWhiteSpace(dir)) { Directory.CreateDirectory(dir); await File.WriteAllBytesAsync(Path.Combine(dir,"publicacion-expediente.pdf"),record); await File.WriteAllBytesAsync(Path.Combine(dir,"publicacion-listado.pdf"),list); await File.WriteAllBytesAsync(Path.Combine(dir,"publicacion-lectura-previa.pdf"),previous); }
        await service.LogExportAsync(qp,p.Id,record);
    }
    private async Task<DocumentPublication> PrepareAsync(string label="2.0") => await service.GetAsync(qp,await service.PrepareAsync(ap,baseVersionId,label,"SIMULACRO: sucesora con cambios revisados; conservar base y comunicar el nuevo circuito",storage.Successor,"successor.pdf"));
    private async Task<Guid> ReviewAsync(DocumentPublication p, bool nominalReading = true)
    {
        var form=new DocumentReviewForm { NominalReadingPlanned=nominalReading, Reason="QA: sucesora",PracticeAndScope="QA alcance y práctica",Responsibilities="QA roles y competencia",RecordsAndRepositories="QA repositorio controlado",ReferencesAndSources="QA fuentes verificadas",ImpactAssessment="QA impacto revisado",TrainingAssessmentAndAudience=nominalReading ? "QA no requiere formación práctica adicional; lectura nominal prevista y bloqueante en publicación" : "QA sin impacto en tareas de personal; lectura adicional no requerida, valoración expresa",PublicationAndWithdrawalReadiness="QA plan de comunicación y retirada; pendiente de condiciones antes de publicar, no entrada inmediata",Conclusion="QA contenido conforme, publicación diferida",NextReviewOn=DateTime.Today.AddMonths(6),Checks=Enum.GetValues<DocumentReviewCheck>().Select(k=>new DocumentReviewCheckResult{Kind=k,Outcome=DocumentReviewOutcome.PASS,Notes="QA comprobado"}).ToList() };
        var id=await reviews.SaveAsync(ap,Guid.Empty,Guid.Empty,p.CandidateVersionId,DocumentReviewKind.VERSION_APPROVAL,form); var r=await reviews.GetAsync(qp,id); await reviews.TechnicalAsync(qp,id,r.RevisionToken,"QA técnica comprobada",Password); r=await reviews.GetAsync(qp,id); await reviews.QualityAsync(qp,id,r.RevisionToken,"QA Calidad comprueba condiciones para aprobación no vigente",Password); return (await reviews.GetAsync(qp,id)).RevisionToken;
    }
    private async Task<DocumentPublication> ApprovedAsync() { var p=await PrepareAsync(); var token=await ReviewAsync(p); await service.ApproveAsync(qp,p.Id,p.RevisionToken,token,DateTime.Today.AddDays(1),new[]{readerStaff},"QA: lector afectado designado y condiciones de implantación documentadas",Password); return await service.GetAsync(qp,p.Id); }
    private async Task AcknowledgeAsync() { var r=(await readings.ListAsync(rp)).Single().Record; await readings.DecideAsync(rp,r.Id,r.RevisionToken,"ACKNOWLEDGE_READING","QA comprendo la sucesora pero no se usará hasta publicación",Password,true); }
    private Task PublishAsync(DocumentPublication p)=>service.PublishAsync(qp,p.Id,p.RevisionToken,"QA: comunicación, índice, adaptación y retirada comprobados; evidencia QA recuperable",Password,true);
    private async Task MutateAsync(Func<QmsDbContext,Task> action) { await using var db=new QmsDbContext(options,new Keys()); await action(db); await db.SaveChangesAsync(); }
    private static string Hash(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes));
    private static ApplicationUser Account(string name)=>new(){Id=Guid.NewGuid(),UserName=name,FullName=name+" SIMULACRO",IsActive=true,EmailConfirmed=true};
    private static ClaimsPrincipal Principal(ApplicationUser u)=>new(new ClaimsIdentity(new[]{new Claim(ClaimTypes.NameIdentifier,u.Id.ToString()),new Claim(ClaimTypes.Name,u.UserName!)},"QA"));
    private sealed class Factory(DbContextOptions<QmsDbContext> options):IDbContextFactory<QmsDbContext> { public QmsDbContext CreateDbContext()=>new(options,new Keys()); }
    private sealed class Keys:IAuditIntegrityKeyProvider { public byte[] PrimaryKey=>Enumerable.Repeat((byte)73,32).ToArray(); public IReadOnlyList<byte[]> VerificationKeys=>new[]{PrimaryKey}; }
    private sealed class Clock:TimeProvider { public int Days; public override DateTimeOffset GetUtcNow()=>DateTimeOffset.UtcNow.AddDays(Days); }
    private sealed class Storage:IDocumentStorageService
    {
        private static byte[] Pdf(string title)=>new ControlledRecordPdfService().Create(new("SIMULACRO","PNT-QA",title,"QA ficticio","1.0","QA",new[]{new ControlledRecordSection("QA","Fuente de ensayo",new[]{new ControlledRecordField("Contenido","Solo datos ficticios; sin datos clínicos")})}));
        public Dictionary<string,byte[]> Files {get;}=new(){{"base.pdf",Pdf("Base vigente de ensayo")}};
        public byte[] Successor {get;}=Pdf("Sucesora NO VIGENTE para ensayo");
        public async Task<DocumentStorageResult> SaveFileAsync(Stream stream,string filename,string subfolder,CancellationToken ct=default) { using var buffer=new MemoryStream(); await stream.CopyToAsync(buffer,ct); var path=Guid.NewGuid()+".pdf"; var bytes=buffer.ToArray(); Files[path]=bytes; return new(path,Hash(bytes),bytes.Length,"application/pdf"); }
        public Task<Stream> ReadFileAsync(string path,CancellationToken ct=default)=>Task.FromResult<Stream>(new MemoryStream(Files[path]));
        public Task<bool> ArchiveFileAsync(string path,CancellationToken ct=default)=>Task.FromResult(Files.Remove(path));
        public Task<bool> FileExistsAsync(string path,CancellationToken ct=default)=>Task.FromResult(Files.ContainsKey(path));
        public Task<string> CalculateHashAsync(string path,CancellationToken ct=default)=>Task.FromResult(Hash(Files[path]));
        public Task<string> CopyToLocalTempAsync(string path,CancellationToken ct=default)=>throw new NotSupportedException();
        public Task<FileMetadata?> GetMetadataAsync(string path,CancellationToken ct=default)=>Task.FromResult<FileMetadata?>(null);
        public Task CreateFolderStructureAsync(CancellationToken ct=default)=>Task.CompletedTask;
    }
    public void Dispose(){users.Dispose();identityDb.Dispose();connection.Dispose();}
}

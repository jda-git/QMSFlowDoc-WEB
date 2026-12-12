using Microsoft.EntityFrameworkCore;
using PdfSharp.Pdf.IO;
using QMSFlowDoc.Application.Services.Documents;
using QMSFlowDoc.Domain.Entities;
using QMSFlowDoc.Infrastructure.Auditing;
using QMSFlowDoc.Infrastructure.Persistence;
using QMSFlowDoc.Shared.DTOs;
using QMSFlowDoc.Web.Services;

namespace QMSFlowDoc.Tests.Compliance;

public sealed partial class DocumentPublicationTests
{
    [Fact]
    public async Task MigrationDowngradeGuardAllowsDatabaseWithoutInitialPublications()
    {
        var migration=new QMSFlowDoc.Infrastructure.Migrations.AllowInitialDocumentPublication();
        var guard=Assert.Single(migration.DownOperations.OfType<Microsoft.EntityFrameworkCore.Migrations.Operations.SqlOperation>());
        await identityDb.Database.ExecuteSqlRawAsync(guard.Sql);
    }
    [Fact]
    public async Task MigrationDowngradeGuardRejectsInitialPublicationWithoutChangingIt()
    {
        var p=await InitialPreparationAsync(true);
        var migration=new QMSFlowDoc.Infrastructure.Migrations.AllowInitialDocumentPublication();
        var guard=Assert.Single(migration.DownOperations.OfType<Microsoft.EntityFrameworkCore.Migrations.Operations.SqlOperation>());
        await Assert.ThrowsAsync<Microsoft.Data.Sqlite.SqliteException>(()=>identityDb.Database.ExecuteSqlRawAsync(guard.Sql));
        Assert.Null((await service.GetAsync(qp,p.Id)).BaseVersionId);
    }
    [Fact]
    public async Task InitialPreparationUsesOriginalPdfAndDoesNotCreateAnOperationalVersion()
    {
        await MakeInitialAsync(); Assert.Single(await service.InitialSourcesAsync(ap)); var count=storage.Files.Count;
        var p=await InitialPreparationAsync(); Assert.Null(p.BaseVersionId); Assert.Equal(baseVersionId,p.CandidateVersionId); Assert.Equal(count,storage.Files.Count);
        var d=await documents.GetDocumentByIdAsync(documentId); Assert.Equal(DocumentStatus.DRAFT,d!.Status); Assert.DoesNotContain(d.Versions,v=>v.IsCurrent); Assert.True(d.Versions.Single().IsCandidate); Assert.Null(await documents.GetFileContentAsync(documentId));
        Assert.Equal("",(await documents.GetDocumentsAsync()).Single().CurrentVersionLabel);
    }
    [Fact]
    public async Task InitialApprovalAndPersonalReadingDoNotSetEffectiveDateOrApprovedDocumentState()
    {
        var p=await InitialApprovedAsync(); var d=await documents.GetDocumentByIdAsync(documentId); Assert.Equal(DocumentStatus.DRAFT,d!.Status); Assert.Null(d.Versions.Single().EffectiveFrom); Assert.NotNull(d.Versions.Single().ApprovalDate);
        var r=(await readings.ListAsync(rp)).Single(); Assert.Null(r.SourceWarning); Assert.Equal(p.Id,r.Record.PreparationPublicationId); await AcknowledgeAsync(); Assert.Equal(DocumentReadingStatus.ACKNOWLEDGED,(await readings.ListAsync(rp)).Single().Record.Status); Assert.Null(await documents.GetFileContentAsync(documentId));
    }
    [Fact]
    public async Task InitialPublicationRequiresDateAndAllRequiredReadings()
    {
        var p=await InitialApprovedAsync(); await Assert.ThrowsAsync<DocumentWorkflowException>(()=>PublishAsync(p)); clock.Days=1; await Assert.ThrowsAsync<DocumentWorkflowException>(()=>PublishAsync(p));
        var d=await documents.GetDocumentByIdAsync(documentId); Assert.Equal(DocumentStatus.DRAFT,d!.Status); Assert.DoesNotContain(d.Versions,v=>v.IsCurrent);
    }
    [Fact]
    public async Task InitialPublicationMakesExactlyOneVersionEffectiveAndKeepsOriginalApproval()
    {
        var p=await InitialApprovedAsync(); var approvedAt=p.ApprovedAt; await AcknowledgeAsync(); clock.Days=1; await PublishAsync(p); p=await service.GetAsync(qp,p.Id);
        var d=await documents.GetDocumentByIdAsync(documentId); Assert.Equal(DocumentStatus.APPROVED,d!.Status); var v=Assert.Single(d.Versions,v=>v.IsCurrent); Assert.Equal(p.CandidateVersionId,v.Id); Assert.Equal(approvedAt,v.ApprovalDate); Assert.Equal(p.PublishedAt,v.EffectiveFrom); Assert.False(v.IsCandidate); Assert.Equal(storage.Files["base.pdf"],await documents.GetFileContentAsync(documentId)); Assert.Contains(p.Actions,a=>a.Action=="PUBLISH_INITIAL_VERSION");
        await using var db=new QmsDbContext(options,new Keys()); Assert.True((await AuditChainIntegrityService.VerifyAsync(db,new Keys())).IsValid);
    }
    [Fact]
    public async Task InitialPreparationRejectsPreviouslyEffectiveDocumentEvenIfItsStatusWasChanged()
    {
        await MutateAsync(async db=> { (await db.Documents.SingleAsync()).Status=DocumentStatus.DRAFT; var v=await db.DocumentVersions.SingleAsync(); v.ApprovedByUserId=null; v.ApprovalDate=null; });
        await Assert.ThrowsAsync<DocumentWorkflowException>(()=>InitialPreparationAsync()); Assert.Empty(await service.ListAsync(qp));
    }
    [Fact]
    public async Task InitialPreparationRejectsUnreconciledHistoricalApproval()
    {
        await MakeInitialAsync(); await MutateAsync(async db=> { db.DocumentVersions.Add(new(){Id=Guid.NewGuid(),DocumentId=documentId,VersionLabel="0.9",ApprovalDate=DateTime.UtcNow.AddDays(-4),ApprovedByUserId=quality.Id}); await Task.CompletedTask; });
        await Assert.ThrowsAsync<DocumentWorkflowException>(()=>InitialPreparationAsync()); Assert.Empty(await service.ListAsync(qp));
    }
    [Fact]
    public async Task InitialPreparationDoesNotSilentlyInvalidateAnOpenReview()
    {
        await MakeInitialAsync(); await reviews.SaveAsync(ap,Guid.Empty,Guid.Empty,baseVersionId,DocumentReviewKind.VERSION_APPROVAL,new(){Reason="QA: borrador anterior"});
        await Assert.ThrowsAsync<DocumentWorkflowException>(()=>InitialPreparationAsync()); var d=await documents.GetDocumentByIdAsync(documentId); Assert.True(d!.Versions.Single().IsCurrent); Assert.False(d.Versions.Single().IsCandidate);
    }
    [Fact]
    public async Task InitialApprovalCannotBypassPublicationOrChangeFrozenMetadata()
    {
        var p=await InitialPreparationAsync(true);
        await Assert.ThrowsAsync<DocumentWorkflowException>(()=>documents.UpdateStatusAsync(documentId,DocumentStatus.REVIEW,"QA no atajo",quality.Id,"QA"));
        await Assert.ThrowsAsync<DocumentWorkflowException>(()=>documents.UpdateDocumentAsync(documentId,new CreateDocumentRequest("PNT-QA-PUB-001","Título cambiado",null,null,null,null,12,"1.0"),quality.Id,"QA"));
        Assert.Equal(DocumentPublicationStatus.PREPARING,(await service.GetAsync(qp,p.Id)).Status);
    }
    [Fact]
    public async Task InitialCancellationBeforeApprovalRestoresUnapprovedDraftWithoutPublishing()
    {
        var p=await InitialPreparationAsync(true); await service.CancelAsync(qp,p.Id,p.RevisionToken,"QA cancelar antes de aprobar",Password);
        var d=await documents.GetDocumentByIdAsync(documentId); Assert.Equal(DocumentStatus.DRAFT,d!.Status); Assert.True(d.Versions.Single().IsCurrent); Assert.False(d.Versions.Single().IsCandidate); Assert.Null(d.Versions.Single().ApprovalDate); Assert.Null(d.Versions.Single().EffectiveFrom);
        Assert.Empty(await service.InitialSourcesAsync(qp)); await Assert.ThrowsAsync<DocumentWorkflowException>(()=>InitialPreparationAsync());
    }
    [Fact]
    public async Task InitialCancellationAfterApprovalPreservesDecisionAndAllowsOnlyAnotherEdition()
    {
        var p=await InitialApprovedAsync(); await AcknowledgeAsync(); await service.CancelAsync(qp,p.Id,p.RevisionToken,"QA replantear alta inicial",Password);
        var d=await documents.GetDocumentByIdAsync(documentId); var old=d!.Versions.Single(); Assert.Equal(p.ApprovedAt,old.ApprovalDate); Assert.False(old.IsCurrent); Assert.False(old.IsCandidate); Assert.Null(old.EffectiveFrom); Assert.Equal(DocumentReadingStatus.ACKNOWLEDGED,(await readings.ListAsync(rp)).Single().Record.Status);
        Assert.True(await documents.UploadFileAsync(documentId,storage.Successor,"replanned.pdf","application/pdf","1.1","QA nueva edición tras cancelar",uploader.Id,"QA")); var next=(await documents.GetDocumentByIdAsync(documentId))!.Versions.Single(v=>v.IsCurrent);
        var id=await service.PrepareInitialAsync(ap,next.Id,"QA nueva preparación identificada"); Assert.NotEqual(p.Id,id); Assert.Null((await service.GetAsync(qp,id)).BaseVersionId);
    }
    [Fact]
    public async Task InitialPublicationFailureRollsBackDocumentStatusVersionAndAudit()
    {
        var p=await InitialApprovedAsync(); await AcknowledgeAsync(); clock.Days=1; await identityDb.Database.ExecuteSqlRawAsync("CREATE TRIGGER QA_BlockInitial BEFORE UPDATE ON Documents WHEN NEW.Status='APPROVED' BEGIN SELECT RAISE(ABORT,'QA failure'); END;");
        await Assert.ThrowsAsync<DbUpdateException>(()=>PublishAsync(p)); var d=await documents.GetDocumentByIdAsync(documentId); Assert.Equal(DocumentStatus.DRAFT,d!.Status); Assert.False(d.Versions.Single().IsCurrent); Assert.Null(d.Versions.Single().EffectiveFrom); Assert.False(await identityDb.AuditLogs.AnyAsync(a=>a.Action=="PUBLISH_INITIAL_VERSION"));
    }
    [Fact]
    public async Task InitialMetadataOrFileDriftBlocksApprovalWithoutOverwritingTheReview()
    {
        var p=await InitialPreparationAsync(true); var token=await ReviewAsync(p); await MutateAsync(async db=>(await db.Documents.SingleAsync()).Title="QA identificación diferente");
        await Assert.ThrowsAsync<DocumentWorkflowException>(()=>service.ApproveAsync(qp,p.Id,p.RevisionToken,token,DateTime.Today.AddDays(1),new[]{readerStaff},"QA no certificar otra identificación",Password)); Assert.Equal(DocumentPublicationStatus.PREPARING,(await service.GetAsync(qp,p.Id)).Status);
    }
    [Fact]
    public async Task DuplicateOrdinaryUploadCannotLeakCurrentFlagsThroughLaterIdentitySave()
    {
        await MakeInitialAsync(); var fileCount=storage.Files.Count;
        await Assert.ThrowsAsync<DocumentWorkflowException>(()=>documents.UploadFileAsync(documentId,storage.Successor,"duplicate.pdf","application/pdf","1.0","QA duplicado",uploader.Id,"QA"));
        var currentUser=await users.FindByIdAsync(quality.Id.ToString()); await users.ResetAccessFailedCountAsync(currentUser!);
        var d=await documents.GetDocumentByIdAsync(documentId); Assert.True(d!.Versions.Single().IsCurrent); Assert.Equal(fileCount,storage.Files.Count); Assert.False(await identityDb.AuditLogs.AnyAsync(a=>a.Action=="UPLOAD"));
    }
    [Fact]
    public async Task OldDraftInLongLivedContextCannotUploadOverPublishedInitialVersion()
    {
        var p=await InitialApprovedAsync(); await identityDb.Entry(await identityDb.Documents.SingleAsync()).ReloadAsync();
        Assert.Equal(DocumentStatus.DRAFT,(await identityDb.Documents.SingleAsync()).Status); await AcknowledgeAsync(); clock.Days=1; await PublishAsync(p);
        await Assert.ThrowsAsync<DocumentWorkflowException>(()=>documents.UploadFileAsync(documentId,storage.Successor,"unsafe.pdf","application/pdf","1.1","QA estado antiguo",uploader.Id,"QA"));
        Assert.Equal(DocumentStatus.APPROVED,(await documents.GetDocumentByIdAsync(documentId))!.Status); Assert.Equal(p.CandidateVersionId,(await documents.GetDocumentByIdAsync(documentId))!.Versions.Single(v=>v.IsCurrent).Id);
    }
    [Fact]
    public async Task InitialPdfDossierIndexAndPriorReadingHaveNoInventedBaseVersion()
    {
        var p=await InitialApprovedAsync(); var view=(await readings.ListAsync(rp)).Single(); var report=new DocumentPublicationPdfService();
        var outputs=new Dictionary<string,byte[]> { ["inicial-expediente.pdf"]=report.Record(p,"LABORATORIO QA - SIMULACRO"),["inicial-listado.pdf"]=report.List(new[]{p},"LABORATORIO QA - SIMULACRO","Alta inicial ficticia, no vigente"),["inicial-lectura-previa.pdf"]=new DocumentReadingPdfService().Record(view,"LABORATORIO QA - SIMULACRO") };
        foreach(var item in outputs) { using var parsed=PdfReader.Open(new MemoryStream(item.Value),PdfDocumentOpenMode.Import); Assert.True(parsed.PageCount>0); var output=Environment.GetEnvironmentVariable("QMS_INITIAL_PUBLICATION_QA_DIR"); if(!string.IsNullOrWhiteSpace(output)) { Directory.CreateDirectory(output); await File.WriteAllBytesAsync(Path.Combine(output,item.Key),item.Value); } }
        await service.LogExportAsync(qp,p.Id,outputs["inicial-expediente.pdf"]);
    }
    private async Task MakeInitialAsync()=>await MutateAsync(async db=> { var d=await db.Documents.SingleAsync(); d.Status=DocumentStatus.DRAFT; d.NextReviewDue=null; var v=await db.DocumentVersions.SingleAsync(); v.ApprovalDate=null; v.ApprovedByUserId=null; v.EffectiveFrom=null; });
    private async Task<DocumentPublication> InitialPreparationAsync(bool reset=false) { if(reset) await MakeInitialAsync(); return await service.GetAsync(qp,await service.PrepareInitialAsync(ap,baseVersionId,"SIMULACRO: primera publicación sin fuente operativa anterior; lectura y condiciones antes de usar")); }
    private async Task<DocumentPublication> InitialApprovedAsync() { var p=await InitialPreparationAsync(true); var token=await ReviewAsync(p); await service.ApproveAsync(qp,p.Id,p.RevisionToken,token,DateTime.Today.AddDays(1),new[]{readerStaff},"QA primer PNT: lector afectado y condiciones definidas, NO VIGENTE",Password); return await service.GetAsync(qp,p.Id); }
}

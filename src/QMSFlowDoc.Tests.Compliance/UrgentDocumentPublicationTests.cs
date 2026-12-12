using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using PdfSharp.Pdf.IO;
using QMSFlowDoc.Application.Services.Documents;
using QMSFlowDoc.Domain.Entities;
using QMSFlowDoc.Infrastructure.Auditing;
using QMSFlowDoc.Infrastructure.Persistence;
using QMSFlowDoc.Web.Services;

namespace QMSFlowDoc.Tests.Compliance;

public sealed partial class DocumentPublicationTests
{
    [Fact]
    public async Task UrgencyMigrationCannotDiscardAnUrgentPlan()
    {
        var migration=new QMSFlowDoc.Infrastructure.Migrations.AddUrgentDocumentPublications(); var guard=Assert.Single(migration.DownOperations.OfType<Microsoft.EntityFrameworkCore.Migrations.Operations.SqlOperation>());
        await identityDb.Database.ExecuteSqlRawAsync(guard.Sql); await UrgentPreparedAsync();
        await Assert.ThrowsAsync<Microsoft.Data.Sqlite.SqliteException>(()=>identityDb.Database.ExecuteSqlRawAsync(guard.Sql));
    }
    [Fact]
    public async Task FailedUrgencyClosureRollsBackTemporaryValidityAndAudit()
    {
        var p=await UrgentPublishedAsync(); await identityDb.Database.ExecuteSqlRawAsync("CREATE TRIGGER QA_BlockUrgencyClosure BEFORE UPDATE ON DocumentPublications WHEN NEW.RegularizedAt IS NOT NULL BEGIN SELECT RAISE(ABORT,'QA failure'); END;");
        await Assert.ThrowsAsync<DbUpdateException>(()=>service.RegularizeUrgencyAsync(qp,p.Id,p.RevisionToken,UrgencyClosure(),Password));
        Assert.Null((await service.GetAsync(qp,p.Id)).RegularizedAt); Assert.NotNull((await documents.GetDocumentByIdAsync(documentId))!.Versions.Single(v=>v.IsCurrent).UrgentValidUntil); Assert.False(await identityDb.AuditLogs.AnyAsync(a=>a.Action=="REGULARIZE_URGENT_PUBLICATION"));
    }
    [Fact]
    public async Task ExpiredUrgencyBlocksReadingSourceAndControllerPrintAndView()
    {
        var p=await UrgentPreparedAsync(); var token=await ReviewAsync(p); await service.ApproveAsync(qp,p.Id,p.RevisionToken,token,DateTime.Today,new[]{readerStaff},"QA lectores",Password); p=await service.GetAsync(qp,p.Id); await AcknowledgeAsync(); await PublishAsync(p);
        await MutateAsync(async db=>(await db.DocumentVersions.SingleAsync(v=>v.Id==p.CandidateVersionId)).UrgentValidUntil=DateTime.Today.AddDays(-1));
        var reading=(await readings.ListAsync(rp)).Single(); Assert.Contains("NO USAR",reading.SourceWarning); await Assert.ThrowsAsync<DocumentWorkflowException>(()=>readings.SourceFileAsync(rp,reading.Record.Id));
        var factory=new Factory(options); var access=new ControlledRecordAccessService(factory,new QMSFlowDoc.Infrastructure.Services.Identity.PermissionService(identityDb,null!,users));
        var controller=new QMSFlowDoc.Web.Controllers.DocumentsController(documents,new QMSFlowDoc.Infrastructure.Services.Documents.PdfWatermarkService(),access,identityDb,Microsoft.Extensions.Logging.Abstractions.NullLogger<QMSFlowDoc.Web.Controllers.DocumentsController>.Instance) { ControllerContext=new(){HttpContext=new Microsoft.AspNetCore.Http.DefaultHttpContext {User=qp}} };
        Assert.Equal(409,Assert.IsType<Microsoft.AspNetCore.Mvc.ConflictObjectResult>(await controller.ViewDocument(documentId)).StatusCode); Assert.Equal(409,Assert.IsType<Microsoft.AspNetCore.Mvc.ConflictObjectResult>(await controller.PrintDocument(documentId)).StatusCode);
    }
    [Fact]
    public async Task OrdinaryPublicationCannotBeApprovedForToday()
    {
        var p=await PrepareAsync(); var control=await ReviewAsync(p,false);
        await Assert.ThrowsAsync<DocumentWorkflowException>(()=>service.ApproveAsync(qp,p.Id,p.RevisionToken,control,DateTime.Today,Array.Empty<Guid>(),"QA no urgencia",Password));
    }
    [Fact]
    public async Task UrgencyPlanRequiresActiveResponsibleAndEssentialSafety()
    {
        var p=await PrepareAsync(); var plan=UrgencyPlan(); plan.EssentialSafetyConfirmed=false;
        await Assert.ThrowsAsync<DocumentWorkflowException>(()=>service.AuthorizeUrgencyAsync(qp,p.Id,p.RevisionToken,plan,Password));
        plan.EssentialSafetyConfirmed=true; plan.ResponsibleStaffId=Guid.NewGuid(); await Assert.ThrowsAsync<DocumentWorkflowException>(()=>service.AuthorizeUrgencyAsync(qp,p.Id,p.RevisionToken,plan,Password));
        Assert.Null((await service.GetAsync(qp,p.Id)).UrgencyPlanJson);
    }
    [Fact]
    public async Task UrgencyRequiresApproverPasswordAndActiveStaff()
    {
        var p=await PrepareAsync(); await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>service.AuthorizeUrgencyAsync(rp,p.Id,p.RevisionToken,UrgencyPlan(),Password));
        await Assert.ThrowsAsync<DocumentWorkflowException>(()=>service.AuthorizeUrgencyAsync(qp,p.Id,p.RevisionToken,UrgencyPlan(),"wrong"));
        await MutateAsync(async db=>(await db.StaffProfiles.SingleAsync(s=>s.UserId==quality.Id)).IsActive=false);
        await Assert.ThrowsAsync<DocumentWorkflowException>(()=>service.AuthorizeUrgencyAsync(qp,p.Id,p.RevisionToken,UrgencyPlan(),Password));
    }
    [Fact]
    public async Task UrgencyDatesAreValidatedAndIdentityComesFromServer()
    {
        var p=await PrepareAsync(); var plan=UrgencyPlan(); plan.RegularizeBy=plan.ValidUntil.AddDays(1);
        await Assert.ThrowsAsync<DocumentWorkflowException>(()=>service.AuthorizeUrgencyAsync(qp,p.Id,p.RevisionToken,plan,Password));
        plan=UrgencyPlan(); plan.ResponsibleName="Forged"; plan.ResponsibleUserId=uploader.Id; await service.AuthorizeUrgencyAsync(qp,p.Id,p.RevisionToken,plan,Password);
        var saved=DocumentPublicationService.Urgency(await service.GetAsync(qp,p.Id))!; Assert.Equal(reader.Id,saved.ResponsibleUserId); Assert.NotEqual("Forged",saved.ResponsibleName);
    }
    [Fact]
    public async Task UrgencyDoesNotBypassReviewOrRequiredReadings()
    {
        var p=await UrgentPreparedAsync(); await Assert.ThrowsAsync<DocumentWorkflowException>(()=>service.ApproveAsync(qp,p.Id,p.RevisionToken,Guid.NewGuid(),DateTime.Today,new[]{readerStaff},"QA no control",Password));
        var token=await ReviewAsync(p); await service.ApproveAsync(qp,p.Id,p.RevisionToken,token,DateTime.Today,new[]{readerStaff},"QA urgente, lectura necesaria",Password); p=await service.GetAsync(qp,p.Id);
        await Assert.ThrowsAsync<DocumentWorkflowException>(()=>PublishAsync(p)); await AcknowledgeAsync(); await PublishAsync(p); Assert.Equal(DocumentPublicationStatus.PUBLISHED,(await service.GetAsync(qp,p.Id)).Status);
    }
    [Fact]
    public async Task UrgentSuccessorCanPublishTodayWithoutChangingOriginalApproval()
    {
        var p=await UrgentPublishedAsync(); var v=(await documents.GetDocumentByIdAsync(documentId))!.Versions.Single(v=>v.IsCurrent);
        Assert.Equal(p.CandidateVersionId,v.Id); Assert.Equal(p.ApprovedAt,v.ApprovalDate); Assert.Equal(p.PublishedAt,v.EffectiveFrom); Assert.Equal(DateTime.Today.AddDays(7),v.UrgentValidUntil);
        Assert.Contains("pendiente",DocumentPublicationService.UrgencyStatus(p,DateTime.Today)); await using var db=new QmsDbContext(options,new Keys()); Assert.True((await AuditChainIntegrityService.VerifyAsync(db,new Keys())).IsValid);
    }
    [Fact]
    public async Task InitialDocumentCanUseUrgencyWithoutInventingBase()
    {
        var p=await InitialPreparationAsync(true); await service.AuthorizeUrgencyAsync(qp,p.Id,p.RevisionToken,UrgencyPlan(),Password); p=await service.GetAsync(qp,p.Id); var token=await ReviewAsync(p,false);
        await service.ApproveAsync(qp,p.Id,p.RevisionToken,token,DateTime.Today,Array.Empty<Guid>(),"QA inicial urgente sin lectores, justificado",Password); p=await service.GetAsync(qp,p.Id); await PublishAsync(p); Assert.Null(p.BaseVersionId); Assert.Equal(DocumentStatus.APPROVED,(await documents.GetDocumentByIdAsync(documentId))!.Status);
    }
    [Fact]
    public async Task ApprovedUrgencyCannotSilentlyExtendOrChangePlan()
    {
        var p=await UrgentPreparedAsync(); var token=await ReviewAsync(p,false); await service.ApproveAsync(qp,p.Id,p.RevisionToken,token,DateTime.Today,Array.Empty<Guid>(),"QA condiciones",Password); p=await service.GetAsync(qp,p.Id); var plan=UrgencyPlan(); plan.ValidUntil=DateTime.Today.AddMonths(2);
        await Assert.ThrowsAsync<DocumentWorkflowException>(()=>service.AuthorizeUrgencyAsync(qp,p.Id,p.RevisionToken,plan,Password)); Assert.Equal(DateTime.Today.AddDays(7),DocumentPublicationService.Urgency(await service.GetAsync(qp,p.Id))!.ValidUntil);
    }
    [Fact]
    public async Task InactiveUrgencyOwnerBlocksPublication()
    {
        var p=await UrgentPreparedAsync(); var token=await ReviewAsync(p,false); await service.ApproveAsync(qp,p.Id,p.RevisionToken,token,DateTime.Today,Array.Empty<Guid>(),"QA condiciones",Password); p=await service.GetAsync(qp,p.Id);
        await MutateAsync(async db=>(await db.StaffProfiles.SingleAsync(s=>s.Id==readerStaff)).IsActive=false); await Assert.ThrowsAsync<DocumentWorkflowException>(()=>PublishAsync(p));
    }
    [Fact]
    public async Task RegularizationRequiresEvidenceAndPreservesApprovalAndEffectiveDates()
    {
        var p=await UrgentPublishedAsync(); await Assert.ThrowsAsync<DocumentWorkflowException>(()=>service.RegularizeUrgencyAsync(qp,p.Id,p.RevisionToken,new(),Password));
        await service.RegularizeUrgencyAsync(qp,p.Id,p.RevisionToken,UrgencyClosure(),Password); var closed=await service.GetAsync(qp,p.Id); Assert.NotNull(closed.RegularizedAt); Assert.NotNull(closed.UrgencyPlanJson); var v=(await documents.GetDocumentByIdAsync(documentId))!.Versions.Single(v=>v.IsCurrent); Assert.Null(v.UrgentValidUntil); Assert.Equal(p.ApprovedAt,v.ApprovalDate); Assert.Equal(p.PublishedAt,v.EffectiveFrom);
        await Assert.ThrowsAsync<DocumentWorkflowException>(()=>service.RegularizeUrgencyAsync(qp,closed.Id,closed.RevisionToken,UrgencyClosure(),Password));
    }
    [Fact]
    public async Task ExpiredUrgencyCannotBeRehabilitatedByRegularizationOrOrdinaryDownload()
    {
        var p=await UrgentPublishedAsync(); clock.Days=8; await Assert.ThrowsAsync<DocumentWorkflowException>(()=>service.RegularizeUrgencyAsync(qp,p.Id,p.RevisionToken,UrgencyClosure(),Password));
        await MutateAsync(async db=>(await db.DocumentVersions.SingleAsync(v=>v.Id==p.CandidateVersionId)).UrgentValidUntil=DateTime.Today.AddDays(-1)); await Assert.ThrowsAsync<DocumentWorkflowException>(()=>documents.GetFileContentAsync(documentId));
        Assert.Contains("NO USAR",DocumentPublicationService.UrgencyStatus(p,DateTime.Today.AddDays(8)));
    }
    [Fact]
    public async Task PeriodicReviewCannotExtendUrgentAuthorization()
    {
        var p=await UrgentPublishedAsync(); var d=(await documents.GetDocumentByIdAsync(documentId))!;
        Assert.Throws<DocumentWorkflowException>(()=>DocumentReviewPolicy.Source(d,d.Versions.Single(v=>v.IsCurrent),DocumentReviewKind.PERIODIC_NO_CHANGE));
    }
    [Fact]
    public async Task ClosureAsWithdrawnRequiresActualWithdrawalAndDoesNotRestoreOldVersion()
    {
        var p=await UrgentPublishedAsync(); var form=UrgencyClosure(); form.EndedByWithdrawalOrReplacement=true;
        await Assert.ThrowsAsync<DocumentWorkflowException>(()=>service.RegularizeUrgencyAsync(qp,p.Id,p.RevisionToken,form,Password));
        await documents.UpdateStatusAsync(documentId,DocumentStatus.OBSOLETE,"QA retirada segura",quality.Id,"QA"); clock.Days=8; await service.RegularizeUrgencyAsync(qp,p.Id,p.RevisionToken,form,Password);
        Assert.NotNull((await service.GetAsync(qp,p.Id)).RegularizedAt); Assert.Equal(DocumentStatus.OBSOLETE,(await documents.GetDocumentByIdAsync(documentId))!.Status); Assert.False((await documents.GetDocumentByIdAsync(documentId))!.Versions.Single(v=>v.Id==baseVersionId).IsCurrent);
    }
    [Fact]
    public async Task UrgencyRegularizationRejectsChangedSourceAndStaleRevision()
    {
        var p=await UrgentPublishedAsync(); await Assert.ThrowsAsync<DbUpdateConcurrencyException>(()=>service.RegularizeUrgencyAsync(qp,p.Id,Guid.NewGuid(),UrgencyClosure(),Password));
        await MutateAsync(async db=>(await db.Documents.SingleAsync()).Title="QA cambiada"); await Assert.ThrowsAsync<DocumentWorkflowException>(()=>service.RegularizeUrgencyAsync(qp,p.Id,p.RevisionToken,UrgencyClosure(),Password));
    }
    [Fact]
    public async Task UrgencyPdfDossierAndListAreReadableForQa()
    {
        var p=await UrgentPublishedAsync(); await service.RegularizeUrgencyAsync(qp,p.Id,p.RevisionToken,UrgencyClosure(),Password); p=await service.GetAsync(qp,p.Id); var pdf=new DocumentPublicationPdfService();
        var outputs=new Dictionary<string,byte[]> { ["urgente-expediente.pdf"]=pdf.Record(p,"LABORATORIO QA - SIMULACRO"), ["urgente-listado.pdf"]=pdf.List(new[]{p},"LABORATORIO QA - SIMULACRO","Urgencia ficticia regularizada") };
        foreach(var item in outputs) { using var parsed=PdfReader.Open(new MemoryStream(item.Value),PdfDocumentOpenMode.Import); Assert.True(parsed.PageCount>0); var dir=Environment.GetEnvironmentVariable("QMS_URGENCY_QA_DIR"); if(!string.IsNullOrWhiteSpace(dir)) { Directory.CreateDirectory(dir); await File.WriteAllBytesAsync(Path.Combine(dir,item.Key),item.Value); } }
    }
    private DocumentUrgencyPlan UrgencyPlan()=>new() { ReasonAndRisk="QA corrección de instrucción que puede afectar seguridad",Scope="QA personal autorizado del área",SafetyAndCompetence="QA validez y competencia verificadas; supervisión identificada",EssentialCommunicationEvidence="QA acta de instrucciones esenciales comunicadas",PendingFormalities="QA incorporar acta de formación al expediente y comprobar copias",ResponsibleStaffId=readerStaff,EssentialSafetyConfirmed=true };
    private static DocumentUrgencyClosure UrgencyClosure()=>new() { TrainingAndCommunication="QA actas personales y comunicación comprobadas",IndexCopiesAndEffectiveness="QA índice y retirada física comprobados, sin incidencias",Conclusion="QA condiciones resueltas; desviaciones valoradas",Evidence=new(){Code="REG-QA-CIERRE",Version="1.0",RepositoryReference="Repositorio QA restringido, simulacro",ApprovedBy="QA custodio",ApprovedOn=DateTime.Today,Sha256=new string('A',64)} };
    private async Task<DocumentPublication> UrgentPreparedAsync() { var p=await PrepareAsync(); await service.AuthorizeUrgencyAsync(qp,p.Id,p.RevisionToken,UrgencyPlan(),Password); return await service.GetAsync(qp,p.Id); }
    private async Task<DocumentPublication> UrgentPublishedAsync() { var p=await UrgentPreparedAsync(); var token=await ReviewAsync(p,false); await service.ApproveAsync(qp,p.Id,p.RevisionToken,token,DateTime.Today,Array.Empty<Guid>(),"QA instrucciones esenciales garantizadas; sin lectores nominales adicionales, justificado",Password); p=await service.GetAsync(qp,p.Id); await PublishAsync(p); return await service.GetAsync(qp,p.Id); }
}

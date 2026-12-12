using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using QMSFlowDoc.Application.Services.Documents;
using QMSFlowDoc.Domain.Entities;
using QMSFlowDoc.Infrastructure.Services.Quality;
using QMSFlowDoc.Web.Services;

namespace QMSFlowDoc.Tests.Compliance;

public sealed partial class CapaPlanTests
{
    private readonly Guid recurrentNC=Guid.NewGuid(),recurrentCapa=Guid.NewGuid();
    private async Task AddRecurrenceSource()
    {
        await Change(db=>{db.Nonconformities.Add(new(){Id=recurrentNC,Title="Recurrencia QA",Status=NCStatus.ACTION,DetectedAt=new(2026,9,1)});db.CapaActions.Add(new(){Id=recurrentCapa,NCId=recurrentNC,Description="Acción del nuevo expediente QA",Status=CAPAStatus.OPEN,DueDate=new(2026,12,1)});return Task.CompletedTask;});
        var c=(await service.ReadAsync(principal)).Rows.Single(c=>c.CapaId==recurrentCapa);var f=Plan();f.OriginalPlanDate=new(2026,9,2);f.OriginalImplementationDue=new(2026,9,20);f.OriginalFinalDue=new(2026,9,30);
        await service.RecordAsync(principal,recurrentCapa,c.Token,c.SourceHash,CapaPlanKind.REGISTER_PLAN,f,Password,"Plan original del segundo expediente QA");
    }
    private async Task<CapaPlanForm> LinkForm(Guid target)
    {
        var antecedent=(await service.ReadAsync(principal)).Rows.Single(c=>c.CapaId==target);var f=Extension();f.NewDue=null;f.RelatedCapaId=target;f.RelatedSourceHash=antecedent.PrimaryHash;f.OccurrenceDate=new(2026,8,25);f.RelationshipAssessment="Criterios y evidencia comparados QA; mismo proceso y mecanismo, no mera coincidencia textual";return f;
    }
    private async Task LinkRecurrence()
    {
        var c=(await service.ReadAsync(principal)).Rows.Single(c=>c.CapaId==recurrentCapa);await service.RecordAsync(principal,recurrentCapa,c.Token,c.SourceHash,CapaPlanKind.LINK_RECURRENCE,await LinkForm(capa),Password,"Recurrencia documentada QA");
    }
    private async Task<CapaPlanForm> ReviewedVerification(CapaEffectivenessResult result=CapaEffectivenessResult.EFFECTIVE)
    {
        var f=Verification(result);f.ObservationStart=new(2026,9,1);f.ObservationEnd=new(2026,9,30);f.VerificationDate=new(2026,10,1);f.RecurrenceLinksReviewed=true;f.RecurrenceReviewHash=(await Card()).IncomingDigest;f.Findings="Revisados todos los vínculos actuales y su evidencia. Episodio previo al nuevo periodo, impacto y seguimiento QA contrastados con criterios; sin nuevos episodios durante este periodo declarado.";return f;
    }
    [Fact]public async Task RecurrenceIsExplicitCrossCaseAndNeverChangesSourceOrClosesAnything()
    {
        await Register();await AddRecurrenceSource();var before=(await Card()).Primary;await LinkRecurrence();var c=await Card();Assert.Single(c.Incoming);Assert.True(c.NeedsRecurrenceReview);Assert.Equal(before,c.Primary);Assert.Equal(new DateTime(2026,7,31),c.State.OriginalFinal);using var db=Db();Assert.Equal(2,await db.CapaActions.CountAsync());Assert.All(await db.Nonconformities.ToListAsync(),n=>Assert.Equal(NCStatus.ACTION,n.Status));
        var link=await db.CapaPlanEntries.SingleAsync(e=>e.Kind==CapaPlanKind.LINK_RECURRENCE);Assert.Contains(capa.ToString(),CapaPlanService.Describe(link));Assert.Contains("mecanismo",CapaPlanService.Describe(link));
    }
    [Fact]public async Task NewRecurrenceInvalidatesPriorFavourableProjectionAndBlocksClosure()
    {
        await ReadyEffective();await Reconcile();await ReadyNC();await AddRecurrenceSource();await LinkRecurrence();var c=await Card();Assert.False(c.PrimaryCurrent);Assert.True(c.NeedsRecurrenceReview);Assert.Equal(CAPAStatus.VERIFIED,c.SourceStatus);Assert.Equal(CAPAStatus.DONE,c.Proposed!.Status);await Assert.ThrowsAsync<InvalidOperationException>(()=>CloseNC());
        await Reconcile();Assert.Equal(CAPAStatus.DONE,(await Card()).SourceStatus);Assert.True((await Card()).NeedsRecurrenceReview);await Assert.ThrowsAsync<InvalidOperationException>(()=>CloseNC());
    }
    [Fact]public async Task ExplicitReviewAndNewReconciliationCanRestoreFavourableFollowup()
    {
        await ReadyEffective();await Reconcile();await ReadyNC();await AddRecurrenceSource();await LinkRecurrence();await Record(CapaPlanKind.VERIFY_EFFECTIVENESS,await ReviewedVerification());Assert.False((await Card()).NeedsRecurrenceReview);Assert.False((await Card()).PrimaryCurrent);await Reconcile();await CloseNC();Assert.True((await Card()).ParentClosed);
    }
    [Fact]public async Task KnownRecurrenceInsideObservedPeriodCannotBeDeclaredAbsent()
    {
        await ReadyEffective();await AddRecurrenceSource();await LinkRecurrence();var f=await ReviewedVerification();f.ObservationStart=new(2026,8,1);await Assert.ThrowsAsync<DocumentWorkflowException>(()=>Record(CapaPlanKind.VERIFY_EFFECTIVENESS,f));
        f.EffectivenessResult=CapaEffectivenessResult.NOT_EFFECTIVE;f.RecurrenceObservation=CapaRecurrenceObservation.OBSERVED;await Record(CapaPlanKind.VERIFY_EFFECTIVENESS,f);Assert.Equal(CapaEffectivenessResult.NOT_EFFECTIVE,CapaPlanService.Form((await Card()).State.Verification!).EffectivenessResult);
    }
    [Theory][InlineData(0)][InlineData(1)][InlineData(2)]
    public async Task MissingStaleOrPredatedRecurrenceReviewCannotCertifyEfficacy(int issue)
    {
        await ReadyEffective();await AddRecurrenceSource();await LinkRecurrence();var f=await ReviewedVerification();if(issue==0)f.RecurrenceLinksReviewed=false;if(issue==1)f.RecurrenceReviewHash="stale";if(issue==2){f.ObservationStart=new(2026,7,21);f.ObservationEnd=new(2026,8,20);f.VerificationDate=new(2026,8,21);}await Assert.ThrowsAnyAsync<Exception>(()=>Record(CapaPlanKind.VERIFY_EFFECTIVENESS,f));Assert.True((await Card()).NeedsRecurrenceReview);
    }
    [Fact]public async Task DuplicateAndCyclicRecurrenceLinksAreRejected()
    {
        await Register();await AddRecurrenceSource();await LinkRecurrence();await Assert.ThrowsAsync<DocumentWorkflowException>(LinkRecurrence);await Assert.ThrowsAsync<DocumentWorkflowException>(async()=>await Record(CapaPlanKind.LINK_RECURRENCE,await LinkForm(recurrentCapa)));
    }
    [Theory][InlineData(0)][InlineData(1)][InlineData(2)][InlineData(3)]
    public async Task RecurrenceRequiresOtherCaseDateCriteriaAndFreshReference(int issue)
    {
        await Register();await AddRecurrenceSource();var f=await LinkForm(recurrentCapa);if(issue==0)f.RelatedCapaId=capa;if(issue==1)f.OccurrenceDate=new(2027,1,1);if(issue==2)f.RelationshipAssessment="";if(issue==3)f.RelatedSourceHash="stale";await Assert.ThrowsAnyAsync<Exception>(()=>Record(CapaPlanKind.LINK_RECURRENCE,f));Assert.Empty((await Card()).Incoming);
    }
    [Fact]public async Task SameNCIsNotCrossExpedientAndArchivedAntecedentIsNotSelectable()
    {
        await Register();await AddRecurrenceSource();var f=await LinkForm(recurrentCapa);await Change(async db=>(await db.CapaActions.SingleAsync(c=>c.Id==recurrentCapa)).NCId=nc);await Assert.ThrowsAsync<DocumentWorkflowException>(()=>Record(CapaPlanKind.LINK_RECURRENCE,f));
        await Change(async db=>(await db.CapaActions.SingleAsync(c=>c.Id==recurrentCapa)).IsDeleted=true);await Assert.ThrowsAsync<DocumentWorkflowException>(()=>Record(CapaPlanKind.LINK_RECURRENCE,f));
    }
    [Fact]public async Task ArchivingOriginDoesNotEraseIncomingPendingReview()
    {
        await ReadyEffective();await Reconcile();await ReadyNC();await AddRecurrenceSource();await LinkRecurrence();await Change(async db=>(await db.CapaActions.SingleAsync(c=>c.Id==recurrentCapa)).IsDeleted=true);Assert.Single((await Card()).Incoming);Assert.True((await Card()).NeedsRecurrenceReview);await Assert.ThrowsAsync<InvalidOperationException>(()=>CloseNC());
    }
    [Fact]public async Task AdministrativeFactualWithdrawalPreservesLinkHistory()
    {
        await Register();await AddRecurrenceSource();await LinkRecurrence();await Change(async db=>(await db.Roles.SingleAsync()).Name="Administrador");var other=(await service.ReadAsync(principal)).Rows.Single(c=>c.CapaId==recurrentCapa);var f=Extension();f.NewDue=null;await service.RecordAsync(principal,recurrentCapa,other.Token,other.SourceHash,CapaPlanKind.WITHDRAW_LAST,f,Password,"Error factual QA con evidencia");Assert.Empty((await Card()).Incoming);using var db=Db();Assert.Single(db.CapaPlanEntries.Where(e=>e.Kind==CapaPlanKind.LINK_RECURRENCE));Assert.Single(db.CapaPlanEntries.Where(e=>e.Kind==CapaPlanKind.WITHDRAW_LAST));
    }
    [Fact]public async Task LegacyAntecedentWithIncomingLinkCannotUseOldVerifyOrClose()
    {
        await Change(async db=>(await db.CapaActions.SingleAsync()).Status=CAPAStatus.VERIFIED);await ReadyNC();await AddRecurrenceSource();await LinkRecurrence();await using var db=Db();var quality=new QualityService(db,users,keys);Assert.True((await quality.GetNCByIdAsync(nc))!.Actions.Single().HasControlledPlan);await Assert.ThrowsAsync<InvalidOperationException>(()=>quality.VerifyCAPAAsync(capa,"legacy",actor,"QA"));await Assert.ThrowsAsync<InvalidOperationException>(()=>CloseNC());
    }
    [Fact]public async Task FailedSignatureCannotLeavePartialLinkAndChangesDuringPdfBlockDelivery()
    {
        await Register();await AddRecurrenceSource();keys.FailSigning=true;await Assert.ThrowsAnyAsync<Exception>(LinkRecurrence);keys.FailSigning=false;Assert.Empty((await Card()).Incoming);
        renderer.Before=()=>LinkRecurrence().GetAwaiter().GetResult();await Assert.ThrowsAsync<DbUpdateConcurrencyException>(()=>service.ExportAsync(principal,capa));
    }
    [Fact]public async Task RecurrencePdfContainsIncomingPendingAndDoesNotClaimOfficialIndicator()
    {
        await ReadyEffective();await Reconcile();await AddRecurrenceSource();await LinkRecurrence();var p=await service.ExportAsync(principal,capa);var text=string.Join("\n",p.Report.Sections.SelectMany(s=>s.Fields).Select(f=>f.Value));Assert.Contains(recurrentCapa.ToString(),text);Assert.Contains("revisión específica pendiente: Sí",text);Assert.Contains("25/08/2026",text);Assert.DoesNotContain(Password,text);
        var dir=Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(),"..","..","..","..","..","scratch","capa-recurrence-qa"));Directory.CreateDirectory(dir);await File.WriteAllBytesAsync(Path.Combine(dir,"capa-recurrencia-simulacro.pdf"),p.Bytes);
    }
}

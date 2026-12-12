using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using QMSFlowDoc.Application.Services.Documents;
using QMSFlowDoc.Domain.Entities;
using QMSFlowDoc.Infrastructure.Services.Documents;
using System.Text.Json;
using QMSFlowDoc.Web.Services;

namespace QMSFlowDoc.Tests.Compliance;

public sealed partial class CapaPlanTests
{
    private readonly Guid executor=Guid.NewGuid();
    private async Task AddExecutor()
    {
        if(await users.FindByIdAsync(executor.ToString())==null)
            Assert.True((await users.CreateAsync(new(){Id=executor,UserName="executor-"+executor,FullName="Ejecutor CAPA SIMULACRO",IsActive=true},Password)).Succeeded);
    }
    private CapaPlanForm Execution()=>new(){ImplementationDate=new(2026,7,20),ImplementationByUserId=executor,ImplementationDetails="Implantación real QA según acta de formación y comprobación del nuevo procedimiento",FollowUpAndCommunication="Observar veinte jornadas y remitir evidencias al revisor",EvidenceVersionId=version};
    private async Task Implement(){await AddExecutor();await Record(CapaPlanKind.RECORD_IMPLEMENTATION,Execution());}
    private CapaPlanForm Verification(CapaEffectivenessResult result=CapaEffectivenessResult.EFFECTIVE)=>new(){ObservationStart=new(2026,7,21),ObservationEnd=new(2026,8,20),VerificationDate=new(2026,8,21),EffectivenessResult=result,RecurrenceObservation=CapaRecurrenceObservation.NONE_OBSERVED,CriteriaReviewed=true,Findings="Veinte jornadas revisadas; criterios QA comparados individualmente con el plan y evidencia primaria",ImpactAndInterimMeasures="Impacto y medidas QA revisados",FollowUpAndCommunication="Seguimiento QA y comunicación al responsable; cierre primario pendiente",EvidenceVersionId=version};

    [Fact]public async Task ExecutionAndIndependentVerificationPreserveSourceAndOriginal()
    {
        await Register();await Implement();await Record(CapaPlanKind.VERIFY_EFFECTIVENESS,Verification());var c=await Card();
        Assert.Equal(new DateTime(2026,7,31),c.State.OriginalFinal);Assert.Equal(new DateTime(2026,7,20),CapaPlanService.Form(c.State.Implementation!).ImplementationDate);Assert.Equal(CapaEffectivenessResult.EFFECTIVE,CapaPlanService.Form(c.State.Verification!).EffectivenessResult);
        Assert.Equal(c.State.Implementation!.Id,c.State.Verification!.TargetEntryId);Assert.Equal(3,c.History.Count);Assert.Contains("Ejecutor CAPA SIMULACRO",CapaPlanService.Describe(c.State.Implementation));
        using var db=Db();var source=await db.CapaActions.SingleAsync();Assert.Equal(CAPAStatus.OPEN,source.Status);Assert.Null(source.CompletedAt);Assert.Equal("TEXTO-HEREDADO-NO-ACREDITA",source.EffectivenessCheck);Assert.Equal(NCStatus.ACTION,(await db.Nonconformities.SingleAsync()).Status);Assert.Empty(db.QualityIndicators);
    }
    [Fact]public async Task ExecutionRequiresOriginalAndVerificationRequiresStructuredExecution()
    {
        await AddExecutor();await Assert.ThrowsAsync<DocumentWorkflowException>(()=>Record(CapaPlanKind.RECORD_IMPLEMENTATION,Execution()));await Register();
        await Change(async db=>{var c=await db.CapaActions.SingleAsync();c.Status=CAPAStatus.VERIFIED;c.CompletedAt=new(2026,7,20);});
        await Assert.ThrowsAsync<DocumentWorkflowException>(()=>Record(CapaPlanKind.VERIFY_EFFECTIVENESS,Verification()));await Implement();await Record(CapaPlanKind.VERIFY_EFFECTIVENESS,Verification());
    }
    [Fact]public async Task ActualExecutorCannotVerifyEvenAsAdministrator()
    {
        await Register();var f=Execution();f.ImplementationByUserId=actor;await Record(CapaPlanKind.RECORD_IMPLEMENTATION,f);
        await Assert.ThrowsAsync<DocumentWorkflowException>(()=>Record(CapaPlanKind.VERIFY_EFFECTIVENESS,Verification()));await Change(async db=>(await db.Roles.SingleAsync()).Name="Administrador");await Assert.ThrowsAsync<DocumentWorkflowException>(()=>Record(CapaPlanKind.VERIFY_EFFECTIVENESS,Verification()));Assert.Null((await Card()).State.Verification);
    }
    [Theory][InlineData(0)][InlineData(1)][InlineData(2)][InlineData(3)][InlineData(4)][InlineData(5)]
    public async Task InvalidExecutionIsRejected(int problem)
    {
        await Register();await AddExecutor();var f=Execution();if(problem==0)f.ImplementationDate=null;if(problem==1)f.ImplementationDate=new(2027,1,1);if(problem==2)f.ImplementationDate=new(2026,6,30);if(problem==3)f.ImplementationByUserId=Guid.NewGuid();if(problem==4)f.ImplementationDetails="";if(problem==5)f.FollowUpAndCommunication="";
        await Assert.ThrowsAsync<DocumentWorkflowException>(()=>Record(CapaPlanKind.RECORD_IMPLEMENTATION,f));Assert.Null((await Card()).State.Implementation);
    }
    [Fact]public async Task RegisteredExecutionCannotBeOverwrittenOrExtended()
    {
        await Register();await Implement();await Assert.ThrowsAsync<DocumentWorkflowException>(Implement);await Assert.ThrowsAsync<DocumentWorkflowException>(()=>Record(CapaPlanKind.EXTEND_IMPLEMENTATION,Extension(new(2026,7,25))));await Record(CapaPlanKind.EXTEND_FINAL,Extension());Assert.NotNull((await Card()).State.Implementation);
    }
    [Theory][InlineData(0)][InlineData(1)][InlineData(2)][InlineData(3)][InlineData(4)][InlineData(5)][InlineData(6)][InlineData(7)][InlineData(8)][InlineData(9)]
    public async Task InvalidVerificationCannotBecomeEffective(int problem)
    {
        await Register();await Implement();var f=Verification();if(problem==0)f.ObservationStart=new(2026,7,19);if(problem==1)f.ObservationEnd=new(2026,7,20);if(problem==2)f.VerificationDate=new(2026,8,19);if(problem==3)f.VerificationDate=new(2027,1,1);if(problem==4)f.CriteriaReviewed=false;if(problem==5)f.EffectivenessResult=null;if(problem==6)f.RecurrenceObservation=null;if(problem==7)f.Findings="";if(problem==8)f.FollowUpAndCommunication="";if(problem==9)f.ImpactAndInterimMeasures="";
        await Assert.ThrowsAsync<DocumentWorkflowException>(()=>Record(CapaPlanKind.VERIFY_EFFECTIVENESS,f));Assert.Null((await Card()).State.Verification);
    }
    [Theory][InlineData(CapaRecurrenceObservation.OBSERVED)][InlineData(CapaRecurrenceObservation.NOT_ASSESSED)]
    public async Task EffectiveRequiresRecurrenceAssessedAndNotObserved(CapaRecurrenceObservation recurrence)
    {
        await Register();await Implement();var f=Verification();f.RecurrenceObservation=recurrence;await Assert.ThrowsAsync<DocumentWorkflowException>(()=>Record(CapaPlanKind.VERIFY_EFFECTIVENESS,f));
    }
    [Theory][InlineData(CapaEffectivenessResult.NOT_EFFECTIVE)][InlineData(CapaEffectivenessResult.INCONCLUSIVE)]
    public async Task UnfavourableOutcomeRemainsVisibleAndAllowsDocumentedReassessment(CapaEffectivenessResult result)
    {
        await Register();await Implement();var f=Verification(result);f.RecurrenceObservation=CapaRecurrenceObservation.OBSERVED;await Record(CapaPlanKind.VERIFY_EFFECTIVENESS,f);var first=(await Card()).State.Verification!.Id;
        var next=Verification();next.VerificationDate=new(2026,8,22);await Record(CapaPlanKind.VERIFY_EFFECTIVENESS,next);var c=await Card();Assert.Equal(4,c.History.Count);Assert.Contains(c.History,e=>e.Id==first&&CapaPlanService.Form(e).EffectivenessResult==result);Assert.Equal(CapaEffectivenessResult.EFFECTIVE,CapaPlanService.Form(c.State.Verification!).EffectivenessResult);Assert.Equal(new DateTime(2026,7,31),c.State.OriginalFinal);
        await Assert.ThrowsAsync<DocumentWorkflowException>(()=>Record(CapaPlanKind.EXTEND_FINAL,Extension()));
    }
    [Fact]public async Task ReassessmentCannotBeBackdatedBeforePreviousVerification()
    {
        await Register();await Implement();await Record(CapaPlanKind.VERIFY_EFFECTIVENESS,Verification(CapaEffectivenessResult.NOT_EFFECTIVE));var next=Verification();next.ObservationEnd=new(2026,8,19);next.VerificationDate=new(2026,8,20);await Assert.ThrowsAsync<DocumentWorkflowException>(()=>Record(CapaPlanKind.VERIFY_EFFECTIVENESS,next));
    }
    [Fact]public async Task NewFieldsCannotBeSmuggledIntoDeadlineEvent()
    {
        await Register();var f=Extension();f.VerificationDate=new(2026,8,21);f.EffectivenessResult=CapaEffectivenessResult.EFFECTIVE;await Assert.ThrowsAsync<DocumentWorkflowException>(()=>Record(CapaPlanKind.EXTEND_FINAL,f));f=Execution();f.NewDue=new(2027,1,1);await Assert.ThrowsAsync<DocumentWorkflowException>(()=>Record(CapaPlanKind.RECORD_IMPLEMENTATION,f));
    }
    [Fact]public async Task ChangedScopeOrCancelledSourcePreventsNewExecutionAndVerification()
    {
        await Register();await AddExecutor();await Change(async db=>(await db.CapaActions.SingleAsync()).Status=CAPAStatus.CANCELLED);await Assert.ThrowsAsync<DocumentWorkflowException>(Implement);await Change(async db=>(await db.CapaActions.SingleAsync()).Status=CAPAStatus.OPEN);await Implement();await Change(async db=>(await db.CapaActions.SingleAsync()).Description="Acción distinta");await Assert.ThrowsAsync<DocumentWorkflowException>(()=>Record(CapaPlanKind.VERIFY_EFFECTIVENESS,Verification()));
    }
    [Fact]public async Task FailedEvidenceAndAuditCannotLeavePartialVerification()
    {
        await Register();await Implement();var original=storage.Bytes;storage.Bytes=[1,2,3];await Assert.ThrowsAsync<DocumentWorkflowException>(()=>Record(CapaPlanKind.VERIFY_EFFECTIVENESS,Verification()));storage.Bytes=original;keys.Fail=true;await Assert.ThrowsAnyAsync<Exception>(()=>Record(CapaPlanKind.VERIFY_EFFECTIVENESS,Verification()));keys.Fail=false;Assert.Null((await Card()).State.Verification);Assert.Equal(2,(await Card()).History.Count);
    }
    [Fact]public async Task WithdrawalPreservesUnfavourableVerificationAndDependencyOrder()
    {
        await Register();await Implement();await Record(CapaPlanKind.VERIFY_EFFECTIVENESS,Verification(CapaEffectivenessResult.NOT_EFFECTIVE));var later=Verification();later.VerificationDate=new(2026,8,22);await Record(CapaPlanKind.VERIFY_EFFECTIVENESS,later);await Change(async db=>(await db.Roles.SingleAsync()).Name="Administrador");
        var f=Extension();f.NewDue=null;await Record(CapaPlanKind.WITHDRAW_LAST,f);var c=await Card();Assert.Equal(CapaEffectivenessResult.NOT_EFFECTIVE,CapaPlanService.Form(c.State.Verification!).EffectivenessResult);await Record(CapaPlanKind.WITHDRAW_LAST,f);Assert.Null((await Card()).State.Verification);Assert.NotNull((await Card()).State.Implementation);await Record(CapaPlanKind.WITHDRAW_LAST,f);Assert.Null((await Card()).State.Implementation);Assert.Equal(7,(await Card()).History.Count);
    }
    [Fact]public async Task ExecutionIdentityAndDateRemainFixedWhenUserOrLegacySourceChanges()
    {
        await Register();await Implement();var original=(await Card()).State.Implementation!.FormJson;await Change(async db=>{(await db.Users.SingleAsync(x=>x.Id==executor)).FullName="Nombre posterior";(await db.CapaActions.SingleAsync()).CompletedAt=new(2026,9,30);});var c=await Card();Assert.Equal(original,c.State.Implementation!.FormJson);Assert.Contains("Ejecutor CAPA SIMULACRO",CapaPlanService.Describe(c.State.Implementation));await Record(CapaPlanKind.VERIFY_EFFECTIVENESS,Verification());
    }
    [Fact]public async Task ExecutionPdfContainsIndependentResultAndEveryAttemptWithAuditedBytes()
    {
        await Register();await Implement();await Record(CapaPlanKind.VERIFY_EFFECTIVENESS,Verification(CapaEffectivenessResult.INCONCLUSIVE));var final=Verification();final.VerificationDate=new(2026,8,22);await Record(CapaPlanKind.VERIFY_EFFECTIVENESS,final);var r=await service.ExportAsync(principal,capa);var text=string.Join("\n",r.Report.Sections.SelectMany(s=>s.Fields).Select(f=>f.Label+"\n"+f.Value));
        Assert.Contains("No concluyente",text);Assert.Contains("Eficaz",text);Assert.Contains("Ejecutor CAPA SIMULACRO",text);Assert.Contains("21/08/2026",text);Assert.Contains("22/08/2026",text);Assert.Contains("31/07/2026",text);Assert.DoesNotContain(Password,text);Assert.Equal(4,r.Report.Sections[1].Fields.Count);
        using var db=Db();Assert.Contains(Convert.ToHexString(SHA256.HashData(r.Bytes)),Assert.Single(db.AuditLogs,a=>a.Action=="EXPORT_CAPA_PLAN_PDF").Reason);
        var dir=Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(),"..","..","..","..","..","scratch","capa-effectiveness-qa"));Directory.CreateDirectory(dir);await File.WriteAllBytesAsync(Path.Combine(dir,"capa-ejecucion-simulacro.pdf"),r.Bytes);
    }
    [Fact]public async Task ExistingSchemaOneJsonRemainsAuthenticatedWithoutNewFormFields()
    {
        var root=new CapaPlanRecord{Id=Guid.NewGuid(),CapaId=capa,RevisionToken=Guid.NewGuid()};var f=Plan();
        var legacy=JsonSerializer.Serialize(new{f.OriginalPlanDate,f.OriginalImplementationDue,f.OriginalFinalDue,f.EffectivenessCriteria,f.VerificationMethod,f.OriginalDatesChecked,f.NewDue,f.ImpactAndInterimMeasures,f.FollowUpAndCommunication,f.EvidenceVersionId});
        var identitySnapshot=JsonSerializer.Serialize(new{Id=capa,NCId=(Guid?)nc,ActionType=CAPAActionType.CORRECTIVE,Description="Acción CAPA QA"});
        var source=JsonSerializer.Serialize(new{Identity=identitySnapshot,LegacyDue=new DateTime(2026,9,1),LegacyStatus=CAPAStatus.OPEN,DocumentCode="PLAN-CAPA-QA",DocumentVersion="1.0",VersionId=version,FileHash=Convert.ToHexString(SHA256.HashData(storage.Bytes)),PreviousOperationalDue=(DateTime?)null});
        var e=new CapaPlanEntry{Id=Guid.NewGuid(),RecordId=root.Id,CapaId=capa,Sequence=1,Kind=CapaPlanKind.REGISTER_PLAN,FormJson=legacy,SourcesJson=source,Reason="Original schema-1 QA",RecordedUtc=new(2026,10,30,12,0,0,DateTimeKind.Utc),RecordedByUserId=actor,RecordedByName="Revisor CAPA SIMULACRO"};
        using(var db=Db())
        {
            db.CapaPlanRecords.Add(root);db.CapaPlanEntries.Add(e);
            DocumentControlSupport.Audit(db,actor,e.RecordedByName,"CREATE_CAPA_PLAN",nameof(CapaPlanRecord),root.Id,JsonSerializer.Serialize(new{root.Id,root.CapaId}));
            DocumentControlSupport.Audit(db,actor,e.RecordedByName,"APPEND_CAPA_PLAN",nameof(CapaPlanEntry),e.Id,JsonSerializer.Serialize(new{e.Id,e.RecordId,e.CapaId,e.Sequence,e.PreviousEntryId,e.TargetEntryId,e.Kind,e.FormJson,e.SourcesJson,e.Reason,Ticks=e.RecordedUtc.Ticks,e.RecordedByUserId,e.RecordedByName}));await db.SaveChangesAsync();
        }
        var c=await Card();Assert.True(c.SourceMatches);Assert.Null(CapaPlanService.Form(c.State.Plan!).ImplementationDate);await Implement();await Record(CapaPlanKind.VERIFY_EFFECTIVENESS,Verification());Assert.Equal(legacy,(await Card()).State.Plan!.FormJson);Assert.Equal(source,(await Card()).State.Plan!.SourcesJson);
    }
    [Fact]public async Task WrongPasswordStaleTokenAndObsoleteEvidenceCannotVerify()
    {
        await Register();var old=await Card();await Implement();var c=await Card();
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(()=>service.RecordAsync(principal,capa,old.Token,old.SourceHash,CapaPlanKind.VERIFY_EFFECTIVENESS,Verification(),Password,"QA"));
        await Assert.ThrowsAsync<DocumentWorkflowException>(()=>service.RecordAsync(principal,capa,c.Token,c.SourceHash,CapaPlanKind.VERIFY_EFFECTIVENESS,Verification(),"wrong","QA"));
        await Change(async db=>(await db.DocumentVersions.SingleAsync()).IsCurrent=false);await Assert.ThrowsAsync<DocumentWorkflowException>(()=>Record(CapaPlanKind.VERIFY_EFFECTIVENESS,Verification()));Assert.Null((await Card()).State.Verification);
    }
    [Fact]public async Task TamperedVerificationCannotBeReadOrExportedAsValid()
    {
        await Register();await Implement();await Record(CapaPlanKind.VERIFY_EFFECTIVENESS,Verification(CapaEffectivenessResult.NOT_EFFECTIVE));
        using(var cmd=connection.CreateCommand()){cmd.CommandText="UPDATE CapaPlanEntries SET FormJson=replace(FormJson, '\"EffectivenessResult\":1', '\"EffectivenessResult\":0') WHERE Kind=5";Assert.Equal(1,cmd.ExecuteNonQuery());}
        await Assert.ThrowsAsync<DocumentWorkflowException>(()=>service.ReadAsync(principal));await Assert.ThrowsAsync<DocumentWorkflowException>(()=>service.ExportAsync(principal,capa));
    }
}

using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using QMSFlowDoc.Application.Services.Documents;
using QMSFlowDoc.Domain.Entities;
using QMSFlowDoc.Web.Services;
namespace QMSFlowDoc.Tests.Compliance;

public sealed partial class CriticalActivityTests
{
    private async Task<ContingencyFollowupForm> CorrectedOriginal(DateTime? original=null)
    {
        var c=(await(await Followups()).ReadAsync(principal)).Activations.Single();
        var f=JsonSerializer.Deserialize<ContingencyFollowupForm>(JsonSerializer.Serialize(c.Basis))!;
        f.OriginalReviewDue=original??new(2026,11,20);f.OriginalCorrectionConfirmed=true;
        f.DeadlineSourceAndAssessment="Acta primaria QA v1: vencimiento correcto contrastado, error de transcripción en base";
        f.OriginalCorrectionAssessment="Error factual de transcripción acreditado, no prórroga ni acuerdo posterior";
        f.ReschedulingAssessment="Fecha actual conservada sin reprogramar; diferencia explicada por corrección del original";
        f.OriginalCorrectionImpact="Calidad QA: cotejar cohortes octubre/noviembre, demoras e informes/PDF previos; comunicar a responsable y revalidar recuperación sin borrar fallos";
        return f;
    }
    private async Task CorrectOriginal(ContingencyFollowupForm? f=null)=>await FollowupRecord(f??await CorrectedOriginal(),ContingencyFollowupKind.ORIGINAL_CORRECTED);
    private static ContingencyFollowupForm OrdinaryAfterCorrection(ContingencyFollowupForm f)
    {
        f=JsonSerializer.Deserialize<ContingencyFollowupForm>(JsonSerializer.Serialize(f))!;f.OriginalCorrectionConfirmed=false;f.OriginalCorrectionAssessment="";f.OriginalCorrectionImpact="";return f;
    }
    [Fact]public async Task OriginalCorrectionAppendKeepsInitialRootRowsAndNativeSource()
    {
        await FollowupIncident();await FollowupRecord();await Admin();var s=await Followups();var before=(await s.ReadAsync(principal)).Activations.Single();await CorrectOriginal();var after=(await s.ReadAsync(principal)).Activations.Single();
        Assert.Equal(before.Incident,after.Incident);Assert.Equal(new DateTime(2026,10,20),after.InitiallyRecordedOriginal);Assert.Equal(new DateTime(2026,11,20),after.OriginalReviewDue);Assert.Contains("Posterior",after.Cohort);Assert.Equal(before.History[0].FormJson,after.History[0].FormJson);Assert.Equal(2,after.History.Count);Assert.Equal(before.History[0].Id,after.History[1].TargetEntryId);Assert.Equal(after.History[1].Id,after.OriginalCorrectionEntryId);Assert.Contains(after.Notices,n=>n.Contains("20/10/2026")&&n.Contains("20/11/2026"));
        using var db=Db();Assert.Equal(new DateTime(2026,10,20),(await db.ContingencyFollowupRecords.SingleAsync()).OriginalReviewDue);Assert.Empty(db.QualityIndicators);Assert.Empty(db.ContinuityDrillRecords);
    }
    [Fact]public async Task OriginalCorrectionAdminOnlyAndOrdinaryCannotDisguiseIt(){await FollowupIncident();await FollowupRecord();await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>CorrectOriginal());await Admin();var f=await CorrectedOriginal();await Assert.ThrowsAsync<DocumentWorkflowException>(()=>FollowupRecord(f));f=OrdinaryAfterCorrection(f);await Assert.ThrowsAsync<DocumentWorkflowException>(()=>FollowupRecord(f));using var db=Db();Assert.Single(db.ContingencyFollowupEntries);}
    [Theory][InlineData(0)][InlineData(1)][InlineData(2)][InlineData(3)][InlineData(4)][InlineData(5)][InlineData(6)][InlineData(7)][InlineData(8)][InlineData(9)][InlineData(10)][InlineData(11)][InlineData(12)]
    public async Task OriginalCorrectionInvalidOrCombinedChangesLeaveNoPartialEntry(int issue)
    {
        await FollowupIncident();await FollowupRecord();await Admin();var f=await CorrectedOriginal();switch(issue){case 0:f.OriginalCorrectionConfirmed=false;break;case 1:f.OriginalCorrectionAssessment="";break;case 2:f.OriginalCorrectionImpact="";break;case 3:f.OriginalReviewDue=new(2026,10,20);break;case 4:f.OriginalReviewDue=null;break;case 5:f.OriginalReviewDue=new(2026,10,9);break;case 6:f.CurrentReviewDue=new(2026,12,1);break;case 7:f.RpoMinutes=30;break;case 8:f.RtoMinutes=300;break;case 9:f.MasterReferenceAndScope="Otro alcance";break;case 10:f.ResponsibleAndFollowUp="Otro responsable";break;case 11:f.EvidenceVersionId=null;break;case 12:f.DeadlineSourceAndAssessment="";break;}
        await Assert.ThrowsAsync<DocumentWorkflowException>(()=>CorrectOriginal(f));using var db=Db();Assert.Single(db.ContingencyFollowupEntries);Assert.Equal(new DateTime(2026,10,20),(await db.ContingencyFollowupRecords.SingleAsync()).OriginalReviewDue);
    }
    [Fact]public async Task OriginalCorrectionCannotCreateOriginalWithoutBase(){await FollowupIncident();await Admin();var f=FollowupBasis();f.OriginalCorrectionConfirmed=true;await Assert.ThrowsAsync<DocumentWorkflowException>(()=>CorrectOriginal(f));using var db=Db();Assert.Empty(db.ContingencyFollowupRecords);}
    [Fact]public async Task OriginalCorrectionCannotReactivateWithdrawnBase(){await FollowupIncident();await FollowupRecord();await Admin();await FollowupRecord(kind:ContingencyFollowupKind.WITHDRAWN);await Assert.ThrowsAsync<DocumentWorkflowException>(()=>CorrectOriginal());Assert.True((await(await Followups()).ReadAsync(principal)).Activations.Single().Withdrawn);}
    [Theory][InlineData(false)][InlineData(true)]public async Task OriginalCorrectionRequiresCurrentOperationalAndDocumentSource(bool doc)
    {
        await FollowupIncident();await FollowupRecord();await Admin();if(doc)await Change(async db=>(await db.Documents.SingleAsync()).Title="Metadata QA cambiada");else await Change(async db=>(await db.ContingencyIncidents.SingleAsync()).Status=ContingencyIncidentStatus.CANCELLED);
        await Assert.ThrowsAsync<DocumentWorkflowException>(()=>CorrectOriginal());using var db=Db();Assert.Single(db.ContingencyFollowupEntries);
    }
    [Fact]public async Task OriginalCorrectionOrdinaryUpdatesAndWithdrawalKeepCorrectedCohortWithoutRevival()
    {
        await FollowupIncident();await FollowupRecord();await Admin();await CorrectOriginal();var s=await Followups();var corrected=(await s.ReadAsync(principal)).Activations.Single();var f=OrdinaryAfterCorrection(corrected.Basis!);f.CurrentReviewDue=new(2026,12,20);f.ReschedulingAssessment="Reprogramación posterior separada sin cambiar original corregido";await FollowupRecord(f);await FollowupRecord(kind:ContingencyFollowupKind.WITHDRAWN);var c=(await s.ReadAsync(principal)).Activations.Single();Assert.True(c.Withdrawn);Assert.Equal(corrected.OriginalReviewDue,c.OriginalReviewDue);Assert.Equal(corrected.OriginalCorrectionEntryId,c.OriginalCorrectionEntryId);await FollowupRecord(f);Assert.False((await s.ReadAsync(principal)).Activations.Single().Withdrawn);await Assert.ThrowsAsync<DocumentWorkflowException>(()=>FollowupRecord());
    }
    [Fact]public async Task OriginalCorrectionSecondCorrectionBackToInitialStillPreservesBothEvents(){await FollowupIncident();await FollowupRecord();await Admin();await CorrectOriginal();await CorrectOriginal(await CorrectedOriginal(new(2026,10,20)));var c=(await(await Followups()).ReadAsync(principal)).Activations.Single();Assert.Equal(c.InitiallyRecordedOriginal,c.OriginalReviewDue);Assert.Equal(3,c.History.Count);Assert.Equal(c.History[1].Id,c.History[2].TargetEntryId);Assert.NotNull(c.OriginalCorrectionEntryId);}
    [Fact]public async Task OriginalCorrectionInvalidatesRecoveryButDoesNotRetroactivelyMakeLateReviewTimely()
    {
        await RecoveredSource();await RecoveryRecord();await RecoveryRecord(ActivationRecoveryKind.REVIEW_RECORDED);await Admin();var s=await Recoveries();var before=(await s.ReadAsync(principal)).Activations.Single();await CorrectOriginal();var c=(await s.ReadAsync(principal)).Activations.Single();Assert.False(c.ReviewCurrent);Assert.False(c.SourceMatches);Assert.Equal(before.History[0].FormJson,c.History[0].FormJson);Assert.Equal(before.History[1].FormJson,c.History[1].FormJson);Assert.Equal(new DateTime(2026,10,20),ContingencyRecoveryService.Basis(c.Facts!).OriginalReviewDue);Assert.Contains(c.Notices,n=>n.Contains("posterior al vencimiento ORIGINAL FIJADO"));await Assert.ThrowsAsync<DocumentWorkflowException>(()=>RecoveryRecord(ActivationRecoveryKind.REVIEW_RECORDED));await Assert.ThrowsAsync<DocumentWorkflowException>(()=>RecoveryRecord());var f=RecoveryFacts();f.SourceChangeAssessment="Cotejo QA de corrección factual; objetivos sin cambiar, recuperar revisión con fallo RPO conservado";await RecoveryRecord(f:f);await RecoveryRecord(ActivationRecoveryKind.REVIEW_RECORDED);c=(await s.ReadAsync(principal)).Activations.Single();Assert.True(c.ReviewCurrent);Assert.Equal(10,ContingencyRecoveryService.Facts(c.Facts!).RpoMinutes);Assert.Equal(4,c.History.Count);
    }
    [Fact]public async Task OriginalCorrectionAuditFailureAndWrongEvidenceBytesPreserveOriginalLedger(){await FollowupIncident();await FollowupRecord();await Admin();keys.FailSigning=true;await Assert.ThrowsAnyAsync<Exception>(()=>CorrectOriginal());keys.FailSigning=false;storage.Bytes=[7,8];await Assert.ThrowsAsync<DocumentWorkflowException>(()=>CorrectOriginal());using var db=Db();Assert.Single(db.ContingencyFollowupEntries);}
    [Theory][InlineData(0)][InlineData(1)][InlineData(2)]public async Task OriginalCorrectionSqlTamperingCannotRewriteCorrectionOrInitialRoot(int issue){await FollowupIncident();await FollowupRecord();await Admin();await CorrectOriginal();using var cmd=connection.CreateCommand();cmd.CommandText=issue switch{0=>"UPDATE ContingencyFollowupEntries SET FormJson='{}' WHERE Kind=2",1=>"UPDATE ContingencyFollowupEntries SET TargetEntryId=NULL WHERE Kind=2",_=>"UPDATE ContingencyFollowupRecords SET OriginalReviewDue='2026-11-20 00:00:00'"};cmd.ExecuteNonQuery();await Assert.ThrowsAnyAsync<Exception>(async()=>await(await Followups()).ReadAsync(principal));}
    [Fact]public async Task OriginalCorrectionStaleSignatureAndPdfRenderAreRejected(){await FollowupIncident();await FollowupRecord();await Admin();var s=await Followups();var old=await s.ReadAsync(principal);var f=await CorrectedOriginal();await CorrectOriginal();await Assert.ThrowsAsync<DbUpdateConcurrencyException>(()=>s.RecordAsync(principal,old.Drills.Planning.From,old.Drills.Planning.To,followupIncident,old.Activations.Single().Token,ContinuityFollowupService.Fingerprint(old),ContingencyFollowupKind.ORIGINAL_CORRECTED,f,Password,"QA"));renderer.Before=()=>CorrectOriginal(CorrectedOriginal(new(2026,10,25)).GetAwaiter().GetResult()).GetAwaiter().GetResult();await Assert.ThrowsAsync<DbUpdateConcurrencyException>(()=>s.ExportAsync(principal,old.Drills.Planning.From,old.Drills.Planning.To));}
    [Fact]public async Task OriginalCorrectionRecoveryPdfAlsoRejectsCorrectionDuringRender(){await RecoveredSource();await RecoveryRecord();await Admin();var s=await Recoveries();var v=await s.ReadAsync(principal);renderer.Before=()=>CorrectOriginal().GetAwaiter().GetResult();await Assert.ThrowsAsync<DbUpdateConcurrencyException>(()=>s.ExportAsync(principal,v.Followup.Drills.Planning.From,v.Followup.Drills.Planning.To));}
    [Fact]public async Task OriginalCorrectionPdfAndHtmlKeepBothDatesImpactHistoryAndNoClinicalSource()
    {
        await FollowupIncident();await FollowupRecord();await Admin();await CorrectOriginal();var s=await Followups();var v=await s.ReadAsync(principal);var pdf=await s.ExportAsync(principal,v.Drills.Planning.From,v.Drills.Planning.To,followupIncident);var text=string.Join("\n",pdf.Report.Sections.SelectMany(s=>s.Fields).Select(f=>f.Label+"\n"+f.Value));Assert.Contains("20/10/2026",text);Assert.Contains("20/11/2026",text);Assert.Contains("CORRECCIÓN FACTUAL",text);Assert.Contains("Calidad QA: cotejar cohortes",text);Assert.Contains("Firma",text,StringComparison.OrdinalIgnoreCase);foreach(var forbidden in new[]{"PRIVATE-PATIENT","PRIVATE-CAUSE","PRIVATE-MANUAL",Password})Assert.DoesNotContain(forbidden,text);
        using(var db=Db())Assert.Contains(Convert.ToHexString(SHA256.HashData(pdf.Bytes)),Assert.Single(db.AuditLogs,a=>a.Action=="EXPORT_CONTINUITY_FOLLOWUP_PDF").Reason);
        var dir=Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(),"..","..","..","..","..","scratch","original-correction-qa"));Directory.CreateDirectory(dir);await File.WriteAllBytesAsync(Path.Combine(dir,"correccion-original-qa.pdf"),pdf.Bytes);
        var services=new ServiceCollection();services.AddLogging();services.AddSingleton(s);services.AddSingleton<AuthenticationStateProvider>(new Authentication(principal));services.AddSingleton<IJSRuntime>(new Js());await using var provider=services.BuildServiceProvider();await using var html=new HtmlRenderer(provider,provider.GetRequiredService<ILoggerFactory>());var body=System.Net.WebUtility.HtmlDecode(await html.Dispatcher.InvokeAsync(async()=>(await html.RenderComponentAsync<QMSFlowDoc.Web.Components.Pages.ContinuityFollowupContent>()).ToHtmlString()));Assert.Contains("Original PRIMERO registrado 20/10/2026",body);Assert.Contains("original aplicable ACTUAL 20/11/2026",body);Assert.DoesNotContain("Incidencia:",body);
    }
}

using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using QMSFlowDoc.Application.Services.Documents;
using QMSFlowDoc.Domain.Entities;
using QMSFlowDoc.DocumentStorage;
using QMSFlowDoc.Infrastructure.Auditing;
using QMSFlowDoc.Web.Services;

namespace QMSFlowDoc.Tests.Compliance;

public sealed class ManualIndicatorRulesTests
{
    internal static ManualIndicatorForm Data(string code="I-01")
    {
        var f=new ManualIndicatorForm{Code=code,From=new(2026,10,1),To=new(2026,10,15),CutoffUtc=new(2026,10,30,10,0,0),Scope="SIMULACRO no clínico",State=ManualIndicatorDataState.CONTRASTED,SourceAndMethod="Fuente QA; edición de procedimiento y criterio de pertenencia/objetivo/reloj; selección y uniones cotejadas sin pacientes.",InterpretationAndActions="Responsable QA; interpretación, causas, plazos, acciones y efecto/cobertura documentados en evidencia ficticia.",ContractEntryId=Guid.NewGuid(),PopulationChecked=true,DeduplicationChecked=true,TimingChecked=true,ComponentsChecked=true,EvidenceChecked=true,PrivacyChecked=true};
        f.Counts=ManualIndicatorRules.Require(code).Fields.ToDictionary(x=>x.Key,_=>(int?)0);
        switch(code)
        {
            case "I-01":f.Counts["affected"]=2;f.Counts["received"]=10;f.Counts["identityImpact"]=1;break;
            case "I-02":f.Service="Prestación QA";f.Urgency="Programada QA";f.Counts["within"]=8;f.Counts["issued"]=10;f.Counts["overdueOpen"]=2;f.MedianHours=4;f.P90Hours=6;break;
            case "I-03":f.Counts["repeated"]=4;f.Counts["notEvaluable"]=3;f.Counts["both"]=2;f.Counts["performed"]=20;break;
            case "I-06":f.Counts["complete"]=9;f.Counts["audited"]=10;f.Counts["critical"]=1;break;
            case "I-07":f.Counts["traceable"]=9;f.Counts["required"]=10;f.Counts["rectifications"]=2;f.Counts["unmanaged"]=1;break;
            case "I-12":f.Channel="Canal QA";f.ContactType="RECLAMACION";f.Counts["received"]=10;f.Counts["closed"]=6;f.Counts["open"]=3;f.Counts["overdue"]=2;f.Counts["otherEnded"]=1;f.Counts["previousClosed"]=2;f.Counts["previousOpen"]=4;f.Counts["previousOverdue"]=1;break;
        }
        return f;
    }
    [Theory][InlineData("I-01",20)][InlineData("I-02",80)][InlineData("I-03",25)][InlineData("I-06",90)][InlineData("I-07",90)]
    public void ManualRulesKeepCorrectUnitsUnionsAndSeparateComponents(string code,decimal expected)
    {
        var f=Data(code);ManualIndicatorRules.Validate(f,new(2026,10,30,12,0,0));var r=ManualIndicatorRules.Calculate(f);Assert.Equal(expected,r.Percentage);Assert.Contains("PROVISIONAL",r.State);
        if(code=="I-03")Assert.Equal(5,r.Numerator);if(code=="I-02")Assert.Contains(r.Warnings,w=>w.Contains("pendientes vencidos"));if(code=="I-07")Assert.Contains(r.Warnings,w=>w.Contains("rectificaciones",StringComparison.OrdinalIgnoreCase));
    }
    [Fact] public void ManualI12HasStockFlowAndPreviousCohortButNoSatisfactionRate(){var f=Data("I-12");ManualIndicatorRules.Validate(f,new(2026,10,30,12,0,0));var r=ManualIndicatorRules.Calculate(f);Assert.Null(r.Percentage);Assert.Null(r.Numerator);Assert.Contains(r.Warnings,w=>w.Contains("sin tasa"));}
    [Theory][InlineData(ManualIndicatorDataState.PENDING)][InlineData(ManualIndicatorDataState.NOT_APPLICABLE)]
    public void ManualNoImplicitResultForPendingOrNotApplicable(ManualIndicatorDataState state){var f=Data();f.State=state;if(state==ManualIndicatorDataState.NOT_APPLICABLE)f.Counts.Clear();ManualIndicatorRules.Validate(f,new(2026,10,30,12,0,0));Assert.Null(ManualIndicatorRules.Calculate(f).Percentage);}
    [Theory][InlineData("I-01")][InlineData("I-02")][InlineData("I-03")][InlineData("I-06")][InlineData("I-07")]
    public void ManualZeroDenominatorIsNeverZeroOrPerfectPercentage(string code)
    {
        var f=Data(code);foreach(var k in f.Counts.Keys.ToArray())f.Counts[k]=0;f.MedianHours=f.P90Hours=null;ManualIndicatorRules.Validate(f,new(2026,10,30,12,0,0));var r=ManualIndicatorRules.Calculate(f);Assert.Equal(0,r.Denominator);Assert.Null(r.Percentage);Assert.Contains(r.Warnings,w=>w.Contains("D=0"));
    }
    [Theory][InlineData(0)][InlineData(1)][InlineData(2)][InlineData(3)][InlineData(4)][InlineData(5)][InlineData(6)][InlineData(7)][InlineData(8)][InlineData(9)][InlineData(10)][InlineData(11)]
    public void ManualInvalidDatesStatesCountsOrUnconfirmedInputsReject(int issue)
    {
        var f=Data();switch(issue){case 0:f.From=null;break;case 1:f.To=f.From!.Value.AddDays(-1);break;case 2:f.To=new(2027,1,1);break;case 3:f.CutoffUtc=new(2026,10,10);break;case 4:f.State=null;break;case 5:f.Counts["received"]=null;break;case 6:f.Counts["received"]=-1;break;case 7:f.Counts["affected"]=11;break;case 8:f.Counts["unknown"]=1;break;case 9:f.PopulationChecked=false;break;case 10:f.ContractEntryId=null;break;case 11:f.State=ManualIndicatorDataState.NOT_APPLICABLE;break;}
        Assert.Throws<DocumentWorkflowException>(()=>ManualIndicatorRules.Validate(f,new(2026,10,30,12,0,0)));
    }
    [Theory][InlineData("I-01")][InlineData("I-02")][InlineData("I-03")][InlineData("I-06")][InlineData("I-07")][InlineData("I-12")]
    public void ManualEveryRequiredCountMustBeExplicit(string code)
    {
        foreach(var field in ManualIndicatorRules.Require(code).Fields){var f=Data(code);f.Counts[field.Key]=null;Assert.Throws<DocumentWorkflowException>(()=>ManualIndicatorRules.Validate(f,new(2026,10,30,12,0,0)));}
    }
    [Theory][InlineData("I-02")][InlineData("I-03")][InlineData("I-06")][InlineData("I-07")][InlineData("I-12")]
    public void ManualContradictoryComponentsReject(string code)
    {
        var f=Data(code);switch(code){case "I-02":f.P90Hours=1;break;case "I-03":f.Counts["both"]=4;break;case "I-06":f.Counts["uncontained"]=2;break;case "I-07":f.Counts["unmanaged"]=3;break;case "I-12":f.Counts["closed"]=8;break;}Assert.Throws<DocumentWorkflowException>(()=>ManualIndicatorRules.Validate(f,new(2026,10,30,12,0,0)));
    }
    [Theory][InlineData(0)][InlineData(1)][InlineData(2)][InlineData(3)][InlineData(4)][InlineData(5)]
    public void ManualAllSixContrastsMustBeExplicit(int missing)
    {
        var f=Data();switch(missing){case 0:f.PopulationChecked=false;break;case 1:f.DeduplicationChecked=false;break;case 2:f.TimingChecked=false;break;case 3:f.ComponentsChecked=false;break;case 4:f.EvidenceChecked=false;break;default:f.PrivacyChecked=false;break;}Assert.Throws<DocumentWorkflowException>(()=>ManualIndicatorRules.Validate(f,new(2026,10,30,12,0,0)));
    }
    [Fact] public void ManualCriticalFindingsAndRectificationCountStayVisibleEvenWithHighPercentage()
    {
        var f=Data();f.Counts["identityUnmanaged"]=1;Assert.Contains(ManualIndicatorRules.Calculate(f).Warnings,w=>w.Contains("gestión inmediata"));f=Data("I-06");f.Counts["uncontained"]=1;Assert.Contains(ManualIndicatorRules.Calculate(f).Warnings,w=>w.Contains("brechas críticas",StringComparison.OrdinalIgnoreCase));f=Data("I-07");f.Counts["unmanaged"]=0;Assert.Contains("2 rectificaciones",ManualIndicatorRules.ResultText(ManualIndicatorRules.Calculate(f)));
    }
    [Fact] public void ManualIdentityIsNormalizedButPeriodServiceUrgencyAndChannelsStayDistinct()
    {
        var f=Data("I-02");var a=ManualIndicatorRules.ScopeKey(f);f.Scope="  simulacro no clínico  ";Assert.Equal(a,ManualIndicatorRules.ScopeKey(f));f.Urgency="Urgente";Assert.NotEqual(a,ManualIndicatorRules.ScopeKey(f));
        Assert.Throws<NotSupportedException>(()=>((IList<ManualCountField>)ManualIndicatorRules.Definitions[0].Fields).Clear());Assert.Null(new ManualIndicatorForm().State);Assert.All(ManualIndicatorRules.Checks(new()),c=>Assert.False(c.Checked));
    }
}

public sealed partial class CapaPlanTests
{
    private ManualIndicatorService Manual()=>new(new Factory(options,keys),users,SourceContracts(),new Clock(),keys,renderer);
    private ManualIndicatorForm ManualForm(string code="I-01",bool pending=false)
    {
        var f=ManualIndicatorRulesTests.Data(code);f.EvidenceVersionId=version;
        if(pending){f.State=ManualIndicatorDataState.PENDING;f.ContractEntryId=null;f.PopulationChecked=f.DeduplicationChecked=f.TimingChecked=f.ComponentsChecked=f.EvidenceChecked=f.PrivacyChecked=false;}
        return f;
    }
    private async Task<Guid> ManualSave(ManualIndicatorForm? f=null,Guid? id=null,ManualIndicatorKind kind=ManualIndicatorKind.CAPTURE)
    {
        var s=Manual();var v=await s.ReadAsync(principal);var c=v.Cards.SingleOrDefault(c=>c.RecordId==id);
        f??=ManualForm(pending:true);if(f.State==ManualIndicatorDataState.CONTRASTED)f.ContractEntryId=v.Sources.Cards.Single(c=>c.Requirement.Code==f.Code).ActiveEntryId;
        return await s.RecordAsync(principal,id,c?.Token,v.Fingerprint,kind,f,Password,"Registro/revisión manual SIMULACRO; sin pacientes ni aprobación institucional");
    }
    [Fact] public async Task ManualReadEmptyCreatesNothing(){var v=await Manual().ReadAsync(principal);Assert.Empty(v.Cards);using var db=Db();Assert.Empty(db.ManualIndicatorEntries);Assert.Empty(db.AuditLogs);}
    [Fact] public async Task ManualPendingCanBeRecordedWithoutContractButNeverCalculates()
    {
        var id=await ManualSave();var c=Assert.Single((await Manual().ReadAsync(principal)).Cards);Assert.Equal(id,c.RecordId);Assert.Null(ManualIndicatorService.Result(c.Active!).Percentage);Assert.Contains(c.Gaps,g=>g.Contains("Sin datos"));using var db=Db();Assert.Empty(db.QualityIndicators);Assert.Empty(db.MiniLisPackageReceipts);Assert.Empty(db.IndicatorSourceContractEntries);
    }
    [Theory][InlineData("I-01",20)][InlineData("I-02",80)][InlineData("I-03",25)][InlineData("I-06",90)][InlineData("I-07",90)]
    public async Task ManualContrastedRequiresCurrentContractAndKeepsFrozenProvisionalResult(string code,decimal expected)
    {
        await SourceRecord(code,SourceForm(true));var id=await ManualSave(ManualForm(code));var c=(await Manual().ReadAsync(principal)).Cards.Single(c=>c.RecordId==id);Assert.Empty(c.Gaps);Assert.Equal(expected,ManualIndicatorService.Result(c.Active!).Percentage);
        var s=Manual();var view=await s.ReadAsync(principal);var pdf=await s.ExportAsync(principal,id,view.Fingerprint);var dir=Environment.GetEnvironmentVariable("QMS_MANUAL_INDICATOR_QA_DIR");if(!string.IsNullOrWhiteSpace(dir)){Directory.CreateDirectory(dir);await File.WriteAllBytesAsync(Path.Combine(dir,$"registro-manual-{code}-qa.pdf"),pdf.Bytes);}
        using var db=Db();Assert.Empty(db.QualityIndicators);Assert.True((await AuditChainIntegrityService.VerifyAsync(db,keys)).IsValid);
    }
    [Fact] public async Task ManualI12RecordHasSeparatedPreviousAndNoPercentage(){await SourceRecord("I-12",SourceForm(true));var id=await ManualSave(ManualForm("I-12"));var e=(await Manual().ReadAsync(principal)).Cards.Single(c=>c.RecordId==id).Active!;Assert.Null(ManualIndicatorService.Result(e).Percentage);Assert.Equal(4,ManualIndicatorService.Form(e).Counts["previousOpen"]);}
    [Fact] public async Task ManualMissingStaleOrForeignContractCannotProduceContrastedResult()
    {
        await Assert.ThrowsAsync<DocumentWorkflowException>(()=>ManualSave(ManualForm()));await SourceRecord(f:SourceForm());await Assert.ThrowsAsync<DocumentWorkflowException>(()=>ManualSave(ManualForm()));
        await SourceRecord(f:SourceForm(true));var s=Manual();var v=await s.ReadAsync(principal);var f=ManualForm();f.ContractEntryId=Guid.NewGuid();await Assert.ThrowsAsync<DocumentWorkflowException>(()=>s.RecordAsync(principal,null,null,v.Fingerprint,ManualIndicatorKind.CAPTURE,f,Password,"QA"));
        await Change(async db=>(await db.Documents.SingleAsync()).NextReviewDue=new(2026,10,29));await Assert.ThrowsAsync<DocumentWorkflowException>(()=>ManualSave(ManualForm()));
    }
    [Fact] public async Task ManualCorrectionPreservesOriginalAndRequiresFreshChecksAndDoesNotMoveIdentity()
    {
        await SourceRecord(f:SourceForm(true));var f=ManualForm();var id=await ManualSave(f);var first=(await Manual().ReadAsync(principal)).Cards[0].Active!;f.Counts["affected"]=3;await ManualSave(f,id);var c=(await Manual().ReadAsync(principal)).Cards[0];Assert.Equal(2,c.History.Count);Assert.Equal(first.FormJson,c.History[0].FormJson);Assert.Equal(30m,ManualIndicatorService.Result(c.Active!).Percentage);Assert.Equal(first.Id,c.Active!.PreviousEntryId);
        f.To=f.To!.Value.AddDays(1);await Assert.ThrowsAsync<DocumentWorkflowException>(()=>ManualSave(f,id));
    }
    [Fact] public async Task ManualExactDuplicateBlockedAndDifferentUrgencyRemainsIndependent()
    {
        await SourceRecord("I-02",SourceForm(true));await ManualSave(ManualForm("I-02"));await Assert.ThrowsAsync<DocumentWorkflowException>(()=>ManualSave(ManualForm("I-02")));var f=ManualForm("I-02");f.Urgency="Urgente";await ManualSave(f);var cards=(await Manual().ReadAsync(principal)).Cards;Assert.Equal(2,cards.Count);Assert.All(cards,c=>Assert.Single(c.OverlappingRecords));
    }
    [Fact] public async Task ManualWithdrawalAdminOnlyAndNewCaptureNeverReactivatesOldRevision()
    {
        var id=await ManualSave();await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>ManualSave(id:id,kind:ManualIndicatorKind.WITHDRAWAL));await MakeAdmin();await ManualSave(id:id,kind:ManualIndicatorKind.WITHDRAWAL);var c=(await Manual().ReadAsync(principal)).Cards[0];Assert.Null(c.Active);Assert.Equal(2,c.History.Count);
        await Assert.ThrowsAsync<DocumentWorkflowException>(()=>ManualSave(id:id,kind:ManualIndicatorKind.WITHDRAWAL));await ManualSave(id:id);c=(await Manual().ReadAsync(principal)).Cards[0];Assert.Equal(3,c.History.Count);Assert.Equal(3,c.Active!.Sequence);Assert.Null(ManualIndicatorService.Result(c.Active).Percentage);
    }
    [Fact] public async Task ManualRevisionEditorClearsConclusionEvidenceContractAndChecksWithoutMutatingHistory()
    {
        await SourceRecord(f:SourceForm(true));await ManualSave(ManualForm());var card=(await Manual().ReadAsync(principal)).Cards[0];var original=card.Active!.FormJson;
        var page=new QMSFlowDoc.Web.Components.Pages.ManualIndicatorsContent();var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
        page.GetType().GetMethod("Edit",flags)!.Invoke(page,new object[]{card});var f=(ManualIndicatorForm)page.GetType().GetField("form",flags)!.GetValue(page)!;
        Assert.Null(f.State);Assert.Null(f.ContractEntryId);Assert.Null(f.EvidenceVersionId);Assert.All(ManualIndicatorRules.Checks(f),c=>Assert.False(c.Checked));Assert.Equal(original,card.Active.FormJson);Assert.Equal(2,f.Counts["affected"]);
    }
    [Theory][InlineData(false)][InlineData(true)]public async Task ManualOrmHistoryCannotBeModifiedOrDeleted(bool delete){await ManualSave();using var db=Db();var e=await db.ManualIndicatorEntries.SingleAsync();if(delete)db.Remove(e);else e.Reason="changed";await Assert.ThrowsAsync<InvalidOperationException>(()=>db.SaveChangesAsync());}
    [Theory][InlineData(false)][InlineData(true)]public async Task ManualSqlTamperingAndDeletionDetected(bool delete){await ManualSave();using(var cmd=connection.CreateCommand()){cmd.CommandText=delete?"DELETE FROM ManualIndicatorEntries":"UPDATE ManualIndicatorEntries SET ResultJson='{}'";cmd.ExecuteNonQuery();}await Assert.ThrowsAnyAsync<Exception>(()=>Manual().ReadAsync(principal));}
    [Fact] public async Task ManualChangedEvidenceDoesNotRecalculateOrEraseFrozenResult()
    {
        await SourceRecord(f:SourceForm(true));var id=await ManualSave(ManualForm());var s=Manual();var v=await s.ReadAsync(principal);var old=v.Cards[0].Active!.ResultJson;await Change(async db=>(await db.DocumentVersions.SingleAsync()).Sha256=new string('A',64));var current=(await s.ReadAsync(principal)).Cards[0];Assert.NotEmpty(current.Gaps);Assert.Equal(old,current.Active!.ResultJson);await Assert.ThrowsAsync<DbUpdateConcurrencyException>(()=>s.ExportAsync(principal,id,v.Fingerprint));
    }
    [Fact] public async Task ManualEvidenceBytesPasswordAndSigningFailuresLeaveNoPartialEntry()
    {
        var s=Manual();var v=await s.ReadAsync(principal);var f=ManualForm(pending:true);await Assert.ThrowsAsync<DocumentWorkflowException>(()=>s.RecordAsync(principal,null,null,v.Fingerprint,ManualIndicatorKind.CAPTURE,f,"wrong","QA"));var original=storage.Bytes;storage.Bytes=[4,5,6];await Assert.ThrowsAsync<DocumentWorkflowException>(()=>ManualSave());storage.Bytes=original;keys.FailSigning=true;await Assert.ThrowsAnyAsync<Exception>(()=>ManualSave());keys.FailSigning=false;using var db=Db();Assert.Empty(db.ManualIndicatorEntries);
    }
    [Fact] public async Task ManualContrastedAlsoVerifiesContractEvidenceBytesNotOnlyManualDataset()
    {
        await SourceRecord(f:SourceForm(true));var otherDoc=Guid.NewGuid();var otherVersion=Guid.NewGuid();
        await Change(db=>{db.Documents.Add(new(){Id=otherDoc,DocCode="DATA-QA",Title="Agregados QA",Status=DocumentStatus.APPROVED,NextReviewDue=new(2027,1,1)});db.DocumentVersions.Add(new(){Id=otherVersion,DocumentId=otherDoc,VersionLabel="1",IsCurrent=true,ApprovedByUserId=actor,ApprovalDate=new(2026,1,1),EffectiveFrom=new(2026,1,2),Sha256=Convert.ToHexString(SHA256.HashData(storage.Bytes)),LocalFilePath="QA-manual",FileName="dataset.pdf"});return Task.CompletedTask;});
        var factory=new Factory(options,keys);var corrupt=new ManualPathStorage(storage);var source=new IndicatorSourceContractService(factory,users,corrupt,new Clock(),keys,renderer);var service=new ManualIndicatorService(factory,users,source,new Clock(),keys,renderer);
        var view=await service.ReadAsync(principal);var f=ManualForm();f.EvidenceVersionId=otherVersion;f.ContractEntryId=view.Sources.Cards[0].ActiveEntryId;
        await Assert.ThrowsAsync<DocumentWorkflowException>(()=>service.RecordAsync(principal,null,null,view.Fingerprint,ManualIndicatorKind.CAPTURE,f,Password,"QA contrato alterado"));Assert.Contains("QA-manual",corrupt.Paths);Assert.Contains("QA-no-real",corrupt.Paths);using var db=Db();Assert.Empty(db.ManualIndicatorEntries);
    }
    private sealed class ManualPathStorage(IDocumentStorageService original):IDocumentStorageService
    {
        public readonly List<string> Paths=new();
        public Task<Stream> ReadFileAsync(string p,CancellationToken ct=default){Paths.Add(p);return p=="QA-no-real"?Task.FromResult<Stream>(new MemoryStream(new byte[]{7,8,9})):original.ReadFileAsync(p,ct);}
        public Task<DocumentStorageResult> SaveFileAsync(Stream s,string f,string sub,CancellationToken ct=default)=>original.SaveFileAsync(s,f,sub,ct);
        public Task<bool> ArchiveFileAsync(string p,CancellationToken ct=default)=>original.ArchiveFileAsync(p,ct);
        public Task<bool> FileExistsAsync(string p,CancellationToken ct=default)=>original.FileExistsAsync(p,ct);
        public Task<string> CalculateHashAsync(string p,CancellationToken ct=default)=>original.CalculateHashAsync(p,ct);
        public Task<string> CopyToLocalTempAsync(string p,CancellationToken ct=default)=>original.CopyToLocalTempAsync(p,ct);
        public Task<FileMetadata?> GetMetadataAsync(string p,CancellationToken ct=default)=>original.GetMetadataAsync(p,ct);
        public Task CreateFolderStructureAsync(CancellationToken ct=default)=>original.CreateFolderStructureAsync(ct);
    }
    [Theory][InlineData("Quality")][InlineData("Documents")]
    public async Task ManualCurrentReadAndPrintPermissionsRequired(string section)
    {
        var id=await ManualSave();var s=Manual();await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>s.ReadAsync(new ClaimsPrincipal()));await Change(async db=>(await db.RolePermissions.SingleAsync(p=>p.Section==section)).CanPrint=false);var v=await s.ReadAsync(principal);Assert.False(v.CanPrint);await Assert.ThrowsAsync<DocumentWorkflowException>(()=>s.ExportAsync(principal,id,v.Fingerprint));await Change(async db=>(await db.RolePermissions.SingleAsync(p=>p.Section==section)).CanRead=false);await Assert.ThrowsAsync<DocumentWorkflowException>(()=>s.ReadAsync(principal));
    }
    [Theory][InlineData(false)][InlineData(true)]public async Task ManualEditAndApprovalPermissionBothRequired(bool approve)
    {
        await Change(async db=>{var p=await db.RolePermissions.SingleAsync(p=>p.Section=="Quality");if(approve)p.CanApprove=false;else p.CanEdit=false;});Assert.False((await Manual().ReadAsync(principal)).CanRecord);await Assert.ThrowsAsync<DocumentWorkflowException>(()=>ManualSave());
    }
    [Fact] public async Task ManualStaleSnapshotCannotAppendRevision(){var id=await ManualSave();var s=Manual();var v=await s.ReadAsync(principal);await ManualSave(id:id);await Assert.ThrowsAsync<DbUpdateConcurrencyException>(()=>s.RecordAsync(principal,id,v.Cards[0].Token,v.Fingerprint,ManualIndicatorKind.CAPTURE,ManualForm(pending:true),Password,"QA"));}
    [Theory][InlineData("Quality")][InlineData("Documents")]
    public async Task ManualPermissionRevocationDuringPdfPreventsDelivery(string section)
    {
        var id=await ManualSave();var s=Manual();var v=await s.ReadAsync(principal);renderer.Before=()=>Change(async db=>(await db.RolePermissions.SingleAsync(p=>p.Section==section)).CanPrint=false).GetAwaiter().GetResult();await Assert.ThrowsAsync<DocumentWorkflowException>(()=>s.ExportAsync(principal,id,v.Fingerprint));using var db=Db();Assert.Empty(db.AuditLogs.Where(a=>a.Action=="EXPORT_MANUAL_INDICATOR_PDF"));
    }
    [Fact] public async Task ManualConcurrentEvidenceAndSigningFailurePreventPdfDelivery()
    {
        var id=await ManualSave();var s=Manual();var v=await s.ReadAsync(principal);renderer.Before=()=>Change(async db=>(await db.DocumentVersions.SingleAsync()).IsCurrent=false).GetAwaiter().GetResult();await Assert.ThrowsAsync<DbUpdateConcurrencyException>(()=>s.ExportAsync(principal,id,v.Fingerprint));renderer.Before=null;v=await s.ReadAsync(principal);keys.FailSigning=true;await Assert.ThrowsAnyAsync<Exception>(()=>s.ExportAsync(principal,id,v.Fingerprint));keys.FailSigning=false;using var db=Db();Assert.Empty(db.AuditLogs.Where(a=>a.Action=="EXPORT_MANUAL_INDICATOR_PDF"));
    }
    [Fact] public async Task ManualPdfFrozenHistoryAndHtmlAreClearAuditedAndProtected()
    {
        await SourceRecord("I-12",SourceForm(true));var f=ManualForm("I-12");var id=await ManualSave(f);f.Counts["previousOverdue"]=2;await ManualSave(f,id);var s=Manual();var v=await s.ReadAsync(principal);var pdf=await s.ExportAsync(principal,id,v.Fingerprint);
        var text=string.Join("\n",pdf.Report.Sections.SelectMany(s=>s.Fields).Select(f=>f.Label+f.Value));foreach(var expected in new[]{"PROVISIONAL","I-12","Canal QA","RECLAMACION","sin porcentaje","sin tasa","FIJAD","SHA-256","sin recertificar","declarado realizado"})Assert.Contains(expected,text,StringComparison.OrdinalIgnoreCase);Assert.DoesNotContain(Password,text);Assert.DoesNotContain("\\u00",text);
        using(var db=Db()){Assert.Contains(db.AuditLogs,a=>a.Action=="EXPORT_MANUAL_INDICATOR_PDF"&&a.Reason!.Contains(Convert.ToHexString(SHA256.HashData(pdf.Bytes))));Assert.Empty(db.QualityIndicators);}
        var dir=Environment.GetEnvironmentVariable("QMS_MANUAL_INDICATOR_QA_DIR");if(!string.IsNullOrWhiteSpace(dir)){Directory.CreateDirectory(dir);await File.WriteAllBytesAsync(Path.Combine(dir,"registro-manual-i12-qa.pdf"),pdf.Bytes);}
        var registrations=new ServiceCollection();registrations.AddLogging();registrations.AddSingleton(s);registrations.AddSingleton<AuthenticationStateProvider>(new Authentication(principal));registrations.AddSingleton<IJSRuntime>(new Js());await using var provider=registrations.BuildServiceProvider();await using var html=new HtmlRenderer(provider,provider.GetRequiredService<ILoggerFactory>());
        var body=System.Net.WebUtility.HtmlDecode(await html.Dispatcher.InvokeAsync(async()=>(await html.RenderComponentAsync<QMSFlowDoc.Web.Components.Pages.ManualIndicatorsContent>()).ToHtmlString()));Assert.DoesNotContain("Incidencia:",body);Assert.Contains("PDF expediente",body);Assert.Contains("Canal QA",body);Assert.Contains("sin tasa",body);Assert.Single(typeof(QMSFlowDoc.Web.Components.Pages.ManualIndicators).GetCustomAttributes(typeof(Microsoft.AspNetCore.Authorization.AuthorizeAttribute),true));
    }
}

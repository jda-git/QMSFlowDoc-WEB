using System.Security.Claims;
using System.Security.Cryptography;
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

public sealed partial class CapaPlanTests
{
    private CapaCoverageService Coverage()=>new(service,new Factory(options,keys),users,storage,new Clock(),keys,renderer);
    private Task<CapaCoverageView> CoverageView(bool archive=false)=>Coverage().ReadAsync(principal,PeriodFrom,PeriodTo,archive);
    private CapaCoverageForm Gap()=>new(){Conclusion=CapaCoverageConclusion.GAPS_IDENTIFIED,MasterReference="INV-CAPA-QA v1 (SIMULACRO)",ScopeAndSources="Todos los expedientes QA, archivo externo y listado local",Findings="Objetivos originales pendientes de cotejo QA",Differences="CAPA heredada sin original",FollowUpAndOwner="Calidad QA: revisar en próxima reunión",EvidenceVersionId=version};
    private CapaCoverageForm Conciliated()=>new(){Conclusion=CapaCoverageConclusion.LOCAL_INVENTORY_RECONCILED,MasterReference="INV-CAPA-QA v2 (SIMULACRO)",ScopeAndSources="Inventario completo local cotejado con archivo QA",Findings="Una CAPA cotejada; continúa pendiente de ejecución, no equivale a cumplimiento",FollowUpAndOwner="Calidad QA, revisión mensual",MasterCount=1,MissingExternalCount=0,OriginalsChecked=true,EarlierPendingChecked=true,RecurrencesChecked=true,ArchivedCancelledChecked=true,DuplicatesChecked=true,EvidenceVersionId=version};
    private CapaCoverageForm Withdrawal()=>new(){Findings="Error factual en inventario maestro, corregir expediente QA",FollowUpAndOwner="Admin QA conserva evidencia y realizará nueva revisión",EvidenceVersionId=version};
    private Task MakeAdmin()=>Change(async db=>(await db.Roles.SingleAsync()).Name="Administrador");
    private async Task CoverageRecord(CapaCoverageForm? f=null,bool archive=false,CapaCoverageKind kind=CapaCoverageKind.REVIEW_RECORDED){var v=await CoverageView(archive);await Coverage().RecordAsync(principal,v.Current.From,v.Current.To,archive,v.Token,v.Current.Fingerprint,kind,f??Gap(),Password,"Revisión de inventario SIMULACRO");}
    [Fact]public async Task CoverageGapPreservesSnapshotWithoutClinicalMutationOrIndicator()
    {
        var before=(await Card()).Primary;await CoverageRecord();var v=await CoverageView();Assert.NotNull(v.Active);Assert.True(v.ActiveMatchesSource);Assert.Null(Assert.Single(v.Current.Rows).OriginalDue);Assert.Equal(before,(await Card()).Primary);
        using var db=Db();Assert.Single(db.CapaCoverageRecords);Assert.Single(db.CapaCoverageEntries);Assert.Empty(db.CapaPlanRecords);Assert.Empty(db.QualityIndicators);Assert.Equal(2,await db.AuditLogs.CountAsync());
    }
    [Fact]public async Task CoverageConciliationDoesNotRequireFavourablePerformanceOrCloseNC()
    {
        await Register();await MakeAdmin();await CoverageRecord(Conciliated(),true);var v=await CoverageView(true);Assert.Equal(CapaCoverageConclusion.LOCAL_INVENTORY_RECONCILED,CapaCoverageService.Form(v.Active!).Conclusion);Assert.True(v.ActiveMatchesSource);Assert.True(v.Current.Rows.Single().OriginalDue< v.Current.LocalDay);Assert.Equal(CAPAStatus.OPEN,(await Card(true)).SourceStatus);using var db=Db();Assert.Empty(db.QualityIndicators);Assert.Equal(NCStatus.ACTION,(await db.Nonconformities.SingleAsync()).Status);
    }
    [Theory][InlineData(0)][InlineData(1)][InlineData(2)][InlineData(3)][InlineData(4)][InlineData(5)][InlineData(6)][InlineData(7)][InlineData(8)][InlineData(9)][InlineData(10)][InlineData(11)]
    public async Task CoverageConciliationRequiresFullExplicitReconciliation(int missing)
    {
        await MakeAdmin();if(missing!=0)await Register();var f=Conciliated();bool archive=missing!=1;
        switch(missing){case 2:f.MasterCount=2;break;case 3:f.MissingExternalCount=1;break;case 4:f.OriginalsChecked=false;break;case 5:f.EarlierPendingChecked=false;break;case 6:f.RecurrencesChecked=false;break;case 7:f.ArchivedCancelledChecked=false;break;case 8:f.DuplicatesChecked=false;break;case 9:f.Differences="Pendiente externo";break;case 10:f.NoActivityChecked=true;break;case 11:await Change(async db=>(await db.CapaActions.SingleAsync()).Description="Ámbito cambiado");break;}
        await Assert.ThrowsAsync<DocumentWorkflowException>(()=>CoverageRecord(f,archive));using var db=Db();Assert.Empty(db.CapaCoverageRecords);Assert.Empty(db.CapaCoverageEntries);
    }
    [Theory][InlineData(0)][InlineData(1)][InlineData(2)][InlineData(3)][InlineData(4)][InlineData(5)][InlineData(6)][InlineData(7)][InlineData(8)]
    public async Task CoverageGapRequiresMeaningfulInputsAndValidEvidence(int issue)
    {
        var f=Gap();switch(issue){case 0:f.MasterReference="";break;case 1:f.ScopeAndSources="";break;case 2:f.Findings="";break;case 3:f.FollowUpAndOwner="";break;case 4:f.Differences="";break;case 5:f.MasterCount=-1;break;case 6:f.MissingExternalCount=-1;break;case 7:f.Conclusion=null;break;case 8:f.EvidenceVersionId=null;break;}
        await Assert.ThrowsAsync<DocumentWorkflowException>(()=>CoverageRecord(f));using var db=Db();Assert.Empty(db.CapaCoverageRecords);
    }
    [Theory][InlineData(0)][InlineData(1)][InlineData(2)][InlineData(3)][InlineData(4)][InlineData(5)]
    public async Task CoverageRejectsUnavailableOrTamperedEvidence(int issue)
    {
        await Change(async db=>{var v=await db.DocumentVersions.SingleAsync();switch(issue){case 0:v.IsCurrent=false;break;case 1:v.IsCandidate=true;break;case 2:v.ApprovalDate=null;break;case 3:v.EffectiveFrom=new(2027,1,1);break;case 4:(await db.Documents.SingleAsync()).NextReviewDue=new(2026,1,1);break;case 5:storage.Bytes=[1,2,3];break;}});
        await Assert.ThrowsAsync<DocumentWorkflowException>(()=>CoverageRecord());using var db=Db();Assert.Empty(db.CapaCoverageRecords);
    }
    [Fact]public async Task CoverageWithdrawRequiresAdminAndNeverReactivatesEarlierReview()
    {
        await CoverageRecord();await CoverageRecord();await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>CoverageRecord(Withdrawal(),false,CapaCoverageKind.REVIEW_WITHDRAWN));await MakeAdmin();await CoverageRecord(Withdrawal(),false,CapaCoverageKind.REVIEW_WITHDRAWN);var v=await CoverageView();Assert.Null(v.Active);Assert.Equal(3,v.History.Count);Assert.Equal(v.History[1].Id,v.History[2].TargetEntryId);await Assert.ThrowsAsync<DocumentWorkflowException>(()=>CoverageRecord(Withdrawal(),false,CapaCoverageKind.REVIEW_WITHDRAWN));await CoverageRecord();Assert.NotNull((await CoverageView()).Active);
    }
    [Fact]public async Task CoverageArchiveReviewRemainsSegregatedAfterAdminRoleRemoved()
    {
        await MakeAdmin();await Register();await Change(async db=>(await db.CapaActions.SingleAsync()).IsDeleted=true);await CoverageRecord(Conciliated(),true);var privileged=await CoverageView(true);await Change(async db=>(await db.Roles.SingleAsync()).Name="Calidad QA");var normal=await CoverageView();Assert.Null(normal.RecordId);Assert.Empty(normal.History);Assert.Empty(normal.Current.Rows);await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>CoverageView(true));await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>Coverage().ExportAsync(principal,privileged.RecordId!.Value,privileged.Active!.Id));
    }
    [Theory][InlineData("Quality",false)][InlineData("Documents",false)][InlineData("Quality",true)]
    public async Task CoverageCurrentPermissionsAndOwnPasswordAreRequired(string section,bool approve)
    {
        await Change(async db=>{var p=await db.RolePermissions.SingleAsync(r=>r.Section==section);if(approve)p.CanApprove=false;else p.CanRead=false;});await Assert.ThrowsAnyAsync<Exception>(()=>CoverageRecord());using var db=Db();Assert.Empty(db.CapaCoverageRecords);
    }
    [Fact]public async Task CoverageWrongPasswordCreatesNoDecision()
    {
        var v=await CoverageView();await Assert.ThrowsAsync<DocumentWorkflowException>(()=>Coverage().RecordAsync(principal,PeriodFrom,PeriodTo,false,v.Token,v.Current.Fingerprint,CapaCoverageKind.REVIEW_RECORDED,Gap(),"not-the-password","QA"));using var db=Db();Assert.Empty(db.CapaCoverageRecords);
    }
    [Fact]public async Task CoverageStaleInventoryOrReviewTokenRejectsDecision()
    {
        var old=await CoverageView();await Change(async db=>(await db.CapaActions.SingleAsync()).DueDate=new(2027,1,1));await Assert.ThrowsAsync<DbUpdateConcurrencyException>(()=>Coverage().RecordAsync(principal,PeriodFrom,PeriodTo,false,old.Token,old.Current.Fingerprint,CapaCoverageKind.REVIEW_RECORDED,Gap(),Password,"QA"));old=await CoverageView();await CoverageRecord();await Assert.ThrowsAsync<DbUpdateConcurrencyException>(()=>Coverage().RecordAsync(principal,PeriodFrom,PeriodTo,false,old.Token,old.Current.Fingerprint,CapaCoverageKind.REVIEW_RECORDED,Gap(),Password,"QA"));
    }
    [Fact]public async Task CoverageSourceChangesMarkReviewStaleButNeverRewriteSnapshot()
    {
        await CoverageRecord();var original=(await CoverageView()).Active!;await Change(async db=>(await db.Nonconformities.SingleAsync()).Title="Título nuevo QA");var v=await CoverageView();Assert.False(v.ActiveMatchesSource);Assert.Equal(original.SnapshotJson,v.Active!.SnapshotJson);Assert.Equal("NC QA",CapaCoverageService.Snapshot(v.Active).Rows.Single().Title);
        var snap=v.Current;Assert.Equal(snap.Fingerprint,(snap with{CaptureUtc=snap.CaptureUtc.AddDays(1),LocalDay=snap.LocalDay.AddDays(1)}).Fingerprint);
    }
    [Theory][InlineData(0)][InlineData(1)][InlineData(2)][InlineData(3)][InlineData(4)]
    public async Task CoverageStoredHistoryIsImmutableAndAuthenticated(int change)
    {
        await CoverageRecord();using(var db=Db()){var e=await db.CapaCoverageEntries.SingleAsync();e.Reason="Alterado";await Assert.ThrowsAsync<InvalidOperationException>(()=>db.SaveChangesAsync());}
        using var command=connection.CreateCommand();command.CommandText=change switch{0=>"UPDATE CapaCoverageEntries SET Reason='SQL alterado'",1=>"DELETE FROM CapaCoverageEntries",2=>"UPDATE CapaCoverageRecords SET PeriodFrom='2026-01-01'",3=>"UPDATE CapaCoverageEntries SET SnapshotJson='{}'",_=>"UPDATE CapaCoverageRecords SET RevisionToken='00000000-0000-0000-0000-000000000000'"};command.ExecuteNonQuery();await Assert.ThrowsAnyAsync<Exception>(()=>CoverageView());
    }
    [Fact]public async Task CoverageFailedSigningRollsBackWholeDecision()
    {
        keys.FailSigning=true;await Assert.ThrowsAnyAsync<Exception>(()=>CoverageRecord());keys.FailSigning=false;using var db=Db();Assert.Empty(db.CapaCoverageRecords);Assert.Empty(db.CapaCoverageEntries);Assert.Empty(db.AuditLogs);
    }
    [Fact]public async Task CoverageExportContainsFrozenEvidenceAndHashesDeliveredBytes()
    {
        await CoverageRecord();var v=await CoverageView();var pdf=await Coverage().ExportAsync(principal,v.RecordId!.Value,v.Active!.Id);var text=string.Join("\n",pdf.Report.Sections.SelectMany(s=>s.Fields).Select(f=>f.Label+"\n"+f.Value));Assert.Contains("INV-CAPA-QA",text);Assert.Contains("PLAN-CAPA-QA",text);Assert.Contains("no cálculo",text);Assert.Contains("Sin original",text);Assert.DoesNotContain(Password,text);using var db=Db();Assert.Contains(Convert.ToHexString(SHA256.HashData(pdf.Bytes)),Assert.Single(db.AuditLogs,a=>a.Action=="EXPORT_CAPA_COVERAGE_PDF").Reason);
        var dir=Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(),"..","..","..","..","..","scratch","capa-coverage-qa"));Directory.CreateDirectory(dir);await File.WriteAllBytesAsync(Path.Combine(dir,"capa-inventario-brechas-simulacro.pdf"),pdf.Bytes);
    }
    [Theory][InlineData("Quality")][InlineData("Documents")]
    public async Task CoverageRevokedPrintPermissionDuringRenderingPreventsDelivery(string section)
    {
        await CoverageRecord();var v=await CoverageView();renderer.Before=()=>Change(async db=>(await db.RolePermissions.SingleAsync(p=>p.Section==section)).CanPrint=false).GetAwaiter().GetResult();await Assert.ThrowsAnyAsync<Exception>(()=>Coverage().ExportAsync(principal,v.RecordId!.Value,v.Active!.Id));using var db=Db();Assert.DoesNotContain(db.AuditLogs,a=>a.Action=="EXPORT_CAPA_COVERAGE_PDF");
    }
    [Fact]public async Task CoverageSourceChangeDuringRenderingPreventsFalseCoincidenceClaim()
    {
        await CoverageRecord();var v=await CoverageView();renderer.Before=()=>Change(async db=>(await db.Nonconformities.SingleAsync()).Title="Cambiado durante PDF").GetAwaiter().GetResult();await Assert.ThrowsAsync<DbUpdateConcurrencyException>(()=>Coverage().ExportAsync(principal,v.RecordId!.Value,v.Active!.Id));using var db=Db();Assert.DoesNotContain(db.AuditLogs,a=>a.Action=="EXPORT_CAPA_COVERAGE_PDF");
    }
    [Fact]public async Task CoverageZeroActivityRequiresExplicitEvidenceAndNeverCreatesIndicator()
    {
        await MakeAdmin();await Change(async db=>{db.CapaActions.Remove(await db.CapaActions.SingleAsync());});var f=Conciliated();f.MasterCount=0;await Assert.ThrowsAsync<DocumentWorkflowException>(()=>CoverageRecord(f,true));f.NoActivityChecked=true;await CoverageRecord(f,true);var v=await CoverageView(true);Assert.Empty(v.Current.Rows);Assert.NotNull(v.Active);using var db=Db();Assert.Empty(db.QualityIndicators);
    }
    [Fact]public async Task CoverageAnonymousOrLockedAccountCannotReadOrRecord()
    {
        await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>Coverage().ReadAsync(new ClaimsPrincipal(),PeriodFrom,PeriodTo));await Change(async db=>{var u=await db.Users.SingleAsync();u.LockoutEnabled=true;u.LockoutEnd=DateTimeOffset.UtcNow.AddHours(1);});await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>CoverageView());
    }
    [Theory][InlineData(false)][InlineData(true)]
    public async Task CoverageChangedHistoryOrAuditFailureDuringRenderNeverDelivers(bool auditFail)
    {
        await CoverageRecord();var v=await CoverageView();renderer.Before=()=>{if(auditFail)keys.FailSigning=true;else CoverageRecord().GetAwaiter().GetResult();};await Assert.ThrowsAnyAsync<Exception>(()=>Coverage().ExportAsync(principal,v.RecordId!.Value,v.Active!.Id));keys.FailSigning=false;using var db=Db();Assert.DoesNotContain(db.AuditLogs,a=>a.Action=="EXPORT_CAPA_COVERAGE_PDF");
    }
    [Fact]public async Task CoverageRootIdentityCannotBeEditedAndWithdrawalCannotRewriteConclusion()
    {
        await CoverageRecord();using(var db=Db()){var root=await db.CapaCoverageRecords.SingleAsync();root.IncludeArchived=true;await Assert.ThrowsAsync<InvalidOperationException>(()=>db.SaveChangesAsync());}await MakeAdmin();var f=Withdrawal();f.Conclusion=CapaCoverageConclusion.LOCAL_INVENTORY_RECONCILED;await Assert.ThrowsAsync<DocumentWorkflowException>(()=>CoverageRecord(f,false,CapaCoverageKind.REVIEW_WITHDRAWN));Assert.Single((await CoverageView()).History);
    }
    [Fact]public async Task CoverageHistoricalWithdrawalPdfIdentifiesRetirementAndPreservesOriginalSnapshot()
    {
        await Register();await MakeAdmin();await CoverageRecord(Conciliated(),true);var v=await CoverageView(true);var original=v.Active!;await Change(async db=>(await db.Nonconformities.SingleAsync()).Title="Título posterior QA");await CoverageRecord(Withdrawal(),true,CapaCoverageKind.REVIEW_WITHDRAWN);v=await CoverageView(true);Assert.Null(v.Active);Assert.Equal(original.SnapshotJson,v.History.Last().SnapshotJson);var pdf=await Coverage().ExportAsync(principal,v.RecordId!.Value,v.History.Last().Id);Assert.Equal("Entrada histórica / no vigente",pdf.Report.Status);var text=string.Join("\n",pdf.Report.Sections.SelectMany(s=>s.Fields).Select(f=>f.Label+"\n"+f.Value));Assert.Contains(original.Id.ToString(),text);Assert.Contains("Retirada de revisión",text);Assert.Contains("NC QA",text);Assert.DoesNotContain("Título posterior QA",text);var dir=Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(),"..","..","..","..","..","scratch","capa-coverage-qa"));Directory.CreateDirectory(dir);await File.WriteAllBytesAsync(Path.Combine(dir,"capa-inventario-retirada-simulacro.pdf"),pdf.Bytes);
    }
    [Fact]public async Task CoveragePeriodUsesCivilDatesWithoutUtcKindDrift()
    {
        var initial=await CoverageView();await Coverage().RecordAsync(principal,DateTime.SpecifyKind(PeriodFrom,DateTimeKind.Utc),DateTime.SpecifyKind(PeriodTo,DateTimeKind.Utc),false,initial.Token,initial.Current.Fingerprint,CapaCoverageKind.REVIEW_RECORDED,Gap(),Password,"Fechas civiles QA");var v=await CoverageView();Assert.True(v.ActiveMatchesSource);Assert.Equal(DateTimeKind.Unspecified,CapaCoverageService.Snapshot(v.Active!).From.Kind);
    }
    [Fact]public async Task CoverageCurrentQuarterHtmlAndAuthorizationArePresent()
    {
        var registrations=new ServiceCollection();registrations.AddLogging();registrations.AddSingleton(Coverage());registrations.AddSingleton<AuthenticationStateProvider>(new Authentication(principal));registrations.AddSingleton<IJSRuntime>(new Js());await using var provider=registrations.BuildServiceProvider();await using var html=new HtmlRenderer(provider,provider.GetRequiredService<ILoggerFactory>());var text=System.Net.WebUtility.HtmlDecode(await html.Dispatcher.InvokeAsync(async()=>(await html.RenderComponentAsync<QMSFlowDoc.Web.Components.Pages.CapaCoverageContent>()).ToHtmlString()));Assert.Contains("01/10/2026",text);Assert.Contains("31/12/2026",text);Assert.Contains("Brechas identificadas",text);Assert.DoesNotContain("Incidencia:",text);Assert.Single(typeof(QMSFlowDoc.Web.Components.Pages.CapaCoverage).GetCustomAttributes(typeof(Microsoft.AspNetCore.Authorization.AuthorizeAttribute),true));
    }
}

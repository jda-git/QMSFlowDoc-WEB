using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using QMSFlowDoc.Application.Services.Documents;
using QMSFlowDoc.Domain.Entities;
using QMSFlowDoc.Infrastructure.Auditing;
using QMSFlowDoc.Web.Services;

namespace QMSFlowDoc.Tests.Compliance;

public sealed class MiniLisIndicatorReviewRulesTests
{
    [Fact] public void AllElevenMetricsMappedExactlyOnceWithoutCollapsingComponentsOrUnits()
    {
        var data=MiniLisFixture.Parser().Inspect(MiniLisFixture.Make());
        var rules=MiniLisIndicatorReviewCatalog.Components;
        Assert.Equal(new[]{"I-01","I-02","I-03","I-06","I-07","I-12"},rules.Select(r=>r.Code).Distinct());
        Assert.Equal(data.Metrics.Select(m=>m.Code).Order(),rules.SelectMany(r=>r.Metrics).Order());
        Assert.Equal(3,rules.Count(r=>r.Code=="I-01"));Assert.Equal(2,rules.Count(r=>r.Code=="I-07"));
        Assert.All(rules,r=>{Assert.NotEmpty(r.Missing);Assert.NotEmpty(r.Contribution);});
        Assert.Throws<NotSupportedException>(()=>((IList<string>)rules[0].Metrics)[0]="FORGED");
        Assert.Contains("sin registrar",MiniLisIndicatorReviewService.ContractText(new(null,null,null,"Sin definición","",Array.Empty<string>())));
        Assert.Contains("no se suman",MiniLisIndicatorReviewCatalog.Scope);Assert.Contains("no acta",MiniLisIndicatorReviewCatalog.Scope);
    }
}

public sealed partial class CapaPlanTests
{
    private MiniLisIndicatorReviewService MiniReview(TimeProvider? time=null)=>new(new Factory(options,keys),MiniLis(time),new(new Factory(options,keys),users,storage,time??new Clock(),keys,renderer),time??new Clock(),renderer);
    private async Task<Guid> MiniReceipt(MiniLisUpload[]? files=null){var s=MiniLis();await MiniSave(s,await MiniPreview(s,files));return Assert.Single((await s.ReadAsync(principal)).Receipts).Id;}
    private static string MiniReviewText(MiniLisPdf pdf)=>string.Join("\n",pdf.Report.Sections.SelectMany(s=>s.Fields).Select(f=>f.Label+"\n"+f.Value));
    [Fact] public async Task MiniReviewRequiresSavedReceiptAndReadDoesNotWriteOrCalculate()
    {
        await Assert.ThrowsAsync<DocumentWorkflowException>(()=>MiniReview().ReadAsync(principal,Guid.NewGuid()));
        var id=await MiniReceipt();int before;using(var db=Db())before=await db.AuditLogs.CountAsync();
        var view=await MiniReview().ReadAsync(principal,id);
        Assert.Equal(6,view.Indicators.Count);Assert.All(view.Indicators,i=>{Assert.Null(i.Contract.ActiveEntryId);Assert.Contains("Sin definición",i.Contract.State);Assert.NotEmpty(i.Contract.Gaps);});
        using var after=Db();Assert.Equal(before,await after.AuditLogs.CountAsync());Assert.Empty(after.IndicatorSourceContractEntries);Assert.Empty(after.QualityIndicators);Assert.Empty(after.CapaPlanEntries);
    }
    [Fact] public async Task MiniReviewKeepsNoDataZeroDurationsAndObservedCountsDistinct()
    {
        var id=await MiniReceipt();var v=await MiniReview().ReadAsync(principal,id);
        var pre=v.Indicators.Single(i=>i.Code=="I-01");Assert.Equal(3,pre.Components.Count);Assert.Equal(0m,pre.Components[0].Declared[0].Value);Assert.Equal(50m,pre.Components[1].Declared[0].Value);Assert.Equal(50m,pre.Components[2].Declared[0].Value);
        var tat=v.Indicators.Single(i=>i.Code=="I-02");Assert.Equal(MiniLisValueState.NO_COMPLETED,tat.Components[0].Declared[0].State);Assert.Null(tat.Components[0].Declared[0].MedianHours);Assert.Equal(MiniLisValueState.NO_DATA,tat.Components[1].Declared[0].State);
        Assert.Contains("2 claves distintas",v.Indicators.Single(i=>i.Code=="I-06").Components[0].Observed);Assert.Contains("no se suman",MiniLisIndicatorReviewCatalog.Scope);
        Assert.Contains("Sin datos",MiniLisPackageParser.MetricText(v.Indicators.Single(i=>i.Code=="I-07").Components[0].Declared[0]));
    }
    [Fact] public async Task MiniReviewContractCurrentStillDoesNotAcceptPackageOrChangeIndicator()
    {
        var id=await MiniReceipt();await SourceRecord(f:SourceForm(true));var v=await MiniReview().ReadAsync(principal,id);var c=v.Indicators[0].Contract;
        Assert.NotNull(c.ActiveEntryId);Assert.Equal(1,c.Sequence);Assert.Contains("NO acepta",c.State);Assert.Contains("PLAN-CAPA-QA",c.Evidence);Assert.Contains(version.ToString(),c.Evidence);
        var pdf=await MiniReview().ExportAsync(principal,id,v.Fingerprint);Assert.Contains("Correspondencia semántica con MiniLIS NO comprobada",MiniReviewText(pdf));Assert.Contains("No calculable",MiniReviewText(pdf));
        using var db=Db();Assert.Empty(db.QualityIndicators);Assert.Single(db.IndicatorSourceContractEntries);Assert.Single(db.MiniLisPackageReceipts);
    }
    [Fact] public async Task MiniReviewContractRevisionWithdrawalAndEvidenceChangesInvalidateDisplayedSnapshot()
    {
        var id=await MiniReceipt();var s=MiniReview();var v=await s.ReadAsync(principal,id);await SourceRecord(f:SourceForm(true));
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(()=>s.ExportAsync(principal,id,v.Fingerprint));v=await s.ReadAsync(principal,id);
        await Change(async db=>(await db.Documents.SingleAsync()).NextReviewDue=new(2026,10,29));await Assert.ThrowsAsync<DbUpdateConcurrencyException>(()=>s.ExportAsync(principal,id,v.Fingerprint));
        Assert.Contains("brechas",(await s.ReadAsync(principal,id)).Indicators[0].Contract.State);
        await MakeAdmin();await SourceRecord(kind:SourceContractKind.DEFINITION_WITHDRAWN);var c=(await s.ReadAsync(principal,id)).Indicators[0].Contract;
        Assert.Null(c.ActiveEntryId);Assert.NotNull(c.LastEntryId);Assert.Contains("Sin evidencia",c.Evidence);
    }
    [Theory][InlineData("Quality")][InlineData("Documents")]
    public async Task MiniReviewReadAndPrintEnforceCurrentPermissions(string section)
    {
        var id=await MiniReceipt();var s=MiniReview();await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>s.ReadAsync(new ClaimsPrincipal(),id));
        await Change(async db=>(await db.RolePermissions.SingleAsync(p=>p.Section==section)).CanPrint=false);var v=await s.ReadAsync(principal,id);Assert.False(v.CanPrint);await Assert.ThrowsAsync<DocumentWorkflowException>(()=>s.ExportAsync(principal,id,v.Fingerprint));
        await Change(async db=>(await db.RolePermissions.SingleAsync(p=>p.Section==section)).CanRead=false);await Assert.ThrowsAsync<DocumentWorkflowException>(()=>s.ReadAsync(principal,id));
    }
    [Fact] public async Task MiniReviewReadonlyCanConsultAndPrintButNeverCreatesAcceptance()
    {
        var id=await MiniReceipt();await Change(async db=>{foreach(var p in await db.RolePermissions.ToListAsync()){p.CanEdit=false;p.CanApprove=false;}});
        var s=MiniReview();var v=await s.ReadAsync(principal,id);Assert.True(v.CanPrint);await s.ExportAsync(principal,id,v.Fingerprint);
        using var after=Db();Assert.Empty(after.IndicatorSourceContractEntries);Assert.Empty(after.QualityIndicators);
    }
    [Theory][InlineData(false)][InlineData(true)]
    public async Task MiniReviewReceiptOrContractSqlTamperPreventsReading(bool contract)
    {
        var id=await MiniReceipt();if(contract)await SourceRecord();using(var cmd=connection.CreateCommand()){cmd.CommandText=contract?"UPDATE IndicatorSourceContractEntries SET Reason='tampered'":"UPDATE MiniLisPackageReceipts SET Reason='tampered'";cmd.ExecuteNonQuery();}
        await Assert.ThrowsAnyAsync<Exception>(()=>MiniReview().ReadAsync(principal,id));
    }
    [Theory][InlineData("Quality")][InlineData("Documents")]
    public async Task MiniReviewPrintRevocationDuringRenderBlocksDeliveryAndAudit(string section)
    {
        var id=await MiniReceipt();var s=MiniReview();var v=await s.ReadAsync(principal,id);renderer.Before=()=>Change(async db=>(await db.RolePermissions.SingleAsync(p=>p.Section==section)).CanPrint=false).GetAwaiter().GetResult();
        await Assert.ThrowsAsync<DocumentWorkflowException>(()=>s.ExportAsync(principal,id,v.Fingerprint));using var db=Db();Assert.Empty(db.AuditLogs.Where(a=>a.Action=="EXPORT_MINILIS_COMPONENT_REVIEW_PDF"));
    }
    [Fact] public async Task MiniReviewEvidenceChangeDuringRenderAndAuditFailurePreventDelivery()
    {
        var id=await MiniReceipt();await SourceRecord(f:SourceForm(true));var s=MiniReview();var v=await s.ReadAsync(principal,id);
        renderer.Before=()=>Change(async db=>(await db.DocumentVersions.SingleAsync()).IsCurrent=false).GetAwaiter().GetResult();await Assert.ThrowsAsync<DbUpdateConcurrencyException>(()=>s.ExportAsync(principal,id,v.Fingerprint));
        renderer.Before=null;v=await s.ReadAsync(principal,id);keys.FailSigning=true;await Assert.ThrowsAnyAsync<Exception>(()=>s.ExportAsync(principal,id,v.Fingerprint));keys.FailSigning=false;
        using var db=Db();Assert.Empty(db.AuditLogs.Where(a=>a.Action=="EXPORT_MINILIS_COMPONENT_REVIEW_PDF"));
    }
    [Fact] public async Task MiniReviewDayChangeOrDifferentReceiptCannotUseOldFingerprint()
    {
        var id=await MiniReceipt();var time=new MiniLisClock();var s=MiniReview(time);var v=await s.ReadAsync(principal,id);time.Current=time.Current.AddDays(1);
        await Assert.ThrowsAsync<DocumentWorkflowException>(()=>s.ExportAsync(principal,Guid.NewGuid(),v.Fingerprint));
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(()=>s.ExportAsync(principal,id,v.Fingerprint));
        Assert.NotEqual(v.Fingerprint,(await s.ReadAsync(principal,id)).Fingerprint);
    }
    [Fact] public async Task MiniReviewCallerMutationsCannotReplaceAuthoritativePdfOrSuppressGaps()
    {
        var id=await MiniReceipt();var s=MiniReview();var v=await s.ReadAsync(principal,id);var first=v.Indicators[0];
        ((IList<MiniLisIndicatorReview>)v.Indicators)[0]=first with{Contract=first.Contract with{State="FORGED ACCEPTED"},Components=Array.Empty<MiniLisComponentReview>()};
        var pdf=await s.ExportAsync(principal,id,v.Fingerprint);Assert.DoesNotContain("FORGED ACCEPTED",MiniReviewText(pdf));Assert.Contains("PCT-SALVEDAD",MiniReviewText(pdf));
    }
    [Fact] public async Task MiniReviewOverlappingReceiptStaysSeparateAndInvalidatesOldSnapshot()
    {
        var id=await MiniReceipt();var s=MiniReview();var v=await s.ReadAsync(principal,id);var other=MiniLis();
        await MiniSave(other,await MiniPreview(other,MiniLisFixture.Make(f=>f["09_USUARIOS.pdf"]+="\nAnother export")));
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(()=>s.ExportAsync(principal,id,v.Fingerprint));
        var current=await s.ReadAsync(principal,id);Assert.Single(current.Overlaps);Assert.Equal(2,current.Indicators.Single(i=>i.Code=="I-03").Components[0].Declared.Single(m=>m.Code=="ACT-MUESTRA").Value);
    }
    [Fact] public async Task MiniReviewPdfIsAuditedPrivateAndAllSixIndicatorsAreVisibleInHtml()
    {
        var id=await MiniReceipt(MiniLisFixture.Make(period:"30/09/2026 — 31/10/2026"));await SourceRecord(f:SourceForm(true));var s=MiniReview();var v=await s.ReadAsync(principal,id);var pdf=await s.ExportAsync(principal,id,v.Fingerprint);
        var text=MiniReviewText(pdf);Assert.Equal(7,pdf.Report.Sections.Count);foreach(var expected in new[]{"30/09/2026","31/10/2026","Sin datos","sin completados","PENDIENTE","MLIS-REC-1.0","SHA-256","NO acepta"})Assert.Contains(expected,text,StringComparison.OrdinalIgnoreCase);
        foreach(var secret in new[]{Password,MiniLisFixture.SampleSecret,MiniLisFixture.ActorSecret,MiniLisFixture.ContextSecret}){Assert.DoesNotContain(secret,text);Assert.DoesNotContain(secret,JsonSerializer.Serialize(v));}
        using(var db=Db()){Assert.Contains(db.AuditLogs,a=>a.Action=="EXPORT_MINILIS_COMPONENT_REVIEW_PDF"&&a.Reason!.Contains(Convert.ToHexString(SHA256.HashData(pdf.Bytes))));Assert.True((await AuditChainIntegrityService.VerifyAsync(db,keys)).IsValid);}
        var dir=Environment.GetEnvironmentVariable("QMS_MINILIS_COMPONENT_QA_DIR");if(!string.IsNullOrWhiteSpace(dir)){Directory.CreateDirectory(dir);await File.WriteAllBytesAsync(Path.Combine(dir,"minilis-componentes-qa.pdf"),pdf.Bytes);}
        var registrations=new ServiceCollection();registrations.AddLogging();registrations.AddSingleton(s);registrations.AddSingleton<AuthenticationStateProvider>(new Authentication(principal));registrations.AddSingleton<IJSRuntime>(new Js());
        await using var provider=registrations.BuildServiceProvider();await using var html=new HtmlRenderer(provider,provider.GetRequiredService<ILoggerFactory>());
        var parameters=ParameterView.FromDictionary(new Dictionary<string,object?>{{"ReceiptId",id}});
        var body=System.Net.WebUtility.HtmlDecode(await html.Dispatcher.InvokeAsync(async()=>(await html.RenderComponentAsync<QMSFlowDoc.Web.Components.Pages.MiniLisIndicatorReviewContent>(parameters)).ToHtmlString()));
        Assert.DoesNotContain("Incidencia:",body);foreach(var i in v.Indicators)Assert.Contains(i.Code,body);Assert.Contains("No calculable",body);Assert.Contains("PDF revisión",body);Assert.DoesNotContain(MiniLisFixture.SampleSecret,body);
        Assert.Single(typeof(QMSFlowDoc.Web.Components.Pages.MiniLisIndicatorReview).GetCustomAttributes(typeof(Microsoft.AspNetCore.Authorization.AuthorizeAttribute),true));
    }
}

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
using QMSFlowDoc.Web.Services;

namespace QMSFlowDoc.Tests.Compliance;

public sealed class SourceContractRulesTests
{
    [Fact] public void SixExplicitSourcesAndSeparateUnitsNeverCalculateIndicators()
    {
        Assert.Equal(new[]{"I-01","I-02","I-03","I-06","I-07","I-12"},SourceContractCatalog.Requirements.Select(r=>r.Code));
        Assert.Contains("dos componentes",SourceContractCatalog.Require("I-07").UnitsAndComponents);
        Assert.Contains("Muestra única",SourceContractCatalog.Require("I-01").UnitsAndComponents);
        Assert.Contains("pendientes",SourceContractCatalog.Require("I-02").RequiredMapping);
        Assert.Contains("No contar",SourceContractCatalog.Require("I-03").Limits);
        Assert.Contains("trazabilidad clínica",SourceContractCatalog.Require("I-06").Limits);
        Assert.Contains("no mide satisfacción",SourceContractCatalog.Require("I-12").Limits);
        Assert.Throws<DocumentWorkflowException>(()=>SourceContractCatalog.Require("I-08"));
        Assert.Contains("ni calcula porcentajes",SourceContractCatalog.Scope);
    }
    internal static SourceContractForm Form()
    {
        var f=new SourceContractForm {Conclusion=SourceContractConclusion.GAPS_PENDING,ReviewDue=new(2026,11,30)};
        foreach(var x in SourceContractCatalog.Fields)x.Write(f,"SIMULACRO documental sin datos reales: "+x.Name);
        return f;
    }
    [Fact] public void InitialChecksAndConclusionAreNeverPreapproved(){var f=new SourceContractForm();Assert.Null(f.Conclusion);Assert.All(SourceContractCatalog.Checks(f),c=>Assert.False(c.Checked));}
    [Theory][InlineData(0)][InlineData(1)][InlineData(2)][InlineData(3)][InlineData(4)][InlineData(5)][InlineData(6)][InlineData(7)][InlineData(8)][InlineData(9)][InlineData(10)][InlineData(11)]
    public void EveryContractFieldRequired(int index){var f=Form();SourceContractCatalog.Fields[index].Write(f,"");Assert.Throws<DocumentWorkflowException>(()=>SourceContractCatalog.Validate(f,new(2026,10,30)));}
    [Theory][InlineData(0)][InlineData(1)][InlineData(2)][InlineData(3)][InlineData(4)][InlineData(5)][InlineData(6)][InlineData(7)]
    public void LocalReconciliationRequiresEachExplicitCheckAndReviewDate(int missing)
    {
        var f=Form();f.Conclusion=SourceContractConclusion.DOCUMENTARY_RECONCILED;
        f.PopulationChecked=f.MappingChecked=f.DeduplicationChecked=f.TimingChecked=f.ComponentsChecked=f.PrivacyChecked=f.SampleChecked=true;
        switch(missing){case 0:f.PopulationChecked=false;break;case 1:f.MappingChecked=false;break;case 2:f.DeduplicationChecked=false;break;case 3:f.TimingChecked=false;break;case 4:f.ComponentsChecked=false;break;case 5:f.PrivacyChecked=false;break;case 6:f.SampleChecked=false;break;default:f.ReviewDue=null;break;}
        Assert.Throws<DocumentWorkflowException>(()=>SourceContractCatalog.Validate(f,new(2026,10,30)));
    }
    [Theory][InlineData(0)][InlineData(1)][InlineData(2)][InlineData(3)]
    public void InvalidConclusionOrCivilReviewRejected(int issue){var f=Form();switch(issue){case 0:f.Conclusion=null;break;case 1:f.Conclusion=(SourceContractConclusion)999;break;case 2:f.ReviewDue=new(2026,10,29);break;default:f.ReviewDue=new(2026,11,30,12,0,0);break;}Assert.Throws<DocumentWorkflowException>(()=>SourceContractCatalog.Validate(f,new(2026,10,30)));}
}

public sealed partial class CapaPlanTests
{
    private IndicatorSourceContractService SourceContracts()=>new(new Factory(options,keys),users,storage,new Clock(),keys,renderer);
    private SourceContractForm SourceForm(bool reconciled=false)
    {
        var f=SourceContractRulesTests.Form();f.EvidenceVersionId=version;
        if(reconciled){f.Conclusion=SourceContractConclusion.DOCUMENTARY_RECONCILED;f.PopulationChecked=f.MappingChecked=f.DeduplicationChecked=f.TimingChecked=f.ComponentsChecked=f.PrivacyChecked=f.SampleChecked=true;}
        return f;
    }
    private async Task SourceRecord(string code="I-01",SourceContractForm? f=null,SourceContractKind kind=SourceContractKind.DEFINITION_RECORDED)
    {
        var s=SourceContracts();var v=await s.ReadAsync(principal);await s.RecordAsync(principal,code,v.Cards.Single(c=>c.Requirement.Code==code).Token,v.Fingerprint,kind,f??SourceForm(),Password,"Decisión documental SIMULACRO, sin aprobar indicador");
    }
    [Fact] public async Task SourceContractEmptyReadCreatesNothingAndSixPendingCases()
    {
        var v=await SourceContracts().ReadAsync(principal);Assert.Equal(6,v.Cards.Count);Assert.All(v.Cards,c=>{Assert.Empty(c.History);Assert.Null(c.Token);Assert.False(c.DocumentaryCurrent);});
        using var db=Db();Assert.Empty(db.IndicatorSourceContractEntries);Assert.Empty(db.AuditLogs);
    }
    [Fact] public async Task SourceContractRevisionHistoryNeverMutatesClinicalOrIndicatorRecords()
    {
        await SourceRecord();var before=(await SourceContracts().ReadAsync(principal)).Cards[0].History[0];await SourceRecord(f:SourceForm(true));
        var card=(await SourceContracts().ReadAsync(principal)).Cards[0];Assert.True(card.DocumentaryCurrent);Assert.Equal(2,card.History.Count);Assert.Equal(before.FormJson,card.History[0].FormJson);Assert.Equal(before.Id,card.History[1].PreviousEntryId);Assert.Equal(2,card.History[1].Sequence);
        using var db=Db();Assert.Empty(db.QualityIndicators);Assert.Equal(CAPAStatus.OPEN,(await db.CapaActions.SingleAsync()).Status);Assert.Equal(NCStatus.ACTION,(await db.Nonconformities.SingleAsync()).Status);Assert.Empty(db.CapaPlanEntries);
    }
    [Fact] public async Task SourceContractSixIndependentHistoriesAndFingerprintStableWithoutChanges()
    {
        foreach(var r in SourceContractCatalog.Requirements)await SourceRecord(r.Code);
        var a=await SourceContracts().ReadAsync(principal);var b=await SourceContracts().ReadAsync(principal);Assert.Equal(a.Fingerprint,b.Fingerprint);Assert.All(b.Cards,c=>{Assert.Single(c.History);Assert.Equal(1,c.History[0].Sequence);Assert.Null(c.History[0].PreviousEntryId);});
    }
    [Fact] public async Task SourceContractWithdrawalAdminOnlyAndNeverReactivatesOldDefinition()
    {
        await SourceRecord();await SourceRecord(f:SourceForm(true));await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>SourceRecord(kind:SourceContractKind.DEFINITION_WITHDRAWN));
        await MakeAdmin();await SourceRecord(kind:SourceContractKind.DEFINITION_WITHDRAWN);var c=(await SourceContracts().ReadAsync(principal)).Cards[0];Assert.Null(c.ActiveEntryId);Assert.False(c.DocumentaryCurrent);Assert.Equal(3,c.History.Count);Assert.Equal(c.History[1].Id,c.History[2].TargetEntryId);
        await Assert.ThrowsAsync<DocumentWorkflowException>(()=>SourceRecord(kind:SourceContractKind.DEFINITION_WITHDRAWN));await SourceRecord();Assert.False((await SourceContracts().ReadAsync(principal)).Cards[0].DocumentaryCurrent);
    }
    [Theory][InlineData(0)][InlineData(1)][InlineData(2)][InlineData(3)][InlineData(4)]
    public async Task SourceContractEvidenceChangesInvalidateCurrentDeclarationWithoutRewriting(int issue)
    {
        await SourceRecord(f:SourceForm(true));var old=(await SourceContracts().ReadAsync(principal)).Cards[0].History[0].FormJson;
        await Change(async db=>{var d=await db.Documents.SingleAsync();var v=await db.DocumentVersions.SingleAsync();switch(issue){case 0:v.IsCurrent=false;break;case 1:v.ApprovedByUserId=Guid.Empty;break;case 2:d.NextReviewDue=new(2026,10,29);break;case 3:v.Sha256=new string('A',64);break;default:v.EffectiveFrom=new(2027,1,1);break;}});
        var c=(await SourceContracts().ReadAsync(principal)).Cards[0];Assert.False(c.DocumentaryCurrent);Assert.Equal(old,c.History[0].FormJson);
    }
    [Fact] public async Task SourceContractBrokenEvidenceBytesOrHmacDoesNotWritePartial()
    {
        var bytes=storage.Bytes;storage.Bytes=[9,8,7];await Assert.ThrowsAsync<DocumentWorkflowException>(()=>SourceRecord());storage.Bytes=bytes;keys.FailSigning=true;await Assert.ThrowsAnyAsync<Exception>(()=>SourceRecord());keys.FailSigning=false;
        using var db=Db();Assert.Empty(db.IndicatorSourceContractEntries);
    }
    [Fact] public async Task SourceContractWrongPasswordAndInvalidCodeDoNotWrite()
    {
        var s=SourceContracts();var v=await s.ReadAsync(principal);await Assert.ThrowsAsync<DocumentWorkflowException>(()=>s.RecordAsync(principal,"I-01",null,v.Fingerprint,SourceContractKind.DEFINITION_RECORDED,SourceForm(),"wrong","QA"));
        await Assert.ThrowsAsync<DocumentWorkflowException>(()=>s.RecordAsync(principal,"I-08",null,v.Fingerprint,SourceContractKind.DEFINITION_RECORDED,SourceForm(),Password,"QA invalid code"));using var db=Db();Assert.Empty(db.IndicatorSourceContractEntries);
    }
    [Theory][InlineData(false)][InlineData(true)]
    public async Task SourceContractEditAndApprovalRequired(bool approval)
    {
        await Change(async db=>{var p=await db.RolePermissions.SingleAsync(p=>p.Section=="Quality");if(approval)p.CanApprove=false;else p.CanEdit=false;});
        Assert.False((await SourceContracts().ReadAsync(principal)).CanRecord);await Assert.ThrowsAsync<DocumentWorkflowException>(()=>SourceRecord());using var db=Db();Assert.Empty(db.IndicatorSourceContractEntries);
    }
    [Theory][InlineData(false)][InlineData(true)]
    public async Task SourceContractInactiveOrBlockedAccountDenied(bool blocked)
    {
        await Change(async db=>{var u=await db.Users.SingleAsync(u=>u.Id==actor);if(blocked){u.LockoutEnabled=true;u.LockoutEnd=DateTimeOffset.UtcNow.AddHours(1);}else u.IsActive=false;});
        await Assert.ThrowsAnyAsync<Exception>(()=>SourceContracts().ReadAsync(principal));await Assert.ThrowsAnyAsync<Exception>(()=>SourceRecord());
    }
    [Fact] public async Task SourceContractWithdrawnPdfKeepsEveryRevisionAndNoFalseReactivation()
    {
        await SourceRecord();await SourceRecord(f:SourceForm(true));await MakeAdmin();await SourceRecord(kind:SourceContractKind.DEFINITION_WITHDRAWN);
        var s=SourceContracts();var v=await s.ReadAsync(principal);var pdf=await s.ExportAsync(principal,"I-01",v.Fingerprint);
        Assert.Equal(4,pdf.Report.Sections.Count);Assert.Contains("Definición retirada",pdf.Report.Sections[^1].Title);Assert.Contains("sin nueva evidencia",pdf.Report.Sections[^1].Fields[^1].Value);Assert.False(v.Cards[0].DocumentaryCurrent);
    }
    [Theory][InlineData("Quality")][InlineData("Documents")]
    public async Task SourceContractBothReadPermissionsAndNoForgedAdminRequired(string section)
    {
        await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>SourceContracts().ReadAsync(new ClaimsPrincipal()));await Change(async db=>(await db.RolePermissions.SingleAsync(p=>p.Section==section)).CanRead=false);
        var forged=new ClaimsPrincipal(new ClaimsIdentity(principal.Claims.Append(new Claim(ClaimTypes.Role,"Administrador")),"QA"));await Assert.ThrowsAsync<DocumentWorkflowException>(()=>SourceContracts().ReadAsync(forged));
    }
    [Theory][InlineData(false)][InlineData(true)]
    public async Task SourceContractOrmHistoryCannotBeChangedOrDeleted(bool deleted)
    {
        await SourceRecord();using var db=Db();var e=await db.IndicatorSourceContractEntries.SingleAsync();if(deleted)db.Remove(e);else e.Reason="changed";await Assert.ThrowsAsync<InvalidOperationException>(()=>db.SaveChangesAsync());
    }
    [Theory][InlineData(0)][InlineData(1)][InlineData(2)][InlineData(3)]
    public async Task SourceContractSqlTamperingOrDeletionDetected(int issue)
    {
        await SourceRecord();using(var cmd=connection.CreateCommand()){cmd.CommandText=issue switch{0=>"UPDATE IndicatorSourceContractEntries SET FormJson='{}'",1=>"UPDATE IndicatorSourceContractEntries SET RequirementsJson='{}'",2=>"UPDATE IndicatorSourceContractEntries SET EvidenceJson='null'",_=>"DELETE FROM IndicatorSourceContractEntries"};cmd.ExecuteNonQuery();}
        await Assert.ThrowsAnyAsync<Exception>(()=>SourceContracts().ReadAsync(principal));
    }
    [Fact] public async Task SourceContractStaleTokenOrEvidenceMetadataBlocksSave()
    {
        var s=SourceContracts();var v=await s.ReadAsync(principal);await SourceRecord();await Assert.ThrowsAsync<DbUpdateConcurrencyException>(()=>s.RecordAsync(principal,"I-01",null,v.Fingerprint,SourceContractKind.DEFINITION_RECORDED,SourceForm(),Password,"QA stale"));
        v=await s.ReadAsync(principal);await Change(async db=>(await db.Documents.SingleAsync()).Title="Título cambiado QA");await Assert.ThrowsAsync<DbUpdateConcurrencyException>(()=>s.RecordAsync(principal,"I-01",v.Cards[0].Token,v.Fingerprint,SourceContractKind.DEFINITION_RECORDED,SourceForm(),Password,"QA stale metadata"));
    }
    [Theory][InlineData("Quality")][InlineData("Documents")]
    public async Task SourceContractPrintPermissionRevocationDuringRenderBlocksDelivery(string section)
    {
        var s=SourceContracts();var v=await s.ReadAsync(principal);renderer.Before=()=>Change(async db=>(await db.RolePermissions.SingleAsync(p=>p.Section==section)).CanPrint=false).GetAwaiter().GetResult();
        await Assert.ThrowsAnyAsync<Exception>(()=>s.ExportAsync(principal,"I-01",v.Fingerprint));using var db=Db();Assert.Empty(db.AuditLogs.Where(a=>a.Action=="EXPORT_INDICATOR_SOURCE_CONTRACT_PDF"));
    }
    [Theory][InlineData(false)][InlineData(true)]
    public async Task SourceContractHistoryOrEligibilityChangeDuringRenderBlocksDelivery(bool history)
    {
        await SourceRecord();var s=SourceContracts();var v=await s.ReadAsync(principal);renderer.Before=()=>{if(history)SourceRecord().GetAwaiter().GetResult();else Change(async db=>(await db.DocumentVersions.SingleAsync()).IsCurrent=false).GetAwaiter().GetResult();};
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(()=>s.ExportAsync(principal,"I-01",v.Fingerprint));
    }
    [Fact] public async Task SourceContractAuditFailureBlocksPdfWithoutExportLog()
    {
        var s=SourceContracts();var v=await s.ReadAsync(principal);keys.FailSigning=true;await Assert.ThrowsAnyAsync<Exception>(()=>s.ExportAsync(principal,"I-01",v.Fingerprint));keys.FailSigning=false;using var db=Db();Assert.Empty(db.AuditLogs.Where(a=>a.Action=="EXPORT_INDICATOR_SOURCE_CONTRACT_PDF"));
    }
    [Fact] public async Task SourceContractPdfAndHtmlHaveHistoryWithoutReadingClinicalNarratives()
    {
        await Change(async db=>(await db.Nonconformities.SingleAsync()).Title="PRIVATE-SOURCE-CLINICAL-NARRATIVE");var s=SourceContracts();var empty=await s.ReadAsync(principal);var preview=await s.ExportAsync(principal,"I-07",empty.Fingerprint);
        await SourceRecord("I-07",SourceForm(true));var v=await s.ReadAsync(principal);var pdf=await s.ExportAsync(principal,"I-07",v.Fingerprint);var text=string.Join("\n",pdf.Report.Sections.SelectMany(s=>s.Fields).Select(f=>f.Label+f.Value));
        foreach(var expected in new[]{"FUE-TEC-1.0","LOCAL","dos componentes","SIMULACRO","SHA-256","FIJADA"})Assert.Contains(expected,text);Assert.DoesNotContain("\\u00",text);
        foreach(var forbidden in new[]{Password,"PRIVATE-SOURCE-CLINICAL-NARRATIVE","TEXTO-HEREDADO-NO-ACREDITA"})Assert.DoesNotContain(forbidden,text);
        using(var db=Db())Assert.Contains(db.AuditLogs,a=>a.Action=="EXPORT_INDICATOR_SOURCE_CONTRACT_PDF"&&a.Reason!.Contains(Convert.ToHexString(SHA256.HashData(pdf.Bytes))));
        var dir=Environment.GetEnvironmentVariable("QMS_CONCORDANCE_QA_DIR");if(!string.IsNullOrWhiteSpace(dir)){Directory.CreateDirectory(dir);await File.WriteAllBytesAsync(Path.Combine(dir,"fuente-i07-expediente-qa.pdf"),pdf.Bytes);await File.WriteAllBytesAsync(Path.Combine(dir,"fuente-i07-sin-registros-qa.pdf"),preview.Bytes);}
        var services=new ServiceCollection();services.AddLogging();services.AddSingleton(s);services.AddSingleton<AuthenticationStateProvider>(new Authentication(principal));services.AddSingleton<IJSRuntime>(new Js());await using var provider=services.BuildServiceProvider();await using var html=new HtmlRenderer(provider,provider.GetRequiredService<ILoggerFactory>());
        var body=System.Net.WebUtility.HtmlDecode(await html.Dispatcher.InvokeAsync(async()=>(await html.RenderComponentAsync<QMSFlowDoc.Web.Components.Pages.IndicatorSourcesContent>()).ToHtmlString()));Assert.Contains("Fuentes externas",body);Assert.Contains("I-07",body);Assert.DoesNotContain("Incidencia:",body);Assert.DoesNotContain("PRIVATE-SOURCE-CLINICAL-NARRATIVE",body);
        Assert.Single(typeof(QMSFlowDoc.Web.Components.Pages.IndicatorSources).GetCustomAttributes(typeof(Microsoft.AspNetCore.Authorization.AuthorizeAttribute),true));
    }
}

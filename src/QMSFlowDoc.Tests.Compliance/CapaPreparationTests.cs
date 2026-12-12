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
    private CapaPreparationService Preparation()=>new(service,Coverage(),new Factory(options,keys),renderer);
    private Task<CapaPreparationView> PreparationView(bool archive=false)=>Preparation().ReadAsync(principal,PeriodFrom,PeriodTo,archive);
    private async Task TimelyPlan(){var f=Plan();f.OriginalFinalDue=new(2026,8,21);await Record(CapaPlanKind.REGISTER_PLAN,f);await Implement();await Record(CapaPlanKind.VERIFY_EFFECTIVENESS,Verification());}
    [Fact]public async Task PreparationNeverUsesLegacyCompletedAtVerifiedOrNCClosureAsActualClosure()
    {
        await Change(async db=>{var c=await db.CapaActions.SingleAsync();c.CompletedAt=new(2026,7,30);c.Status=CAPAStatus.VERIFIED;(await db.Nonconformities.SingleAsync()).Status=NCStatus.CLOSED;});var v=await PreparationView();var r=Assert.Single(v.Rows);Assert.Null(r.ImplementationDate);Assert.Null(r.VerificationDate);Assert.Null(r.VerificationDateWithinOriginal);Assert.False(r.FavourableCurrent);Assert.Equal(1,v.WithoutOriginal);Assert.Contains("CompletedAt es implantación",CapaPreparationService.Scope);using var db=Db();Assert.Empty(db.CapaPlanRecords);Assert.Empty(db.CapaCoverageRecords);Assert.Empty(db.QualityIndicators);Assert.Empty(db.AuditLogs);
    }
    [Fact]public async Task PreparationKeepsOriginalSeparateFromExtensionsAndDatesAreOnlyComponents()
    {
        await Register();await Record(CapaPlanKind.EXTEND_FINAL,Extension());await Implement();await Record(CapaPlanKind.VERIFY_EFFECTIVENESS,Verification());await Reconcile();var r=Assert.Single((await PreparationView()).Rows);Assert.Equal(new DateTime(2026,7,31),r.Followup.Card.State.OriginalFinal);Assert.Equal(new DateTime(2026,12,1),r.Followup.Card.State.CurrentFinal);Assert.True(r.ImplementationDateWithinOriginal);Assert.False(r.VerificationDateWithinOriginal);Assert.True(r.FavourableCurrent);Assert.Contains(r.Warnings,x=>x.Contains("prórroga"));Assert.Equal("Anteriores al periodo",r.Followup.Group);
    }
    [Fact]public async Task PreparationShowsDeclaredDatesAndLateRecordingWithoutHistoricalAssertion()
    {
        await TimelyPlan();await Reconcile();var v=await Preparation().ReadAsync(principal,new(2026,7,1),new(2026,9,30));var r=Assert.Single(v.Rows);Assert.True(r.VerificationDateWithinOriginal);Assert.True(r.ImplementationDateWithinOriginal);Assert.Equal(new DateTime(2026,8,21),r.VerificationDate);Assert.Equal(new DateTime(2026,10,30,12,0,0,DateTimeKind.Utc),r.VerificationRecordedUtc);Assert.Contains(r.Warnings,x=>x.Contains("Verificación registrada después"));Assert.Contains(v.Limitations,x=>x.Contains("fuente/definición de cierre"));Assert.Equal(1,v.InPeriod);using var db=Db();Assert.Empty(db.QualityIndicators);
    }
    [Theory][InlineData(CapaEffectivenessResult.NOT_EFFECTIVE)][InlineData(CapaEffectivenessResult.INCONCLUSIVE)]
    public async Task PreparationNeverEquatesVerificationDateWithinDeadlineWithFavourableEfficacy(CapaEffectivenessResult result)
    {
        var plan=Plan();plan.OriginalFinalDue=new(2026,9,30);await Record(CapaPlanKind.REGISTER_PLAN,plan);await Implement();await Record(CapaPlanKind.VERIFY_EFFECTIVENESS,Verification(result));await Reconcile();var r=Assert.Single((await PreparationView()).Rows);Assert.True(r.VerificationDateWithinOriginal);Assert.False(r.FavourableCurrent);Assert.Equal(result,r.Result);Assert.Contains(r.Warnings,x=>x.Contains("Sin resultado actual de eficacia favorable"));
    }
    [Fact]public async Task PreparationRequiresCurrentConciliationAndRecurrenceReviewForFavourableCurrentState()
    {
        await ReadyEffective();Assert.False(Assert.Single((await PreparationView()).Rows).FavourableCurrent);await Reconcile();Assert.True(Assert.Single((await PreparationView()).Rows).FavourableCurrent);await AddRecurrenceSource();await LinkRecurrence();var v=await PreparationView();var r=v.Rows.Single(r=>r.Followup.Card.CapaId==capa);Assert.False(r.FavourableCurrent);Assert.Equal(CapaEffectivenessResult.EFFECTIVE,r.Result);Assert.Equal(1,v.PendingRecurrenceReview);Assert.Contains(r.Warnings,x=>x.Contains("Recurrencias vinculadas"));
    }
    [Fact]public async Task PreparationLocalInventoryDeclarationNeverRemovesInstitutionalLimitations()
    {
        await Register();await MakeAdmin();await CoverageRecord(Conciliated(),true);var v=await PreparationView(true);Assert.True(v.LocalInventoryDeclarationMatches);Assert.NotNull(v.Coverage.Active);Assert.Contains(v.Limitations,x=>x.Contains("Pendiente validación institucional"));Assert.Contains(v.Limitations,x=>x.Contains("no ha terminado"));using var db=Db();Assert.Empty(db.QualityIndicators);
    }
    [Fact]public async Task PreparationChangedOrWithdrawnInventoryCannotReusePreviousDeclaration()
    {
        await Register();await MakeAdmin();await CoverageRecord(Conciliated(),true);await Change(async db=>(await db.Nonconformities.SingleAsync()).Title="Cambio posterior QA");var v=await PreparationView(true);Assert.False(v.LocalInventoryDeclarationMatches);Assert.Contains(v.Limitations,x=>x.Contains("inventario cambió"));await CoverageRecord(Withdrawal(),true,CapaCoverageKind.REVIEW_WITHDRAWN);v=await PreparationView(true);Assert.Null(v.Coverage.Active);Assert.False(v.LocalInventoryDeclarationMatches);Assert.Contains(v.Limitations,x=>x.Contains("Sin revisión activa"));
    }
    [Fact]public async Task PreparationGapAndDifferentPeriodAreNotInventoryConciliation()
    {
        await CoverageRecord();var v=await PreparationView();Assert.False(v.LocalInventoryDeclarationMatches);Assert.Contains(v.Limitations,x=>x.Contains("declara brechas"));v=await Preparation().ReadAsync(principal,new(2026,7,1),new(2026,9,30));Assert.Null(v.Coverage.Active);Assert.False(v.LocalInventoryDeclarationMatches);
    }
    [Fact]public async Task PreparationKeepsAllFourGroupsAndCountsAreExplicitlyLocal()
    {
        await Register();var source=await service.ReadAsync(principal);var c=Assert.Single(source.Rows);CapaPlanCard With(DateTime? due)=>c with{CapaId=Guid.NewGuid(),State=c.State with{OriginalFinal=due}};source=source with{Rows=new[]{With(new(2026,7,1)),With(new(2026,10,30)),With(null),With(new(2027,1,1))}};var cov=await CoverageView();var prototype=Assert.Single(cov.Current.Rows);cov=cov with{Current=cov.Current with{Rows=source.Rows.Select(r=>prototype with{CapaId=r.CapaId,OriginalDue=r.State.OriginalFinal}).ToArray()}};var v=CapaPreparationService.Build(source,cov,PeriodFrom,PeriodTo);Assert.Equal(4,v.Rows.Count);Assert.Equal(1,v.InPeriod);Assert.Equal(1,v.EarlierPending);Assert.Equal(1,v.WithoutOriginal);Assert.Equal(4,v.Rows.Select(r=>r.Followup.Group).Distinct().Count());
    }
    [Fact]public async Task PreparationArchivedAndCancelledCasesStayVisibleWithoutAutomaticExclusion()
    {
        await Register();await MakeAdmin();await Change(async db=>{var c=await db.CapaActions.SingleAsync();c.IsDeleted=true;c.Status=CAPAStatus.CANCELLED;});var v=await PreparationView(true);var r=Assert.Single(v.Rows);Assert.True(r.Followup.Card.Archived);Assert.Contains(r.Warnings,x=>x.Contains("archivado"));Assert.Contains(r.Warnings,x=>x.Contains("Cancelada"));Assert.False(r.FavourableCurrent);await Change(async db=>(await db.Roles.SingleAsync()).Name="Calidad QA");var partial=await PreparationView();Assert.Empty(partial.Rows);Assert.Contains(partial.Limitations,x=>x.Contains("Cero filas visibles"));Assert.Contains(partial.Limitations,x=>x.Contains("Archivo oculto"));await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>PreparationView(true));
    }
    [Theory][InlineData("Quality")][InlineData("Documents")]
    public async Task PreparationUsesCurrentReadPermissions(string section)
    {
        await Change(async db=>(await db.RolePermissions.SingleAsync(p=>p.Section==section)).CanRead=false);await Assert.ThrowsAnyAsync<Exception>(()=>PreparationView());
    }
    [Theory][InlineData(false)][InlineData(true)]
    public async Task PreparationAnonymousOrBlockedAccountsAreDenied(bool locked)
    {
        if(locked){await Change(async db=>{var u=await db.Users.SingleAsync();u.LockoutEnabled=true;u.LockoutEnd=DateTimeOffset.UtcNow.AddHours(1);});await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>PreparationView());}else await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>Preparation().ReadAsync(new ClaimsPrincipal(),PeriodFrom,PeriodTo));
    }
    [Theory][InlineData(0)][InlineData(1)]
    public async Task PreparationRejectsInvalidPeriods(int issue)
    {
        await Assert.ThrowsAsync<DocumentWorkflowException>(()=>Preparation().ReadAsync(principal,issue==0?DateTime.MinValue:PeriodTo,PeriodFrom));using var db=Db();Assert.Empty(db.AuditLogs);
    }
    [Fact]public async Task PreparationCannotCombineDifferentNativeAndInventorySnapshots()
    {
        var source=await service.ReadAsync(principal);var cov=await CoverageView();source=source with{Rows=source.Rows.Select(r=>r with{NCTitle="Otra fuente"}).ToArray()};Assert.Throws<DbUpdateConcurrencyException>(()=>CapaPreparationService.Build(source,cov,PeriodFrom,PeriodTo));
    }
    [Fact]public async Task PreparationPdfContainsAllComponentsAndHashesDeliveredBytes()
    {
        await TimelyPlan();await Reconcile();await MakeAdmin();await CoverageRecord(Conciliated(),true);var service=Preparation();var v=await service.ReadAsync(principal,PeriodFrom,PeriodTo,true);var p=await service.ExportAsync(principal,PeriodFrom,PeriodTo,true,CapaPreparationService.Fingerprint(v));var text=string.Join("\n",p.Report.Sections.SelectMany(s=>s.Fields).Select(f=>f.Label+"\n"+f.Value));Assert.Contains("CompletedAt es implantación",text);Assert.Contains("Verificación declarada 21/08/2026",text);Assert.Contains("registrada después del objetivo original",text);Assert.Contains("no resultado I-08",p.Report.Sections[0].Title);Assert.DoesNotContain(Password,text);Assert.DoesNotContain("%",text);using var db=Db();Assert.Contains(Convert.ToHexString(SHA256.HashData(p.Bytes)),Assert.Single(db.AuditLogs,a=>a.Action=="EXPORT_CAPA_PREPARATION_PDF").Reason);Assert.Empty(db.QualityIndicators);
        var dir=Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(),"..","..","..","..","..","scratch","capa-preparation-qa"));Directory.CreateDirectory(dir);await File.WriteAllBytesAsync(Path.Combine(dir,"capa-preparacion-simulacro.pdf"),p.Bytes);
    }
    [Theory][InlineData("Quality")][InlineData("Documents")]
    public async Task PreparationRevokedPrintPermissionDuringRenderPreventsDelivery(string section)
    {
        renderer.Before=()=>Change(async db=>(await db.RolePermissions.SingleAsync(p=>p.Section==section)).CanPrint=false).GetAwaiter().GetResult();await Assert.ThrowsAnyAsync<Exception>(()=>Preparation().ExportAsync(principal,PeriodFrom,PeriodTo));using var db=Db();Assert.DoesNotContain(db.AuditLogs,a=>a.Action=="EXPORT_CAPA_PREPARATION_PDF");
    }
    [Theory][InlineData(0)][InlineData(1)][InlineData(2)]
    public async Task PreparationSourceOrInventoryChangesDuringRenderPreventDelivery(int change)
    {
        renderer.Before=()=>{if(change==0)Change(async db=>(await db.Nonconformities.SingleAsync()).Title="Modificada al render").GetAwaiter().GetResult();else if(change==1)CoverageRecord().GetAwaiter().GetResult();else Register().GetAwaiter().GetResult();};await Assert.ThrowsAsync<DbUpdateConcurrencyException>(()=>Preparation().ExportAsync(principal,PeriodFrom,PeriodTo));using var db=Db();Assert.DoesNotContain(db.AuditLogs,a=>a.Action=="EXPORT_CAPA_PREPARATION_PDF");
    }
    [Fact]public async Task PreparationPdfRejectsStaleShownFingerprintBeforeRender()
    {
        var v=await PreparationView();await Register();await Assert.ThrowsAsync<DbUpdateConcurrencyException>(()=>Preparation().ExportAsync(principal,PeriodFrom,PeriodTo,false,CapaPreparationService.Fingerprint(v)));Assert.Equal(0,renderer.Calls);
    }
    [Fact]public async Task PreparationAuditSigningFailureRollsBackExport()
    {
        renderer.Before=()=>keys.FailSigning=true;await Assert.ThrowsAnyAsync<Exception>(()=>Preparation().ExportAsync(principal,PeriodFrom,PeriodTo));keys.FailSigning=false;using var db=Db();Assert.DoesNotContain(db.AuditLogs,a=>a.Action=="EXPORT_CAPA_PREPARATION_PDF");
    }
    [Fact]public async Task PreparationTamperedCoveragePreventsConsultationAndExport()
    {
        await CoverageRecord();using(var cmd=connection.CreateCommand()){cmd.CommandText="UPDATE CapaCoverageEntries SET Reason='Alteración SQL'";cmd.ExecuteNonQuery();}await Assert.ThrowsAsync<DocumentWorkflowException>(()=>PreparationView());await Assert.ThrowsAsync<DocumentWorkflowException>(()=>Preparation().ExportAsync(principal,PeriodFrom,PeriodTo));Assert.Equal(0,renderer.Calls);
    }
    [Theory][InlineData(21,59,false)][InlineData(22,0,true)]
    public async Task PreparationLateRecordingUsesMadridCivilDateNotUtcDate(int hour,int minute,bool expected)
    {
        await TimelyPlan();var source=await service.ReadAsync(principal);var inventory=await CoverageView();Assert.Single(source.Rows).State.Verification!.RecordedUtc=new DateTime(2026,8,21,hour,minute,0,DateTimeKind.Utc);var v=CapaPreparationService.Build(source,inventory,PeriodFrom,PeriodTo);Assert.Equal(expected,Assert.Single(v.Rows).Warnings.Any(x=>x.StartsWith("Verificación registrada después")));
    }
    [Fact]public async Task PreparationCurrentQuarterHtmlAndRouteAuthorizationArePresent()
    {
        var registrations=new ServiceCollection();registrations.AddLogging();registrations.AddSingleton(Preparation());registrations.AddSingleton<AuthenticationStateProvider>(new Authentication(principal));registrations.AddSingleton<IJSRuntime>(new Js());await using var provider=registrations.BuildServiceProvider();await using var html=new HtmlRenderer(provider,provider.GetRequiredService<ILoggerFactory>());var text=System.Net.WebUtility.HtmlDecode(await html.Dispatcher.InvokeAsync(async()=>(await html.RenderComponentAsync<QMSFlowDoc.Web.Components.Pages.CapaPreparationContent>()).ToHtmlString()));Assert.Contains("01/10/2026",text);Assert.Contains("31/12/2026",text);Assert.Contains("No calculado",text);Assert.Contains("Sin original contrastado",text);Assert.DoesNotContain("Incidencia:",text);Assert.Single(typeof(QMSFlowDoc.Web.Components.Pages.CapaPreparation).GetCustomAttributes(typeof(Microsoft.AspNetCore.Authorization.AuthorizeAttribute),true));
    }
}

using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Components;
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
    private CapaFollowupService Followup()=>new(service,new Factory(options,keys),renderer);
    private static DateTime PeriodFrom=>new(2026,10,1);
    private static DateTime PeriodTo=>new(2026,12,31);
    [Fact]public async Task FollowupKeepsEarlierOriginalAfterExtensionAndDoesNotUseLegacyDue()
    {
        await Register();await Record(CapaPlanKind.EXTEND_FINAL,Extension());var v=await Followup().ReadAsync(principal,PeriodFrom,PeriodTo);var r=Assert.Single(v.Rows);Assert.Equal("Anteriores al periodo",r.Group);Assert.True(r.OriginalOverdue);Assert.Equal(new DateTime(2026,7,31),r.Card.State.OriginalFinal);Assert.Equal(new DateTime(2026,12,1),r.Card.State.CurrentFinal);
    }
    [Fact]public async Task MissingOriginalAndLegacyVerifiedNeverBecomeAnOfficialCohortOrSatisfied()
    {
        await Change(async db=>(await db.CapaActions.SingleAsync()).Status=CAPAStatus.VERIFIED);var v=await Followup().ReadAsync(principal,PeriodFrom,PeriodTo);var r=Assert.Single(v.Rows);Assert.Equal("Sin original contrastado",r.Group);Assert.True(r.NeedsAttention);Assert.False(r.OriginalOverdue);using var db=Db();Assert.Empty(db.CapaPlanRecords);Assert.Empty(db.QualityIndicators);
    }
    [Fact]public async Task AllFourGroupsRemainVisibleAndCurrentDayIsNotHistoricallyBackcast()
    {
        await Register();var v=await service.ReadAsync(principal);var c=Assert.Single(v.Rows);CapaPlanCard With(DateTime? due)=>c with{CapaId=Guid.NewGuid(),State=c.State with{OriginalFinal=due}};
        var view=v with{Rows=new[]{With(new(2026,7,31)),With(new(2026,10,30)),With(null),With(new(2027,1,1))}};var report=CapaFollowupService.Build(view,PeriodFrom,PeriodTo);Assert.Equal(4,report.Rows.Select(r=>r.Group).Distinct().Count());Assert.False(report.Rows.Single(r=>r.Group=="Objetivo original en el periodo").OriginalOverdue);
        var historical=CapaFollowupService.Build(v,new(2026,7,1),new(2026,7,31));Assert.Equal(new DateTime(2026,10,30),historical.Source.LocalDay);Assert.True(Assert.Single(historical.Rows).OriginalOverdue);
    }
    [Fact]public async Task FavourableConciliationIsDocumentaryNotAutomaticNCClosureAndRecurrenceRestoresAttention()
    {
        await ReadyEffective();await Reconcile();var r=Assert.Single((await Followup().ReadAsync(principal,PeriodFrom,PeriodTo)).Rows);Assert.False(r.NeedsAttention);Assert.False(r.Card.ParentClosed);await AddRecurrenceSource();await LinkRecurrence();r=(await Followup().ReadAsync(principal,PeriodFrom,PeriodTo)).Rows.Single(r=>r.Card.CapaId==capa);Assert.True(r.NeedsAttention);Assert.True(r.OriginalOverdue);
    }
    [Theory][InlineData(0)][InlineData(1)]public async Task InvalidFollowupPeriodDoesNotMutateSources(int issue)
    {
        await Assert.ThrowsAsync<DocumentWorkflowException>(()=>Followup().ReadAsync(principal,issue==0?DateTime.MinValue:PeriodTo,PeriodFrom));using var db=Db();Assert.Empty(db.AuditLogs);Assert.Empty(db.CapaPlanRecords);
    }
    [Fact]public async Task CancelledClosedAndMissingPlanCasesAreNotSilentlyExcluded()
    {
        await Change(async db=>{(await db.CapaActions.SingleAsync()).Status=CAPAStatus.CANCELLED;(await db.Nonconformities.SingleAsync()).Status=NCStatus.CLOSED;});Assert.Single((await Followup().ReadAsync(principal,PeriodFrom,PeriodTo)).Rows);
    }
    [Fact]public async Task ArchiveVisibilityRequiresRealAdminAndNeverCreatesClinicalDecision()
    {
        await Register();await Change(async db=>(await db.CapaActions.SingleAsync()).IsDeleted=true);Assert.Empty((await Followup().ReadAsync(principal,PeriodFrom,PeriodTo)).Rows);await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>Followup().ReadAsync(principal,PeriodFrom,PeriodTo,true));await Change(async db=>(await db.Roles.SingleAsync()).Name="Administrador");Assert.True(Assert.Single((await Followup().ReadAsync(principal,PeriodFrom,PeriodTo,true)).Rows).Card.Archived);
    }
    [Theory][InlineData("Quality")][InlineData("Documents")]
    public async Task FollowupPrintRevocationDuringRenderPreventsDelivery(string section)
    {
        renderer.Before=()=>Change(async db=>(await db.RolePermissions.SingleAsync(r=>r.Section==section)).CanPrint=false).GetAwaiter().GetResult();await Assert.ThrowsAnyAsync<Exception>(()=>Followup().ExportAsync(principal,PeriodFrom,PeriodTo));using var db=Db();Assert.DoesNotContain(db.AuditLogs,a=>a.Action=="EXPORT_CAPA_FOLLOWUP_PDF");
    }
    [Fact]public async Task FollowupHashProtectsShownConsultationAndConcurrentSourceChange()
    {
        var f=Followup();var v=await f.ReadAsync(principal,PeriodFrom,PeriodTo);await Change(async db=>(await db.Nonconformities.SingleAsync()).Title="Título modificado");await Assert.ThrowsAsync<DbUpdateConcurrencyException>(()=>f.ExportAsync(principal,PeriodFrom,PeriodTo,false,CapaFollowupService.Fingerprint(v)));Assert.Equal(0,renderer.Calls);
        renderer.Before=()=>Change(async db=>(await db.CapaActions.SingleAsync()).DueDate=new(2027,1,1)).GetAwaiter().GetResult();await Assert.ThrowsAsync<DbUpdateConcurrencyException>(()=>f.ExportAsync(principal,PeriodFrom,PeriodTo));
    }
    [Fact]public async Task NewRecurrenceDuringFollowupRenderingPreventsStaleDelivery()
    {
        await ReadyEffective();await Reconcile();await AddRecurrenceSource();renderer.Before=()=>LinkRecurrence().GetAwaiter().GetResult();await Assert.ThrowsAsync<DbUpdateConcurrencyException>(()=>Followup().ExportAsync(principal,PeriodFrom,PeriodTo));
    }
    [Fact]public async Task FollowupPdfListsEarlierAndUnknownRowsAndAuditsExactBytes()
    {
        await Register();await AddRecurrenceSource();await LinkRecurrence();await Change(db=>{db.CapaActions.Add(new(){Id=Guid.NewGuid(),NCId=nc,Description="Sin original QA",Status=CAPAStatus.OPEN,DueDate=new(2026,10,1)});return Task.CompletedTask;});var p=await Followup().ExportAsync(principal,PeriodFrom,PeriodTo);var text=string.Join("\n",p.Report.Sections.SelectMany(s=>s.Fields).Select(f=>f.Label+"\n"+f.Value));Assert.Contains("Anteriores al periodo",text);Assert.Contains("Sin original contrastado",text);Assert.Contains("31/07/2026",text);Assert.Contains("Sin original QA",text);Assert.DoesNotContain(Password,text);
        using var db=Db();Assert.Contains(Convert.ToHexString(SHA256.HashData(p.Bytes)),Assert.Single(db.AuditLogs,a=>a.Action=="EXPORT_CAPA_FOLLOWUP_PDF").Reason);Assert.Equal(3,await db.CapaActions.CountAsync());Assert.Empty(db.QualityIndicators);
        var dir=Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(),"..","..","..","..","..","scratch","capa-recurrence-qa"));Directory.CreateDirectory(dir);await File.WriteAllBytesAsync(Path.Combine(dir,"capa-seguimiento-simulacro.pdf"),p.Bytes);
    }
    [Fact]public async Task FailedFollowupAuditPreventsDeliveryWithoutChangingBusiness()
    {
        var before=(await Card()).Primary;keys.FailSigning=true;await Assert.ThrowsAnyAsync<Exception>(()=>Followup().ExportAsync(principal,PeriodFrom,PeriodTo));keys.FailSigning=false;Assert.Equal(before,(await Card()).Primary);using var db=Db();Assert.DoesNotContain(db.AuditLogs,a=>a.Action=="EXPORT_CAPA_FOLLOWUP_PDF");
    }
    [Fact]public async Task FollowupRendersCurrentQuarterAndRouteRequiresAuthentication()
    {
        await Register();var registrations=new ServiceCollection();registrations.AddLogging();registrations.AddSingleton(Followup());registrations.AddSingleton<AuthenticationStateProvider>(new Authentication(principal));registrations.AddSingleton<IJSRuntime>(new Js());await using var provider=registrations.BuildServiceProvider();await using var html=new HtmlRenderer(provider,provider.GetRequiredService<ILoggerFactory>());
        var text=System.Net.WebUtility.HtmlDecode(await html.Dispatcher.InvokeAsync(async()=>(await html.RenderComponentAsync<QMSFlowDoc.Web.Components.Pages.CapaFollowupContent>()).ToHtmlString()));Assert.Contains("01/10/2026",text);Assert.Contains("31/12/2026",text);Assert.Contains("Anteriores al periodo",text);Assert.DoesNotContain("Incidencia:",text);Assert.Single(typeof(QMSFlowDoc.Web.Components.Pages.CapaFollowup).GetCustomAttributes(typeof(Microsoft.AspNetCore.Authorization.AuthorizeAttribute),true));
    }
}

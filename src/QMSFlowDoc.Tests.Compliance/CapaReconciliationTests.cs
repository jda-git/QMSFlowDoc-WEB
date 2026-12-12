using Microsoft.EntityFrameworkCore;
using QMSFlowDoc.Domain.Entities;
using QMSFlowDoc.Infrastructure.Services.Quality;
using QMSFlowDoc.Web.Services;
using SharedCapa=QMSFlowDoc.Shared.Models;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;

namespace QMSFlowDoc.Tests.Compliance;

public sealed partial class CapaPlanTests
{
    private async Task Reconcile()
    {
        var f=Extension();f.NewDue=null;f.PrimaryReviewed=true;f.PrimarySourceHash=(await Card()).PrimaryHash;await Record(CapaPlanKind.RECONCILE_PRIMARY,f);
    }
    private Task ReadyNC()=>Change(async db=>{var n=await db.Nonconformities.SingleAsync();n.RootCauseAnalysis="Causa raíz QA";n.Containment="Contención QA";});
    private async Task CloseNC(string? password=Password)
    {
        await using var db=Db();await new QualityService(db,users,keys).UpdateNCStatusAsync(nc,SharedCapa.NCStatus.CLOSED,actor,"QA",password);
    }
    private async Task ReadyEffective(){await Register();await Implement();await Record(CapaPlanKind.VERIFY_EFFECTIVENESS,Verification());}

    [Fact]public async Task ReconciliationTransfersOnlyControlledFieldsAndNeverClosesNC()
    {
        await ReadyEffective();await Change(async db=>(await db.CapaActions.SingleAsync()).OwnerUserId=actor);var before=await Card();Assert.False(before.PrimaryCurrent);await Reconcile();var c=await Card();
        Assert.True(c.PrimaryCurrent);Assert.Equal(CAPAStatus.VERIFIED,c.SourceStatus);Assert.Equal(new DateTime(2026,7,20),c.SourceCompleted);Assert.Equal(executor,c.Primary.ClosedByUserId);Assert.Equal(actor,c.Primary.OwnerUserId);Assert.Equal(new DateTime(2026,9,1),c.SourceDue);Assert.Equal(new DateTime(2026,7,31),c.State.OriginalFinal);
        using var db=Db();Assert.Equal(NCStatus.ACTION,(await db.Nonconformities.SingleAsync()).Status);Assert.Contains(db.AuditLogs,a=>a.Action=="RECONCILE_CONTROLLED_CAPA"&&a.EntityId==capa);Assert.Equal(4,c.History.Count);Assert.Equal(3,c.State.Active.Count);
        var text=CapaPlanService.Describe(c.History.Last());Assert.Contains("ANTES",text);Assert.Contains("DESPUÉS",text);Assert.Contains("TEXTO-HEREDADO-NO-ACREDITA",text);
    }
    [Theory][InlineData(CapaEffectivenessResult.NOT_EFFECTIVE)][InlineData(CapaEffectivenessResult.INCONCLUSIVE)]
    public async Task NonEffectiveDecisionCannotTransferVerified(CapaEffectivenessResult result)
    {
        await Register();await Implement();await Record(CapaPlanKind.VERIFY_EFFECTIVENESS,Verification(result));await Reconcile();var c=await Card();Assert.Equal(CAPAStatus.DONE,c.SourceStatus);Assert.True(c.PrimaryCurrent);await ReadyNC();await Assert.ThrowsAsync<InvalidOperationException>(()=>CloseNC());
    }
    [Fact]public async Task ExplicitPlanOnlyReconciliationRemovesUnsubstantiatedLegacyVerified()
    {
        await Change(async db=>{var c=await db.CapaActions.SingleAsync();c.Status=CAPAStatus.VERIFIED;c.CompletedAt=new(2026,8,1);c.ClosedByUserId=actor;});await Register();Assert.Equal(CAPAStatus.VERIFIED,(await Card()).SourceStatus);await Reconcile();var c=await Card();Assert.Equal(CAPAStatus.OPEN,c.SourceStatus);Assert.Null(c.SourceCompleted);Assert.Null(c.Primary.ClosedByUserId);Assert.True(c.PrimaryCurrent);
    }
    [Fact]public async Task ImplementationCanBeConciliatedWhileEfficacyRemainsPending()
    {
        await Register();await Implement();await Reconcile();Assert.Equal(CAPAStatus.DONE,(await Card()).SourceStatus);Assert.True((await Card()).PrimaryCurrent);await Record(CapaPlanKind.VERIFY_EFFECTIVENESS,Verification());Assert.False((await Card()).PrimaryCurrent);Assert.Equal(CAPAStatus.DONE,(await Card()).SourceStatus);await Reconcile();Assert.Equal(CAPAStatus.VERIFIED,(await Card()).SourceStatus);
    }
    [Fact]public async Task DuplicateReconciliationDoesNotCreateReceipt()
    {
        await ReadyEffective();await Reconcile();await Assert.ThrowsAnyAsync<Exception>(Reconcile);Assert.Equal(4,(await Card()).History.Count);
    }
    [Theory][InlineData(0)][InlineData(1)][InlineData(2)]
    public async Task ExplicitConsentCurrentHashAndEvidenceRequiredForReconciliation(int missing)
    {
        await ReadyEffective();var f=Extension();f.NewDue=null;f.PrimaryReviewed=missing!=0;f.PrimarySourceHash=missing==1?"stale":(await Card()).PrimaryHash;if(missing==2)f.EvidenceVersionId=null;
        await Assert.ThrowsAnyAsync<Exception>(()=>Record(CapaPlanKind.RECONCILE_PRIMARY,f));Assert.Equal(CAPAStatus.OPEN,(await Card()).SourceStatus);Assert.Equal(3,(await Card()).History.Count);
    }
    [Fact]public async Task PrimaryHashDetectsChangedLegacyFieldsNotJustPlanToken()
    {
        await ReadyEffective();var old=await Card();await Change(async db=>(await db.CapaActions.SingleAsync()).DueDate=new(2026,12,1));var f=Extension();f.NewDue=null;f.PrimaryReviewed=true;f.PrimarySourceHash=old.PrimaryHash;
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(()=>Record(CapaPlanKind.RECONCILE_PRIMARY,f));Assert.Equal(CAPAStatus.OPEN,(await Card()).SourceStatus);
    }
    [Fact]public async Task AuditFailureRollsBackReceiptAndPrimaryUpdateTogether()
    {
        await ReadyEffective();var before=(await Card()).Primary;keys.FailSigning=true;await Assert.ThrowsAnyAsync<Exception>(Reconcile);keys.FailSigning=false;var c=await Card();Assert.Equal(before,c.Primary);Assert.Equal(3,c.History.Count);Assert.False(c.PrimaryCurrent);
    }
    [Theory][InlineData(0)][InlineData(1)][InlineData(2)]
    public async Task LegacyStatusCompleteAndVerifyAreBlockedForControlledActions(int operation)
    {
        await Register();await using var db=Db();var quality=new QualityService(db,users,keys);
        await Assert.ThrowsAsync<InvalidOperationException>(async()=>{if(operation==0)await quality.UpdateCAPAStatusAsync(capa,SharedCapa.CAPAStatus.VERIFIED,actor,"QA");if(operation==1)await quality.CompleteCAPAAsync(capa,"fake",actor,"QA");if(operation==2)await quality.VerifyCAPAAsync(capa,"fake",actor,"QA");});Assert.Equal(CAPAStatus.OPEN,(await Card()).SourceStatus);
    }
    [Fact]public async Task MissingProviderOrDeletedHistoryCannotBypassPrimaryGuard()
    {
        await Register();await using(var db=Db())await Assert.ThrowsAsync<InvalidOperationException>(()=>new QualityService(db,users).UpdateCAPAStatusAsync(capa,SharedCapa.CAPAStatus.VERIFIED,actor,"QA"));
        using(var cmd=connection.CreateCommand()){cmd.CommandText="DELETE FROM CapaPlanEntries;DELETE FROM CapaPlanRecords";cmd.ExecuteNonQuery();}
        await using(var db=Db())await Assert.ThrowsAnyAsync<Exception>(()=>new QualityService(db,users,keys).CompleteCAPAAsync(capa,"bypass",actor,"QA"));
    }
    [Fact]public async Task UncontrolledLegacyActionStillWorksAndDetailIdentifiesControl()
    {
        await using(var db=Db()){var quality=new QualityService(db,users,keys);Assert.False((await quality.GetNCByIdAsync(nc))!.Actions.Single().HasControlledPlan);Assert.True(await quality.CompleteCAPAAsync(capa,"Legacy QA",actor,"QA"));}
        await Register();await using(var db=Db())Assert.True((await new QualityService(db,users,keys).GetNCByIdAsync(nc))!.Actions.Single().HasControlledPlan);
    }
    [Fact]public async Task ClosureRequiresCurrentFavourableReconciliationAndPassword()
    {
        await ReadyEffective();await ReadyNC();await Assert.ThrowsAnyAsync<Exception>(()=>CloseNC());await Reconcile();await Assert.ThrowsAnyAsync<Exception>(()=>CloseNC("wrong"));await CloseNC();using var db=Db();var n=await db.Nonconformities.SingleAsync();Assert.Equal(NCStatus.CLOSED,n.Status);Assert.NotNull(n.ClosedAt);Assert.Equal(actor,n.ClosedByUserId);
    }
    [Fact]public async Task MerePrimaryVerifiedCannotHideUnreconciledControl()
    {
        await ReadyEffective();await ReadyNC();await Change(async db=>(await db.CapaActions.SingleAsync()).Status=CAPAStatus.VERIFIED);await Assert.ThrowsAsync<InvalidOperationException>(()=>CloseNC());
    }
    [Fact]public async Task LaterUnfavourableDecisionInvalidatesConciliationUntilExplicitDowngrade()
    {
        await ReadyEffective();await Reconcile();await ReadyNC();var f=Verification(CapaEffectivenessResult.NOT_EFFECTIVE);f.VerificationDate=new(2026,8,22);f.RecurrenceObservation=CapaRecurrenceObservation.OBSERVED;await Record(CapaPlanKind.VERIFY_EFFECTIVENESS,f);
        Assert.False((await Card()).PrimaryCurrent);Assert.Equal(CAPAStatus.VERIFIED,(await Card()).SourceStatus);await Assert.ThrowsAsync<InvalidOperationException>(()=>CloseNC());await Reconcile();Assert.Equal(CAPAStatus.DONE,(await Card()).SourceStatus);await Assert.ThrowsAsync<InvalidOperationException>(()=>CloseNC());
    }
    [Fact]public async Task WithdrawalDoesNotUndoReceiptOrPrimaryButBlocksClosure()
    {
        await ReadyEffective();await Reconcile();await Change(async db=>(await db.Roles.SingleAsync()).Name="Administrador");var f=Extension();f.NewDue=null;await Record(CapaPlanKind.WITHDRAW_LAST,f);var c=await Card();Assert.Null(c.State.Verification);Assert.Equal(CAPAStatus.VERIFIED,c.SourceStatus);Assert.False(c.PrimaryCurrent);Assert.Contains(c.History,e=>e.Kind==CapaPlanKind.RECONCILE_PRIMARY);await ReadyNC();await Assert.ThrowsAsync<InvalidOperationException>(()=>CloseNC());await Reconcile();Assert.Equal(CAPAStatus.DONE,(await Card()).SourceStatus);
    }
    [Theory][InlineData(0)][InlineData(1)][InlineData(2)]
    public async Task ClosedNCPreventsPostClosureDecisionsWithdrawalAndReconciliation(int operation)
    {
        await ReadyEffective();await Reconcile();await ReadyNC();await CloseNC();await Change(async db=>(await db.Roles.SingleAsync()).Name="Administrador");
        await Assert.ThrowsAnyAsync<Exception>(async()=>{if(operation==0)await Record(CapaPlanKind.VERIFY_EFFECTIVENESS,Verification(CapaEffectivenessResult.NOT_EFFECTIVE));if(operation==1){var f=Extension();f.NewDue=null;await Record(CapaPlanKind.WITHDRAW_LAST,f);}if(operation==2)await Reconcile();});Assert.Equal(4,(await Card()).History.Count);
    }
    [Fact]public async Task ArchivedControlledActionCannotBeHiddenToCloseNC()
    {
        await ReadyEffective();await Reconcile();await ReadyNC();await Change(async db=>{(await db.CapaActions.SingleAsync()).IsDeleted=true;db.CapaActions.Add(new(){Id=Guid.NewGuid(),NCId=nc,Description="Otra acción legacy",Status=CAPAStatus.VERIFIED});});await Assert.ThrowsAsync<InvalidOperationException>(()=>CloseNC());
    }
    [Fact]public async Task ReassignedControlledActionStillBlocksOriginalNCClosure()
    {
        await ReadyEffective();await Reconcile();await ReadyNC();await Change(async db=>{var other=Guid.NewGuid();db.Nonconformities.Add(new(){Id=other,Title="Otra NC"});(await db.CapaActions.SingleAsync()).NCId=other;db.CapaActions.Add(new(){Id=Guid.NewGuid(),NCId=nc,Description="Otra acción legacy",Status=CAPAStatus.VERIFIED});});await Assert.ThrowsAsync<InvalidOperationException>(()=>CloseNC());
    }
    [Fact]public async Task ControlledCloserRequiresCurrentPermissionsAndActiveAccount()
    {
        await ReadyEffective();await Reconcile();await ReadyNC();await Change(async db=>(await db.RolePermissions.SingleAsync(x=>x.Section=="Quality")).CanApprove=false);await Assert.ThrowsAnyAsync<Exception>(()=>CloseNC());await Change(async db=>{(await db.RolePermissions.SingleAsync(x=>x.Section=="Quality")).CanApprove=true;(await db.Users.SingleAsync(x=>x.Id==actor)).IsActive=false;});await Assert.ThrowsAnyAsync<Exception>(()=>CloseNC());
    }
    [Fact]public async Task TamperedPrimaryPreventsClosureAndRequiresFreshReconciliation()
    {
        await ReadyEffective();await Reconcile();await ReadyNC();await Change(async db=>(await db.CapaActions.SingleAsync()).EffectivenessCheck="Texto cambiado" );Assert.False((await Card()).PrimaryCurrent);await Assert.ThrowsAsync<InvalidOperationException>(()=>CloseNC());await Reconcile();await CloseNC();
    }
    [Fact]public async Task CancelledSourceReactivationNeedsRealAdminAndClosedParentNeverAutoReopens()
    {
        await Register();await Change(async db=>(await db.CapaActions.SingleAsync()).Status=CAPAStatus.CANCELLED);await Assert.ThrowsAsync<UnauthorizedAccessException>(Reconcile);await Change(async db=>(await db.Roles.SingleAsync()).Name="Administrador");await Reconcile();Assert.Equal(CAPAStatus.OPEN,(await Card()).SourceStatus);
        await Change(async db=>(await db.Nonconformities.SingleAsync()).Status=NCStatus.CLOSED);await Assert.ThrowsAnyAsync<Exception>(Implement);
    }
    [Fact]public async Task PrimaryChangeDuringRenderingPreventsDeliveryOfStaleCurrentClaim()
    {
        await ReadyEffective();await Reconcile();renderer.Before=()=>Change(async db=>(await db.CapaActions.SingleAsync()).DueDate=new(2027,1,1)).GetAwaiter().GetResult();await Assert.ThrowsAsync<DbUpdateConcurrencyException>(()=>service.ExportAsync(principal,capa));using var db=Db();Assert.DoesNotContain(db.AuditLogs,a=>a.Action=="EXPORT_CAPA_PLAN_PDF");
    }
    [Fact]public async Task ReconciliationPdfContainsBeforeAfterAndKeepsActualDecisionHistory()
    {
        await ReadyEffective();await Reconcile();var result=await service.ExportAsync(principal,capa);var text=string.Join("\n",result.Report.Sections.SelectMany(s=>s.Fields).Select(f=>f.Label+"\n"+f.Value));Assert.Contains("Ficha ANTES",text);Assert.Contains("Ficha DESPUÉS",text);Assert.Contains("Conciliación actual autenticada y coincidente: Sí",text);Assert.Contains("31/07/2026",text);Assert.Contains("01/09/2026",text);Assert.DoesNotContain(Password,text);
        var dir=Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(),"..","..","..","..","..","scratch","capa-reconciliation-qa"));Directory.CreateDirectory(dir);await File.WriteAllBytesAsync(Path.Combine(dir,"capa-conciliacion-simulacro.pdf"),result.Bytes);
    }
    [Fact]public async Task FailedClosureAuditCannotPersistClosedNCAndRepeatedClosureCannotReDate()
    {
        await ReadyEffective();await Reconcile();await ReadyNC();keys.FailSigning=true;await Assert.ThrowsAnyAsync<Exception>(()=>CloseNC());keys.FailSigning=false;using(var db=Db()){var n=await db.Nonconformities.SingleAsync();Assert.Equal(NCStatus.ACTION,n.Status);Assert.Null(n.ClosedAt);}
        await CloseNC();DateTime? original;using(var db=Db())original=(await db.Nonconformities.SingleAsync()).ClosedAt;await Assert.ThrowsAsync<InvalidOperationException>(()=>CloseNC());using(var db=Db())Assert.Equal(original,(await db.Nonconformities.SingleAsync()).ClosedAt);
    }
    [Fact]public async Task FailedCloseLeavesNoTrackedMutationForLaterCircuitSave()
    {
        await ReadyEffective();await Reconcile();await ReadyNC();await using var db=Db();var quality=new QualityService(db,users,keys);keys.FailSigning=true;
        await Assert.ThrowsAnyAsync<Exception>(()=>quality.UpdateNCStatusAsync(nc,SharedCapa.NCStatus.CLOSED,actor,"QA",Password));keys.FailSigning=false;Assert.Empty(db.ChangeTracker.Entries());
        await db.SaveChangesAsync();Assert.Equal(NCStatus.ACTION,(await db.Nonconformities.AsNoTracking().SingleAsync()).Status);Assert.DoesNotContain(db.AuditLogs,a=>a.EntityId==nc&&a.Details!.Contains("estado cambiado a CLOSED"));
    }
    [Fact]public async Task ReconciledDetailRendersCurrentStatusAndBeforeAfterWithoutIncident()
    {
        await ReadyEffective();await Reconcile();var registrations=new ServiceCollection();registrations.AddLogging();registrations.AddSingleton(service);registrations.AddSingleton<AuthenticationStateProvider>(new Authentication(principal));registrations.AddSingleton<IJSRuntime>(new Js());
        await using var provider=registrations.BuildServiceProvider();await using var html=new HtmlRenderer(provider,provider.GetRequiredService<ILoggerFactory>());
        var text=System.Net.WebUtility.HtmlDecode(await html.Dispatcher.InvokeAsync(async()=>(await html.RenderComponentAsync<QMSFlowDoc.Web.Components.Pages.CapaPlansContent>(ParameterView.FromDictionary(new Dictionary<string,object?>{{"InitialAction",capa}}))).ToHtmlString()));
        Assert.Contains("Ficha principal conciliada con la decisión actual",text);Assert.Contains("Ficha ANTES",text);Assert.Contains("Ficha DESPUÉS",text);Assert.DoesNotContain("Incidencia:",text);
    }
}

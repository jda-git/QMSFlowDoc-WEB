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

public sealed class ServiceCalendarMathTests
{
    private static ServiceCalendarForm Plan(params ServiceWeeklyWindow[] windows)=>new(){ValidFrom=new(2026,1,1),ValidTo=new(2026,12,31),Windows=windows.ToList()};
    private static ServiceWeeklyWindow W(DayOfWeek day,int start,int end,bool next=false)=>new(){Day=day,StartMinute=start,EndMinute=end,EndsNextDay=next};
    [Theory][InlineData(1,5,7)][InlineData(6,1,6)]public void UsesMadridUtcOffsetNotServerTimezone(int month,int day,int expectedUtcHour)
    {
        var d=new DateTime(2026,month,day);var p=ServiceCalendarMath.Project(Plan(W(DayOfWeek.Monday,480,960)),d,d);var r=Assert.Single(p.Windows);Assert.Equal(expectedUtcHour,r.StartUtc.Hour);Assert.Equal(480,p.PlannedMinutes);
    }
    [Theory][InlineData(3,29,1380)][InlineData(10,25,1500)]public void WholeDayAcrossDstHasActualUtcDuration(int month,int day,int minutes)
    {
        var d=new DateTime(2026,month,day);var p=ServiceCalendarMath.Project(Plan(W(DayOfWeek.Sunday,0,0,true)),d,d);Assert.Equal(minutes,p.PlannedMinutes);Assert.Empty(p.Issues);
    }
    [Theory][InlineData(3,29)][InlineData(10,25)]public void NonexistentOrAmbiguousEndpointDoesNotGuessAFullTotal(int month,int day)
    {
        var d=new DateTime(2026,month,day);var p=ServiceCalendarMath.Project(Plan(W(DayOfWeek.Sunday,0,60),W(DayOfWeek.Sunday,150,210)),d,d);Assert.Null(p.PlannedMinutes);Assert.Single(p.Windows);Assert.NotEmpty(p.Issues);
    }
    [Fact]public void ExcludedAmbiguousDayHasNoPlannedWindowOrFalseDstError()
    {
        var d=new DateTime(2026,10,25);var f=Plan(W(DayOfWeek.Sunday,150,210));f.ExcludedDates.Add(d);f.ExceptionsRationale="Cierre declarado QA";var p=ServiceCalendarMath.Project(f,d,d);Assert.Equal(0,p.PlannedMinutes);Assert.Empty(p.Issues);
    }
    [Fact]public void OvernightWindowIsClippedToQueryAndCivilExclusion()
    {
        var f=Plan(W(DayOfWeek.Friday,1320,120,true));var fri=new DateTime(2026,10,30);var sat=fri.AddDays(1);Assert.Equal(120,ServiceCalendarMath.Project(f,sat,sat).PlannedMinutes);Assert.Equal(120,ServiceCalendarMath.Project(f,fri,fri).PlannedMinutes);Assert.Equal(240,ServiceCalendarMath.Project(f,fri,sat).PlannedMinutes);f.ExcludedDates.Add(sat);f.ExceptionsRationale="Festivo declarado";Assert.Equal(120,ServiceCalendarMath.Project(f,fri,sat).PlannedMinutes);
    }
    [Fact]public void ValidityClipsOvernightFragmentsAndNoTimeOutsideValidity()
    {
        var f=Plan(W(DayOfWeek.Friday,1320,120,true));f.ValidFrom=new(2026,10,31);Assert.Equal(120,ServiceCalendarMath.Project(f,new(2026,10,30),new(2026,10,31)).PlannedMinutes);Assert.Equal(0,ServiceCalendarMath.Project(f,new(2026,1,1),new(2026,1,7)).PlannedMinutes);
    }
    [Fact]public void TouchingWindowsDoNotDoubleCount()
    {
        var f=Plan(W(DayOfWeek.Monday,480,720),W(DayOfWeek.Monday,720,960));var p=ServiceCalendarMath.Project(f,new(2026,6,1),new(2026,6,1));Assert.Equal(480,p.PlannedMinutes);Assert.Equal(2,p.Windows.Count);
    }
    [Theory][InlineData(DayOfWeek.Saturday,DayOfWeek.Sunday)][InlineData(DayOfWeek.Sunday,DayOfWeek.Monday)]public void OverlapAcrossWeekBoundaryIsRejected(DayOfWeek first,DayOfWeek second)
    {
        var f=Plan(W(first,1380,120,true),W(second,60,180));Assert.Throws<DocumentWorkflowException>(()=>ServiceCalendarMath.Validate(f));
    }
    [Theory][InlineData(0)][InlineData(1)][InlineData(2)][InlineData(3)][InlineData(4)][InlineData(5)][InlineData(6)]public void InvalidWindowsAndExceptionsAreRejected(int issue)
    {
        var f=Plan(W(DayOfWeek.Monday,480,960));switch(issue){case 0:f.Windows[0].Day=(DayOfWeek)9;break;case 1:f.Windows[0].StartMinute=-1;break;case 2:f.Windows[0].EndMinute=1440;break;case 3:f.Windows[0].EndMinute=480;break;case 4:f.Windows.Add(W(DayOfWeek.Monday,600,720));break;case 5:f.ExcludedDates.AddRange(new[]{new DateTime(2026,1,1),new DateTime(2026,1,1)});break;case 6:f.ExcludedDates.Add(new(2027,1,1));break;}Assert.Throws<DocumentWorkflowException>(()=>ServiceCalendarMath.Validate(f));
    }
    [Fact]public void SevenWholeDaysAcrossFallBackAre169RealHours()
    {
        var f=Plan(Enum.GetValues<DayOfWeek>().Select(d=>W(d,0,0,true)).ToArray());Assert.Equal(169*60,ServiceCalendarMath.Project(f,new(2026,10,19),new(2026,10,25)).PlannedMinutes);
    }
    [Theory][InlineData(0)][InlineData(1)][InlineData(2)]public void InvalidOrExcessiveQueryPeriodIsRejected(int issue)
    {
        Assert.Throws<DocumentWorkflowException>(()=>ServiceCalendarMath.Project(Plan(W(DayOfWeek.Monday,480,960)),issue==0?DateTime.MinValue:new(2026,1,1),issue==1?new(2025,12,31):issue==2?new(2027,1,2):new(2026,1,1)));
    }
}

public sealed partial class CriticalActivityTests
{
    private async Task<ServiceCalendarService> Calendars()
    {
        await Change(async db=>{if(!await db.RolePermissions.AnyAsync(p=>p.RoleId==role&&p.Section=="Quality"))db.RolePermissions.Add(new(){RoleId=role,Section="Quality",CanRead=true,CanEdit=true,CanApprove=true,CanPrint=true});});return new(new Factory(options,keys),users,storage,new Clock(),keys,renderer);
    }
    private ServiceCalendarForm Calendar()=>new(){Code="SERV-CIT-QA-001",Name="Citometría urgente QA",ScopeAndCriticality="Prestación crítica definida por Cartera; no confundir equipo y prestación",MasterReference="ANX-CIT-008 QA v1 y horario QA v1 (SIMULACRO)",ResponsibleAndFollowUp="Responsable técnico QA; cotejo mensual de calendario y excepciones",ValidFrom=new(2026,1,1),ValidTo=new(2026,12,31),ReviewDue=new(2027,1,1),EvidenceVersionId=version,Windows=new(){new(){Day=DayOfWeek.Monday,StartMinute=480,EndMinute=960}}};
    private async Task CalendarRecord(ServiceCalendarForm? form=null)
    {
        var s=await Calendars();var v=await s.ReadAsync(principal);var r=v.Services.SingleOrDefault();await s.RecordAsync(principal,v.From,v.To,r?.Id,r?.Token??Guid.Empty,ServiceCalendarService.Fingerprint(v),ServiceCalendarKind.CALENDAR_RECORDED,form??Calendar(),Password,"Calendario declarado QA");
    }
    private async Task CalendarRetire()
    {
        var s=await Calendars();var v=await s.ReadAsync(principal);var r=Assert.Single(v.Services);await s.RecordAsync(principal,v.From,v.To,r.Id,r.Token,ServiceCalendarService.Fingerprint(v),ServiceCalendarKind.RETIRED,new(){EvidenceVersionId=version,ResponsibleAndFollowUp="Retirada documentada QA; conservar historial"},Password,"Retirada por cambio de cartera QA");
    }
    [Fact]public async Task CalendarRegistrationDoesNotCreateAvailabilityOrModifyClinicalSources()
    {
        await CalendarRecord();var v=await(await Calendars()).ReadAsync(principal);var r=Assert.Single(v.Services);Assert.True(r.SourceCurrent);Assert.Equal(1920,r.Projection!.PlannedMinutes);Assert.Equal(4,r.Projection.Windows.Count);using var db=Db();Assert.Single(db.ServiceCalendarRecords);Assert.Single(db.ServiceCalendarEntries);Assert.Empty(db.ContingencyIncidents);Assert.Empty(db.QualityIndicators);Assert.Equal(2,await db.StaffAuthorizations.CountAsync());Assert.Empty(db.PortfolioRecords);
    }
    [Fact]public async Task CalendarMonthDefaultAndNoRowsNeverBecomeCompleteAvailability()
    {
        var v=await(await Calendars()).ReadAsync(principal);Assert.Equal(new DateTime(2026,10,1),v.From);Assert.Equal(new DateTime(2026,10,31),v.To);Assert.Empty(v.Services);Assert.Contains("No es disponibilidad real",ServiceCalendarService.Scope);
    }
    [Fact]public async Task CalendarFutureDefinitionIsOnlyPlanningAndExceptionIsNotAutomaticHoliday()
    {
        var f=Calendar();f.ValidFrom=new(2026,11,1);f.ReviewDue=new(2027,1,1);f.ExcludedDates.Add(new(2026,11,2));f.ExceptionsRationale="Festivo declarado por fuente QA";await CalendarRecord(f);var v=await(await Calendars()).ReadAsync(principal,new(2026,11,1),new(2026,11,7));var r=Assert.Single(v.Services);Assert.Equal(0,r.Projection!.PlannedMinutes);Assert.Contains(r.Notices,x=>x.Contains("futuro"));Assert.Contains(r.Notices,x=>x.Contains("Cero tiempo"));
    }
    [Theory][InlineData(0)][InlineData(1)][InlineData(2)][InlineData(3)][InlineData(4)][InlineData(5)]public async Task CalendarInvalidDefinitionsCreateNoPartialRecord(int issue)
    {
        var f=Calendar();switch(issue){case 0:f.Code="bad code";break;case 1:f.Name="";break;case 2:f.MasterReference="";break;case 3:f.ReviewDue=null;break;case 4:f.EvidenceVersionId=null;break;case 5:f.Windows.Clear();break;}await Assert.ThrowsAsync<DocumentWorkflowException>(()=>CalendarRecord(f));using var db=Db();Assert.Empty(db.ServiceCalendarRecords);Assert.Empty(db.ServiceCalendarEntries);
    }
    [Fact]public async Task CalendarRevisionPreservesOriginalAndCodeIsImmutable()
    {
        await CalendarRecord();var first=Assert.Single((await(await Calendars()).ReadAsync(principal)).Services).History[0].FormJson;var f=Calendar();f.Windows[0].EndMinute=900;await CalendarRecord(f);var r=Assert.Single((await(await Calendars()).ReadAsync(principal)).Services);Assert.Equal(first,r.History[0].FormJson);Assert.Equal(2,r.History.Count);Assert.Equal(1680,r.Projection!.PlannedMinutes);f.Code="OTHER-SERVICE";await Assert.ThrowsAsync<DocumentWorkflowException>(()=>CalendarRecord(f));
    }
    [Fact]public async Task CalendarRetirementAndReactivationRequireAdminWithoutRevivingOldVersion()
    {
        await CalendarRecord();await CalendarRecord();await Assert.ThrowsAsync<UnauthorizedAccessException>(CalendarRetire);await Admin();await CalendarRetire();var r=Assert.Single((await(await Calendars()).ReadAsync(principal)).Services);Assert.True(r.Retired);Assert.Null(r.Projection);Assert.Equal(3,r.History.Count);await Change(async db=>(await db.Roles.SingleAsync()).Name="Calidad QA");await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>CalendarRecord());await Admin();await CalendarRecord();Assert.False(Assert.Single((await(await Calendars()).ReadAsync(principal)).Services).Retired);
    }
    [Theory][InlineData(0)][InlineData(1)][InlineData(2)]public async Task CalendarEvidenceChangesInvalidateCurrentProjection(int issue)
    {
        await CalendarRecord();await Change(async db=>{if(issue==0)(await db.DocumentVersions.SingleAsync()).IsCurrent=false;if(issue==1)(await db.Documents.SingleAsync()).NextReviewDue=new(2026,1,1);if(issue==2)(await db.Documents.SingleAsync()).Title="Evidencia modificada";});var r=Assert.Single((await(await Calendars()).ReadAsync(principal)).Services);Assert.False(r.SourceCurrent);Assert.Null(r.Projection);
    }
    [Fact]public async Task CalendarBytesMismatchCannotBeSigned()
    {
        storage.Bytes=[9,9,9];await Assert.ThrowsAsync<DocumentWorkflowException>(()=>CalendarRecord());using var db=Db();Assert.Empty(db.ServiceCalendarRecords);
    }
    [Theory][InlineData("Quality",false)][InlineData("Documents",false)][InlineData("Quality",true)]public async Task CalendarUsesCurrentPermissions(string section,bool approve)
    {
        await Calendars();await Change(async db=>{var p=await db.RolePermissions.SingleAsync(p=>p.Section==section);if(approve)p.CanApprove=false;else p.CanRead=false;});await Assert.ThrowsAnyAsync<Exception>(()=>CalendarRecord());using var db=Db();Assert.Empty(db.ServiceCalendarRecords);
    }
    [Fact]public async Task CalendarAnonymousOrWrongPasswordCannotWrite()
    {
        var s=await Calendars();await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>s.ReadAsync(new ClaimsPrincipal()));var v=await s.ReadAsync(principal);await Assert.ThrowsAsync<DocumentWorkflowException>(()=>s.RecordAsync(principal,v.From,v.To,null,Guid.Empty,ServiceCalendarService.Fingerprint(v),ServiceCalendarKind.CALENDAR_RECORDED,Calendar(),"wrong","QA"));
    }
    [Fact]public async Task CalendarSourceOrRevisionRaceRejectsStaleDecision()
    {
        var s=await Calendars();var old=await s.ReadAsync(principal);await Change(async db=>(await db.Documents.SingleAsync()).Title="Cambio fuente" );await Assert.ThrowsAsync<DbUpdateConcurrencyException>(()=>s.RecordAsync(principal,old.From,old.To,null,Guid.Empty,ServiceCalendarService.Fingerprint(old),ServiceCalendarKind.CALENDAR_RECORDED,Calendar(),Password,"QA"));await CalendarRecord();old=await s.ReadAsync(principal);await CalendarRecord();var now=await s.ReadAsync(principal);await Assert.ThrowsAsync<DbUpdateConcurrencyException>(()=>s.RecordAsync(principal,now.From,now.To,old.Services.Single().Id,old.Services.Single().Token,ServiceCalendarService.Fingerprint(now),ServiceCalendarKind.CALENDAR_RECORDED,Calendar(),Password,"QA"));
    }
    [Theory][InlineData(0)][InlineData(1)][InlineData(2)][InlineData(3)]public async Task CalendarImmutableHistoryAndAuthenticatedHeadRejectSqlTampering(int issue)
    {
        await CalendarRecord();using(var db=Db()){(await db.ServiceCalendarEntries.SingleAsync()).Reason="alterado";await Assert.ThrowsAsync<InvalidOperationException>(()=>db.SaveChangesAsync());}using var cmd=connection.CreateCommand();cmd.CommandText=issue switch{0=>"UPDATE ServiceCalendarEntries SET Reason='SQL'",1=>"DELETE FROM ServiceCalendarEntries",2=>"UPDATE ServiceCalendarRecords SET Code='SQL'",_=>"UPDATE ServiceCalendarRecords SET RevisionToken='00000000-0000-0000-0000-000000000000'"};cmd.ExecuteNonQuery();await Assert.ThrowsAnyAsync<Exception>(async()=>await(await Calendars()).ReadAsync(principal));
    }
    [Fact]public async Task CalendarAuditFailureRollsBackWholeRecord()
    {
        keys.FailSigning=true;await Assert.ThrowsAnyAsync<Exception>(()=>CalendarRecord());keys.FailSigning=false;using var db=Db();Assert.Empty(db.ServiceCalendarRecords);Assert.Empty(db.ServiceCalendarEntries);Assert.Empty(db.AuditLogs);
    }
    [Theory][InlineData("Quality")][InlineData("Documents")]public async Task CalendarPrintRevocationDuringRenderingBlocksDelivery(string section)
    {
        await CalendarRecord();var s=await Calendars();var v=await s.ReadAsync(principal);renderer.Before=()=>Change(async db=>(await db.RolePermissions.SingleAsync(p=>p.Section==section)).CanPrint=false).GetAwaiter().GetResult();await Assert.ThrowsAnyAsync<Exception>(()=>s.ExportAsync(principal,v.From,v.To));using var db=Db();Assert.DoesNotContain(db.AuditLogs,a=>a.Action=="EXPORT_SERVICE_CALENDAR_PDF");
    }
    [Fact]public async Task CalendarConcurrentRevisionDuringRenderPreventsStalePdf()
    {
        await CalendarRecord();var s=await Calendars();var v=await s.ReadAsync(principal);renderer.Before=()=>CalendarRecord().GetAwaiter().GetResult();await Assert.ThrowsAsync<DbUpdateConcurrencyException>(()=>s.ExportAsync(principal,v.From,v.To));using var db=Db();Assert.DoesNotContain(db.AuditLogs,a=>a.Action=="EXPORT_SERVICE_CALENDAR_PDF");
    }
    [Fact]public async Task CalendarPdfContainsPlanningUnitsTimezoneEvidenceAndHashWithoutIndicator()
    {
        await CalendarRecord();var s=await Calendars();var v=await s.ReadAsync(principal,new(2026,10,26),new(2026,10,30));var pdf=await s.ExportAsync(principal,v.From,v.To,v.Services.Single().Id,ServiceCalendarService.Fingerprint(v));var text=string.Join("\n",pdf.Report.Sections.SelectMany(s=>s.Fields).Select(f=>f.Label+"\n"+f.Value));Assert.Contains("Europe/Madrid",text);Assert.Contains("minutos 480",text);Assert.Contains("MATRIZ-CRIT-QA",text);Assert.Contains("no indicador I-10",pdf.Report.Status);Assert.DoesNotContain(Password,text);using var db=Db();Assert.Contains(Convert.ToHexString(SHA256.HashData(pdf.Bytes)),Assert.Single(db.AuditLogs,a=>a.Action=="EXPORT_SERVICE_CALENDAR_PDF").Reason);Assert.Empty(db.QualityIndicators);var dir=Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(),"..","..","..","..","..","scratch","service-calendar-qa"));Directory.CreateDirectory(dir);await File.WriteAllBytesAsync(Path.Combine(dir,"calendario-prestacion-simulacro.pdf"),pdf.Bytes);
    }
    [Fact]public async Task CalendarRetiredPdfPreservesHistoryWithoutCalendarReplacement()
    {
        await CalendarRecord();await Admin();await CalendarRetire();var s=await Calendars();var v=await s.ReadAsync(principal,new(2026,10,26),new(2026,10,30));var pdf=await s.ExportAsync(principal,v.From,v.To);var text=string.Join("\n",pdf.Report.Sections.SelectMany(s=>s.Fields).Select(f=>f.Value));Assert.Contains("Retirada sin calendario nuevo",text);Assert.Contains("No calculables",text);var dir=Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(),"..","..","..","..","..","scratch","service-calendar-qa"));Directory.CreateDirectory(dir);await File.WriteAllBytesAsync(Path.Combine(dir,"calendario-retirado-simulacro.pdf"),pdf.Bytes);
    }
    [Fact]public async Task CalendarHtmlAndRouteAreProtectedAndExplainNoAvailabilityClaim()
    {
        await CalendarRecord();var registrations=new ServiceCollection();registrations.AddLogging();registrations.AddSingleton(await Calendars());registrations.AddSingleton<AuthenticationStateProvider>(new Authentication(principal));registrations.AddSingleton<IJSRuntime>(new Js());await using var provider=registrations.BuildServiceProvider();await using var html=new HtmlRenderer(provider,provider.GetRequiredService<ILoggerFactory>());var text=System.Net.WebUtility.HtmlDecode(await html.Dispatcher.InvokeAsync(async()=>(await html.RenderComponentAsync<QMSFlowDoc.Web.Components.Pages.ServiceCalendarsContent>()).ToHtmlString()));Assert.Contains("SERV-CIT-QA-001",text);Assert.Contains("No es tiempo disponible observado",text);Assert.DoesNotContain("Incidencia:",text);Assert.Single(typeof(QMSFlowDoc.Web.Components.Pages.ServiceCalendars).GetCustomAttributes(typeof(Microsoft.AspNetCore.Authorization.AuthorizeAttribute),true));
    }
}

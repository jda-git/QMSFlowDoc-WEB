using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.JSInterop;
using QMSFlowDoc.Application.Services.Documents;
using QMSFlowDoc.Domain.Entities;
using QMSFlowDoc.Domain.Identity;
using QMSFlowDoc.Infrastructure.Auditing;
using QMSFlowDoc.Infrastructure.Persistence;
using QMSFlowDoc.Infrastructure.Services.Identity;
using QMSFlowDoc.Web.Services;

namespace QMSFlowDoc.Tests.Compliance;

public sealed class EqaIndicatorTests:IDisposable
{
    private readonly SqliteConnection connection=new("Data Source=:memory:");
    private readonly DbContextOptions<QmsDbContext> options;
    private readonly QmsDbContext identity;
    private readonly UserManager<ApplicationUser> users;
    private readonly Guid actor=Guid.NewGuid(),reader=Guid.NewGuid(),role=Guid.NewGuid(),program=Guid.NewGuid(),historical=Guid.NewGuid(),suspended=Guid.NewGuid(),notEnrolled=Guid.NewGuid(),hidden=Guid.NewGuid(),m1=Guid.NewGuid(),m2=Guid.NewGuid(),m3=Guid.NewGuid(),draft=Guid.NewGuid();
    private readonly ClaimsPrincipal principal,readPrincipal;
    private readonly Keys keys=new();private readonly Renderer renderer=new();private readonly EqaIndicatorService service;
    private readonly EqaIndicatorQuery both=new(2026,true);
    private int number;
    public EqaIndicatorTests()
    {
        connection.Open();options=new DbContextOptionsBuilder<QmsDbContext>().UseSqlite(connection).Options;identity=new(options,keys);identity.Database.EnsureCreated();
        users=new(new UserStore<ApplicationUser,ApplicationRole,QmsDbContext,Guid>(identity),Options.Create(new IdentityOptions()),new PasswordHasher<ApplicationUser>(),[],[],new UpperInvariantLookupNormalizer(),new IdentityErrorDescriber(),null!,NullLogger<UserManager<ApplicationUser>>.Instance);
        foreach(var id in new[]{actor,reader})Assert.True(users.CreateAsync(new(){Id=id,UserName="qa-"+id,FullName="Fuentes EQA SIMULACRO",IsActive=true},"Only-QA-NotReal123!").GetAwaiter().GetResult().Succeeded);
        var rr=Guid.NewGuid();identity.Roles.AddRange(new(){Id=role,Name="EQA fuentes QA",NormalizedName="EQA FUENTES QA"},new(){Id=rr,Name="Lector EQA QA",NormalizedName="LECTOR EQA QA"});
        identity.UserRoles.AddRange(new(){UserId=actor,RoleId=role},new(){UserId=reader,RoleId=rr});
        foreach(var section in new[]{"Quality","EQA","Methods"})identity.RolePermissions.Add(new(){RoleId=role,Section=section,CanRead=true,CanPrint=true});
        foreach(var section in new[]{"Quality","EQA"})identity.RolePermissions.Add(new(){RoleId=rr,Section=section,CanRead=true});
        identity.SystemSettings.Add(new(){Key="Laboratory.OrganizationName",Value="LABORATORIO FUENTES EQA - SIMULACRO"});
        identity.EQAPrograms.AddRange(new(){Id=program,InternalCode="EQA-A-QA",Name="Programa QA",Status=EQAStatus.ACTIVE},new(){Id=historical,InternalCode="EQA-H-QA",Name="Histórico QA",Status=EQAStatus.HISTORICAL},new(){Id=suspended,InternalCode="EQA-S-QA",Name="Suspendido QA",Status=EQAStatus.SUSPENDED},new(){Id=notEnrolled,InternalCode="EQA-N-QA",Name="No inscrito QA",Status=EQAStatus.NOT_ENROLLED},new(){Id=hidden,InternalCode="OCULTO-NO-INCLUIR",Name="PRIVADO-NO-INCLUIR",IsDeleted=true});
        void R(DateTime? receipt,EQARoundStatus state,EQAPerformance outcome,DateTime? evaluation,int year=2026,Guid? parent=null,bool deleted=false)=>identity.EQARounds.Add(new(){Id=Guid.NewGuid(),ProgramId=parent??program,Year=year,RoundNumber=++number,RealReceiptDate=receipt,Status=state,GlobalOutcome=outcome,InternalEvaluationDate=evaluation,IsDeleted=deleted,RealReportDate=new(2025,1,1),ReportFilePath="RUTA-PRIVADA-NO-INCLUIR",AssessorComments="COMENTARIO-NO-INCLUIR",InternalNotes="NOTA-PRIVADA-NO-INCLUIR",GlobalScore=12345});
        R(new(2026,1,1),EQARoundStatus.EVALUATED,EQAPerformance.SATISFACTORY,new(2026,1,2),2025);
        R(new(2026,2,1),EQARoundStatus.CLOSED,EQAPerformance.ACCEPTABLE,new(2026,2,1),parent:historical);
        R(new(2026,3,1),EQARoundStatus.CLOSED_WITH_ACTIONS,EQAPerformance.ACCEPTABLE_WITH_OBSERVATIONS,new(2026,3,1));
        R(new(2026,4,1),EQARoundStatus.EVALUATED,EQAPerformance.UNSATISFACTORY,new(2026,4,2));
        R(new(2026,5,1),EQARoundStatus.EVALUATED,EQAPerformance.NOT_EVALUABLE,new(2026,5,1));
        R(new(2026,6,1),EQARoundStatus.CANCELLED,EQAPerformance.SATISFACTORY,new(2026,6,1));
        R(new(2026,7,1),EQARoundStatus.IN_PROGRESS,EQAPerformance.SATISFACTORY,new(2026,7,1));
        R(new(2026,8,1),EQARoundStatus.EVALUATED,EQAPerformance.SATISFACTORY,null);
        R(new(2026,9,1),EQARoundStatus.EVALUATED,EQAPerformance.SATISFACTORY,new(2026,8,31));
        R(new(2026,10,1),EQARoundStatus.EVALUATED,(EQAPerformance)99,new(2026,10,2));
        R(new(2026,10,20),EQARoundStatus.EVALUATED,EQAPerformance.SATISFACTORY,new(2026,10,30));
        R(new(2026,10,30),EQARoundStatus.EVALUATED,EQAPerformance.SATISFACTORY,new(2026,10,30));
        R(new(2025,12,31),EQARoundStatus.EVALUATED,EQAPerformance.SATISFACTORY,new(2026,1,1));
        R(new(2026,2,1),EQARoundStatus.EVALUATED,EQAPerformance.SATISFACTORY,new(2026,2,2),parent:hidden);
        R(new(2026,2,1),EQARoundStatus.EVALUATED,EQAPerformance.SATISFACTORY,new(2026,2,2),deleted:true);
        R(null,EQARoundStatus.PLANNED,EQAPerformance.PENDING_REVIEW,null);R(DateTime.MinValue,EQARoundStatus.PLANNED,EQAPerformance.PENDING_REVIEW,null);R(null,EQARoundStatus.PLANNED,EQAPerformance.PENDING_REVIEW,null,2025);
        identity.Methods.AddRange(new(){Id=m1,Code="MET-A1-QA",Name="Método 1 QA",Status=MethodStatus.ACTIVE,CurrentVersion="1.0",EffectiveDate=new(2026,1,1)},new(){Id=m2,Code="MET-A2-QA",Name="Método sin vínculo QA",Status=MethodStatus.ACTIVE},new(){Id=m3,Code="MET-A3-QA",Name="Método de fecha futura QA",Status=MethodStatus.ACTIVE,CurrentVersion="2.0",EffectiveDate=new(2026,12,31)},new(){Id=draft,Code="BORRADOR-NO-INCLUIR",Name="DRAFT privado QA",Status=MethodStatus.DRAFT},new(){Id=Guid.NewGuid(),Code="OBSOLETO-QA",Status=MethodStatus.OBSOLETE},new(){Id=Guid.NewGuid(),Code="DESCONOCIDO-QA",Status=(MethodStatus)99});
        identity.MethodVersions.AddRange(new(){Id=Guid.NewGuid(),MethodId=m1,Version="1.0",Status="APPROVED",ApprovedAt=new(2026,1,1)},new(){Id=Guid.NewGuid(),MethodId=m3,Version="2.0",Status="APPROVED",ApprovedAt=new(2026,11,1)});
        void M(Guid? method,Guid parent,string name,bool deleted=false)=>identity.EQAMappings.Add(new(){Id=Guid.NewGuid(),ProgramId=parent,MethodId=method,InternalTestName=name,IsDeleted=deleted});
        M(m1,program,"Mapping 1 QA");M(m1,program,"Mapping duplicado de método QA");M(m3,suspended,"Mapping 3 QA");M(m3,historical,"Mapping de confirmación futura QA");M(null,program,"Sin método QA");M(draft,program,"A borrador QA");M(m2,hidden,"OCULTO-MAPPING-NO-INCLUIR");M(m2,program,"Mapping eliminado QA",true);
        void E(int year,DateTime? confirmation,EQAEnrollmentStatus status=EQAEnrollmentStatus.CONFIRMED,Guid?parent=null)=>identity.EQAEnrollments.Add(new(){Id=Guid.NewGuid(),ProgramId=parent??program,Year=year,Status=status,ConfirmationDate=confirmation,ExternalUser="CREDENCIAL-NO-INCLUIR",ExternalPlatformUrl="URL-PRIVADA-NO-INCLUIR",ParticipantCode="PARTICIPANTE-NO-INCLUIR"});
        E(2026,new(2026,2,1));E(2026,null,parent:suspended);E(2026,new(2026,11,1),parent:historical);E(2025,new(2025,1,1));E(2026,new(2026,2,1),EQAEnrollmentStatus.CANCELLED,notEnrolled);
        identity.SaveChanges();principal=Principal(actor);readPrincipal=Principal(reader);var factory=new Factory(options,keys);service=new(factory,new(factory,new PermissionService(identity,null!,users)),new FixedClock(),renderer);
    }
    [Fact] public async Task CohortUsesReceiptNotYearAndReadChangesNothing()
    {
        var before=BusinessHash();var s=await service.ReadAsync(principal,both);Assert.Equal(before,BusinessHash());using(var db=Db()){Assert.Empty(db.AuditLogs);Assert.Empty(db.QualityIndicators);}
        Assert.Equal(new DateOnly(2026,10,29),s.LocalCut);Assert.Equal(11,s.Summary.Received);Assert.Equal(3,s.Summary.Satisfactory);Assert.Equal(1,s.Summary.Unsatisfactory);Assert.Equal(4,s.Summary.EvaluatedDenominator);Assert.Equal(75m,s.Summary.ObservedPercentage);Assert.Equal(5,s.Summary.PendingOrInconsistent);Assert.Equal(1,s.Summary.NotEvaluable);Assert.Equal(1,s.Summary.Cancelled);
        Assert.Equal(1,s.Summary.FutureReceipts);Assert.Equal(3,s.Summary.UndatedAll);Assert.Equal(2,s.Summary.UndatedStoredYear);Assert.Equal(2,s.Summary.ArchivedOrMissingParent);
        Assert.Contains(s.Rounds,r=>r.StoredYear==2025);Assert.Contains(s.Rounds,r=>r.ProgramStatus==EQAStatus.HISTORICAL);Assert.All(s.Rounds,r=>Assert.Equal(2026,r.Receipt.Year));
        Assert.Equal(s.Rounds.Count,s.Summary.Satisfactory+s.Summary.Unsatisfactory+s.Summary.NotEvaluable+s.Summary.Cancelled+s.Summary.PendingOrInconsistent);
    }
    [Fact] public async Task ReceptionCohortOfPastYearCanUseEvaluationAvailableNowWithoutClaimingHistoricalClose()
    {
        var s=await service.ReadAsync(principal,new(2025,true));Assert.Single(s.Rounds);Assert.Equal(2026,s.Rounds[0].StoredYear);Assert.Equal(2026,s.Rounds[0].Evaluation!.Value.Year);Assert.Equal(2026,s.Coverage!.EnrollmentYear);Assert.Equal(100m,s.Summary.ObservedPercentage);
    }
    [Fact] public async Task InventoryIncludesActiveMissingAndFutureDataWithoutTreatingLinksAsCoverage()
    {
        var c=(await service.ReadAsync(principal,both)).Coverage!;Assert.Equal(3,c.ActiveMethods.Count);Assert.Equal(2,c.WithDeclaredLinks);Assert.Equal(1,c.WithoutDeclaredLinks);Assert.Equal(3,c.NonActiveMethods);Assert.Equal(1,c.UnknownMethodStatus);Assert.Equal(2,c.UnreconciledLinks.Count);
        var first=Assert.Single(c.ActiveMethods,m=>m.Id==m1);Assert.Equal(2,first.Links.Count);Assert.Equal(1,first.ApprovedCurrentVersionMatches);Assert.All(first.Links,l=>{Assert.Single(l.DatedConfirmedEnrollments);Assert.Equal(0,l.UndatedConfirmations);Assert.Equal("Completa",l.DeclaredLevel);});Assert.Equal(1,Assert.Single(c.ActiveMethods,m=>m.Id==m3).Links.Single(l=>l.ProgramId==suspended).UndatedConfirmations);Assert.Empty(Assert.Single(c.ActiveMethods,m=>m.Id==m3).Links.Single(l=>l.ProgramId==historical).DatedConfirmedEnrollments);
        Assert.Equal(0,Assert.Single(c.ActiveMethods,m=>m.Id==m3).ApprovedCurrentVersionMatches);Assert.Null(Assert.Single(c.ActiveMethods,m=>m.Id==m2).CurrentVersion);Assert.Contains(c.ActiveMethods.SelectMany(m=>m.Links),l=>l.ProgramStatus==EQAStatus.SUSPENDED);
    }
    [Fact] public async Task ReceiptOnlyDoesNotReadOrExposeMethodsAndUnknownScopeCannotSilentlyDowngrade()
    {
        Assert.False(await service.CanReadMethodsAsync(readPrincipal));var s=await service.ReadAsync(readPrincipal,new(2026,false));Assert.Null(s.Coverage);Assert.False(s.CanPrint);Assert.DoesNotContain("MET-A1-QA",JsonSerializer.Serialize(s));await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>service.ReadAsync(readPrincipal,both));
    }
    [Theory][InlineData("Quality")][InlineData("EQA")][InlineData("Methods")] public async Task RevokedReadIsEnforcedAgainstCurrentRoles(string section)
    {
        await Change(async db=>(await db.RolePermissions.SingleAsync(p=>p.RoleId==role&&p.Section==section)).CanRead=false);
        await Assert.ThrowsAnyAsync<Exception>(()=>service.ReadAsync(principal,both));await Assert.ThrowsAnyAsync<Exception>(()=>service.ExportAsync(principal,both));Assert.Equal(0,renderer.Calls);
    }
    [Fact] public async Task ForgedAdministratorOrAnonymousCannotPrint()
    {
        var forged=new ClaimsPrincipal(new ClaimsIdentity(readPrincipal.Claims.Append(new Claim(ClaimTypes.Role,"Administrador")),"QA"));await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>service.ExportAsync(forged,new(2026,false)));await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>service.ReadAsync(new(),both));Assert.Equal(0,renderer.Calls);
    }
    [Theory][InlineData("Quality")][InlineData("EQA")][InlineData("Methods")] public async Task RevokedPrintDuringRenderingPreventsDeliveryAndAudit(string section)
    {
        renderer.Before=()=>Change(async db=>(await db.RolePermissions.SingleAsync(p=>p.RoleId==role&&p.Section==section)).CanPrint=false).GetAwaiter().GetResult();await Assert.ThrowsAsync<DocumentWorkflowException>(()=>service.ExportAsync(principal,both));using var db=Db();Assert.Empty(db.AuditLogs);
    }
    [Fact] public async Task BlockedOrInactiveAccountCannotReadOrExport()
    {
        await Change(async db=>(await db.Users.SingleAsync(u=>u.Id==actor)).IsActive=false);await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>service.ReadAsync(principal,both));await Change(async db=>{var u=await db.Users.SingleAsync(u=>u.Id==actor);u.IsActive=true;u.LockoutEnabled=true;u.LockoutEnd=DateTimeOffset.UtcNow.AddHours(1);});await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>service.ReadAsync(principal,both));await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>service.ExportAsync(principal,both));
    }
    [Fact] public async Task BlockingDuringRenderPreventsDelivery()
    {
        renderer.Before=()=>Change(async db=>{var u=await db.Users.SingleAsync(u=>u.Id==actor);u.LockoutEnabled=true;u.LockoutEnd=DateTimeOffset.UtcNow.AddHours(1);}).GetAwaiter().GetResult();await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>service.ExportAsync(principal,both));using var db=Db();Assert.Empty(db.AuditLogs);
    }
    [Fact] public async Task AuditFailurePreventsPdfDeliveryWithoutBusinessChanges()
    {
        var before=BusinessHash();keys.Fail=true;await Assert.ThrowsAnyAsync<Exception>(()=>service.ExportAsync(principal,both));keys.Fail=false;Assert.Equal(before,BusinessHash());using var db=Db();Assert.Empty(db.AuditLogs);
    }
    [Fact] public async Task SourcesChangedDuringRenderDoNotChangeCapturedProportion()
    {
        renderer.Before=()=>Change(async db=>{foreach(var r in await db.EQARounds.Where(r=>r.GlobalOutcome==EQAPerformance.UNSATISFACTORY).ToListAsync())r.GlobalOutcome=EQAPerformance.SATISFACTORY;}).GetAwaiter().GetResult();var r=await service.ExportAsync(principal,both);Assert.Equal(75m,r.Snapshot.Summary.ObservedPercentage);
    }
    [Fact] public async Task EmptyCohortIsNotOneHundredPercentAndCollectionsAreReadOnly()
    {
        var s=await service.ReadAsync(principal,new(2024,true));Assert.Null(s.Summary.ObservedPercentage);Assert.Equal(0,s.Summary.EvaluatedDenominator);Assert.Throws<NotSupportedException>(()=>((IList<EqaReceiptRow>)s.Rounds).Clear());Assert.Throws<NotSupportedException>(()=>((IList<EqaMethodInventory>)s.Coverage!.ActiveMethods).Clear());
    }
    [Theory][InlineData(false)][InlineData(true)] public async Task PdfIncludesSelectedSourcesOnlyAndAuditsExactBytes(bool includeMethods)
    {
        var before=BusinessHash();var pdf=await service.ExportAsync(principal,new(2026,includeMethods));Assert.Equal(before,BusinessHash());var text=Text(pdf);
        Assert.Contains("ACCEPTABLE_WITH_OBSERVATIONS",text);Assert.Contains("75.00",text.Replace(',','.'));Assert.Contains(EqaIndicatorService.SatisfactionRule,text);Assert.Contains("NOT_EVALUABLE",text);
        Assert.Equal(includeMethods,text.Contains("MET-A1-QA"));Assert.Equal(includeMethods,text.Contains("NO CALCULABLE"));
        foreach(var secret in new[]{"RUTA-PRIVADA-NO-INCLUIR","COMENTARIO-NO-INCLUIR","NOTA-PRIVADA-NO-INCLUIR","CREDENCIAL-NO-INCLUIR","URL-PRIVADA-NO-INCLUIR","PARTICIPANTE-NO-INCLUIR","OCULTO-NO-INCLUIR","BORRADOR-NO-INCLUIR","PasswordHash"})Assert.DoesNotContain(secret,text);
        foreach(var r in pdf.Snapshot.Rounds)Assert.Contains(r.Id.ToString(),text);
        using var db=Db();var a=Assert.Single(db.AuditLogs);Assert.Equal("EXPORT_EQA_INDICATOR_SOURCES_PDF",a.Action);Assert.Contains(pdf.Snapshot.Hash,a.Reason);Assert.Contains(Convert.ToHexString(SHA256.HashData(pdf.Bytes)),a.Reason);Assert.True((await AuditChainIntegrityService.VerifyAsync(db,keys)).IsValid);
        if(Environment.GetEnvironmentVariable("QMS_EQA_INDICATOR_QA_DIR")is{}dir){Directory.CreateDirectory(dir);await File.WriteAllBytesAsync(Path.Combine(dir,includeMethods?"recepcion-cobertura.pdf":"recepcion.pdf"),pdf.Bytes);}
    }
    [Fact] public async Task MoreThanFiveHundredReceivedRowsAreNotTruncated()
    {
        await Change(db=>{for(var i=0;i<501;i++)db.EQARounds.Add(new(){Id=Guid.NewGuid(),ProgramId=program,Year=2020,RoundNumber=1000+i,RealReceiptDate=new(2026,2,1),InternalEvaluationDate=new(2026,2,2),Status=EQARoundStatus.EVALUATED,GlobalOutcome=EQAPerformance.ACCEPTABLE});return Task.CompletedTask;});var s=await service.ReadAsync(principal,new(2026,false));Assert.Equal(512,s.Rounds.Count);Assert.Equal(505,s.Summary.EvaluatedDenominator);
    }
    [Theory][InlineData(EQAPerformance.SATISFACTORY,true)][InlineData(EQAPerformance.ACCEPTABLE,true)][InlineData(EQAPerformance.ACCEPTABLE_WITH_OBSERVATIONS,true)][InlineData(EQAPerformance.UNSATISFACTORY,false)][InlineData(EQAPerformance.NOT_EVALUABLE,false)][InlineData(EQAPerformance.PENDING_REVIEW,false)]
    public void ThreeConfirmedCategoriesAndNoOthersAreSatisfactory(EQAPerformance o,bool expected)=>Assert.Equal(expected,EqaIndicatorService.IsSatisfactory(o));
    [Theory][InlineData(false)][InlineData(true)] public async Task ScreenShowsDistinctComponentsAndRespectsSourcePermission(bool limited)
    {
        var services=new ServiceCollection();services.AddLogging();services.AddSingleton(service);services.AddSingleton<AuthenticationStateProvider>(new Authentication(limited?readPrincipal:principal));services.AddSingleton<IJSRuntime>(new Js());await using var provider=services.BuildServiceProvider();await using var html=new HtmlRenderer(provider,provider.GetRequiredService<ILoggerFactory>());
        var markup=await html.Dispatcher.InvokeAsync(async()=>(await html.RenderComponentAsync<QMSFlowDoc.Web.Components.Pages.EqaIndicatorsContent>()).ToHtmlString());Assert.Contains("satisfacci",markup);Assert.Equal(!limited,markup.Contains("NO CALCULABLE"));Assert.Equal(!limited,markup.Contains("MET-A1-QA"));Assert.DoesNotContain("Incidencia:",markup);
    }
    private static string Text(EqaIndicatorPdf pdf)=>string.Join("\n",pdf.Report.Sections.SelectMany(s=>s.Fields).Select(f=>f.Label+"\n"+f.Value));
    [Theory][InlineData(2025,12,31)][InlineData(2026,2,1)][InlineData(2026,11,1)]
    public void IncoherentSubmissionDoesNotBecomeComputable(int y,int m,int d)
    {
        var row=new EqaReceiptRow(Guid.NewGuid(),program,"QA",EQAStatus.ACTIVE,2026,new(2026,1,1),new(2026,1,2),new(y,m,d),EQARoundStatus.EVALUATED,EQAPerformance.SATISFACTORY);
        Assert.Equal(EqaReceiptBucket.PENDING_OR_INCONSISTENT,EqaIndicatorService.Bucket(row,new(2026,10,29)));
    }
    private static ClaimsPrincipal Principal(Guid id)=>new(new ClaimsIdentity(new[]{new Claim(ClaimTypes.NameIdentifier,id.ToString()),new Claim(ClaimTypes.Name,"QA")},"QA"));
    private QmsDbContext Db()=>new(options,keys);
    private async Task Change(Func<QmsDbContext,Task> f){await using var db=Db();await f(db);await db.SaveChangesAsync();}
    private string BusinessHash()
    {
        using var cmd=connection.CreateCommand();cmd.CommandText="SELECT name FROM sqlite_master WHERE type='table' AND name NOT LIKE 'sqlite_%' AND name NOT IN ('AuditLogs','AuditChainLinks') ORDER BY name";var names=new List<string>();using(var r=cmd.ExecuteReader())while(r.Read())names.Add(r.GetString(0));var b=new StringBuilder();
        foreach(var n in names){cmd.CommandText="SELECT * FROM \""+n.Replace("\"","\"\"")+"\"";var rows=new List<string>();using var r=cmd.ExecuteReader();while(r.Read()){var v=new object[r.FieldCount];r.GetValues(v);rows.Add(JsonSerializer.Serialize(v));}b.Append(n).AppendJoin("\n",rows.OrderBy(x=>x,StringComparer.Ordinal));}return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(b.ToString())));
    }
    private sealed class Keys:IAuditIntegrityKeyProvider{public bool Fail;public byte[] PrimaryKey=>Fail?throw new InvalidOperationException("QA audit failure"):Enumerable.Repeat((byte)89,32).ToArray();public IReadOnlyList<byte[]> VerificationKeys=>new[]{PrimaryKey};}
    private sealed class Factory(DbContextOptions<QmsDbContext> o,Keys keys):IDbContextFactory<QmsDbContext>{public QmsDbContext CreateDbContext()=>new(o,keys);}
    private sealed class FixedClock:TimeProvider{public override DateTimeOffset GetUtcNow()=>new(2026,10,29,12,0,0,TimeSpan.Zero);}
    private sealed class Renderer:IEqaIndicatorRenderer{public Action? Before;public int Calls;public byte[] Render(ControlledRecordReport r){Calls++;Before?.Invoke();return new ControlledRecordPdfService().Create(r);}}
    private sealed class Authentication(ClaimsPrincipal p):AuthenticationStateProvider{public override Task<AuthenticationState> GetAuthenticationStateAsync()=>Task.FromResult(new AuthenticationState(p));}
    private sealed class Js:IJSRuntime{public ValueTask<T> InvokeAsync<T>(string id,object?[]?args)=>ValueTask.FromResult(default(T)!);public ValueTask<T> InvokeAsync<T>(string id,CancellationToken ct,object?[]?args)=>ValueTask.FromResult(default(T)!);}
    public void Dispose(){users.Dispose();identity.Dispose();connection.Dispose();}
}

using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.JSInterop;
using QMSFlowDoc.Application.Services.Documents;
using QMSFlowDoc.DocumentStorage;
using QMSFlowDoc.Domain.Entities;
using QMSFlowDoc.Domain.Identity;
using QMSFlowDoc.Infrastructure.Auditing;
using QMSFlowDoc.Infrastructure.Persistence;
using QMSFlowDoc.Web.Services;
namespace QMSFlowDoc.Tests.Compliance;

public sealed partial class CapaPlanTests:IDisposable
{
    private const string Password="Only-QA-NotReal123!";
    private readonly SqliteConnection connection=new("Data Source=:memory:");
    private readonly DbContextOptions<QmsDbContext> options;private readonly QmsDbContext identity;private readonly UserManager<ApplicationUser> users;
    private readonly Guid actor=Guid.NewGuid(),role=Guid.NewGuid(),nc=Guid.NewGuid(),capa=Guid.NewGuid(),doc=Guid.NewGuid(),version=Guid.NewGuid();
    private readonly ClaimsPrincipal principal;private readonly Keys keys=new();private readonly Storage storage=new();private readonly Renderer renderer=new();private readonly CapaPlanService service;
    public CapaPlanTests()
    {
        connection.Open();options=new DbContextOptionsBuilder<QmsDbContext>().UseSqlite(connection).Options;identity=new(options,keys);identity.Database.EnsureCreated();
        users=new(new UserStore<ApplicationUser,ApplicationRole,QmsDbContext,Guid>(identity),Options.Create(new IdentityOptions()),new PasswordHasher<ApplicationUser>(),[],[],new UpperInvariantLookupNormalizer(),new IdentityErrorDescriber(),null!,NullLogger<UserManager<ApplicationUser>>.Instance);
        Assert.True(users.CreateAsync(new(){Id=actor,UserName="qa-"+actor,FullName="Revisor CAPA SIMULACRO",IsActive=true},Password).GetAwaiter().GetResult().Succeeded);
        identity.Roles.Add(new(){Id=role,Name="Calidad QA",NormalizedName="CALIDAD QA"});identity.UserRoles.Add(new(){UserId=actor,RoleId=role});
        foreach(var s in new[]{"Quality","Documents"})identity.RolePermissions.Add(new(){RoleId=role,Section=s,CanRead=true,CanEdit=true,CanApprove=true,CanPrint=true});
        identity.SystemSettings.Add(new(){Key="Laboratory.OrganizationName",Value="CENTRO PLAN CAPA SIMULACRO"});
        identity.Nonconformities.Add(new(){Id=nc,Title="NC QA",Description="Descripción NC QA",Status=NCStatus.ACTION});
        identity.CapaActions.Add(new(){Id=capa,NCId=nc,Description="Acción CAPA QA",DueDate=new(2026,9,1),Status=CAPAStatus.OPEN,EffectivenessCheck="TEXTO-HEREDADO-NO-ACREDITA"});
        identity.Documents.Add(new(){Id=doc,DocCode="PLAN-CAPA-QA",Title="Plan aprobado SIMULACRO",Status=DocumentStatus.APPROVED,NextReviewDue=new(2027,1,1)});
        identity.DocumentVersions.Add(new(){Id=version,DocumentId=doc,VersionLabel="1.0",IsCurrent=true,ApprovedByUserId=actor,ApprovalDate=new(2026,1,1),EffectiveFrom=new(2026,1,2),Sha256=Convert.ToHexString(SHA256.HashData(storage.Bytes)),LocalFilePath="QA-no-real",FileName="plan.pdf"});
        identity.SaveChanges();principal=new(new ClaimsIdentity(new[]{new Claim(ClaimTypes.NameIdentifier,actor.ToString())},"QA"));service=new(new Factory(options,keys),users,storage,new Clock(),keys,renderer);
    }
    private QmsDbContext Db()=>new(options,keys);
    private async Task Change(Func<QmsDbContext,Task> f){await using var db=Db();await f(db);await db.SaveChangesAsync();}
    private async Task<CapaPlanCard> Card(bool archived=false)=>(await service.ReadAsync(principal,archived)).Rows.Single(c=>c.CapaId==capa);
    private CapaPlanForm Plan()=>new(){OriginalPlanDate=new(2026,7,1),OriginalImplementationDue=new(2026,7,20),OriginalFinalDue=new(2026,7,31),OriginalDatesChecked=true,EffectivenessCriteria="Criterio medible QA, recurrencias y umbral definidos",VerificationMethod="Revisar evidencia primaria QA, responsable y periodo de observación",EvidenceVersionId=version};
    private CapaPlanForm Extension(DateTime? due=null)=>new(){NewDue=due??new(2026,12,1),ImpactAndInterimMeasures="Impacto y medidas provisionales QA",FollowUpAndCommunication="Responsable informado y seguimiento QA",EvidenceVersionId=version};
    private async Task Record(CapaPlanKind kind,CapaPlanForm f){var c=await Card();await service.RecordAsync(principal,capa,c.Token,c.SourceHash,kind,f,Password,"Decisión documentada QA");}
    private Task Register()=>Record(CapaPlanKind.REGISTER_PLAN,Plan());
    [Fact]public async Task InitialViewDoesNotCopyLegacyDueOrVerifiedToNewPlan()
    {
        await Change(async db=>(await db.CapaActions.SingleAsync()).Status=CAPAStatus.VERIFIED);var c=await Card();Assert.Null(c.State.Plan);Assert.Null(c.State.OriginalFinal);Assert.Equal(new DateTime(2026,9,1),c.SourceDue);using var db=Db();Assert.Empty(db.CapaPlanEntries);Assert.Empty(db.AuditLogs);
    }
    [Fact]public async Task RegistrationPinsDocumentedOriginalNotMutableDateAndDoesNotChangeSource()
    {
        await Register();var c=await Card();Assert.Equal(new DateTime(2026,7,31),c.State.OriginalFinal);Assert.Equal(c.State.OriginalFinal,c.State.CurrentFinal);Assert.Equal(new DateTime(2026,9,1),c.SourceDue);Assert.Equal(1,storage.Reads);
        using var db=Db();var raw=await db.CapaActions.SingleAsync();Assert.Equal(CAPAStatus.OPEN,raw.Status);Assert.Null(raw.CompletedAt);Assert.Equal("TEXTO-HEREDADO-NO-ACREDITA",raw.EffectivenessCheck);Assert.Empty(db.QualityIndicators);Assert.True((await AuditChainIntegrityService.VerifyAsync(db,keys)).IsValid);
    }
    [Fact]public async Task ExtensionOnlyChangesControlledOperationalDateAndRetainsOriginal()
    {
        await Register();await Record(CapaPlanKind.EXTEND_FINAL,Extension());var c=await Card();Assert.Equal(new DateTime(2026,7,31),c.State.OriginalFinal);Assert.Equal(new DateTime(2026,12,1),c.State.CurrentFinal);Assert.Equal(new DateTime(2026,9,1),c.SourceDue);Assert.Equal(2,c.History.Count);Assert.Contains("el vencimiento previo ya había pasado",CapaPlanService.Describe(c.History[1]));
    }
    [Fact]public async Task BothDeadlinesStaySeparateAndImplementationCannotExceedFinal()
    {
        await Register();await Assert.ThrowsAsync<DocumentWorkflowException>(()=>Record(CapaPlanKind.EXTEND_IMPLEMENTATION,Extension(new(2026,8,1))));
        await Record(CapaPlanKind.EXTEND_FINAL,Extension());await Record(CapaPlanKind.EXTEND_IMPLEMENTATION,Extension(new(2026,11,1)));var c=await Card();Assert.Equal(new DateTime(2026,7,20),c.State.OriginalImplementation);Assert.Equal(new DateTime(2026,11,1),c.State.CurrentImplementation);Assert.Equal(new DateTime(2026,7,31),c.State.OriginalFinal);
    }
    [Fact]public async Task CannotOverwriteOriginalByNewRegistrationOrExtensionFields()
    {
        await Register();await Assert.ThrowsAsync<DocumentWorkflowException>(Register);var f=Extension();f.OriginalFinalDue=new(2027,1,1);await Assert.ThrowsAsync<DocumentWorkflowException>(()=>Record(CapaPlanKind.EXTEND_FINAL,f));Assert.Single((await Card()).History);
    }
    [Fact]public async Task MissingImplementationIsNotInventedFromLegacyDue()
    {
        var f=Plan();f.OriginalImplementationDue=null;await Record(CapaPlanKind.REGISTER_PLAN,f);await Assert.ThrowsAsync<DocumentWorkflowException>(()=>Record(CapaPlanKind.EXTEND_IMPLEMENTATION,Extension()));Assert.Null((await Card()).State.OriginalImplementation);
    }
    [Theory][InlineData(0)][InlineData(1)][InlineData(2)][InlineData(3)][InlineData(4)]
    public async Task IncompleteContradictoryOrUnconfirmedPlanIsRejected(int kind)
    {
        var f=Plan();if(kind==0)f.OriginalDatesChecked=false;if(kind==1)f.OriginalFinalDue=null;if(kind==2)f.OriginalImplementationDue=new(2027,1,1);if(kind==3)f.EffectivenessCriteria="";if(kind==4)f.OriginalPlanDate=new(2027,1,1);await Assert.ThrowsAsync<DocumentWorkflowException>(()=>Record(CapaPlanKind.REGISTER_PLAN,f));using var db=Db();Assert.Empty(db.CapaPlanRecords);
    }
    [Fact]public async Task ExtensionRequiresProgressionImpactAndCommunication()
    {
        await Register();await Assert.ThrowsAsync<DocumentWorkflowException>(()=>Record(CapaPlanKind.EXTEND_FINAL,Extension(new(2026,7,1))));var f=Extension();f.ImpactAndInterimMeasures="";await Assert.ThrowsAsync<DocumentWorkflowException>(()=>Record(CapaPlanKind.EXTEND_FINAL,f));f=Extension();f.FollowUpAndCommunication="";await Assert.ThrowsAsync<DocumentWorkflowException>(()=>Record(CapaPlanKind.EXTEND_FINAL,f));
    }
    [Theory][InlineData(CAPAStatus.VERIFIED)][InlineData(CAPAStatus.CANCELLED)]
    public async Task NoNewExtensionOfSourceClaimedConcludedAction(CAPAStatus status)
    {
        await Register();await Change(async db=>(await db.CapaActions.SingleAsync()).Status=status);await Assert.ThrowsAsync<DocumentWorkflowException>(()=>Record(CapaPlanKind.EXTEND_FINAL,Extension()));
    }
    [Fact]public async Task DoneActionCannotExtendImplementationButCanPlanPendingEfficacy()
    {
        await Register();await Change(async db=>{var c=await db.CapaActions.SingleAsync();c.Status=CAPAStatus.DONE;c.CompletedAt=new(2026,7,25);});await Assert.ThrowsAsync<DocumentWorkflowException>(()=>Record(CapaPlanKind.EXTEND_IMPLEMENTATION,Extension(new(2026,7,26))));await Record(CapaPlanKind.EXTEND_FINAL,Extension());Assert.Equal(2,(await Card()).History.Count);
    }
    [Fact]public async Task ClosedNCPreventsNewExtensions()
    {
        await Register();await Change(async db=>(await db.Nonconformities.SingleAsync()).Status=NCStatus.CLOSED);await Assert.ThrowsAsync<DocumentWorkflowException>(()=>Record(CapaPlanKind.EXTEND_FINAL,Extension()));
    }
    [Fact]public async Task ChangedScopeRequiresReviewButPreviousOriginalIsPreserved()
    {
        await Register();await Change(async db=>(await db.CapaActions.SingleAsync()).Description="Otra acción");var c=await Card();Assert.False(c.SourceMatches);Assert.Equal(new DateTime(2026,7,31),c.State.OriginalFinal);await Assert.ThrowsAsync<DocumentWorkflowException>(()=>Record(CapaPlanKind.EXTEND_FINAL,Extension()));
    }
    [Fact]public async Task StaleSourceHashOrLedgerTokenCannotCreateDecision()
    {
        var before=await Card();await Change(async db=>(await db.CapaActions.SingleAsync()).Description="Cambia alcance");await Assert.ThrowsAsync<DbUpdateConcurrencyException>(()=>service.RecordAsync(principal,capa,before.Token,before.SourceHash,CapaPlanKind.REGISTER_PLAN,Plan(),Password,"QA"));
        await Register();var original=await Card();await Record(CapaPlanKind.EXTEND_FINAL,Extension());await Assert.ThrowsAsync<DbUpdateConcurrencyException>(()=>service.RecordAsync(principal,capa,original.Token,original.SourceHash,CapaPlanKind.EXTEND_FINAL,Extension(new(2027,1,1)),Password,"QA"));
    }
    [Fact]public async Task WrongPasswordCannotRegisterOriginal()
    {
        var c=await Card();await Assert.ThrowsAsync<DocumentWorkflowException>(()=>service.RecordAsync(principal,capa,c.Token,c.SourceHash,CapaPlanKind.REGISTER_PLAN,Plan(),"wrong","QA"));Assert.Null((await Card()).State.Plan);
    }
    [Fact]public async Task WithdrawalRequiresRealAdminEvidenceAndPreservesAllHistory()
    {
        await Register();await Record(CapaPlanKind.EXTEND_FINAL,Extension());var f=Extension();f.NewDue=null;var c=await Card();
        var forged=new ClaimsPrincipal(new ClaimsIdentity(principal.Claims.Append(new Claim(ClaimTypes.Role,"Administrador")),"QA"));await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>service.RecordAsync(forged,capa,c.Token,c.SourceHash,CapaPlanKind.WITHDRAW_LAST,f,Password,"Error factual QA"));
        await Change(async db=>(await db.Roles.SingleAsync()).Name="Administrador");await Record(CapaPlanKind.WITHDRAW_LAST,f);c=await Card();Assert.Equal(new DateTime(2026,7,31),c.State.CurrentFinal);Assert.Equal(3,c.History.Count);await Record(CapaPlanKind.WITHDRAW_LAST,f);Assert.Null((await Card()).State.Plan);await Register();Assert.Equal(5,(await Card()).History.Count);
    }
    [Fact]public async Task RemovingLastExtensionUnwindsOnlyItsOperationalEffect()
    {
        await Register();await Record(CapaPlanKind.EXTEND_FINAL,Extension());await Record(CapaPlanKind.EXTEND_IMPLEMENTATION,Extension(new(2026,11,1)));await Change(async db=>(await db.Roles.SingleAsync()).Name="Administrador");
        var f=Extension();f.NewDue=null;await Record(CapaPlanKind.WITHDRAW_LAST,f);var c=await Card();Assert.Equal(new DateTime(2026,7,20),c.State.CurrentImplementation);Assert.Equal(new DateTime(2026,12,1),c.State.CurrentFinal);Assert.Equal(new DateTime(2026,7,31),c.State.OriginalFinal);
    }
    [Theory][InlineData("Quality")][InlineData("Documents")]
    public async Task RevokedReadPreventsAllOperations(string section)
    {
        await Change(async db=>(await db.RolePermissions.SingleAsync(r=>r.Section==section)).CanRead=false);await Assert.ThrowsAnyAsync<Exception>(()=>service.ReadAsync(principal));await Assert.ThrowsAnyAsync<Exception>(()=>service.ExportAsync(principal,capa));Assert.Equal(0,renderer.Calls);
    }
    [Fact]public async Task ApprovalPermissionAndAccountStateAreEnforced()
    {
        await Change(async db=>(await db.RolePermissions.SingleAsync(r=>r.Section=="Quality")).CanApprove=false);await Assert.ThrowsAnyAsync<Exception>(Register);await Change(async db=>(await db.Users.SingleAsync()).IsActive=false);await Assert.ThrowsAnyAsync<Exception>(()=>service.ReadAsync(principal));await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>service.ReadAsync(new()));
    }
    [Fact]public async Task EvidenceBytesAreCheckedAndNoPartialRootRemainsOnFailure()
    {
        storage.Bytes=Encoding.UTF8.GetBytes("ALTERADO");await Assert.ThrowsAsync<DocumentWorkflowException>(Register);using var db=Db();Assert.Empty(db.CapaPlanRecords);Assert.Empty(db.CapaPlanEntries);
    }
    [Fact]public async Task AuditFailureRollsBackWholeRegistration()
    {
        keys.Fail=true;await Assert.ThrowsAnyAsync<Exception>(Register);keys.Fail=false;using var db=Db();Assert.Empty(db.CapaPlanRecords);Assert.Empty(db.CapaPlanEntries);Assert.Empty(db.AuditLogs);
    }
    [Fact]public async Task ImmutableContextAndAuthenticatedAuditDetectSqlTampering()
    {
        await Register();using(var db=Db()){(await db.CapaPlanEntries.SingleAsync()).Reason="ALTERADO";await Assert.ThrowsAsync<InvalidOperationException>(()=>db.SaveChangesAsync());}
        using(var cmd=connection.CreateCommand()){cmd.CommandText="UPDATE CapaPlanEntries SET Reason='ALTERADO'";cmd.ExecuteNonQuery();}await Assert.ThrowsAsync<DocumentWorkflowException>(()=>service.ReadAsync(principal));
    }
    [Fact]public async Task ArchivedControlCanBePrintedByAdminButNotExtended()
    {
        await Register();await Change(async db=>(await db.CapaActions.SingleAsync()).IsDeleted=true);Assert.Empty((await service.ReadAsync(principal)).Rows);await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>service.ReadAsync(principal,true));await Change(async db=>(await db.Roles.SingleAsync()).Name="Administrador");Assert.NotEmpty((await service.ExportAsync(principal,capa,true)).Bytes);
        var c=await Card(true);await Assert.ThrowsAsync<DocumentWorkflowException>(()=>service.RecordAsync(principal,capa,c.Token,c.SourceHash,CapaPlanKind.EXTEND_FINAL,Extension(),Password,"QA"));
    }
    [Theory][InlineData("Quality")][InlineData("Documents")]
    public async Task RevokedPrintDuringRenderPreventsDelivery(string section)
    {
        await Register();renderer.Before=()=>Change(async db=>(await db.RolePermissions.SingleAsync(r=>r.Section==section)).CanPrint=false).GetAwaiter().GetResult();await Assert.ThrowsAnyAsync<Exception>(()=>service.ExportAsync(principal,capa));using var db=Db();Assert.DoesNotContain(db.AuditLogs,a=>a.Action=="EXPORT_CAPA_PLAN_PDF");
    }
    [Fact]public async Task PdfPreservesOriginalDatesHistoryAndExactAuditedBytes()
    {
        await Register();await Record(CapaPlanKind.EXTEND_FINAL,Extension());var result=await service.ExportAsync(principal,capa);var text=string.Join("\n",result.Report.Sections.SelectMany(s=>s.Fields).Select(f=>f.Value));Assert.Contains("31/07/2026",text);Assert.Contains("01/12/2026",text);Assert.Contains("PLAN-CAPA-QA",text);Assert.Contains("eficacia",result.Report.Status);Assert.DoesNotContain(Password,text);Assert.Equal(2,result.Report.Sections[1].Fields.Count);
        using var db=Db();Assert.Contains(Convert.ToHexString(SHA256.HashData(result.Bytes)),Assert.Single(db.AuditLogs,a=>a.Action=="EXPORT_CAPA_PLAN_PDF").Reason);
        var dir=Path.Combine(Directory.GetCurrentDirectory(),"..","..","..","..","..","scratch","capa-plan-qa");Directory.CreateDirectory(dir);await File.WriteAllBytesAsync(Path.Combine(dir,"capa-plan-simulacro.pdf"),result.Bytes);
    }
    [Fact]public async Task BodySupportsDirectCapaSelectionAndRouteRequiresAuth()
    {
        var s=new ServiceCollection();s.AddLogging();s.AddSingleton(service);s.AddSingleton<AuthenticationStateProvider>(new Authentication(principal));s.AddSingleton<IJSRuntime>(new Js());await using var provider=s.BuildServiceProvider();await using var html=new HtmlRenderer(provider,provider.GetRequiredService<ILoggerFactory>());
        var text=System.Net.WebUtility.HtmlDecode(await html.Dispatcher.InvokeAsync(async()=>(await html.RenderComponentAsync<QMSFlowDoc.Web.Components.Pages.CapaPlansContent>(ParameterView.FromDictionary(new Dictionary<string,object?>{{"InitialAction",capa}}))).ToHtmlString()));Assert.Contains("Acción CAPA QA",text);Assert.Contains("No consta plan original activo",text);Assert.DoesNotContain("Incidencia:",text);Assert.Single(typeof(QMSFlowDoc.Web.Components.Pages.CapaPlans).GetCustomAttributes(typeof(Microsoft.AspNetCore.Authorization.AuthorizeAttribute),true));
    }
    [Fact]public async Task BlockedAccountCannotReadOrApprove()
    {
        await Change(async db=>{var u=await db.Users.SingleAsync();u.LockoutEnabled=true;u.LockoutEnd=DateTimeOffset.UtcNow.AddHours(1);});await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>service.ReadAsync(principal));await Assert.ThrowsAsync<UnauthorizedAccessException>(Register);
    }
    [Fact]public async Task OldHistoricalDocumentVersionCanBePreservedButNotUsedForNewDecision()
    {
        await Register();await Change(async db=>(await db.DocumentVersions.SingleAsync()).IsCurrent=false);Assert.NotNull((await Card()).State.Plan);await Assert.ThrowsAsync<DocumentWorkflowException>(()=>Record(CapaPlanKind.EXTEND_FINAL,Extension()));Assert.Single((await Card()).History);
    }
    [Fact]public async Task MissingHistoryTailAndAuditFailureDuringRenderAreDetected()
    {
        await Register();renderer.Before=()=>keys.Fail=true;await Assert.ThrowsAnyAsync<Exception>(()=>service.ExportAsync(principal,capa));keys.Fail=false;renderer.Before=null;
        using(var cmd=connection.CreateCommand()){cmd.CommandText="DELETE FROM CapaPlanEntries";cmd.ExecuteNonQuery();}await Assert.ThrowsAsync<DocumentWorkflowException>(()=>service.ReadAsync(principal));
    }
    private sealed class Keys:IAuditIntegrityKeyProvider{public bool Fail,FailSigning;public byte[] PrimaryKey=>Fail||FailSigning?throw new InvalidOperationException("QA key failure"):Enumerable.Repeat((byte)95,32).ToArray();public IReadOnlyList<byte[]> VerificationKeys=>Fail?throw new InvalidOperationException("QA verification key failure"):new[]{Enumerable.Repeat((byte)95,32).ToArray()};}
    private sealed class Factory(DbContextOptions<QmsDbContext> o,Keys k):IDbContextFactory<QmsDbContext>{public QmsDbContext CreateDbContext()=>new(o,k);}
    private sealed class Clock:TimeProvider{public override DateTimeOffset GetUtcNow()=>new(2026,10,30,12,0,0,TimeSpan.Zero);}
    private sealed class Renderer:IQualityPdfRenderer{public Action? Before;public int Calls;public byte[] Render(ControlledRecordReport r){Calls++;Before?.Invoke();return new ControlledRecordPdfService().Create(r);}}
    private sealed class Authentication(ClaimsPrincipal p):AuthenticationStateProvider{public override Task<AuthenticationState> GetAuthenticationStateAsync()=>Task.FromResult(new AuthenticationState(p));}
    private sealed class Js:IJSRuntime{public ValueTask<T> InvokeAsync<T>(string id,object?[]?args)=>ValueTask.FromResult(default(T)!);public ValueTask<T> InvokeAsync<T>(string id,CancellationToken ct,object?[]?args)=>ValueTask.FromResult(default(T)!);}
    private sealed class Storage:IDocumentStorageService
    {
        public byte[] Bytes=Encoding.UTF8.GetBytes("Evidencia PLAN CAPA SIMULACRO");public int Reads;
        public Task<Stream> ReadFileAsync(string p,CancellationToken ct=default){Reads++;return Task.FromResult<Stream>(new MemoryStream(Bytes));}
        public Task<DocumentStorageResult> SaveFileAsync(Stream s,string f,string sub,CancellationToken ct=default)=>throw new NotSupportedException();
        public Task<bool> ArchiveFileAsync(string p,CancellationToken ct=default)=>throw new NotSupportedException();
        public Task<bool> FileExistsAsync(string p,CancellationToken ct=default)=>Task.FromResult(true);
        public Task<string> CalculateHashAsync(string p,CancellationToken ct=default)=>Task.FromResult(Convert.ToHexString(SHA256.HashData(Bytes)));
        public Task<string> CopyToLocalTempAsync(string p,CancellationToken ct=default)=>throw new NotSupportedException();
        public Task<FileMetadata?> GetMetadataAsync(string p,CancellationToken ct=default)=>Task.FromResult<FileMetadata?>(null);
        public Task CreateFolderStructureAsync(CancellationToken ct=default)=>Task.CompletedTask;
    }
    public void Dispose(){users.Dispose();identity.Dispose();connection.Dispose();}
}

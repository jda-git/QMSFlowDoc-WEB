using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using QMSFlowDoc.Application.Services.Documents;
using QMSFlowDoc.DocumentStorage;
using QMSFlowDoc.Domain.Entities;
using QMSFlowDoc.Domain.Identity;
using QMSFlowDoc.Infrastructure.Auditing;
using QMSFlowDoc.Infrastructure.Persistence;
using QMSFlowDoc.Web.Services;

namespace QMSFlowDoc.Tests.Compliance;

public sealed class EqaCoverageTests : IDisposable
{
    private const string Password = "Only-QA-NotReal123!";
    private readonly SqliteConnection connection = new("Data Source=:memory:");
    private readonly DbContextOptions<QmsDbContext> options;
    private readonly QmsDbContext identity;
    private readonly UserManager<ApplicationUser> users;
    private readonly Guid actor=Guid.NewGuid(), role=Guid.NewGuid(), method=Guid.NewGuid(), other=Guid.NewGuid(), program=Guid.NewGuid(), mapping=Guid.NewGuid(), document=Guid.NewGuid(), version=Guid.NewGuid();
    private readonly ClaimsPrincipal principal;
    private readonly Keys keys=new(); private readonly Storage storage=new(); private readonly Clock clock=new(); private readonly Renderer renderer=new();
    private readonly EqaCoverageService service;
    public EqaCoverageTests()
    {
        connection.Open();options=new DbContextOptionsBuilder<QmsDbContext>().UseSqlite(connection).Options;identity=new(options,keys);identity.Database.EnsureCreated();
        users=new(new UserStore<ApplicationUser,ApplicationRole,QmsDbContext,Guid>(identity),Options.Create(new IdentityOptions()),new PasswordHasher<ApplicationUser>(),[],[],new UpperInvariantLookupNormalizer(),new IdentityErrorDescriber(),null!,NullLogger<UserManager<ApplicationUser>>.Instance);
        Assert.True(users.CreateAsync(new(){Id=actor,UserName="qa-"+actor,FullName="Revisor EQA SIMULACRO",IsActive=true},Password).GetAwaiter().GetResult().Succeeded);
        identity.Roles.Add(new(){Id=role,Name="Evaluador QA",NormalizedName="EVALUADOR QA"});identity.UserRoles.Add(new(){UserId=actor,RoleId=role});
        foreach(var s in new[]{"EQA","Methods","Quality","Documents"})identity.RolePermissions.Add(new(){RoleId=role,Section=s,CanRead=true,CanPrint=true,CanEdit=true,CanApprove=true});
        identity.SystemSettings.Add(new(){Key="Laboratory.OrganizationName",Value="CENTRO COBERTURA SIMULACRO"});
        identity.Methods.AddRange(new(){Id=method,Code="MET-COB-01",Name="Método citometría QA",Status=MethodStatus.ACTIVE,CurrentVersion="1.0",EffectiveDate=new(2026,1,1)},new(){Id=other,Code="MET-COB-02",Name="Otro método QA",Status=MethodStatus.ACTIVE,CurrentVersion="1.0",EffectiveDate=new(2026,1,1)});
        foreach(var id in new[]{method,other})identity.MethodVersions.Add(new(){Id=Guid.NewGuid(),MethodId=id,Version="1.0",Status="APPROVED",ApprovedAt=new(2026,1,1),ApprovedBy="Aprobador QA"});
        identity.Documents.Add(new(){Id=document,DocCode="INF-EQA-QA",Title="Informe cobertura SIMULACRO",Status=DocumentStatus.APPROVED,NextReviewDue=new(2027,1,1)});
        identity.DocumentVersions.Add(new(){Id=version,DocumentId=document,VersionLabel="2.0",IsCurrent=true,ApprovedByUserId=actor,ApprovalDate=new(2026,1,1),EffectiveFrom=new(2026,1,2),Sha256=Convert.ToHexString(SHA256.HashData(storage.Bytes)),LocalFilePath="QA-no-real",FileName="informe.pdf"});
        identity.EQAPrograms.Add(new(){Id=program,InternalCode="EQA-QA",Name="Programa QA",Status=EQAStatus.ACTIVE});
        identity.EQAMappings.Add(new(){Id=mapping,ProgramId=program,MethodId=method,InternalTestName="Panel QA"});
        identity.EQAEnrollments.Add(new(){Id=Guid.NewGuid(),ProgramId=program,Year=2026,Status=EQAEnrollmentStatus.CONFIRMED,ConfirmationDate=new(2026,1,1),ExternalUser="SECRET-NO-EXPORTAR"});
        identity.SaveChanges();principal=new(new ClaimsIdentity(new[]{new Claim(ClaimTypes.NameIdentifier,actor.ToString())},"QA"));
        service=new(new Factory(options,keys),users,storage,clock,keys,renderer);
    }
    private QmsDbContext Db()=>new(options,keys);
    private async Task Change(Func<QmsDbContext,Task> action){await using var db=Db();await action(db);await db.SaveChangesAsync();}
    private async Task<EqaCoverageCard> Card(Guid? id=null)=>(await service.ReadAsync(principal)).Methods.Single(c=>c.MethodId==(id??method));
    private EqaCoverageForm Valid(EqaCoverageRoute route=EqaCoverageRoute.ALTERNATIVE)=>new(){Requirement=EqaCoverageRequirement.REQUIRED,Route=route,Conclusion=EqaCoverageConclusion.CONFORMING,Rationale="Requiere evaluación externa para su finalidad declarada QA",Scope="Panel, muestras y parámetros explícitos QA",FrequencyAndPlan="Frecuencia local revisada y calendario QA",ParticipationEvidence="Comparación realizada QA, referencia de ejecución y resultados",AcceptanceCriteria="Criterios predefinidos QA",Evaluation="Evaluación contrastada QA",ValidFrom=new(2026,10,1),ValidUntil=new(2026,12,31),ReviewDueOn=new(2026,12,1),MappingId=route==EqaCoverageRoute.EQA?mapping:null,EvidenceVersionId=version,EvidenceChecked=true};
    private async Task Save(EqaCoverageForm? f=null,Guid? id=null)=>await service.SaveDraftAsync(principal,id??method,(await Card(id)).Token,f??Valid(),"Alta/cambio QA");
    private async Task Approve(Guid? id=null)=>await service.ApproveAsync(principal,id??method,(await Card(id)).Token,Password,"Revisión documentada QA");
    [Fact] public async Task InitialMappingsNeverCreateApprovalsOrCoverage()
    {
        var v=await service.ReadAsync(principal);Assert.Equal(2,v.Unclassified);Assert.Null(v.LocalPercentage);Assert.All(v.Methods,c=>{Assert.Null(c.RecordId);Assert.Empty(c.History);});using var db=Db();Assert.Empty(db.EqaCoverageRecords);Assert.Empty(db.AuditLogs);
    }
    [Fact] public async Task DraftIsAppendOnlyAndApprovalPinsAllSources()
    {
        await Save();var c=await Card();Assert.NotNull(c.Draft);Assert.Null(c.Approval);Assert.False(c.Covered);await Approve();c=await Card();Assert.Null(c.Draft);Assert.True(c.ClassificationCurrent);Assert.True(c.Covered);Assert.Equal(2,c.History.Count);Assert.Contains("INF-EQA-QA",c.Approval!.SourcesJson);Assert.Equal(1,storage.Reads);
        var v=await service.ReadAsync(principal);Assert.Null(v.LocalPercentage);Assert.Equal(1,v.Unclassified);using var db=Db();Assert.True((await AuditChainIntegrityService.VerifyAsync(db,keys)).IsValid);Assert.Empty(db.QualityIndicators);
    }
    [Fact] public async Task PercentOnlyWhenWholeActiveInventoryIsClassified()
    {
        await Save();await Approve();var f=Valid();f.Requirement=EqaCoverageRequirement.NOT_REQUIRED;f.Route=EqaCoverageRoute.NONE;f.Conclusion=EqaCoverageConclusion.NOT_ASSESSED;await Save(f,other);await Approve(other);
        var v=await service.ReadAsync(principal);Assert.Equal(0,v.Unclassified);Assert.Equal(1,v.Required);Assert.Equal(1,v.NotRequired);Assert.Equal(100m,v.LocalPercentage);
    }
    [Fact] public async Task AReviewedUncoveredMethodStaysInDenominator()
    {
        var f=Valid();f.Route=EqaCoverageRoute.NONE;f.Conclusion=EqaCoverageConclusion.NOT_CONFORMING;await Save(f);await Approve();await Save(Valid(),other);await Approve(other);var v=await service.ReadAsync(principal);Assert.Equal(2,v.Required);Assert.Equal(1,v.Covered);Assert.Equal(50m,v.LocalPercentage);
    }
    [Fact] public async Task AllJustifiedNotRequiredIsNotHundredPercent()
    {
        var f=Valid();f.Requirement=EqaCoverageRequirement.NOT_REQUIRED;f.Route=EqaCoverageRoute.NONE;f.Conclusion=EqaCoverageConclusion.NOT_ASSESSED;
        await Save(f);await Approve();await Save(f,other);await Approve(other);Assert.Null((await service.ReadAsync(principal)).LocalPercentage);
    }
    [Fact] public async Task NewDraftDoesNotReplaceCurrentApprovalAndReapprovalKeepsOriginal()
    {
        await Save();await Approve();var original=(await Card()).Approval!;var f=Valid();f.Evaluation="Rectificación QA";await Save(f);Assert.Equal(original.Id,(await Card()).Approval!.Id);await Approve();var c=await Card();Assert.Equal(4,c.History.Count);Assert.Equal(original.FormJson,c.History[1].FormJson);Assert.NotEqual(original.Id,c.Approval!.Id);
    }
    [Fact] public async Task WithdrawRequiresRealAdminAndNeverResurrectsOldApproval()
    {
        await Save();await Approve();await Save();await Approve();var token=(await Card()).Token;
        await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>service.WithdrawAsync(principal,method,token,Password,"Error QA"));
        var forged=new ClaimsPrincipal(new ClaimsIdentity(principal.Claims.Append(new Claim(ClaimTypes.Role,"Administrador")),"QA"));await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>service.WithdrawAsync(forged,method,token,Password,"Error QA"));
        await Change(async db=>(await db.Roles.SingleAsync(r=>r.Id==role)).Name="Administrador");
        await service.WithdrawAsync(principal,method,token,Password,"Retirada por error QA");var c=await Card();Assert.Null(c.Approval);Assert.False(c.Covered);Assert.Equal(5,c.History.Count);
    }
    [Fact] public async Task StaleTokenAndWrongPasswordDoNotApprove()
    {
        await Save();var old=(await Card()).Token;await Save();await Assert.ThrowsAsync<DbUpdateConcurrencyException>(()=>service.ApproveAsync(principal,method,old,Password,"QA"));
        await Assert.ThrowsAsync<DocumentWorkflowException>(()=>service.ApproveAsync(principal,method,(Card().GetAwaiter().GetResult()).Token,"wrong","QA"));Assert.Null((await Card()).Approval);
    }
    [Theory][InlineData("Quality")][InlineData("EQA")][InlineData("Methods")][InlineData("Documents")]
    public async Task RevokedReadBlocksAllOperations(string section)
    {
        await Change(async db=>(await db.RolePermissions.SingleAsync(r=>r.RoleId==role&&r.Section==section)).CanRead=false);
        await Assert.ThrowsAnyAsync<Exception>(()=>service.ReadAsync(principal));await Assert.ThrowsAnyAsync<Exception>(()=>Save());await Assert.ThrowsAnyAsync<Exception>(()=>service.ExportAsync(principal,method));Assert.Equal(0,renderer.Calls);
    }
    [Fact] public async Task EditAndApproveAreSeparateAndRevalidated()
    {
        await Save();await Change(async db=>(await db.RolePermissions.SingleAsync(r=>r.RoleId==role&&r.Section=="EQA")).CanApprove=false);
        await Assert.ThrowsAnyAsync<Exception>(()=>Approve());await Save();Assert.Null((await Card()).Approval);
    }
    [Fact] public async Task BlockedInactiveAndAnonymousCannotRead()
    {
        await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>service.ReadAsync(new()));
        await Change(async db=>(await db.Users.SingleAsync(u=>u.Id==actor)).IsActive=false);await Assert.ThrowsAnyAsync<Exception>(()=>service.ReadAsync(principal));
        await Change(async db=>{var u=await db.Users.SingleAsync(u=>u.Id==actor);u.IsActive=true;u.LockoutEnabled=true;u.LockoutEnd=DateTimeOffset.UtcNow.AddHours(1);});await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>service.ReadAsync(principal));
    }
    [Theory][InlineData(0)][InlineData(1)][InlineData(2)][InlineData(3)][InlineData(4)]
    public async Task ApprovalRejectsUnreviewedIncompleteExpiredAndFalseConformity(int kind)
    {
        var f=Valid();switch(kind){case 0:f.Requirement=EqaCoverageRequirement.UNREVIEWED;break;case 1:f.EvidenceChecked=false;break;case 2:f.ReviewDueOn=new(2026,10,1);break;case 3:f.Route=EqaCoverageRoute.NONE;break;case 4:f.ParticipationEvidence="";break;}
        await Save(f);await Assert.ThrowsAsync<DocumentWorkflowException>(()=>Approve());Assert.Null((await Card()).Approval);
    }
    [Fact] public async Task EqaRouteChecksMappingMethodAndCurrentDatedEnrollment()
    {
        await Save(Valid(EqaCoverageRoute.EQA));await Change(async db=>(await db.EQAEnrollments.SingleAsync()).ConfirmationDate=null);await Assert.ThrowsAsync<DocumentWorkflowException>(()=>Approve());
        await Change(async db=>(await db.EQAEnrollments.SingleAsync()).ConfirmationDate=new(2026,1,1));await Approve();Assert.True((await Card()).Covered);
        await Change(async db=>(await db.EQAPrograms.SingleAsync()).Status=EQAStatus.SUSPENDED);var c=await Card();Assert.True(c.ClassificationCurrent);Assert.False(c.Covered);
    }
    [Fact] public async Task MappingToAnotherMethodCannotCoverThisMethod()
    {
        await Save(Valid(EqaCoverageRoute.EQA),other);await Assert.ThrowsAsync<DocumentWorkflowException>(()=>Approve(other));
    }
    [Fact] public async Task ChangedScopeOrVersionInvalidatesCoverageWithoutRewritingApproval()
    {
        await Save();await Approve();var entry=(await Card()).Approval!.Id;await Change(async db=>(await db.Methods.SingleAsync(m=>m.Id==method)).PanelDescription="Panel cambiado");var c=await Card();Assert.Equal(entry,c.Approval!.Id);Assert.False(c.ClassificationCurrent);Assert.False(c.Covered);
    }
    [Fact] public async Task MethodApprovalAndDocumentMustRemainCurrent()
    {
        await Save();await Change(async db=>(await db.MethodVersions.SingleAsync(m=>m.MethodId==method)).Status="DRAFT");await Assert.ThrowsAsync<DocumentWorkflowException>(()=>Approve());
        await Change(async db=>(await db.MethodVersions.SingleAsync(m=>m.MethodId==method)).Status="APPROVED");await Approve();
        await Change(async db=>(await db.DocumentVersions.SingleAsync()).IsCurrent=false);Assert.False((await Card()).ClassificationCurrent);
    }
    [Fact] public async Task EvidenceBytesAreCheckedAtApproval()
    {
        await Save();storage.Bytes=Encoding.UTF8.GetBytes("ALTERADO");await Assert.ThrowsAsync<DocumentWorkflowException>(()=>Approve());Assert.Null((await Card()).Approval);
    }
    [Fact] public async Task ExpiryDoesNotSilentlyRevertToEarlierApproval()
    {
        await Save();await Approve();clock.Utc=new(2026,12,2,12,0,0,TimeSpan.Zero);var c=await Card();Assert.False(c.ClassificationCurrent);Assert.NotNull(c.Approval);Assert.Contains("Vencida",c.State);
    }
    [Fact] public async Task ObsoleteMethodHistoryCanStillBePrintedAndIsOutsideDenominator()
    {
        await Save();await Approve();await Change(async db=>(await db.Methods.SingleAsync(m=>m.Id==method)).Status=MethodStatus.OBSOLETE);var c=await Card();Assert.False(c.Active);Assert.False(c.Covered);Assert.Equal(1,(await service.ReadAsync(principal)).Unclassified);
        Assert.NotEmpty((await service.ExportAsync(principal,method)).Bytes);await Assert.ThrowsAsync<DocumentWorkflowException>(()=>Save());
    }
    [Fact] public async Task ContextRejectsMutationAndSqlTamperingCannotBeHiddenByRecalculatingHash()
    {
        await Save();using(var db=Db()){(await db.EqaCoverageEntries.SingleAsync()).Reason="alterado";await Assert.ThrowsAsync<InvalidOperationException>(()=>db.SaveChangesAsync());}
        using(var cmd=connection.CreateCommand()){cmd.CommandText="UPDATE EqaCoverageEntries SET Reason='alterado'";cmd.ExecuteNonQuery();}
        await Assert.ThrowsAsync<DocumentWorkflowException>(()=>service.ReadAsync(principal));await Assert.ThrowsAsync<DocumentWorkflowException>(()=>service.ExportAsync(principal,method));
    }
    [Fact] public async Task DeletingTailViaSqlIsDetectedByAuthenticatedAudit()
    {
        await Save();using(var cmd=connection.CreateCommand()){cmd.CommandText="DELETE FROM EqaCoverageEntries";cmd.ExecuteNonQuery();}
        await Assert.ThrowsAsync<DocumentWorkflowException>(()=>service.ReadAsync(principal));
    }
    [Fact] public async Task AuditFailureRollsBackDraftAndRoot()
    {
        keys.Fail=true;await Assert.ThrowsAnyAsync<Exception>(()=>service.SaveDraftAsync(principal,method,Guid.Empty,Valid(),"QA"));keys.Fail=false;using var db=Db();Assert.Empty(db.EqaCoverageRecords);Assert.Empty(db.EqaCoverageEntries);Assert.Empty(db.AuditLogs);
    }
    [Theory][InlineData("EQA")][InlineData("Methods")][InlineData("Quality")][InlineData("Documents")]
    public async Task PrintRevocationDuringRenderingBlocksPdfDelivery(string section)
    {
        await Save();await Approve();renderer.Before=()=>Change(async db=>(await db.RolePermissions.SingleAsync(r=>r.RoleId==role&&r.Section==section)).CanPrint=false).GetAwaiter().GetResult();
        await Assert.ThrowsAnyAsync<Exception>(()=>service.ExportAsync(principal,method));using var db=Db();Assert.DoesNotContain(db.AuditLogs,a=>a.Action=="EXPORT_EQA_COVERAGE_PDF");
    }
    [Fact] public async Task PdfHasCompleteHistoryPinnedSourcesAndExactAuditHash()
    {
        await Save();await Approve();await Save();await Approve();var pdf=await service.ExportAsync(principal,method);var text=string.Join("\n",pdf.Report.Sections.SelectMany(s=>s.Fields).Select(f=>f.Value));
        Assert.Contains("INF-EQA-QA",text);Assert.Contains("2.0",text);Assert.Contains("Revisor EQA SIMULACRO",text);Assert.DoesNotContain(Password,text);Assert.DoesNotContain("SECRET-NO-EXPORTAR",text);Assert.Equal(4,pdf.Report.Sections[1].Fields.Count);
        using var db=Db();var audit=Assert.Single(db.AuditLogs,a=>a.Action=="EXPORT_EQA_COVERAGE_PDF");Assert.Contains(Convert.ToHexString(SHA256.HashData(pdf.Bytes)),audit.Reason);
        var folder=Path.Combine(Directory.GetCurrentDirectory(),"..","..","..","..","..","scratch","eqa-coverage-qa");Directory.CreateDirectory(folder);File.WriteAllBytes(Path.Combine(folder,"expediente-simulacro.pdf"),pdf.Bytes);
    }
    [Fact] public async Task BodyRendersNativeAssessmentsWithoutActivatingCoverage()
    {
        var services=new ServiceCollection();services.AddLogging();services.AddSingleton(service);services.AddSingleton<AuthenticationStateProvider>(new Authentication(principal));services.AddSingleton<IJSRuntime>(new Js());
        await using var provider=services.BuildServiceProvider();await using var html=new HtmlRenderer(provider,provider.GetRequiredService<ILoggerFactory>());
        var markup=System.Net.WebUtility.HtmlDecode(await html.Dispatcher.InvokeAsync(async()=>(await html.RenderComponentAsync<QMSFlowDoc.Web.Components.Pages.EqaCoverageContent>()).ToHtmlString()));
        Assert.Contains("MET-COB-01",markup);Assert.Contains("No calculable",markup);Assert.Contains("Sin evaluación aprobada",markup);Assert.DoesNotContain("Incidencia:",markup);
        var auth=typeof(QMSFlowDoc.Web.Components.Pages.EqaCoverage).GetCustomAttributes(typeof(Microsoft.AspNetCore.Authorization.AuthorizeAttribute),true);Assert.Single(auth);
    }
    [Fact] public async Task RootIdentityChangeAndMissingWholeLedgerAreDetected()
    {
        await Save();
        using(var cmd=connection.CreateCommand()){cmd.CommandText="UPDATE EqaCoverageRecords SET MethodId=$method";cmd.Parameters.AddWithValue("$method",other.ToString());cmd.ExecuteNonQuery();}
        await Assert.ThrowsAsync<DocumentWorkflowException>(()=>service.ReadAsync(principal));
    }
    [Fact] public async Task AuditWriteFailurePreventsPdfDelivery()
    {
        await Save();await Approve();renderer.Before=()=>keys.Fail=true;await Assert.ThrowsAnyAsync<Exception>(()=>service.ExportAsync(principal,method));keys.Fail=false;
        using var db=Db();Assert.DoesNotContain(db.AuditLogs,a=>a.Action=="EXPORT_EQA_COVERAGE_PDF");
    }
    [Fact] public async Task SourceProgramScopeChangesRetainRequirementButRemoveCoverage()
    {
        await Save(Valid(EqaCoverageRoute.EQA));await Approve();await Change(async db=>(await db.EQAMappings.SingleAsync()).Panel="Otro panel");
        var card=await Card();Assert.True(card.ClassificationCurrent);Assert.False(card.Covered);
    }
    [Fact] public async Task FutureApprovalIsNotBackdatedAndNewRecordsUseUniqueMethodIdentity()
    {
        var f=Valid();f.ValidFrom=new(2026,11,1);await Save(f);await Approve();var c=await Card();Assert.NotNull(c.Approval);Assert.False(c.ClassificationCurrent);Assert.False(c.Covered);Assert.Equal(clock.Utc.UtcDateTime.Ticks,c.Approval!.RecordedUtc.Ticks);
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(()=>service.SaveDraftAsync(principal,method,Guid.Empty,Valid(),"Alta duplicada QA"));using var db=Db();Assert.Single(db.EqaCoverageRecords);
    }
    [Fact] public async Task UnknownMethodStatusBlocksLocalPercentRatherThanInflatingIt()
    {
        await Save();await Approve();await Change(async db=>(await db.Methods.SingleAsync(m=>m.Id==other)).Status=(MethodStatus)99);
        var v=await service.ReadAsync(principal);Assert.Equal(0,v.Unclassified);Assert.Equal(1,v.UnknownMethodStatuses);Assert.Null(v.LocalPercentage);
    }
    private sealed class Authentication(ClaimsPrincipal p):AuthenticationStateProvider{public override Task<AuthenticationState> GetAuthenticationStateAsync()=>Task.FromResult(new AuthenticationState(p));}
    private sealed class Js:IJSRuntime{public ValueTask<T> InvokeAsync<T>(string id,object?[]?args)=>ValueTask.FromResult(default(T)!);public ValueTask<T> InvokeAsync<T>(string id,CancellationToken ct,object?[]?args)=>ValueTask.FromResult(default(T)!);}
    private sealed class Keys:IAuditIntegrityKeyProvider{public bool Fail;public byte[] PrimaryKey=>Fail?throw new InvalidOperationException("QA key failure"):Enumerable.Repeat((byte)91,32).ToArray();public IReadOnlyList<byte[]> VerificationKeys=>new[]{PrimaryKey};}
    private sealed class Factory(DbContextOptions<QmsDbContext> o,Keys k):IDbContextFactory<QmsDbContext>{public QmsDbContext CreateDbContext()=>new(o,k);}
    private sealed class Clock:TimeProvider{public DateTimeOffset Utc=new(2026,10,29,12,0,0,TimeSpan.Zero);public override DateTimeOffset GetUtcNow()=>Utc;}
    private sealed class Renderer:IEqaIndicatorRenderer{public Action? Before;public int Calls;public byte[] Render(ControlledRecordReport r){Calls++;Before?.Invoke();return new ControlledRecordPdfService().Create(r);}}
    private sealed class Storage:IDocumentStorageService
    {
        public byte[] Bytes=Encoding.UTF8.GetBytes("Evidencia SIMULACRO sin validez operativa");public int Reads;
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

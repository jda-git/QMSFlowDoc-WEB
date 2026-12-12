using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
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
public sealed class EqaRoundReviewTests:IDisposable
{
    private const string Password="Only-QA-NotReal123!";
    private readonly SqliteConnection connection=new("Data Source=:memory:");
    private readonly DbContextOptions<QmsDbContext> options;private readonly QmsDbContext identity;private readonly UserManager<ApplicationUser> users;
    private readonly Guid actor=Guid.NewGuid(),role=Guid.NewGuid(),program=Guid.NewGuid(),good=Guid.NewGuid(),bad=Guid.NewGuid(),ne=Guid.NewGuid(),undated=Guid.NewGuid(),future=Guid.NewGuid(),doc=Guid.NewGuid(),version=Guid.NewGuid();
    private readonly ClaimsPrincipal principal;private readonly Keys keys=new();private readonly Storage storage=new();private readonly Clock clock=new();private readonly Renderer renderer=new();private readonly EqaRoundReviewService service;
    public EqaRoundReviewTests()
    {
        connection.Open();options=new DbContextOptionsBuilder<QmsDbContext>().UseSqlite(connection).Options;identity=new(options,keys);identity.Database.EnsureCreated();
        users=new(new UserStore<ApplicationUser,ApplicationRole,QmsDbContext,Guid>(identity),Options.Create(new IdentityOptions()),new PasswordHasher<ApplicationUser>(),[],[],new UpperInvariantLookupNormalizer(),new IdentityErrorDescriber(),null!,NullLogger<UserManager<ApplicationUser>>.Instance);
        Assert.True(users.CreateAsync(new(){Id=actor,UserName="qa-"+actor,FullName="Revisor ronda SIMULACRO",IsActive=true},Password).GetAwaiter().GetResult().Succeeded);
        identity.Roles.Add(new(){Id=role,Name="Revisor QA",NormalizedName="REVISOR QA"});identity.UserRoles.Add(new(){UserId=actor,RoleId=role});
        foreach(var s in new[]{"EQA","Quality","Documents"})identity.RolePermissions.Add(new(){RoleId=role,Section=s,CanRead=true,CanEdit=true,CanApprove=true,CanPrint=true});
        identity.SystemSettings.Add(new(){Key="Laboratory.OrganizationName",Value="CENTRO EVALUABILIDAD SIMULACRO"});
        identity.Documents.Add(new(){Id=doc,DocCode="INF-EVAL-QA",Title="Evidencia de ronda SIMULACRO",Status=DocumentStatus.APPROVED,NextReviewDue=new(2027,1,1)});
        identity.DocumentVersions.Add(new(){Id=version,DocumentId=doc,VersionLabel="1.0",IsCurrent=true,ApprovedByUserId=actor,ApprovalDate=new(2026,1,1),EffectiveFrom=new(2026,1,2),Sha256=Convert.ToHexString(SHA256.HashData(storage.Bytes)),LocalFilePath="QA-no-real",FileName="evidencia.pdf"});
        identity.EQAPrograms.Add(new(){Id=program,InternalCode="EQA-RONDA-QA",Name="Programa QA",Status=EQAStatus.HISTORICAL});
        void R(Guid id,int number,DateTime? receipt,EQAPerformance outcome,EQARoundStatus status=EQARoundStatus.EVALUATED,int year=2026)=>identity.EQARounds.Add(new(){Id=id,ProgramId=program,RoundNumber=number,Year=year,ExternalCode="R-QA-"+number,RealReceiptDate=receipt,GlobalOutcome=outcome,Status=status,InternalEvaluationDate=receipt?.AddDays(1),InternalNotes="NOTA-NO-EXPORTAR",ReportFilePath="RUTA-NO-EXPORTAR",GlobalScore=12345});
        R(good,1,new(2026,6,1),EQAPerformance.ACCEPTABLE_WITH_OBSERVATIONS,year:2025);R(bad,2,new(2026,6,10),EQAPerformance.UNSATISFACTORY);R(ne,3,new(2026,6,11),EQAPerformance.NOT_EVALUABLE);R(undated,4,null,EQAPerformance.PENDING_REVIEW,EQARoundStatus.PENDING_RECEIPT);R(future,5,new(2026,11,1),EQAPerformance.PENDING_REVIEW,EQARoundStatus.PLANNED);
        identity.SaveChanges();principal=new(new ClaimsIdentity(new[]{new Claim(ClaimTypes.NameIdentifier,actor.ToString())},"QA"));service=new(new Factory(options,keys),users,storage,clock,keys,renderer);
    }
    private QmsDbContext Db()=>new(options,keys);
    private async Task Change(Func<QmsDbContext,Task> f){await using var db=Db();await f(db);await db.SaveChangesAsync();}
    private async Task<EqaRoundReviewCard> Card(Guid id,bool archived=false)=>(await service.ReadAsync(principal,2026,archived)).Rows.Single(c=>c.RoundId==id);
    private EqaRoundReviewForm Valid()=>new(){Participation=EqaParticipation.PARTICIPATED,Evaluability=EqaEvaluability.EVALUABLE,CriteriaAndAssessment="Criterios y evaluación documentada QA",EvidenceAndExecution="Registro de ejecución/participación verificado QA",EvidenceVersionId=version,EvidenceChecked=true};
    private EqaRoundReviewForm NotEvaluable(){var f=Valid();f.Evaluability=EqaEvaluability.NOT_EVALUABLE;f.NonEvaluableCause=EqaReviewCause.MATERIAL_UNSUITABLE;f.NonEvaluableReason="Material inadecuado documentado QA";f.FollowUpReferences="Seguimiento NC QA, sin duplicar CAPA";return f;}
    private EqaRoundReviewForm NotReceived(){var f=Valid();f.Participation=EqaParticipation.NOT_PARTICIPATED;f.Evaluability=EqaEvaluability.UNREVIEWED;f.NonParticipationCause=EqaReviewCause.MATERIAL_NOT_RECEIVED;f.NonParticipationReason="Proveedor acredita no recepción QA";f.FollowUpReferences="Seguimiento QA";return f;}
    private async Task Save(Guid id,EqaRoundReviewForm? f=null)=>await service.SaveDraftAsync(principal,id,(await Card(id)).Token,f??Valid(),"Alta/cambio QA");
    private async Task Approve(Guid id)=>await service.ApproveAsync(principal,id,(await Card(id)).Token,Password,"Revisión documentada QA");
    private async Task Complete(){await Save(good);await Approve(good);await Save(bad);await Approve(bad);await Save(ne,NotEvaluable());await Approve(ne);await Save(undated,NotReceived());await Approve(undated);}
    [Fact]public async Task InitialViewUsesReceiptAndInfersNoParticipationOrExclusion()
    {
        var v=await service.ReadAsync(principal,2026);Assert.Equal(3,v.Summary.Received);Assert.Equal(3,v.Summary.Unreviewed);Assert.Equal(1,v.Summary.UnresolvedUndatedAll);Assert.Equal(1,v.Summary.Future);Assert.Equal(0,v.Summary.NonParticipation);Assert.Null(v.Summary.Percentage);Assert.Equal(2025,v.Rows.Single(c=>c.RoundId==good).StoredYear);
        Assert.Equal(0,(await service.ReadAsync(principal,2025)).Summary.Received);using var db=Db();Assert.Empty(db.EqaRoundReviewRecords);Assert.Empty(db.AuditLogs);
    }
    [Fact]public async Task DraftIsNotDecisionAndApprovalDoesNotChangeSource()
    {
        using var before=Db();var raw=await before.EQARounds.AsNoTracking().SingleAsync(r=>r.Id==good);await Save(good);Assert.False((await Card(good)).Current);await Approve(good);var c=await Card(good);Assert.True(c.Current);Assert.Equal(2,c.History.Count);Assert.Contains("INF-EVAL-QA",c.Approval!.SourcesJson);Assert.Equal(1,storage.Reads);
        using var db=Db();var after=await db.EQARounds.AsNoTracking().SingleAsync(r=>r.Id==good);Assert.Equal(raw.Status,after.Status);Assert.Equal(raw.GlobalOutcome,after.GlobalOutcome);Assert.Equal(raw.Year,after.Year);Assert.Empty(db.QualityIndicators);
    }
    [Fact]public async Task CompleteReconciliationSeparatesNonEvaluableAndSatisfactory()
    {
        await Complete();var n=(await service.ReadAsync(principal,2026)).Summary;Assert.Equal(2,n.Evaluable);Assert.Equal(1,n.NotEvaluable);Assert.Equal(1,n.Satisfactory);Assert.Equal(1,n.Unsatisfactory);Assert.Equal(0,n.Unreviewed);Assert.Equal(1,n.JustifiedNotReceivedAll);Assert.Equal(50m,n.Percentage);
    }
    [Fact]public async Task NonParticipationCanBeEvaluableAndUnsatisfactoryNotAnExclusion()
    {
        var f=Valid();f.Participation=EqaParticipation.NOT_PARTICIPATED;f.NonParticipationCause=EqaReviewCause.TECHNICAL;f.NonParticipationReason="No se participó: fallo técnico QA";f.FollowUpReferences="Seguimiento QA";await Save(bad,f);await Approve(bad);var n=(await service.ReadAsync(principal,2026)).Summary;Assert.Equal(1,n.NonParticipation);Assert.Equal(1,n.Unsatisfactory);Assert.Equal(0,n.NotEvaluable);
    }
    [Theory][InlineData(0)][InlineData(1)][InlineData(2)]
    public async Task EvaluatedOutcomesCannotBeExcludedViaLocalReview(int type)
    {
        if(type>0)await Change(async db=>(await db.EQARounds.SingleAsync(r=>r.Id==bad)).GlobalOutcome=type==1?EQAPerformance.SATISFACTORY:EQAPerformance.ACCEPTABLE);
        await Save(bad,NotEvaluable());await Assert.ThrowsAsync<DocumentWorkflowException>(()=>Approve(bad));Assert.Null((await Card(bad)).Approval);
    }
    [Fact]public async Task PendingResultRemainsInDenominatorButBlocksPercent()
    {
        await Complete();await Change(async db=>{var r=await db.EQARounds.SingleAsync(r=>r.Id==bad);r.GlobalOutcome=EQAPerformance.PENDING_REVIEW;r.Status=EQARoundStatus.RECEIVED;r.InternalEvaluationDate=null;});await Save(bad);await Approve(bad);var n=(await service.ReadAsync(principal,2026)).Summary;Assert.Equal(2,n.Evaluable);Assert.Equal(1,n.PendingResult);Assert.Equal(0,n.Unsatisfactory);Assert.Null(n.Percentage);
    }
    [Fact]public async Task UnknownMissingReceiptBlocksInsteadOfImputingYear()
    {
        await Save(good);await Approve(good);await Save(bad);await Approve(bad);await Save(ne,NotEvaluable());await Approve(ne);Assert.Null((await service.ReadAsync(principal,2026)).Summary.Percentage);await Save(undated,NotReceived());await Approve(undated);Assert.Equal(50m,(await service.ReadAsync(principal,2026)).Summary.Percentage);
    }
    [Fact]public async Task UndatedRowsOfEveryStoredYearAreVisibleForReconciliation()
    {
        await Change(async db=>(await db.EQARounds.SingleAsync(r=>r.Id==undated)).Year=2019);var v=await service.ReadAsync(principal,2026);Assert.Contains(v.Rows,r=>r.RoundId==undated&&r.StoredYear==2019);Assert.Equal(3,v.Summary.Received);
    }
    [Fact]public async Task OutcomeOrDateChangeMakesReviewStaleWithoutDeletingOriginal()
    {
        await Save(good);await Approve(good);var original=(await Card(good)).Approval!.Id;await Change(async db=>(await db.EQARounds.SingleAsync(r=>r.Id==good)).GlobalOutcome=EQAPerformance.UNSATISFACTORY);var c=await Card(good);Assert.False(c.Current);Assert.Equal(original,c.Approval!.Id);Assert.Contains("ACCEPTABLE_WITH_OBSERVATIONS",EqaRoundReviewService.Describe(c.Approval));
    }
    [Fact]public async Task SourceReceiptAddedLaterDoesNotReuseNonReceiptJustification()
    {
        await Save(undated,NotReceived());await Approve(undated);await Change(async db=>(await db.EQARounds.SingleAsync(r=>r.Id==undated)).RealReceiptDate=new(2026,6,15));var c=await Card(undated);Assert.False(c.Current);Assert.Equal(4,(await service.ReadAsync(principal,2026)).Summary.Received);
    }
    [Fact]public async Task WrongPasswordAndStaleTokenCannotApprove()
    {
        await Save(good);var old=(await Card(good)).Token;await Save(good);await Assert.ThrowsAsync<DbUpdateConcurrencyException>(()=>service.ApproveAsync(principal,good,old,Password,"QA"));var current=(await Card(good)).Token;await Assert.ThrowsAsync<DocumentWorkflowException>(()=>service.ApproveAsync(principal,good,current,"wrong","QA"));Assert.Null((await Card(good)).Approval);
    }
    [Fact]public async Task SubsequentDraftAndApprovalKeepAllPreviousEntries()
    {
        await Save(good);await Approve(good);var original=(await Card(good)).Approval!.Id;await Save(good);Assert.Equal(original,(await Card(good)).Approval!.Id);await Approve(good);Assert.Equal(4,(await Card(good)).History.Count);
    }
    [Fact]public async Task WithdrawalRequiresActualAdminAndDoesNotReactivateOlderReview()
    {
        await Save(good);await Approve(good);await Save(good);await Approve(good);var token=(await Card(good)).Token;
        var forged=new ClaimsPrincipal(new ClaimsIdentity(principal.Claims.Append(new Claim(ClaimTypes.Role,"Administrador")),"QA"));await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>service.WithdrawAsync(forged,good,token,Password,"QA"));
        await Change(async db=>(await db.Roles.SingleAsync()).Name="Administrador");await service.WithdrawAsync(principal,good,token,Password,"Retirada por error QA");var c=await Card(good);Assert.Null(c.Approval);Assert.Equal(5,c.History.Count);Assert.False(c.Current);
    }
    [Theory][InlineData("EQA")][InlineData("Quality")][InlineData("Documents")]
    public async Task RevokedReadsBlockReadWriteAndExport(string section)
    {
        await Change(async db=>(await db.RolePermissions.SingleAsync(r=>r.Section==section)).CanRead=false);await Assert.ThrowsAnyAsync<Exception>(()=>service.ReadAsync(principal,2026));await Assert.ThrowsAnyAsync<Exception>(()=>service.SaveDraftAsync(principal,good,Guid.Empty,Valid(),"QA"));await Assert.ThrowsAnyAsync<Exception>(()=>service.ExportAsync(principal,good,2026));Assert.Equal(0,renderer.Calls);
    }
    [Fact]public async Task NoMethodsPermissionIsRequiredButApprovePermissionIs()
    {
        await Save(good);await Change(async db=>(await db.RolePermissions.SingleAsync(r=>r.Section=="EQA")).CanApprove=false);await Assert.ThrowsAnyAsync<Exception>(()=>Approve(good));await Save(good);Assert.False((await service.ReadAsync(principal,2026)).CanApprove);
    }
    [Fact]public async Task InactiveBlockedAndAnonymousAccountsCannotRead()
    {
        await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>service.ReadAsync(new(),2026));await Change(async db=>(await db.Users.SingleAsync()).IsActive=false);await Assert.ThrowsAnyAsync<Exception>(()=>service.ReadAsync(principal,2026));await Change(async db=>{var u=await db.Users.SingleAsync();u.IsActive=true;u.LockoutEnabled=true;u.LockoutEnd=DateTimeOffset.UtcNow.AddHours(1);});await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>service.ReadAsync(principal,2026));
    }
    [Theory][InlineData(0)][InlineData(1)][InlineData(2)][InlineData(3)]
    public async Task ApproveRejectsUnknownIncompleteAndFutureInput(int kind)
    {
        var f=Valid();if(kind==0)f.Participation=EqaParticipation.UNKNOWN;if(kind==1)f.EvidenceChecked=false;if(kind==2)f.CriteriaAndAssessment="";var id=kind==3?future:good;await Save(id,f);await Assert.ThrowsAsync<DocumentWorkflowException>(()=>Approve(id));
    }
    [Fact]public async Task DeclaredNonParticipationCannotContradictActualSubmission()
    {
        await Change(async db=>(await db.EQARounds.SingleAsync(r=>r.Id==bad)).RealSubmissionDate=new(2026,6,10));var f=NotReceived();f.Evaluability=EqaEvaluability.EVALUABLE;await Save(bad,f);await Assert.ThrowsAsync<DocumentWorkflowException>(()=>Approve(bad));
    }
    [Fact]public async Task NeitherFreeTextNorReceiptAbsenceCanExcludeKnownFailure()
    {
        await Change(async db=>(await db.EQARounds.SingleAsync(r=>r.Id==bad)).RealReceiptDate=null);await Save(bad,NotReceived());await Assert.ThrowsAsync<DocumentWorkflowException>(()=>Approve(bad));Assert.Equal(2,(await service.ReadAsync(principal,2026)).Summary.UnresolvedUndatedAll);
    }
    [Fact]public async Task EvidenceBytesAndDocumentVersionAreVerified()
    {
        await Save(good);storage.Bytes=Encoding.UTF8.GetBytes("ALTERADO");await Assert.ThrowsAsync<DocumentWorkflowException>(()=>Approve(good));storage.Bytes=Encoding.UTF8.GetBytes("Evidencia EQA SIMULACRO");await Approve(good);await Change(async db=>(await db.DocumentVersions.SingleAsync()).IsCurrent=false);Assert.False((await Card(good)).Current);
    }
    [Fact]public async Task ArchivedRowsCannotBeUsedToInflateRateOrEdited()
    {
        await Complete();await Change(async db=>(await db.EQARounds.SingleAsync(r=>r.Id==bad)).IsDeleted=true);var v=await service.ReadAsync(principal,2026);Assert.DoesNotContain(v.Rows,c=>c.RoundId==bad);Assert.Equal(1,v.Summary.ArchivedReceived);Assert.Null(v.Summary.Percentage);await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>service.ReadAsync(principal,2026,true));
        await Change(async db=>(await db.Roles.SingleAsync()).Name="Administrador");Assert.NotEmpty((await service.ExportAsync(principal,bad,2026,true)).Bytes);var token=(await Card(bad,true)).Token;await Assert.ThrowsAsync<DocumentWorkflowException>(()=>service.SaveDraftAsync(principal,bad,token,Valid(),"QA"));
    }
    [Fact]public async Task DeletingOrChangingHistoryIsBlockedAndSqlTamperingDetected()
    {
        await Save(good);using(var db=Db()){var e=await db.EqaRoundReviewEntries.SingleAsync();e.Reason="ALTERADO";await Assert.ThrowsAsync<InvalidOperationException>(()=>db.SaveChangesAsync());}
        using(var cmd=connection.CreateCommand()){cmd.CommandText="DELETE FROM EqaRoundReviewEntries";cmd.ExecuteNonQuery();}await Assert.ThrowsAsync<DocumentWorkflowException>(()=>service.ReadAsync(principal,2026));
    }
    [Fact]public async Task AuditFailureRollsBackDraftAndRoot()
    {
        keys.Fail=true;await Assert.ThrowsAnyAsync<Exception>(()=>service.SaveDraftAsync(principal,good,Guid.Empty,Valid(),"QA"));keys.Fail=false;using var db=Db();Assert.Empty(db.EqaRoundReviewRecords);Assert.Empty(db.EqaRoundReviewEntries);Assert.Empty(db.AuditLogs);
    }
    [Theory][InlineData("EQA")][InlineData("Quality")][InlineData("Documents")]
    public async Task RevokedPrintDuringRenderBlocksDelivery(string section)
    {
        await Save(good);await Approve(good);renderer.Before=()=>Change(async db=>(await db.RolePermissions.SingleAsync(r=>r.Section==section)).CanPrint=false).GetAwaiter().GetResult();await Assert.ThrowsAnyAsync<Exception>(()=>service.ExportAsync(principal,good,2026));using var db=Db();Assert.DoesNotContain(db.AuditLogs,a=>a.Action=="EXPORT_EQA_ROUND_REVIEW_PDF");
    }
    [Fact]public async Task PdfPreservesAllEntriesAndAuditsExactBytesWithoutSecrets()
    {
        await Save(good);await Approve(good);await Save(good);await Approve(good);var result=await service.ExportAsync(principal,good,2026);var text=string.Join("\n",result.Report.Sections.SelectMany(s=>s.Fields).Select(f=>f.Value));Assert.Contains("INF-EVAL-QA",text);Assert.Contains("Revisor ronda SIMULACRO",text);Assert.Equal(4,result.Report.Sections[1].Fields.Count);foreach(var forbidden in new[]{Password,"NOTA-NO-EXPORTAR","RUTA-NO-EXPORTAR","PasswordHash"})Assert.DoesNotContain(forbidden,text);
        using var db=Db();Assert.Contains(Convert.ToHexString(SHA256.HashData(result.Bytes)),Assert.Single(db.AuditLogs,a=>a.Action=="EXPORT_EQA_ROUND_REVIEW_PDF").Reason);Assert.True((await AuditChainIntegrityService.VerifyAsync(db,keys)).IsValid);
        var dir=Path.Combine(Directory.GetCurrentDirectory(),"..","..","..","..","..","scratch","eqa-round-review-qa");Directory.CreateDirectory(dir);await File.WriteAllBytesAsync(Path.Combine(dir,"ronda-simulacro.pdf"),result.Bytes);
    }
    [Fact]public async Task BodyRendersNoAutomaticDecisionAndRouteRequiresAuthentication()
    {
        var s=new ServiceCollection();s.AddLogging();s.AddSingleton(service);s.AddSingleton<AuthenticationStateProvider>(new Authentication(principal));s.AddSingleton<IJSRuntime>(new Js());await using var provider=s.BuildServiceProvider();await using var html=new HtmlRenderer(provider,provider.GetRequiredService<ILoggerFactory>());
        var text=System.Net.WebUtility.HtmlDecode(await html.Dispatcher.InvokeAsync(async()=>(await html.RenderComponentAsync<QMSFlowDoc.Web.Components.Pages.EqaRoundReviewsContent>()).ToHtmlString()));Assert.Contains("EQA-RONDA-QA",text);Assert.Contains("No calculable",text);Assert.DoesNotContain("Incidencia:",text);Assert.Single(typeof(QMSFlowDoc.Web.Components.Pages.EqaRoundReviews).GetCustomAttributes(typeof(Microsoft.AspNetCore.Authorization.AuthorizeAttribute),true));
    }
    [Fact]public async Task RoundChangeBetweenDraftAndApprovalRequiresFreshReview()
    {
        await Save(good);await Change(async db=>(await db.EQARounds.SingleAsync(r=>r.Id==good)).GlobalOutcome=EQAPerformance.UNSATISFACTORY);await Assert.ThrowsAsync<DocumentWorkflowException>(()=>Approve(good));await Save(good);await Approve(good);Assert.True((await Card(good)).Current);
    }
    [Fact]public async Task ArchivedUndatedCannotHideUnresolvedPopulation()
    {
        await Complete();await Change(async db=>(await db.EQARounds.SingleAsync(r=>r.Id==undated)).IsDeleted=true);var n=(await service.ReadAsync(principal,2026)).Summary;Assert.Equal(1,n.ArchivedReceived);Assert.Null(n.Percentage);
    }
    [Fact]public async Task NonParticipationCannotContradictSatisfactorySource()
    {
        var f=NotReceived();f.Evaluability=EqaEvaluability.EVALUABLE;await Save(good,f);await Assert.ThrowsAsync<DocumentWorkflowException>(()=>Approve(good));
    }
    [Fact]public async Task AuditFailureDuringPdfRenderingPreventsDelivery()
    {
        await Save(good);await Approve(good);renderer.Before=()=>keys.Fail=true;await Assert.ThrowsAnyAsync<Exception>(()=>service.ExportAsync(principal,good,2026));keys.Fail=false;using var db=Db();Assert.DoesNotContain(db.AuditLogs,a=>a.Action=="EXPORT_EQA_ROUND_REVIEW_PDF");
    }
    private sealed class Keys:IAuditIntegrityKeyProvider{public bool Fail;public byte[] PrimaryKey=>Fail?throw new InvalidOperationException("QA key failure"):Enumerable.Repeat((byte)93,32).ToArray();public IReadOnlyList<byte[]> VerificationKeys=>new[]{PrimaryKey};}
    private sealed class Factory(DbContextOptions<QmsDbContext> o,Keys k):IDbContextFactory<QmsDbContext>{public QmsDbContext CreateDbContext()=>new(o,k);}
    private sealed class Clock:TimeProvider{public override DateTimeOffset GetUtcNow()=>new(2026,10,30,12,0,0,TimeSpan.Zero);}
    private sealed class Renderer:IEqaIndicatorRenderer{public Action? Before;public int Calls;public byte[] Render(ControlledRecordReport r){Calls++;Before?.Invoke();return new ControlledRecordPdfService().Create(r);}}
    private sealed class Authentication(ClaimsPrincipal p):AuthenticationStateProvider{public override Task<AuthenticationState> GetAuthenticationStateAsync()=>Task.FromResult(new AuthenticationState(p));}
    private sealed class Js:IJSRuntime{public ValueTask<T> InvokeAsync<T>(string id,object?[]?args)=>ValueTask.FromResult(default(T)!);public ValueTask<T> InvokeAsync<T>(string id,CancellationToken ct,object?[]?args)=>ValueTask.FromResult(default(T)!);}
    private sealed class Storage:IDocumentStorageService
    {
        public byte[] Bytes=Encoding.UTF8.GetBytes("Evidencia EQA SIMULACRO");public int Reads;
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

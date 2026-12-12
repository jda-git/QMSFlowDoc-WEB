using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using QMSFlowDoc.Application.Services.Documents;
using QMSFlowDoc.Domain.Entities;
using QMSFlowDoc.Domain.Identity;
using QMSFlowDoc.DocumentStorage;
using QMSFlowDoc.Infrastructure.Auditing;
using QMSFlowDoc.Infrastructure.Persistence;
using QMSFlowDoc.Web.Services;

namespace QMSFlowDoc.Tests.Compliance;

public sealed partial class CriticalActivityTests:IDisposable
{
    private const string Password="QA-Critical-Only-NotReal157!";
    private readonly SqliteConnection connection=new("Data Source=:memory:");private readonly DbContextOptions<QmsDbContext> options;private readonly QmsDbContext identity;private readonly UserManager<ApplicationUser> users;
    private readonly Guid actor=Guid.NewGuid(),role=Guid.NewGuid(),primary=Guid.NewGuid(),backup=Guid.NewGuid(),person=Guid.NewGuid(),other=Guid.NewGuid(),auth=Guid.NewGuid(),comp=Guid.NewGuid(),doc=Guid.NewGuid(),version=Guid.NewGuid();
    private readonly Keys keys=new();private readonly Storage storage=new();private readonly Renderer renderer=new();private readonly ClaimsPrincipal principal;private readonly CriticalActivityService service;
    public CriticalActivityTests()
    {
        connection.Open();options=new DbContextOptionsBuilder<QmsDbContext>().UseSqlite(connection).Options;identity=new(options,keys);identity.Database.EnsureCreated();users=new(new UserStore<ApplicationUser,ApplicationRole,QmsDbContext,Guid>(identity),Options.Create(new IdentityOptions()),new PasswordHasher<ApplicationUser>(),[],[],new UpperInvariantLookupNormalizer(),new IdentityErrorDescriber(),null!,NullLogger<UserManager<ApplicationUser>>.Instance);
        foreach(var u in new[]{new ApplicationUser{Id=actor,UserName="quality.qa",FullName="Calidad SIMULACRO",IsActive=true},new(){Id=person,UserName="primary.qa",FullName="Titular SIMULACRO",IsActive=true},new(){Id=other,UserName="backup.qa",FullName="Suplente SIMULACRO",IsActive=true}})Assert.True(users.CreateAsync(u,Password).GetAwaiter().GetResult().Succeeded);
        identity.Roles.Add(new(){Id=role,Name="Calidad QA",NormalizedName="CALIDAD QA"});identity.UserRoles.Add(new(){UserId=actor,RoleId=role});foreach(var section in new[]{"Staff","Documents"})identity.RolePermissions.Add(new(){RoleId=role,Section=section,CanRead=true,CanEdit=true,CanApprove=true,CanPrint=true});
        identity.SystemSettings.Add(new(){Key="Laboratory.OrganizationName",Value="LABORATORIO I09 SIMULACRO"});identity.StaffProfiles.AddRange(new(){Id=primary,UserId=person},new(){Id=backup,UserId=other});
        identity.CompetencyCatalogs.Add(new(){Id=comp,Code="COMP-CIT-QA",Name="Interpretación citometría QA",IsActive=true});identity.AuthorizationCatalogs.Add(new(){Id=auth,Code="AUTH-CIT-QA",Name="Validación técnica QA",RequiresCompetency=true,ValidityMonths=12});identity.AuthorizationRequiredCompetencies.Add(new(){AuthorizationId=auth,CompetencyId=comp});
        foreach(var staff in new[]{primary,backup}){identity.StaffAuthorizations.Add(new(){StaffId=staff,AuthorizationId=auth,GrantedByUserId=actor,GrantedAt=new(2026,1,1),ValidFrom=new(2026,1,1),ValidUntil=new(2027,1,1),CreatedAt=new(2026,1,1),UpdatedAt=new(2026,1,1)});identity.CompetencyEvaluations.Add(new(){StaffId=staff,CompetencyId=comp,EvaluatorStaffId=actor,EvaluationDate=new(2026,1,1),CreatedAt=new(2026,1,2),Outcome="PASS",ValidUntil=new(2027,1,1),NextDueDate=new(2027,1,1)});}
        identity.Documents.Add(new(){Id=doc,DocCode="MATRIZ-CRIT-QA",Title="Matriz institucional SIMULACRO",Status=DocumentStatus.APPROVED,NextReviewDue=new(2027,1,1)});identity.DocumentVersions.Add(new(){Id=version,DocumentId=doc,VersionLabel="1.0",IsCurrent=true,ApprovedByUserId=actor,ApprovalDate=new(2026,1,1),EffectiveFrom=new(2026,1,2),LocalFilePath="QA-only",Sha256=Convert.ToHexString(SHA256.HashData(storage.Bytes))});identity.SaveChanges();principal=new(new ClaimsIdentity(new[]{new Claim(ClaimTypes.NameIdentifier,actor.ToString())},"QA"));service=new(new Factory(options,keys),users,storage,new Clock(),keys,renderer);
    }
    private QmsDbContext Db()=>new(options,keys);
    private async Task Change(Func<QmsDbContext,Task> work){await using var db=Db();await work(db);await db.SaveChangesAsync();}
    private CriticalActivityForm Requirement()=>new(){Code="ACT-CIT-QA-001",Name="Validación de inmunofenotipo QA",ScopeAndCriticality="Paneles hematológicos; validar alcance técnico con procedimiento y matriz QA",AuthorizationId=auth,MinimumPeople=2,DistinctBackupRequired=true,PrimaryStaffId=primary,BackupStaffId=backup,EffectiveFrom=new(2026,10,1),ReviewDue=new(2027,10,1),EvidenceVersionId=version,FollowUpAndOwner="Calidad QA, cotejo trimestral de dotación real"};
    private async Task Register(CriticalActivityForm? f=null){var v=await service.ReadAsync(principal);var r=v.Activities.SingleOrDefault();await service.RecordAsync(principal,r?.Id,r?.Token??Guid.Empty,CriticalActivityService.Fingerprint(v),CriticalActivityKind.REQUIREMENT_RECORDED,f??Requirement(),Password,"Requisito documental QA");}
    private Task Admin()=>Change(async db=>(await db.Roles.SingleAsync()).Name="Administrador");
    private async Task Retire(){var v=await service.ReadAsync(principal);var r=Assert.Single(v.Activities);await service.RecordAsync(principal,r.Id,r.Token,CriticalActivityService.Fingerprint(v),CriticalActivityKind.RETIRED,new(){EvidenceVersionId=version,FollowUpAndOwner="Retirada por cambio de cartera QA, conservar historia"},Password,"Motivo de retirada QA");}
    [Fact]public async Task RequirementPreservesNominalSourcesWithoutGrantingAuthorityOrCalculatingI09()
    {
        await Register();var v=await service.ReadAsync(principal);var c=Assert.Single(v.Activities);Assert.True(c.DefinitionCurrent);Assert.Equal(2,c.NominalPeople);Assert.All(c.People,x=>Assert.True(x.NominalEvidence));Assert.Contains(c.Gaps,x=>x.Contains("disponibilidad real"));using var db=Db();Assert.Single(db.CriticalActivityRecords);Assert.Single(db.CriticalActivityEntries);Assert.Equal(2,await db.StaffAuthorizations.CountAsync());Assert.Equal(2,await db.CompetencyEvaluations.CountAsync());Assert.Empty(db.QualityIndicators);Assert.Equal(2,await db.AuditLogs.CountAsync());
    }
    [Theory][InlineData("PASS")][InlineData("COMPETENTE")][InlineData("APTO")]
    public async Task SupportedPositiveEncodingsAreExplicit(string outcome){await Change(async db=>{foreach(var e in await db.CompetencyEvaluations.ToListAsync())e.Outcome=outcome;});await Register();Assert.Equal(2,Assert.Single((await service.ReadAsync(principal)).Activities).NominalPeople);}
    [Theory][InlineData("FAIL")][InlineData("CONDITIONAL")][InlineData("NO_COMPETENTE")][InlineData("EN_FORMACION")][InlineData("UNKNOWN")]
    public async Task LatestNonPositiveEvaluationDoesNotFallBackToOlderPass(string outcome)
    {
        await Change(db=>{db.CompetencyEvaluations.Add(new(){StaffId=primary,CompetencyId=comp,EvaluationDate=new(2026,10,1),CreatedAt=new(2026,10,2),EvaluatorStaffId=actor,Outcome=outcome,ValidUntil=new(2027,1,1)});return Task.CompletedTask;});await Register();var c=Assert.Single((await service.ReadAsync(principal)).Activities);Assert.Equal(1,c.NominalPeople);Assert.Contains(c.People.Single(p=>p.StaffId==primary).Details,x=>x.Contains("no se reutiliza otra anterior"));
    }
    [Theory][InlineData(0)][InlineData(1)][InlineData(2)][InlineData(3)][InlineData(4)][InlineData(5)]
    public async Task MissingExpiredFutureOrAmbiguousEvaluationsRemainGaps(int issue)
    {
        await Change(async db=>{var e=await db.CompetencyEvaluations.SingleAsync(e=>e.StaffId==primary);switch(issue){case 0:e.ValidUntil=null;e.NextDueDate=null;break;case 1:e.ValidUntil=new(2026,10,30,12,0,0);break;case 2:e.NextDueDate=new(2026,10,29);break;case 3:e.EvaluationDate=new(2027,1,1);break;case 4:e.EvaluatorStaffId=null;break;case 5:db.CompetencyEvaluations.Add(new(){StaffId=primary,CompetencyId=comp,EvaluationDate=e.EvaluationDate,CreatedAt=new(2026,1,1),EvaluatorStaffId=actor,Outcome="PASS",ValidUntil=new(2027,1,1)});break;}});await Register();Assert.Equal(1,Assert.Single((await service.ReadAsync(principal)).Activities).NominalPeople);
    }
    [Theory][InlineData(0)][InlineData(1)][InlineData(2)][InlineData(3)][InlineData(4)][InlineData(5)]
    public async Task AuthorizationStatusDatesAndOverlapsCannotBeSilentlyAccepted(int issue)
    {
        await Change(async db=>{var g=await db.StaffAuthorizations.SingleAsync(g=>g.StaffId==primary);switch(issue){case 0:g.Status="REVOCADA";break;case 1:g.ValidUntil=new(2026,10,30,12,0,0);break;case 2:g.ValidFrom=new(2027,1,1);break;case 3:g.ValidUntil=null;break;case 4:g.GrantedByUserId=null;break;case 5:db.StaffAuthorizations.Add(new(){StaffId=primary,AuthorizationId=auth,GrantedByUserId=actor,GrantedAt=new(2026,2,1),ValidFrom=new(2026,2,1),ValidUntil=new(2027,1,1)});break;}});await Register();Assert.Equal(1,Assert.Single((await service.ReadAsync(principal)).Activities).NominalPeople);
    }
    [Fact]public async Task LaterRevokedGrantDoesNotResurrectOldGrant()
    {
        await Change(db=>{db.StaffAuthorizations.Add(new(){StaffId=primary,AuthorizationId=auth,GrantedByUserId=actor,GrantedAt=new(2026,9,1),ValidFrom=new(2026,9,1),ValidUntil=new(2027,1,1),Status="REVOCADA"});return Task.CompletedTask;});await Register();Assert.Equal(1,Assert.Single((await service.ReadAsync(principal)).Activities).NominalPeople);
    }
    [Fact]public async Task NoCompetencyMappingIsVisibleAsConfigurationGapNotAutomaticPermission()
    {
        await Change(async db=>db.AuthorizationRequiredCompetencies.Remove(await db.AuthorizationRequiredCompetencies.SingleAsync()));await Register();var c=Assert.Single((await service.ReadAsync(principal)).Activities);Assert.False(c.DefinitionCurrent);Assert.Equal(0,c.NominalPeople);Assert.Contains(c.Gaps,x=>x.Contains("incompleta"));
    }
    [Fact]public async Task CatalogChangeNeverSilentlyAdoptsRelaxedRequirements()
    {
        await Register();await Change(async db=>{db.AuthorizationRequiredCompetencies.Remove(await db.AuthorizationRequiredCompetencies.SingleAsync());});var c=Assert.Single((await service.ReadAsync(principal)).Activities);Assert.False(c.DefinitionCurrent);Assert.Equal(0,c.NominalPeople);Assert.Single(System.Text.Json.JsonSerializer.Deserialize<CriticalActivitySource>(c.History[0].SourceJson)!.Competencies);Assert.Contains(c.Gaps,x=>x.Contains("cambiada"));
    }
    [Fact]public async Task InactiveStaffAndDuplicateProfilesCannotIncreasePersonCount()
    {
        await Register();await Change(async db=>(await db.StaffProfiles.SingleAsync(s=>s.Id==backup)).IsActive=false);Assert.Equal(1,Assert.Single((await service.ReadAsync(principal)).Activities).NominalPeople);await Change(db=>{db.StaffProfiles.Add(new(){Id=Guid.NewGuid(),UserId=person});return Task.CompletedTask;});Assert.Equal(0,Assert.Single((await service.ReadAsync(principal)).Activities).NominalPeople);
    }
    [Fact]public async Task TwoProfilesOfSamePersonCannotBePrimaryAndBackup()
    {
        var duplicate=Guid.NewGuid();await Change(db=>{db.StaffProfiles.Add(new(){Id=duplicate,UserId=person});return Task.CompletedTask;});var f=Requirement();f.BackupStaffId=duplicate;await Assert.ThrowsAsync<DocumentWorkflowException>(()=>Register(f));using var db=Db();Assert.Empty(db.CriticalActivityRecords);
    }
    [Theory][InlineData(0)][InlineData(1)][InlineData(2)][InlineData(3)][InlineData(4)][InlineData(5)][InlineData(6)][InlineData(7)]
    public async Task InvalidRequirementsAreRejectedWithoutDraftOrPartialHistory(int issue)
    {
        var f=Requirement();switch(issue){case 0:f.Code="bad code";break;case 1:f.Name="";break;case 2:f.ScopeAndCriticality="";break;case 3:f.MinimumPeople=0;break;case 4:f.EffectiveFrom=new(2027,1,1);break;case 5:f.ReviewDue=null;break;case 6:f.EvidenceVersionId=null;break;case 7:f.PrimaryStaffId=f.BackupStaffId;break;}await Assert.ThrowsAsync<DocumentWorkflowException>(()=>Register(f));using var db=Db();Assert.Empty(db.CriticalActivityRecords);Assert.Empty(db.CriticalActivityEntries);
    }
    [Fact]public async Task MissingAssignmentsRemainVisibleAndDoNotBecomeOrganizationAssignments()
    {
        var f=Requirement();f.PrimaryStaffId=null;f.BackupStaffId=null;await Register(f);var c=Assert.Single((await service.ReadAsync(principal)).Activities);Assert.Equal(2,c.NominalPeople);Assert.Contains(c.Gaps,x=>x.Contains("Titular técnico sin"));Assert.Contains(c.Gaps,x=>x.Contains("Suplencia distinta"));using var db=Db();Assert.Empty(db.OrganizationAssignments);
    }
    [Fact]public async Task NewRevisionKeepsHistoryAndRetirementNeverReactivatesPreviousRequirement()
    {
        await Register();var f=Requirement();f.MinimumPeople=3;await Register(f);await Assert.ThrowsAsync<UnauthorizedAccessException>(Retire);await Admin();await Retire();var c=Assert.Single((await service.ReadAsync(principal)).Activities);Assert.True(c.Retired);Assert.Equal(3,c.History.Count);Assert.Equal(0,c.NominalPeople);Assert.Equal(3,c.Requirement.MinimumPeople);await Change(async db=>(await db.Roles.SingleAsync()).Name="Calidad QA");await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>Register());await Admin();await Register();Assert.False(Assert.Single((await service.ReadAsync(principal)).Activities).Retired);
    }
    [Fact]public async Task CodeIsUniqueAndImmutableAcrossRevisions()
    {
        await Register();var f=Requirement();f.Code="ACT-OTHER";await Assert.ThrowsAsync<DocumentWorkflowException>(()=>Register(f));var v=await service.ReadAsync(principal);await Assert.ThrowsAsync<DocumentWorkflowException>(()=>service.RecordAsync(principal,null,Guid.Empty,CriticalActivityService.Fingerprint(v),CriticalActivityKind.REQUIREMENT_RECORDED,Requirement(),Password,"Duplicado QA"));
    }
    [Theory][InlineData("Staff",false)][InlineData("Documents",false)][InlineData("Staff",true)]
    public async Task CurrentPermissionsAreRequired(string section,bool approve)
    {
        await Change(async db=>{var p=await db.RolePermissions.SingleAsync(p=>p.Section==section);if(approve)p.CanApprove=false;else p.CanRead=false;});await Assert.ThrowsAnyAsync<Exception>(()=>Register());using var db=Db();Assert.Empty(db.CriticalActivityRecords);
    }
    [Fact]public async Task AnonymousLockedOrWrongPasswordCannotCreateRequirement()
    {
        await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>service.ReadAsync(new ClaimsPrincipal()));var v=await service.ReadAsync(principal);await Assert.ThrowsAsync<DocumentWorkflowException>(()=>service.RecordAsync(principal,null,Guid.Empty,CriticalActivityService.Fingerprint(v),CriticalActivityKind.REQUIREMENT_RECORDED,Requirement(),"wrong","QA"));await Change(async db=>{var u=await db.Users.SingleAsync(u=>u.Id==actor);u.LockoutEnabled=true;u.LockoutEnd=DateTimeOffset.UtcNow.AddHours(1);});await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>service.ReadAsync(principal));
    }
    [Theory][InlineData(0)][InlineData(1)][InlineData(2)]
    public async Task EvidenceMustBeApprovedCurrentAndMatchBytes(int issue)
    {
        await Change(async db=>{if(issue==0)(await db.Documents.SingleAsync()).Status=DocumentStatus.DRAFT;if(issue==1)(await db.DocumentVersions.SingleAsync()).IsCurrent=false;if(issue==2)storage.Bytes=[9,9,9];});await Assert.ThrowsAsync<DocumentWorkflowException>(()=>Register());using var db=Db();Assert.Empty(db.CriticalActivityRecords);
    }
    [Fact]public async Task StaleSourceAndStaleRevisionAreRejected()
    {
        var v=await service.ReadAsync(principal);await Change(async db=>(await db.AuthorizationCatalogs.SingleAsync()).Name="Cambio fuente QA");await Assert.ThrowsAsync<DbUpdateConcurrencyException>(()=>service.RecordAsync(principal,null,Guid.Empty,CriticalActivityService.Fingerprint(v),CriticalActivityKind.REQUIREMENT_RECORDED,Requirement(),Password,"QA"));await Register();v=await service.ReadAsync(principal);var old=Assert.Single(v.Activities);await Register();var current=await service.ReadAsync(principal);await Assert.ThrowsAsync<DbUpdateConcurrencyException>(()=>service.RecordAsync(principal,old.Id,old.Token,CriticalActivityService.Fingerprint(current),CriticalActivityKind.REQUIREMENT_RECORDED,Requirement(),Password,"QA"));
    }
    [Theory][InlineData(0)][InlineData(1)][InlineData(2)][InlineData(3)]
    public async Task AuthenticatedHistoryAndHeadDetectSqlTampering(int issue)
    {
        await Register();using(var db=Db()){var e=await db.CriticalActivityEntries.SingleAsync();e.Reason="Cambio";await Assert.ThrowsAsync<InvalidOperationException>(()=>db.SaveChangesAsync());}using var command=connection.CreateCommand();command.CommandText=issue switch{0=>"UPDATE CriticalActivityEntries SET Reason='SQL'",1=>"DELETE FROM CriticalActivityEntries",2=>"UPDATE CriticalActivityRecords SET Code='SQL'",_=>"UPDATE CriticalActivityRecords SET RevisionToken='00000000-0000-0000-0000-000000000000'"};command.ExecuteNonQuery();await Assert.ThrowsAnyAsync<Exception>(()=>service.ReadAsync(principal));
    }
    [Fact]public async Task AuditFailureRollsBackRequirementAndCannotDeliverPdf()
    {
        keys.FailSigning=true;await Assert.ThrowsAnyAsync<Exception>(()=>Register());keys.FailSigning=false;using(var db=Db()){Assert.Empty(db.CriticalActivityRecords);Assert.Empty(db.CriticalActivityEntries);Assert.Empty(db.AuditLogs);}await Register();renderer.Before=()=>keys.FailSigning=true;await Assert.ThrowsAnyAsync<Exception>(()=>service.ExportAsync(principal));keys.FailSigning=false;using var check=Db();Assert.DoesNotContain(check.AuditLogs,a=>a.Action=="EXPORT_CRITICAL_ACTIVITY_PDF");
    }
    [Theory][InlineData("Staff")][InlineData("Documents")]
    public async Task RevokedPrintPermissionDuringRenderPreventsDelivery(string section)
    {
        await Register();renderer.Before=()=>Change(async db=>(await db.RolePermissions.SingleAsync(p=>p.Section==section)).CanPrint=false).GetAwaiter().GetResult();await Assert.ThrowsAnyAsync<Exception>(()=>service.ExportAsync(principal));using var db=Db();Assert.DoesNotContain(db.AuditLogs,a=>a.Action=="EXPORT_CRITICAL_ACTIVITY_PDF");
    }
    [Fact]public async Task SourceOrHistoryChangeDuringPdfPreventsStaleDelivery()
    {
        await Register();renderer.Before=()=>Change(async db=>(await db.StaffAuthorizations.FirstAsync()).Status="REVOCADA").GetAwaiter().GetResult();await Assert.ThrowsAsync<DbUpdateConcurrencyException>(()=>service.ExportAsync(principal));using var db=Db();Assert.DoesNotContain(db.AuditLogs,a=>a.Action=="EXPORT_CRITICAL_ACTIVITY_PDF");
    }
    [Fact]public async Task NativePdfContainsRequirementPeopleHistoryAndAuditHashWithoutCredentials()
    {
        await Register();var v=await service.ReadAsync(principal);var pdf=await service.ExportAsync(principal,v.Activities.Single().Id,CriticalActivityService.Fingerprint(v));var text=string.Join("\n",pdf.Report.Sections.SelectMany(s=>s.Fields).Select(f=>f.Label+"\n"+f.Value));Assert.Contains("MATRIZ-CRIT-QA",text);Assert.Contains("Titular SIMULACRO",text);Assert.Contains("COMP-CIT-QA",text);Assert.Contains("no indicador I-09",pdf.Report.Status);Assert.DoesNotContain(Password,text);Assert.DoesNotContain("%",text);using var db=Db();Assert.Contains(Convert.ToHexString(SHA256.HashData(pdf.Bytes)),Assert.Single(db.AuditLogs,a=>a.Action=="EXPORT_CRITICAL_ACTIVITY_PDF").Reason);Assert.Empty(db.QualityIndicators);var dir=Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(),"..","..","..","..","..","scratch","critical-activities-qa"));Directory.CreateDirectory(dir);await File.WriteAllBytesAsync(Path.Combine(dir,"actividad-critica-simulacro.pdf"),pdf.Bytes);
    }
    [Fact]public async Task HtmlAndRouteRequireAuthorizationWithoutClaimingCoverage()
    {
        await Register();var registrations=new ServiceCollection();registrations.AddLogging();registrations.AddSingleton(service);registrations.AddSingleton<AuthenticationStateProvider>(new Authentication(principal));registrations.AddSingleton<IJSRuntime>(new Js());await using var provider=registrations.BuildServiceProvider();await using var html=new HtmlRenderer(provider,provider.GetRequiredService<ILoggerFactory>());var text=System.Net.WebUtility.HtmlDecode(await html.Dispatcher.InvokeAsync(async()=>(await html.RenderComponentAsync<QMSFlowDoc.Web.Components.Pages.CriticalActivitiesContent>()).ToHtmlString()));Assert.Contains("ACT-CIT-QA-001",text);Assert.Contains("No es disponibilidad ni porcentaje I-09",text);Assert.DoesNotContain("Incidencia:",text);Assert.Single(typeof(QMSFlowDoc.Web.Components.Pages.CriticalActivities).GetCustomAttributes(typeof(Microsoft.AspNetCore.Authorization.AuthorizeAttribute),true));
    }
    [Theory][InlineData(false)][InlineData(true)]
    public async Task UnknownOrFutureRecordedEvaluationCannotHideBehindOldPass(bool future)
    {
        await Change(db=>{db.CompetencyEvaluations.Add(new(){StaffId=primary,CompetencyId=comp,EvaluatorStaffId=actor,EvaluationDate=new(2026,10,1),CreatedAt=future?new(2027,1,1):new(2026,10,2),Status=future?"ACTIVO":"DESCONOCIDO",Outcome="FAIL",ValidUntil=new(2027,1,1)});return Task.CompletedTask;});await Register();Assert.Equal(1,Assert.Single((await service.ReadAsync(principal)).Activities).NominalPeople);
    }
    [Theory][InlineData(0)][InlineData(1)][InlineData(2)]
    public async Task DefinitionEvidenceExpiryAndAssignedIdentityChangesRequireReview(int change)
    {
        await Register();await Change(async db=>{if(change==0)(await db.Documents.SingleAsync()).NextReviewDue=new(2026,1,1);if(change==1)(await db.CompetencyCatalogs.SingleAsync()).IsActive=false;if(change==2)(await db.StaffProfiles.SingleAsync(s=>s.Id==backup)).UserId=actor;});var c=Assert.Single((await service.ReadAsync(principal)).Activities);Assert.False(c.DefinitionCurrent);Assert.Equal(0,c.NominalPeople);
    }
    [Fact]public async Task UnresolvedEvaluatorDoesNotBecomeNamedEvidence()
    {
        await Change(async db=>(await db.CompetencyEvaluations.SingleAsync(e=>e.StaffId==primary)).EvaluatorStaffId=Guid.NewGuid());await Register();var c=Assert.Single((await service.ReadAsync(principal)).Activities);Assert.Equal(1,c.NominalPeople);Assert.Contains(c.People.Single(p=>p.StaffId==primary).Details,x=>x.Contains("no localizado"));
    }
    [Fact]public async Task RetiredInventoryPdfKeepsAllRequirementsAndRetirementWithoutInventedNewMinimum()
    {
        await Register();var f=Requirement();f.MinimumPeople=3;await Register(f);await Admin();await Retire();var pdf=await service.ExportAsync(principal);var text=string.Join("\n",pdf.Report.Sections.SelectMany(s=>s.Fields).Select(f=>f.Label+"\n"+f.Value));Assert.Contains("sin nuevos requisitos",text);Assert.Contains("mínimo de personas distintas 3",text);Assert.DoesNotContain("mínimo de personas distintas 1",text);Assert.Contains("Historia 1",text);Assert.Contains("Historia 3",text);var dir=Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(),"..","..","..","..","..","scratch","critical-activities-qa"));Directory.CreateDirectory(dir);await File.WriteAllBytesAsync(Path.Combine(dir,"actividad-critica-retirada-simulacro.pdf"),pdf.Bytes);
    }
    private sealed class Factory(DbContextOptions<QmsDbContext> o,Keys k):IDbContextFactory<QmsDbContext>{public QmsDbContext CreateDbContext()=>new(o,k);}
    private sealed class Keys:IAuditIntegrityKeyProvider{public bool FailSigning;public byte[] PrimaryKey=>FailSigning?throw new InvalidOperationException("QA fallo de firma"):Enumerable.Repeat((byte)76,32).ToArray();public IReadOnlyList<byte[]> VerificationKeys=>new[]{Enumerable.Repeat((byte)76,32).ToArray()};}
    private sealed class Clock:TimeProvider{public override DateTimeOffset GetUtcNow()=>new(2026,10,30,12,0,0,TimeSpan.Zero);}
    private sealed class Renderer:IQualityPdfRenderer{public Action? Before;public byte[] Render(ControlledRecordReport r){Before?.Invoke();return new ControlledRecordPdfService().Create(r);}}
    private sealed class Authentication(ClaimsPrincipal p):AuthenticationStateProvider{public override Task<AuthenticationState> GetAuthenticationStateAsync()=>Task.FromResult(new AuthenticationState(p));}
    private sealed class Js:IJSRuntime{public ValueTask<T> InvokeAsync<T>(string id,object?[]?args)=>ValueTask.FromResult(default(T)!);public ValueTask<T> InvokeAsync<T>(string id,CancellationToken ct,object?[]?args)=>ValueTask.FromResult(default(T)!);}
    private sealed class Storage:IDocumentStorageService
    {
        public byte[] Bytes=Encoding.UTF8.GetBytes("MATRIZ CRITICA SIMULACRO");public Task<Stream> ReadFileAsync(string p,CancellationToken ct=default)=>Task.FromResult<Stream>(new MemoryStream(Bytes));
        public Task<DocumentStorageResult> SaveFileAsync(Stream s,string f,string sub,CancellationToken ct=default)=>throw new NotSupportedException();public Task<bool> ArchiveFileAsync(string p,CancellationToken ct=default)=>throw new NotSupportedException();public Task<bool> FileExistsAsync(string p,CancellationToken ct=default)=>Task.FromResult(true);public Task<string> CalculateHashAsync(string p,CancellationToken ct=default)=>Task.FromResult(Convert.ToHexString(SHA256.HashData(Bytes)));public Task<string> CopyToLocalTempAsync(string p,CancellationToken ct=default)=>throw new NotSupportedException();public Task<FileMetadata?> GetMetadataAsync(string p,CancellationToken ct=default)=>Task.FromResult<FileMetadata?>(null);public Task CreateFolderStructureAsync(CancellationToken ct=default)=>Task.CompletedTask;
    }
    public void Dispose(){users.Dispose();identity.Dispose();connection.Dispose();}
}

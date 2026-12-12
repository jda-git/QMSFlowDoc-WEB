using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using PdfSharp.Pdf.IO;
using QMSFlowDoc.Application.Services.Documents;
using QMSFlowDoc.DocumentStorage;
using QMSFlowDoc.Domain.Entities;
using QMSFlowDoc.Domain.Identity;
using QMSFlowDoc.Infrastructure.Auditing;
using QMSFlowDoc.Infrastructure.Persistence;
using QMSFlowDoc.Infrastructure.Services.Identity;
using QMSFlowDoc.Web.Services;

namespace QMSFlowDoc.Tests.Compliance;

public sealed class RetentionTests:IDisposable
{
    private const string Password="QA-Only-NoRealCredential123!";
    private readonly SqliteConnection connection=new("Data Source=:memory:");
    private readonly DbContextOptions<QmsDbContext> options;
    private readonly QmsDbContext identityDb;
    private readonly UserManager<ApplicationUser> users;
    private readonly ApplicationUser owner=Account("owner.qa"),administrator=Account("admin.qa"),reader=Account("reader.qa");
    private readonly ClaimsPrincipal qp,ap,rp;
    private readonly Guid ownerStaff=Guid.NewGuid(),version=Guid.NewGuid(),document=Guid.NewGuid(),qualityRole=Guid.NewGuid();
    private readonly RetentionService service;
    private readonly Storage storage=new();
    public RetentionTests()
    {
        connection.Open();options=new DbContextOptionsBuilder<QmsDbContext>().UseSqlite(connection).Options;identityDb=new(options,new Keys());identityDb.Database.EnsureCreated();
        users=new(new UserStore<ApplicationUser,ApplicationRole,QmsDbContext,Guid>(identityDb),Options.Create(new IdentityOptions()),new PasswordHasher<ApplicationUser>(),[],[],new UpperInvariantLookupNormalizer(),new IdentityErrorDescriber(),null!,NullLogger<UserManager<ApplicationUser>>.Instance);
        foreach(var u in new[]{owner,administrator,reader})Assert.True(users.CreateAsync(u,Password).GetAwaiter().GetResult().Succeeded);
        var qr=new ApplicationRole("Responsable calidad"){Id=qualityRole,NormalizedName="RESPONSABLE CALIDAD"};var ar=new ApplicationRole("Administrador"){Id=Guid.NewGuid(),NormalizedName="ADMINISTRADOR"};var tr=new ApplicationRole("Técnico"){Id=Guid.NewGuid(),NormalizedName="TÉCNICO"};identityDb.Roles.AddRange(qr,ar,tr);
        foreach(var pair in new[]{(owner,qr),(administrator,ar),(reader,tr)}){identityDb.UserRoles.Add(new IdentityUserRole<Guid>{UserId=pair.Item1.Id,RoleId=pair.Item2.Id});identityDb.StaffProfiles.Add(new(){Id=pair.Item1==owner?ownerStaff:Guid.NewGuid(),UserId=pair.Item1.Id,PositionTitle=pair.Item2.Name});}
        foreach(var r in new[]{qr,ar,tr})foreach(var s in new[]{"Documents","Retention"})identityDb.RolePermissions.Add(new(){RoleId=r.Id,Section=s,CanRead=s=="Documents"||r.Id!=tr.Id,CanPrint=r.Id!=tr.Id,CanCreate=r.Id!=tr.Id,CanEdit=r.Id!=tr.Id,CanApprove=r.Id!=tr.Id});
        identityDb.Documents.Add(new(){Id=document,DocCode="PNT-QA-ARCHIVO",Title="Histórico SIMULACRO",Status=DocumentStatus.OBSOLETE,Versions=new(){new(){Id=version,VersionLabel="1.0",IsCurrent=true,CreatedAt=DateTime.UtcNow.AddYears(-3),CreatedByUserId=administrator.Id,ApprovedByUserId=owner.Id,ApprovalDate=DateTime.UtcNow.AddYears(-3).AddDays(1),EffectiveFrom=DateTime.UtcNow.AddYears(-3).AddDays(2),MimeType="application/pdf",FileName="historico.pdf",LocalFilePath="memory/historical.pdf",Sha256=Convert.ToHexString(SHA256.HashData(storage.Bytes))}}});identityDb.SaveChanges();
        qp=Principal(owner);ap=Principal(administrator);rp=Principal(reader);var factory=new Factory(options);service=new(factory,new ControlledRecordAccessService(factory,new PermissionService(identityDb,null!,users)),users,storage);
    }
    [Fact]
    public async Task DowngradeCannotDiscardConservationHistory()
    {var migration=new QMSFlowDoc.Infrastructure.Migrations.AddRetentionCustodyControl();var guard=Assert.Single(migration.DownOperations.OfType<Microsoft.EntityFrameworkCore.Migrations.Operations.SqlOperation>());await identityDb.Database.ExecuteSqlRawAsync(guard.Sql);await ApprovedRuleAsync();await Assert.ThrowsAsync<SqliteException>(()=>identityDb.Database.ExecuteSqlRawAsync(guard.Sql));Assert.Single(await service.RulesAsync(qp));}
    [Fact]
    public async Task ExpiredRecoveryEvidenceIsPreservedButDoesNotPermitDisposition()
    {var r=await ApprovedRuleAsync();var c=await CustodyAsync(r);var f=Recovery();f.OnDate=DateTime.Today.AddMonths(-13);f.NextCheckOn=f.OnDate.AddMonths(12);await service.RecordRecoveryAsync(qp,c.Id,c.RevisionToken,f,Password);c=await service.GetCaseAsync(qp,c.Id);Assert.True(RetentionService.LastRecovery(c)!.NextCheckOn<DateTime.Today);await Assert.ThrowsAsync<DocumentWorkflowException>(()=>AuthorizeAsync(c));}
    [Fact]
    public async Task HistoricalReadDoesNotReturnBytesChangedAfterInitialVerification()
    {var r=await ApprovedRuleAsync();var c=await CustodyAsync(r);storage.TamperOnRead=storage.Reads+2;await Assert.ThrowsAsync<DocumentWorkflowException>(()=>service.HistoricalFileAsync(qp,c.Id));Assert.False(await identityDb.AuditLogs.AnyAsync(a=>a.Action=="VIEW_HISTORICAL_SOURCE"));}
    [Fact]
    public async Task RestrictedCatalogDoesNotLeakToTechnicalAccounts()
    {Assert.Null(await service.AccessAsync(rp));await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>service.CasesAsync(rp));await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>service.SourcesAsync(rp));Assert.Single(await service.SourcesAsync(qp));}
    [Fact]
    public async Task NoRetentionPeriodIsInventedAndInstitutionalEvidenceIsRequired()
    {var p=Policy();p.Months=null;await Assert.ThrowsAsync<DocumentWorkflowException>(()=>SaveRuleAsync(p));p=Policy();p.InstitutionalApproval=new();var r=await SaveRuleAsync(p);await Assert.ThrowsAsync<DocumentWorkflowException>(()=>ApproveAsync(r));Assert.Equal(RetentionRuleStatus.DRAFT,(await service.GetRuleAsync(qp,r.Id)).Status);}
    [Fact]
    public async Task PolicyRequiresCurrentPasswordAndOwnerIdentityComesFromServer()
    {var p=Policy();p.OwnerName="Forged";p.OwnerUserId=administrator.Id;var r=await SaveRuleAsync(p);Assert.Equal(owner.Id,RetentionService.RuleData(r).OwnerUserId);await Assert.ThrowsAsync<DocumentWorkflowException>(()=>service.ApproveRuleAsync(qp,r.Id,r.RevisionToken,"QA evidencia","wrong"));Assert.Null((await service.GetRuleAsync(qp,r.Id)).ApprovedAt);}
    [Fact]
    public async Task ApprovedRuleIsImmutableAndRevisionPreservesOldCustodyDeadline()
    {var r=await ApprovedRuleAsync();var c=await CustodyAsync(r);var p=Policy(2);await Assert.ThrowsAsync<DocumentWorkflowException>(()=>service.SaveRuleAsync(qp,r.Id,r.RevisionToken,r.Code,p,DateTime.Today.AddYears(1),"QA no sobrescribir"));var next=await ApprovedRuleAsync(2);Assert.Equal(RetentionRuleStatus.SUPERSEDED,(await service.GetRuleAsync(qp,r.Id)).Status);Assert.Equal(c.RetainThrough,(await service.GetCaseAsync(qp,c.Id)).RetainThrough);Assert.Equal(next.Id,(await service.RulesAsync(qp)).Single(x=>x.Status==RetentionRuleStatus.APPROVED).Id);}
    [Fact]
    public async Task RuleReviewWithoutChangesPreservesDefinitionAndOriginalApproval()
    {var r=await ApprovedRuleAsync();await service.ReviewRuleAsync(qp,r.Id,r.RevisionToken,DateTime.Today.AddMonths(11),"QA vigente sin cambios",Evidence(),Password);var after=await service.GetRuleAsync(qp,r.Id);Assert.Equal(r.DataJson,after.DataJson);Assert.Equal(r.ApprovedAt,after.ApprovedAt);Assert.Equal(DateTime.Today.AddMonths(11),after.NextReviewOn);}
    [Fact]
    public async Task RuleRevisionApplicationCanExtendButNeverShorten()
    {var r=await ApprovedRuleAsync(2);var c=await CustodyAsync(r);var shorter=await ApprovedRuleAsync(1);await Assert.ThrowsAsync<DocumentWorkflowException>(()=>service.ApplyCurrentRuleAsync(qp,c.Id,c.RevisionToken,shorter.Id,"QA no reducir",Evidence(),Password));var longer=await ApprovedRuleAsync(3);await service.ApplyCurrentRuleAsync(qp,c.Id,c.RevisionToken,longer.Id,"QA ampliación aprobada",Evidence(),Password);var after=await service.GetCaseAsync(qp,c.Id);Assert.Equal(r.Id,after.InitialRuleId);Assert.Equal(longer.Id,after.RuleId);Assert.True(after.RetainThrough>c.RetainThrough);Assert.Contains(after.Actions,a=>a.Kind=="APPLY_EXTENDED_RULE");}
    [Fact]
    public async Task IndefiniteCustodyCannotBeConvertedToFiniteOrDisposed()
    {var p=Policy();p.Indefinite=true;p.Months=null;var r=await SaveRuleAsync(p);await ApproveAsync(r);r=await service.GetRuleAsync(qp,r.Id);var c=await CustodyAsync(r);await RecoveryAsync(c);c=await service.GetCaseAsync(qp,c.Id);await Assert.ThrowsAsync<DocumentWorkflowException>(()=>AuthorizeAsync(c));var finite=await ApprovedRuleAsync(1);await Assert.ThrowsAsync<DocumentWorkflowException>(()=>service.ApplyCurrentRuleAsync(qp,c.Id,c.RevisionToken,finite.Id,"QA no reducir indefinida",Evidence(),Password));}
    [Fact]
    public async Task DraftCustodyDoesNotMoveFilesAndDuplicateSourceIsRejected()
    {var r=await ApprovedRuleAsync();var c=await DraftCaseAsync(r);Assert.Null(c.CustodyConfirmedAt);Assert.Equal(0,storage.Mutations);await Assert.ThrowsAsync<DocumentWorkflowException>(()=>DraftCaseAsync(r));Assert.Single(await service.CasesAsync(qp));}
    [Fact]
    public async Task OperationalAndCandidateVersionsCannotBeArchivedAsHistorical()
    {var r=await ApprovedRuleAsync();await ChangeAsync(async db=>(await db.Documents.SingleAsync()).Status=DocumentStatus.APPROVED);await Assert.ThrowsAsync<DocumentWorkflowException>(()=>DraftCaseAsync(r));await ChangeAsync(async db=>{(await db.Documents.SingleAsync()).Status=DocumentStatus.OBSOLETE;(await db.DocumentVersions.SingleAsync()).IsCandidate=true;});await Assert.ThrowsAsync<DocumentWorkflowException>(()=>DraftCaseAsync(r));}
    [Fact]
    public async Task CustodyEvidenceAndExactFileIntegrityAreRequired()
    {var r=await ApprovedRuleAsync();var p=CaseForm();p.ArchiveEvidence=new();var c=await DraftCaseAsync(r,p);await Assert.ThrowsAsync<DocumentWorkflowException>(()=>ConfirmCustodyAsync(c));p=CaseForm();await service.SaveCaseAsync(qp,c.Id,c.RevisionToken,r.Id,p,"QA completar evidencia");c=await service.GetCaseAsync(qp,c.Id);storage.Bytes=new byte[]{1,2};await Assert.ThrowsAsync<DocumentWorkflowException>(()=>ConfirmCustodyAsync(c));Assert.Equal(RetentionCaseStatus.DRAFT,(await service.GetCaseAsync(qp,c.Id)).Status);}
    [Theory]
    [InlineData(RetentionHoldKind.LEGAL)][InlineData(RetentionHoldKind.AUDIT)][InlineData(RetentionHoldKind.INVESTIGATION)][InlineData(RetentionHoldKind.INCIDENT)][InlineData(RetentionHoldKind.CLINICAL_NEED)][InlineData(RetentionHoldKind.OTHER)]
    public async Task EveryActiveHoldBlocksDisposition(RetentionHoldKind kind)
    {var c=await ReadyAsync();await service.AddHoldAsync(qp,c.Id,c.RevisionToken,kind,"QA obligación comprobada",Password);c=await service.GetCaseAsync(qp,c.Id);await Assert.ThrowsAsync<DocumentWorkflowException>(()=>AuthorizeAsync(c));Assert.Contains("bloqueo",RetentionService.CaseStatus(c));}
    [Fact]
    public async Task DraftWithHoldCannotBeHiddenByEditingOrCancellation()
    {var r=await ApprovedRuleAsync();var c=await DraftCaseAsync(r);await service.AddHoldAsync(qp,c.Id,c.RevisionToken,RetentionHoldKind.AUDIT,"QA auditoría",Password);c=await service.GetCaseAsync(qp,c.Id);await Assert.ThrowsAsync<DocumentWorkflowException>(()=>service.SaveCaseAsync(qp,c.Id,c.RevisionToken,r.Id,CaseForm(),"QA no cambiar alcance"));await Assert.ThrowsAsync<DocumentWorkflowException>(()=>service.CancelDraftCaseAsync(qp,c.Id,c.RevisionToken,"QA no ocultar",Password));}
    [Fact]
    public async Task HoldReleaseRequiresEvidenceAndDoesNotRestorePriorAuthorization()
    {var c=await AuthorizedAsync();var auth=c.ActiveAuthorizationId!.Value;await service.AddHoldAsync(qp,c.Id,c.RevisionToken,RetentionHoldKind.LEGAL,"QA nuevo requerimiento",Password);c=await service.GetCaseAsync(qp,c.Id);Assert.Null(c.ActiveAuthorizationId);var h=Assert.Single(c.Holds);await Assert.ThrowsAsync<DocumentWorkflowException>(()=>service.ReleaseHoldAsync(qp,c.Id,c.RevisionToken,h.Id,"QA falta evidencia",new(),Password));await service.ReleaseHoldAsync(qp,c.Id,c.RevisionToken,h.Id,"QA levantamiento comprobado",Evidence(),Password);c=await service.GetCaseAsync(qp,c.Id);Assert.NotNull(c.Holds.Single().ReleasedAt);Assert.Null(c.ActiveAuthorizationId);await Assert.ThrowsAsync<DocumentWorkflowException>(()=>service.RecordExecutionAsync(qp,c.Id,c.RevisionToken,auth,Execution(),Password));}
    [Fact]
    public async Task MissingFailedOrExpiredRecoveryBlocksDisposition()
    {var r=await ApprovedRuleAsync();var c=await CustodyAsync(r);await Assert.ThrowsAsync<DocumentWorkflowException>(()=>AuthorizeAsync(c));var f=Recovery();f.Successful=false;f.IntegrityReadabilityAndAccessChecked=false;await service.RecordRecoveryAsync(qp,c.Id,c.RevisionToken,f,Password);c=await service.GetCaseAsync(qp,c.Id);await Assert.ThrowsAsync<DocumentWorkflowException>(()=>AuthorizeAsync(c));}
    [Fact]
    public async Task OlderRecoveryCannotLaunderNewerFailure()
    {var c=await ReadyAsync();var fail=Recovery();fail.Successful=false;await service.RecordRecoveryAsync(qp,c.Id,c.RevisionToken,fail,Password);c=await service.GetCaseAsync(qp,c.Id);var old=Recovery();old.OnDate=DateTime.Today.AddDays(-1);old.NextCheckOn=old.OnDate.AddMonths(11);await Assert.ThrowsAsync<DocumentWorkflowException>(()=>service.RecordRecoveryAsync(qp,c.Id,c.RevisionToken,old,Password));Assert.False(RetentionService.LastRecovery(await service.GetCaseAsync(qp,c.Id))!.Successful);}
    [Fact]
    public async Task RecoveryChangeRevokesAuthorizationEvenWhenRetestIsSuccessful()
    {var c=await AuthorizedAsync();await RecoveryAsync(c);c=await service.GetCaseAsync(qp,c.Id);Assert.Null(c.ActiveAuthorizationId);Assert.Equal(RetentionCaseStatus.IN_CUSTODY,c.Status);Assert.Contains(c.Actions,a=>a.Kind=="INVALIDATE_AUTHORIZATION_RECOVERY");}
    [Fact]
    public async Task ConservationDeadlineIsInclusiveAndCannotBeBypassedByOwner()
    {
        var today=DateTime.Today;
        // AddMonths is not invertible at month ends (31 Oct -> 30 Sep -> 30 Oct).
        // Build a real inclusive deadline of TODAY, rather than accidentally an expired case.
        var months=Enumerable.Range(1,48).First(m=>today.AddMonths(-m).AddMonths(m)==today);
        var r=await ApprovedRuleAsync(months);var p=CaseForm();p.PeriodFrom=p.PeriodTo=p.TriggerOn=today.AddMonths(-months);
        var c=await CustodyAsync(r,p);await RecoveryAsync(c);c=await service.GetCaseAsync(qp,c.Id);
        Assert.Equal(today,c.RetainThrough);await Assert.ThrowsAsync<DocumentWorkflowException>(()=>AuthorizeAsync(c));
    }
    [Fact]
    public async Task AdministratorCannotSubstituteForTheRequiredPersonalOwner()
    {var c=await ReadyAsync();await Assert.ThrowsAsync<DocumentWorkflowException>(()=>service.AuthorizeDispositionAsync(ap,c.Id,c.RevisionToken,Authorization(),Password));Assert.Null((await service.GetCaseAsync(qp,c.Id)).ActiveAuthorizationId);}
    [Fact]
    public async Task QmsOriginalCannotBeDeclaredDestroyedAndRemainsReadable()
    {var c=await ReadyAsync();var plan=Authorization();plan.Kind=RetentionDispositionKind.EXTERNAL_SECURE_DESTRUCTION;await Assert.ThrowsAsync<DocumentWorkflowException>(()=>service.AuthorizeDispositionAsync(qp,c.Id,c.RevisionToken,plan,Password));var historical=await service.HistoricalFileAsync(qp,c.Id);Assert.NotEqual(storage.Bytes,historical);using var parsed=PdfReader.Open(new MemoryStream(historical),PdfDocumentOpenMode.Import);Assert.True(parsed.PageCount>0);Assert.Equal(0,storage.Mutations);}
    [Fact]
    public async Task ManagedDocumentCannotBeHiddenInOrdinaryTrash()
    {var r=await ApprovedRuleAsync();await CustodyAsync(r);var docs=new QMSFlowDoc.Infrastructure.Services.Documents.DocumentService(identityDb,storage,users);await Assert.ThrowsAsync<DocumentWorkflowException>(()=>docs.DeleteDocumentAsync(document,owner.Id,"QA"));Assert.False((await identityDb.Documents.AsNoTracking().SingleAsync()).IsDeleted);}
    [Fact]
    public async Task ExecutionRequiresExactCurrentAuthorizationAndRealDate()
    {var c=await AuthorizedAsync();await Assert.ThrowsAsync<DocumentWorkflowException>(()=>service.RecordExecutionAsync(qp,c.Id,c.RevisionToken,Guid.NewGuid(),Execution(),Password));var f=Execution();f.ActivityOn=DateTime.Today.AddDays(-1);await Assert.ThrowsAsync<DocumentWorkflowException>(()=>service.RecordExecutionAsync(qp,c.Id,c.RevisionToken,c.ActiveAuthorizationId!.Value,f,Password));Assert.Null((await service.GetCaseAsync(qp,c.Id)).ExecutionJson);}
    [Fact]
    public async Task CorporateExecutionIsRecordedWithoutAnyFilesystemMutation()
    {var c=await AuthorizedAsync();await service.RecordExecutionAsync(qp,c.Id,c.RevisionToken,c.ActiveAuthorizationId!.Value,Execution(),Password);c=await service.GetCaseAsync(qp,c.Id);Assert.Equal(RetentionCaseStatus.EXTERNAL_ACTION_RECORDED,c.Status);Assert.NotNull(c.ExecutionJson);Assert.Null(c.ActiveAuthorizationId);Assert.Equal(0,storage.Mutations);await Assert.ThrowsAsync<DocumentWorkflowException>(()=>service.RecordExecutionAsync(qp,c.Id,c.RevisionToken,Guid.NewGuid(),Execution(),Password));await using var db=new QmsDbContext(options,new Keys());Assert.True((await AuditChainIntegrityService.VerifyAsync(db,new Keys())).IsValid);}
    [Fact]
    public async Task ExternalDestructionMayBeDocumentedOnlyWithCorporateEvidence()
    {var r=await ApprovedRuleAsync();var p=CaseForm();p.DocumentVersionId=null;p.OriginModule="Repositorio externo QA";p.OriginalReference="Lote externo SIMULACRO, sin datos";var c=await CustodyAsync(r,p);await RecoveryAsync(c);c=await service.GetCaseAsync(qp,c.Id);var auth=Authorization();auth.Kind=RetentionDispositionKind.EXTERNAL_SECURE_DESTRUCTION;await service.AuthorizeDispositionAsync(qp,c.Id,c.RevisionToken,auth,Password);c=await service.GetCaseAsync(qp,c.Id);var f=Execution();f.CorporateActionConfirmed=false;await Assert.ThrowsAsync<DocumentWorkflowException>(()=>service.RecordExecutionAsync(qp,c.Id,c.RevisionToken,c.ActiveAuthorizationId!.Value,f,Password));f=Execution();await service.RecordExecutionAsync(qp,c.Id,c.RevisionToken,c.ActiveAuthorizationId!.Value,f,Password);Assert.Equal(0,storage.Mutations);}
    [Fact]
    public async Task SupersededRuleBlocksDispositionUntilExplicitNonShorteningReassessment()
    {var c=await ReadyAsync();var next=await ApprovedRuleAsync(2);await Assert.ThrowsAsync<DocumentWorkflowException>(()=>AuthorizeAsync(c));await service.ApplyCurrentRuleAsync(qp,c.Id,c.RevisionToken,next.Id,"QA política revisada, plazo ampliado",Evidence(),Password);c=await service.GetCaseAsync(qp,c.Id);await AuthorizeAsync(c);Assert.NotNull((await service.GetCaseAsync(qp,c.Id)).ActiveAuthorizationId);}
    [Fact]
    public async Task FailedExecutionRollsBackStatusAndAudit()
    {var c=await AuthorizedAsync();await identityDb.Database.ExecuteSqlRawAsync("CREATE TRIGGER QA_BlockDisposition BEFORE UPDATE ON RetentionCases WHEN NEW.Status=3 BEGIN SELECT RAISE(ABORT,'QA failure'); END;");await Assert.ThrowsAsync<DbUpdateException>(()=>service.RecordExecutionAsync(qp,c.Id,c.RevisionToken,c.ActiveAuthorizationId!.Value,Execution(),Password));var after=await service.GetCaseAsync(qp,c.Id);Assert.Equal(RetentionCaseStatus.DISPOSITION_AUTHORIZED,after.Status);Assert.NotNull(after.ActiveAuthorizationId);Assert.Null(after.ExecutionJson);Assert.False(await identityDb.AuditLogs.AnyAsync(a=>a.Action=="RECORD_CORPORATE_DISPOSITION"));}
    [Fact]
    public async Task StaleRevisionAndInactiveOwnerAreRejected()
    {var c=await ReadyAsync();await Assert.ThrowsAsync<DbUpdateConcurrencyException>(()=>service.AddHoldAsync(qp,c.Id,Guid.NewGuid(),RetentionHoldKind.AUDIT,"QA token antiguo",Password));await ChangeAsync(async db=>(await db.StaffProfiles.SingleAsync(s=>s.Id==ownerStaff)).IsActive=false);await Assert.ThrowsAsync<DocumentWorkflowException>(()=>AuthorizeAsync(c));}
    [Fact]
    public async Task RuleCaseAndIndexPdfsAreGeneratedForVisualQa()
    {var r=await ApprovedRuleAsync();var c=await CustodyAsync(r);await RecoveryAsync(c);c=await service.GetCaseAsync(qp,c.Id);await service.AddHoldAsync(qp,c.Id,c.RevisionToken,RetentionHoldKind.AUDIT,"SIMULACRO: auditoría representativa, no eliminar",Password);c=await service.GetCaseAsync(qp,c.Id);var reports=new RetentionPdfService();var outputs=new Dictionary<string,byte[]>{["conservacion-regla.pdf"]=reports.Rule(await service.GetRuleAsync(qp,r.Id),"LABORATORIO QA - SIMULACRO"),["conservacion-expediente.pdf"]=reports.Case(c,"LABORATORIO QA - SIMULACRO"),["conservacion-listado.pdf"]=reports.List(await service.RulesAsync(qp),await service.CasesAsync(qp),"LABORATORIO QA - SIMULACRO","Solo política y expediente ficticios; con bloqueo de auditoría")};foreach(var pair in outputs){using var pdf=PdfReader.Open(new MemoryStream(pair.Value),PdfDocumentOpenMode.Import);Assert.True(pdf.PageCount>0);var dir=Environment.GetEnvironmentVariable("QMS_RETENTION_QA_DIR");if(!string.IsNullOrWhiteSpace(dir)){Directory.CreateDirectory(dir);await File.WriteAllBytesAsync(Path.Combine(dir,pair.Key),pair.Value);}}}
    private RetentionRuleData Policy(int months=1)=>new(){Category="Histórico documental QA",CriticalityAndScope="Calidad; SIMULACRO sin datos clínicos",Trigger="Retirada del documento, fecha comprobada",Months=months,Justification="PLAZO SOLO QA FICTICIO, no recomendación legal. Validar política del centro",Repository="Repositorio QA autorizado",AccessProfiles="Calidad y custodios QA autorizados",BackupAndRecoveryReference="INF-QA-004 configuración de ensayo",RecoveryProcedure="Recuperación representativa con integridad, legibilidad y acceso, evidencia corporativa",DispositionProcedure="Procedimiento corporativo QA, incluye derivados y soportes; QMS no ejecuta",OwnerStaffId=ownerStaff,InstitutionalApproval=Evidence()};
    private RetentionCaseData CaseForm()=>new(){OriginModule="Documentos",OriginalReference="PNT-QA-ARCHIVO / v1.0",DocumentVersionId=version,Inventory="Un PDF de ensayo histórico; no contiene pacientes",PeriodFrom=DateTime.Today.AddYears(-3),PeriodTo=DateTime.Today.AddYears(-2),Quantity=1,QuantityUnit="archivo PDF",TriggerOn=DateTime.Today.AddYears(-2),TriggerEvidence="QA acta de retirada simulada",RepositoriesAndDerivedCopies="Original QMS conservado; copia institucional de ensayo identificada",CustodyAndAccessEvidence="QA custodio y acceso comprobados, sin réplica real",ArchiveEvidence=Evidence()};
    private static RestrictedEvidenceReference Evidence()=>new(){Code="ANX-QA-CONSERVACION",Version="1.0",RepositoryReference="Repositorio QA restringido, no documento real",ApprovedBy="QA autoridades ficticias",ApprovedOn=DateTime.Today,Sha256=new string('A',64)};
    private static RetentionRecoveryData Recovery()=>new(){Successful=true,IntegrityReadabilityAndAccessChecked=true,ScopeAndApplicability="QA recuperación representativa aplicable al lote, sin operación real",ConclusionAndActions="QA integridad, legibilidad y acceso conformes",Evidence=Evidence(),NextCheckOn=DateTime.Today.AddMonths(11)};
    private static RetentionAuthorization Authorization()=>new(){Kind=RetentionDispositionKind.CUSTODY_TRANSFER,ValidThrough=DateTime.Today.AddDays(7),PlanMethodDestinationAndCopies="QA transferencia corporativa de custodia, original QMS intacto",NoOutstandingObligationsEvidence="QA comprobaciones legal/auditoría/investigación/incidencia/asistencial sin pendientes",NoLegalAuditInvestigationIncidentOrClinicalNeed=true};
    private static RetentionExecution Execution()=>new(){ExecutorAndOrganization="QA ejecutor corporativo ficticio",MethodDestinationAndCopies="QA transferencia con copias identificadas; originales QMS conservados",ResultAndVerification="QA constancia de ensayo, no ejecución física",Evidence=Evidence(),CorporateActionConfirmed=true};
    private async Task<RetentionRule> SaveRuleAsync(RetentionRuleData p)=>await service.GetRuleAsync(qp,await service.SaveRuleAsync(qp,Guid.Empty,Guid.Empty,"CONS-QA-001",p,DateTime.Today.AddYears(1),"SIMULACRO política, no aplicar en producción"));
    private Task ApproveAsync(RetentionRule r)=>service.ApproveRuleAsync(qp,r.Id,r.RevisionToken,"QA evidencia institucional ficticia comprobada",Password);
    private async Task<RetentionRule> ApprovedRuleAsync(int months=1){var r=await SaveRuleAsync(Policy(months));await ApproveAsync(r);return await service.GetRuleAsync(qp,r.Id);}
    private async Task<RetentionCase> DraftCaseAsync(RetentionRule r,RetentionCaseData? p=null)=>await service.GetCaseAsync(qp,await service.SaveCaseAsync(qp,Guid.Empty,Guid.Empty,r.Id,p??CaseForm(),"SIMULACRO custodia sin mover originales"));
    private Task ConfirmCustodyAsync(RetentionCase c)=>service.ConfirmCustodyAsync(qp,c.Id,c.RevisionToken,"QA archivo, legibilidad, acceso y copias comprobados",Password);
    private async Task<RetentionCase> CustodyAsync(RetentionRule r,RetentionCaseData? p=null){var c=await DraftCaseAsync(r,p);await ConfirmCustodyAsync(c);return await service.GetCaseAsync(qp,c.Id);}
    private Task RecoveryAsync(RetentionCase c)=>service.RecordRecoveryAsync(qp,c.Id,c.RevisionToken,Recovery(),Password);
    private async Task<RetentionCase> ReadyAsync(){var r=await ApprovedRuleAsync();var c=await CustodyAsync(r);await RecoveryAsync(c);return await service.GetCaseAsync(qp,c.Id);}
    private Task AuthorizeAsync(RetentionCase c)=>service.AuthorizeDispositionAsync(qp,c.Id,c.RevisionToken,Authorization(),Password);
    private async Task<RetentionCase> AuthorizedAsync(){var c=await ReadyAsync();await AuthorizeAsync(c);return await service.GetCaseAsync(qp,c.Id);}
    private async Task ChangeAsync(Func<QmsDbContext,Task> f){await using var db=new QmsDbContext(options,new Keys());await f(db);await db.SaveChangesAsync();}
    private static ApplicationUser Account(string name)=>new(){Id=Guid.NewGuid(),UserName=name,FullName=name+" SIMULACRO",IsActive=true};
    private static ClaimsPrincipal Principal(ApplicationUser u)=>new(new ClaimsIdentity(new[]{new Claim(ClaimTypes.NameIdentifier,u.Id.ToString()),new Claim(ClaimTypes.Name,u.UserName!)},"QA"));
    private sealed class Factory(DbContextOptions<QmsDbContext> options):IDbContextFactory<QmsDbContext>{public QmsDbContext CreateDbContext()=>new(options,new Keys());}
    private sealed class Keys:IAuditIntegrityKeyProvider{public byte[] PrimaryKey=>Enumerable.Repeat((byte)73,32).ToArray();public IReadOnlyList<byte[]> VerificationKeys=>new[]{PrimaryKey};}
    private sealed class Storage:IDocumentStorageService
    {
        public byte[] Bytes=new ControlledRecordPdfService().Create(new("SIMULACRO","PNT-QA","Fuente histórica de ensayo","Obsoleta QA","1.0","QA",new[]{new ControlledRecordSection("QA","Fuente",new[]{new ControlledRecordField("Contenido","Solo datos ficticios; conservar original para trazabilidad")})}));public int Mutations,Reads,TamperOnRead;
        public Task<Stream> ReadFileAsync(string path,CancellationToken ct=default){Reads++;if(Reads==TamperOnRead)Bytes=new byte[]{1,2,3};return Task.FromResult<Stream>(new MemoryStream(Bytes));}public Task<DocumentStorageResult> SaveFileAsync(Stream s,string f,string sub,CancellationToken ct=default){Mutations++;throw new NotSupportedException();}public Task<bool> ArchiveFileAsync(string p,CancellationToken ct=default){Mutations++;throw new NotSupportedException();}public Task<bool> FileExistsAsync(string p,CancellationToken ct=default)=>Task.FromResult(true);public Task<string> CalculateHashAsync(string p,CancellationToken ct=default)=>Task.FromResult(Convert.ToHexString(SHA256.HashData(Bytes)));public Task<string> CopyToLocalTempAsync(string p,CancellationToken ct=default)=>throw new NotSupportedException();public Task<FileMetadata?> GetMetadataAsync(string p,CancellationToken ct=default)=>Task.FromResult<FileMetadata?>(null);public Task CreateFolderStructureAsync(CancellationToken ct=default)=>Task.CompletedTask;
    }
    public void Dispose(){users.Dispose();identityDb.Dispose();connection.Dispose();}
}

using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using PdfSharp.Pdf.IO;
using QMSFlowDoc.Application.Services.Documents;
using QMSFlowDoc.Domain.Entities;
using QMSFlowDoc.Domain.Identity;
using QMSFlowDoc.Infrastructure.Auditing;
using QMSFlowDoc.Infrastructure.Persistence;
using QMSFlowDoc.Infrastructure.Services.Identity;
using QMSFlowDoc.Web.Services;

namespace QMSFlowDoc.Tests.Compliance;

public sealed class ExternalDocumentTests : IDisposable
{
    private const string Password="QA-Only-NoRealCredential123!";
    private readonly SqliteConnection connection=new("Data Source=:memory:");
    private readonly DbContextOptions<QmsDbContext> options;
    private readonly QmsDbContext identityDb;
    private readonly UserManager<ApplicationUser> users;
    private readonly ApplicationUser editor=Account("editor.qa"),quality=Account("quality.qa"),reader=Account("reader.qa");
    private readonly Guid staff=Guid.NewGuid(),qualityRole=Guid.NewGuid(),version=Guid.NewGuid(),document=Guid.NewGuid();
    private readonly ClaimsPrincipal ep,qp,rp;
    private readonly ExternalDocumentService service;
    public ExternalDocumentTests()
    {
        connection.Open(); options=new DbContextOptionsBuilder<QmsDbContext>().UseSqlite(connection).Options; identityDb=new(options,new Keys()); identityDb.Database.EnsureCreated();
        users=new(new UserStore<ApplicationUser,ApplicationRole,QmsDbContext,Guid>(identityDb),Options.Create(new IdentityOptions()),new PasswordHasher<ApplicationUser>(),[],[],new UpperInvariantLookupNormalizer(),new IdentityErrorDescriber(),null!,NullLogger<UserManager<ApplicationUser>>.Instance);
        foreach(var u in new[]{editor,quality,reader}) Assert.True(users.CreateAsync(u,Password).GetAwaiter().GetResult().Succeeded);
        var faculty=new ApplicationRole("Facultativo"){Id=Guid.NewGuid(),NormalizedName="FACULTATIVO"};var qr=new ApplicationRole("Responsable calidad"){Id=qualityRole,NormalizedName="RESPONSABLE CALIDAD"};var tech=new ApplicationRole("Técnico"){Id=Guid.NewGuid(),NormalizedName="TÉCNICO"};identityDb.Roles.AddRange(faculty,qr,tech);
        foreach(var pair in new[]{(editor,faculty),(quality,qr),(reader,tech)}){identityDb.UserRoles.Add(new IdentityUserRole<Guid>{UserId=pair.Item1.Id,RoleId=pair.Item2.Id});identityDb.StaffProfiles.Add(new(){Id=pair.Item1==quality?staff:Guid.NewGuid(),UserId=pair.Item1.Id,PositionTitle=pair.Item2.Name});}
        foreach(var role in new[]{faculty,qr,tech})foreach(var section in new[]{"Documents","ExternalDocuments"})identityDb.RolePermissions.Add(new(){RoleId=role.Id,Section=section,CanRead=true,CanPrint=true,CanCreate=role.Id!=tech.Id,CanEdit=role.Id!=tech.Id,CanApprove=role.Id==qr.Id});
        identityDb.Documents.Add(new(){Id=document,DocCode="PNT-QA-001",Title="PNT interno SIMULACRO",Status=DocumentStatus.APPROVED,NextReviewDue=DateTime.Today.AddYears(1),Versions=new(){new(){Id=version,VersionLabel="1.0",IsCurrent=true,CreatedAt=DateTime.UtcNow.AddDays(-3),CreatedByUserId=editor.Id,ApprovedByUserId=quality.Id,ApprovalDate=DateTime.UtcNow.AddDays(-2),EffectiveFrom=DateTime.UtcNow.AddDays(-1),FileName="qa.pdf",LocalFilePath="memoria/qa.pdf",MimeType="application/pdf",Sha256=new string('A',64)}}});identityDb.SaveChanges();
        ep=Principal(editor);qp=Principal(quality);rp=Principal(reader);var factory=new Factory(options);service=new(factory,new ControlledRecordAccessService(factory,new PermissionService(identityDb,null!,users)),users);
    }
    [Fact]
    public async Task SearchUsesReadableSpanishTextInsteadOfEscapedJson()
    {
        var e=await DraftAsync();Assert.Contains("citometría",ExternalDocumentService.SearchLabel(e));Assert.DoesNotContain("citometría",e.DefinitionJson);Assert.Contains("EXT-QA-001",ExternalDocumentService.SearchLabel(e));
    }
    [Fact]
    public async Task OwnershipCanChangeWithoutInventingEditionOrRenewingChecks()
    {
        var e=await UpdatedAsync();var newStaff=(await identityDb.StaffProfiles.AsNoTracking().SingleAsync(s=>s.UserId==editor.Id)).Id;await service.AssignOwnerAsync(qp,e.Id,e.RevisionToken,newStaff,"QA nueva responsabilidad autorizada",Evidence(),Password);var now=await service.GetAsync(qp,e.Id);Assert.Equal(e.DefinitionJson,now.DefinitionJson);Assert.Equal(e.NextReviewOn,now.NextReviewOn);Assert.Equal(e.AdoptedAt,now.AdoptedAt);Assert.Equal(editor.Id,ExternalDocumentService.EffectiveOwner(now).UserId);Assert.Equal(2,now.Reviews.Count);Assert.Contains("PENDIENTE",ExternalDocumentService.Status(now));
    }
    [Fact]
    public async Task InactiveOriginalOwnerCanBeReplacedByAnActiveAuthorizedActor()
    {
        var e=await AdoptedAsync();await ChangeAsync(async db=>{(await db.StaffProfiles.SingleAsync(s=>s.Id==staff)).IsActive=false;db.StaffProfiles.Add(new(){Id=Guid.NewGuid(),UserId=quality.Id,PositionTitle="QA autoridad de sustitución"});});var nextStaff=(await identityDb.StaffProfiles.AsNoTracking().SingleAsync(s=>s.UserId==editor.Id)).Id;await service.AssignOwnerAsync(qp,e.Id,e.RevisionToken,nextStaff,"QA sustitución de propietario inactivo",Evidence(),Password);e=await service.GetAsync(qp,e.Id);await service.ReviewAsync(qp,e.Id,e.RevisionToken,ReviewForm(),Password);Assert.Equal(editor.Id,ExternalDocumentService.EffectiveOwner(await service.GetAsync(qp,e.Id)).UserId);
    }
    [Fact]
    public async Task OwnershipAssignmentRequiresPasswordAndCannotBeForgedAsAReview()
    {
        var e=await AdoptedAsync();var nextStaff=(await identityDb.StaffProfiles.AsNoTracking().SingleAsync(s=>s.UserId==editor.Id)).Id;await Assert.ThrowsAsync<DocumentWorkflowException>(()=>service.AssignOwnerAsync(qp,e.Id,e.RevisionToken,nextStaff,"QA cambio",Evidence(),"wrong"));await Assert.ThrowsAsync<DbUpdateConcurrencyException>(()=>service.AssignOwnerAsync(qp,e.Id,Guid.NewGuid(),nextStaff,"QA cambio",Evidence(),Password));var f=ReviewForm();f.Outcome=ExternalReviewOutcome.OWNER_REASSIGNED;await Assert.ThrowsAsync<DocumentWorkflowException>(()=>service.ReviewAsync(qp,e.Id,e.RevisionToken,f,Password));Assert.Equal(quality.Id,ExternalDocumentService.EffectiveOwner(await service.GetAsync(qp,e.Id)).UserId);
    }
    [Fact]
    public async Task MigrationDowngradeCannotDiscardCatalogHistoryEvenIfDraftOnly()
    {
        var migration=new QMSFlowDoc.Infrastructure.Migrations.AddExternalDocumentCatalog();var guard=Assert.Single(migration.DownOperations.OfType<Microsoft.EntityFrameworkCore.Migrations.Operations.SqlOperation>());await identityDb.Database.ExecuteSqlRawAsync(guard.Sql);await DraftAsync();await Assert.ThrowsAsync<SqliteException>(()=>identityDb.Database.ExecuteSqlRawAsync(guard.Sql));Assert.Single(await service.ListAsync(qp));
    }
    [Fact]
    public async Task NonApplicableReviewWithdrawsCatalogEntryWithoutRewritingDefinition()
    {
        var e=await AdoptedAsync();var f=ReviewForm();f.Outcome=ExternalReviewOutcome.NO_LONGER_APPLICABLE;await service.ReviewAsync(qp,e.Id,e.RevisionToken,f,Password);var ended=await service.GetAsync(qp,e.Id);Assert.Equal(ExternalEditionStatus.WITHDRAWN,ended.Status);Assert.Equal(e.DefinitionJson,ended.DefinitionJson);Assert.NotNull(ended.EndedAt);Assert.Single(ended.Reviews);
    }
    [Fact]
    public async Task NoInternalPntLinkRequiresExplicitReasonButMayBeJustified()
    {
        var d=Definition();d.AffectedInternalVersionIds.Clear();await Assert.ThrowsAsync<DocumentWorkflowException>(()=>SaveAsync(d));d.NoInternalReferencesReason="QA referencia transversal, procedimiento corporativo identificado en custodia";var e=await SaveAsync(d);await AdoptAsync(e);Assert.Equal("",ExternalDocumentService.Definition(await service.GetAsync(qp,e.Id)).InternalReferencesSnapshot);
    }
    [Fact]
    public async Task ReviewFailureRollsBackScheduleAndAudit()
    {
        var e=await AdoptedAsync();await identityDb.Database.ExecuteSqlRawAsync("CREATE TRIGGER QA_BlockExternalReview BEFORE INSERT ON ExternalDocumentReviews BEGIN SELECT RAISE(ABORT,'QA failure'); END;");await Assert.ThrowsAsync<DbUpdateException>(()=>service.ReviewAsync(qp,e.Id,e.RevisionToken,ReviewForm(),Password));var after=await service.GetAsync(qp,e.Id);Assert.Equal(e.RevisionToken,after.RevisionToken);Assert.Equal(e.NextReviewOn,after.NextReviewOn);Assert.Empty(after.Reviews);
    }
    [Fact]
    public async Task AdoptedOwnerAccountCannotBeRelinkedSilently()
    {
        var e=await AdoptedAsync();await ChangeAsync(async db=>(await db.StaffProfiles.SingleAsync(s=>s.Id==staff)).UserId=editor.Id);await Assert.ThrowsAsync<DocumentWorkflowException>(()=>service.ReviewAsync(qp,e.Id,e.RevisionToken,ReviewForm(),Password));
    }
    [Fact]
    public async Task CatalogLoadsAndPrintPermissionsAreIndependent()
    {
        Assert.Empty(await service.ListAsync(rp));Assert.Single(await service.InternalDocumentsAsync(rp));Assert.Equal(3,(await service.OwnersAsync(rp)).Count);Assert.False((await service.AccessAsync(rp))!.Create);
        var e=await DraftAsync();await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>service.SaveDraftAsync(rp,Guid.Empty,Guid.Empty,null,"QA",Definition(),DateTime.Today.AddYears(1),"QA"));
        await ChangeAsync(async db=>(await db.RolePermissions.SingleAsync(p=>p.RoleId==qualityRole&&p.Section=="Documents")).CanPrint=false);Assert.False((await service.AccessAsync(qp))!.Print);await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>service.GetAsync(qp,e.Id,true));
    }
    [Fact]
    public async Task SaveDraftFixesOwnerIdentityAndDoesNotAdoptOrModifyInternalPnt()
    {
        var input=Definition();input.OwnerName="Forged";input.OwnerUserId=reader.Id;var e=await SaveAsync(input);var f=ExternalDocumentService.Definition(e);Assert.Equal(quality.Id,f.OwnerUserId);Assert.NotEqual("Forged",f.OwnerName);Assert.Contains("PNT-QA-001",f.InternalReferencesSnapshot);Assert.Equal(ExternalEditionStatus.DRAFT,e.Status);Assert.Null(e.AdoptedAt);Assert.Equal("Forged",input.OwnerName);Assert.Equal(DocumentStatus.APPROVED,(await identityDb.Documents.AsNoTracking().SingleAsync()).Status);
    }
    [Fact]
    public async Task DuplicateCodesAndExternalIdentityAreRejected()
    {
        await DraftAsync();await Assert.ThrowsAsync<DocumentWorkflowException>(()=>SaveAsync(Definition(),"ext-qa-001"));await Assert.ThrowsAsync<DocumentWorkflowException>(()=>SaveAsync(Definition(),"EXT-QA-OTHER"));Assert.Single(await service.ListAsync(qp));
    }
    [Theory]
    [InlineData("http://example.invalid/manual")]
    [InlineData("https://user:password@example.invalid/manual")]
    [InlineData("file:///C:/source.pdf")]
    [InlineData("javascript:alert(1)")]
    public async Task SourcesAreReferencesNotUnsafeDownloadCommands(string source)
    {var d=Definition();d.OfficialSource=source;await Assert.ThrowsAsync<DocumentWorkflowException>(()=>SaveAsync(d));Assert.Empty(await service.ListAsync(qp));}
    [Fact]
    public async Task DatesAndMinimumAnnualCheckingAreEnforced()
    {
        var f=Definition();await Assert.ThrowsAsync<DocumentWorkflowException>(()=>service.SaveDraftAsync(ep,Guid.Empty,Guid.Empty,null,"EXT-QA",f,DateTime.Today.AddYears(1).AddDays(1),"QA"));f.ConsultedOn=DateTime.Today.AddDays(1);await Assert.ThrowsAsync<DocumentWorkflowException>(()=>SaveAsync(f));f=Definition();f.IssuedOn=null;await Assert.ThrowsAsync<DocumentWorkflowException>(()=>SaveAsync(f));f.UndatedJustification="QA emisor no fecha la versión, identificada por revisión";Assert.NotNull(await SaveAsync(f));
    }
    [Fact]
    public async Task AdoptionRequiresEvidenceSafetyDeclarationAndCurrentPassword()
    {
        var f=Definition();f.SourceEvidence=new();var e=await SaveAsync(f);await Assert.ThrowsAsync<DocumentWorkflowException>(()=>AdoptAsync(e));f=Definition();await service.SaveDraftAsync(ep,e.Id,e.RevisionToken,e.CatalogId,"",f,e.NextReviewOn,"QA evidencia completada");e=await service.GetAsync(qp,e.Id);
        await Assert.ThrowsAsync<DocumentWorkflowException>(()=>service.AdoptAsync(qp,e.Id,e.RevisionToken,"QA","wrong",true));await Assert.ThrowsAsync<DocumentWorkflowException>(()=>service.AdoptAsync(qp,e.Id,e.RevisionToken,"QA",Password,false));await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>service.AdoptAsync(ep,e.Id,e.RevisionToken,"QA",Password,true));Assert.Null((await service.GetAsync(qp,e.Id)).AdoptedAt);
    }
    [Fact]
    public async Task InactiveAccountProfileAndChangedPermissionsBlockDecisions()
    {
        var e=await DraftAsync();await ChangeAsync(async db=>(await db.StaffProfiles.SingleAsync(s=>s.Id==staff)).IsActive=false);await Assert.ThrowsAsync<DocumentWorkflowException>(()=>AdoptAsync(e));
        await ChangeAsync(async db=>{(await db.StaffProfiles.SingleAsync(s=>s.Id==staff)).IsActive=true;(await db.RolePermissions.SingleAsync(p=>p.RoleId==qualityRole&&p.Section=="ExternalDocuments")).CanApprove=false;});await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>AdoptAsync(e));
    }
    [Fact]
    public async Task InternalSourceDriftPreventsAdoptionUntilDraftIsReassessed()
    {
        var e=await DraftAsync();await ChangeAsync(async db=>(await db.Documents.SingleAsync()).Title="QA título cambiado");await Assert.ThrowsAsync<DocumentWorkflowException>(()=>AdoptAsync(e));Assert.Equal(ExternalEditionStatus.DRAFT,(await service.GetAsync(qp,e.Id)).Status);
    }
    [Fact]
    public async Task AdoptedDefinitionCannotBeOverwrittenAndReapprovalIsBlocked()
    {
        var e=await AdoptedAsync();var f=ExternalDocumentService.Definition(e);f.Title="QA no sobrescribir";await Assert.ThrowsAsync<DocumentWorkflowException>(()=>service.SaveDraftAsync(ep,e.Id,e.RevisionToken,e.CatalogId,"",f,e.NextReviewOn,"QA"));await Assert.ThrowsAsync<DocumentWorkflowException>(()=>AdoptAsync(e));Assert.DoesNotContain("no sobrescribir",(await service.GetAsync(qp,e.Id)).DefinitionJson);
    }
    [Fact]
    public async Task NewEditionPreparationLeavesOldAdoptedAndDuplicateDraftOrEditionAreRejected()
    {
        var old=await AdoptedAsync();var next=await DraftAsync("2.0",old.CatalogId);Assert.Equal(ExternalEditionStatus.ADOPTED,(await service.GetAsync(qp,old.Id)).Status);await Assert.ThrowsAsync<DocumentWorkflowException>(()=>DraftAsync("3.0",old.CatalogId));await service.EndAsync(qp,next.Id,next.RevisionToken,"QA anular borrador",Password);await Assert.ThrowsAsync<DocumentWorkflowException>(()=>DraftAsync("2.0",old.CatalogId));
    }
    [Fact]
    public async Task NewAdoptionAtomicallySupersedesPriorWithoutLosingApprovalOrReview()
    {
        var old=await AdoptedAsync();var next=await DraftAsync("2.0",old.CatalogId);await AdoptAsync(next);old=await service.GetAsync(qp,old.Id);Assert.Equal(ExternalEditionStatus.SUPERSEDED,old.Status);Assert.NotNull(old.AdoptedAt);Assert.NotNull(old.EndedAt);Assert.Single(await service.ListAsync(qp),x=>x.Status==ExternalEditionStatus.ADOPTED);await using var db=new QmsDbContext(options,new Keys());Assert.True((await AuditChainIntegrityService.VerifyAsync(db,new Keys())).IsValid);
    }
    [Fact]
    public async Task AdoptionFailureRollsBackPreviousCurrentEditionAndAudit()
    {
        var old=await AdoptedAsync();var next=await DraftAsync("2.0",old.CatalogId);await identityDb.Database.ExecuteSqlRawAsync("CREATE TRIGGER QA_BlockExternal BEFORE UPDATE ON ExternalDocumentEditions WHEN NEW.Status=1 AND NEW.EditionKey='2.0' BEGIN SELECT RAISE(ABORT,'QA failure'); END;");await Assert.ThrowsAsync<DbUpdateException>(()=>AdoptAsync(next));Assert.Equal(ExternalEditionStatus.ADOPTED,(await service.GetAsync(qp,old.Id)).Status);Assert.Null((await service.GetAsync(qp,old.Id)).EndedAt);Assert.Equal(ExternalEditionStatus.DRAFT,(await service.GetAsync(qp,next.Id)).Status);
    }
    [Fact]
    public async Task ReviewWithoutChangesDoesNotRewriteOriginalDefinitionOrAdoption()
    {
        var e=await AdoptedAsync();var json=e.DefinitionJson;var adopted=e.AdoptedAt;await service.ReviewAsync(qp,e.Id,e.RevisionToken,ReviewForm(),Password);var now=await service.GetAsync(qp,e.Id);Assert.Equal(json,now.DefinitionJson);Assert.Equal(adopted,now.AdoptedAt);Assert.Single(now.Reviews);Assert.Equal(DateTime.Today.AddYears(1),now.NextReviewOn);
    }
    [Fact]
    public async Task DifferentEditionOrHashCannotBeCertifiedUnchanged()
    {
        var e=await AdoptedAsync();var f=ReviewForm();f.ObservedEdition="2.0";await Assert.ThrowsAsync<DocumentWorkflowException>(()=>service.ReviewAsync(qp,e.Id,e.RevisionToken,f,Password));f=ReviewForm();f.Evidence.Sha256=new string('B',64);await Assert.ThrowsAsync<DocumentWorkflowException>(()=>service.ReviewAsync(qp,e.Id,e.RevisionToken,f,Password));Assert.Empty((await service.GetAsync(qp,e.Id)).Reviews);
    }
    [Fact]
    public async Task UpdateNeedsOwnerDeadlineImpactAndNeverAutoAdoptsNewEdition()
    {
        var e=await AdoptedAsync();var f=ReviewForm(true);f.ActionOwnerStaffId=null;await Assert.ThrowsAsync<DocumentWorkflowException>(()=>service.ReviewAsync(qp,e.Id,e.RevisionToken,f,Password));f=ReviewForm(true);await service.ReviewAsync(qp,e.Id,e.RevisionToken,f,Password);var now=await service.GetAsync(qp,e.Id);Assert.Equal(ExternalEditionStatus.ADOPTED,now.Status);Assert.Equal("1.0",ExternalDocumentService.Definition(now).Edition);Assert.Contains("PENDIENTE",ExternalDocumentService.Status(now));Assert.Equal(e.NextReviewOn,now.NextReviewOn);
    }
    [Fact]
    public async Task UnchangedReviewDoesNotClearAnEarlierPendingAlert()
    {
        var e=await UpdatedAsync();await service.ReviewAsync(qp,e.Id,e.RevisionToken,ReviewForm(),Password);var now=await service.GetAsync(qp,e.Id);Assert.Contains("PENDIENTE",ExternalDocumentService.Status(now));Assert.Equal(2,now.Reviews.Count);Assert.Null(now.Reviews.Single(r=>ExternalDocumentService.Review(r).Outcome==ExternalReviewOutcome.UPDATE_REQUIRED).ResolvedAt);
    }
    [Fact]
    public async Task ImpactCannotCloseUntilExactObservedSourceIsAdoptedOrWithdrawn()
    {
        var old=await UpdatedAsync();var r=Assert.Single(old.Reviews);await Assert.ThrowsAsync<DocumentWorkflowException>(()=>service.ResolveAsync(qp,r.Id,r.RevisionToken,Evidence(),"QA no ocultar cambio",Password));var next=await DraftAsync("2.0",old.CatalogId);await AdoptAsync(next);await service.ResolveAsync(qp,r.Id,r.RevisionToken,Evidence(),"QA implantación y eficacia comprobadas",Password);var closed=Assert.Single((await service.GetAsync(qp,old.Id)).Reviews);Assert.NotNull(closed.ResolvedAt);Assert.Equal(r.FormJson,closed.FormJson);await Assert.ThrowsAsync<DocumentWorkflowException>(()=>service.ResolveAsync(qp,closed.Id,closed.RevisionToken,Evidence(),"QA no reescribir",Password));
    }
    [Fact]
    public async Task WithdrawalDoesNotDeleteReviewsOrRetireInternalPntsAutomatically()
    {
        var e=await UpdatedAsync();await service.EndAsync(qp,e.Id,e.RevisionToken,"QA retirada; comunicación y referencias revisadas",Password);var ended=await service.GetAsync(qp,e.Id);Assert.Equal(ExternalEditionStatus.WITHDRAWN,ended.Status);Assert.Single(ended.Reviews);var r=ended.Reviews.Single();await service.ResolveAsync(qp,r.Id,r.RevisionToken,Evidence(),"QA retirada efectiva y medidas verificadas",Password);Assert.Equal(DocumentStatus.APPROVED,(await identityDb.Documents.AsNoTracking().SingleAsync()).Status);
    }
    [Fact]
    public async Task StaleVersionAndFutureReviewDateAreRejected()
    {
        var e=await AdoptedAsync();await Assert.ThrowsAsync<DbUpdateConcurrencyException>(()=>service.EndAsync(qp,e.Id,Guid.NewGuid(),"QA versión consultada antigua",Password));var f=ReviewForm();f.ConsultedOn=DateTime.Today.AddDays(1);await Assert.ThrowsAsync<DocumentWorkflowException>(()=>service.ReviewAsync(qp,e.Id,e.RevisionToken,f,Password));
    }
    [Fact]
    public async Task SourceDefinitionIntegrityIsCheckedBeforeAdoption()
    {
        var e=await DraftAsync();await ChangeAsync(async db=>(await db.ExternalDocumentEditions.SingleAsync()).DefinitionHash=new string('0',64));await Assert.ThrowsAsync<DocumentWorkflowException>(()=>AdoptAsync(e));
    }
    [Fact]
    public async Task PdfDossierAndCatalogAreGeneratedForVisualQa()
    {
        var old=await UpdatedAsync();var r=Assert.Single(old.Reviews);var newStaff=(await identityDb.StaffProfiles.AsNoTracking().SingleAsync(s=>s.UserId==editor.Id)).Id;await service.AssignOwnerAsync(qp,old.Id,old.RevisionToken,newStaff,"QA nueva responsabilidad sin cambiar edición externa",Evidence(),Password);var next=await DraftAsync("2.0",old.CatalogId);await AdoptAsync(next);await service.ResolveAsync(qp,r.Id,r.RevisionToken,Evidence(),"QA cambio implantado y eficacia comprobada sin datos clínicos",Password);old=await service.GetAsync(qp,old.Id);var reports=new ExternalDocumentPdfService();var outputs=new Dictionary<string,byte[]>{["externos-expediente.pdf"]=reports.Record(old,"LABORATORIO QA - SIMULACRO"),["externos-listado.pdf"]=reports.List(await service.ListAsync(qp),"LABORATORIO QA - SIMULACRO","Solo referencias ficticias de ensayo")};foreach(var item in outputs){using var parsed=PdfReader.Open(new MemoryStream(item.Value),PdfDocumentOpenMode.Import);Assert.True(parsed.PageCount>0);var dir=Environment.GetEnvironmentVariable("QMS_EXTERNAL_QA_DIR");if(!string.IsNullOrWhiteSpace(dir)){Directory.CreateDirectory(dir);await File.WriteAllBytesAsync(Path.Combine(dir,item.Key),item.Value);}}await service.LogExportAsync(qp,old.Id,outputs["externos-expediente.pdf"]);
    }
    private ExternalDocumentDefinition Definition(string edition="1.0")=>new(){Issuer="Emisor QA SIMULACRO",ExternalCode="MAN-QA-001",Title="Manual de citometría - referencia ficticia",Edition=edition,IssuedOn=DateTime.Today.AddDays(-1),OfficialSource="https://example.invalid/qa-manual",AuthorizedLocation="Repositorio autorizado QA, sin archivo real",LicenseAndAccess="SIMULACRO, solo metadatos; comprobar licencia real antes de uso",OwnerStaffId=staff,Applicability="QA configuración y técnica del laboratorio, sin pacientes",AffectedInternalVersionIds=new(){version},Impact=Impact(),SourceEvidence=Evidence(edition)};
    private static ExternalDocumentImpact Impact()=>new(){PntAndPanels="QA revisar PNT y paneles, alcance identificado",ValidationAndReports="QA revisar validación e informes; impacto valorado",TrainingAndPortfolio="QA formación y cartera evaluadas",Risks="QA controles de seguridad y validez definidos",Implementation="QA acciones y responsables documentados, condiciones comprobadas"};
    private static RestrictedEvidenceReference Evidence(string edition="1.0")=>new(){Code="MAN-QA-001",Version=edition,RepositoryReference="Repositorio QA autorizado; SIMULACRO",Sha256=new string(edition=="2.0"?'B':'A',64),ApprovedBy="QA custodio",ApprovedOn=DateTime.Today};
    private ExternalDocumentReviewForm ReviewForm(bool update=false)=>new(){Outcome=update?ExternalReviewOutcome.UPDATE_REQUIRED:ExternalReviewOutcome.CONFIRMED_CURRENT,OfficialSourceChecked="https://example.invalid/qa-manual",ObservedEdition=update?"2.0":"1.0",Conclusion="QA consulta real simulada y aplicabilidad evaluada",Impact=Impact(),Actions=update?"QA evaluar e implantar nueva edición; no sustituir hasta resolver seguridad":"",ActionOwnerStaffId=update?staff:null,ActionDueOn=update?DateTime.Today.AddDays(7):null,Evidence=Evidence(update?"2.0":"1.0"),OfficialSourceAndApplicabilityChecked=true};
    private async Task<ExternalDocumentEdition> SaveAsync(ExternalDocumentDefinition d,string code="EXT-QA-001",Guid? catalog=null)=>await service.GetAsync(qp,await service.SaveDraftAsync(ep,Guid.Empty,Guid.Empty,catalog,code,d,DateTime.Today.AddYears(1),"SIMULACRO alta externa"));
    private Task<ExternalDocumentEdition> DraftAsync(string edition="1.0",Guid? catalog=null)=>SaveAsync(Definition(edition),"EXT-QA-001",catalog);
    private Task AdoptAsync(ExternalDocumentEdition e)=>service.AdoptAsync(qp,e.Id,e.RevisionToken,"QA adopción tras evaluar impacto y resolver condiciones",Password,true);
    private async Task<ExternalDocumentEdition> AdoptedAsync(){var e=await DraftAsync();await AdoptAsync(e);return await service.GetAsync(qp,e.Id);}
    private async Task<ExternalDocumentEdition> UpdatedAsync(){var e=await AdoptedAsync();await service.ReviewAsync(qp,e.Id,e.RevisionToken,ReviewForm(true),Password);return await service.GetAsync(qp,e.Id);}
    private async Task ChangeAsync(Func<QmsDbContext,Task> action){await using var db=new QmsDbContext(options,new Keys());await action(db);await db.SaveChangesAsync();}
    private static ApplicationUser Account(string name)=>new(){Id=Guid.NewGuid(),UserName=name,FullName=name+" SIMULACRO",IsActive=true};
    private static ClaimsPrincipal Principal(ApplicationUser u)=>new(new ClaimsIdentity(new[]{new Claim(ClaimTypes.NameIdentifier,u.Id.ToString()),new Claim(ClaimTypes.Name,u.UserName!)},"QA"));
    private sealed class Factory(DbContextOptions<QmsDbContext> options):IDbContextFactory<QmsDbContext>{public QmsDbContext CreateDbContext()=>new(options,new Keys());}
    private sealed class Keys:IAuditIntegrityKeyProvider{public byte[] PrimaryKey=>Enumerable.Repeat((byte)73,32).ToArray();public IReadOnlyList<byte[]> VerificationKeys=>new[]{PrimaryKey};}
    public void Dispose(){users.Dispose();identityDb.Dispose();connection.Dispose();}
}

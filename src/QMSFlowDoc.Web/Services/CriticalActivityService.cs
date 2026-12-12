using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using QMSFlowDoc.Application.Services.Documents;
using QMSFlowDoc.DocumentStorage;
using QMSFlowDoc.Domain.Entities;
using QMSFlowDoc.Domain.Identity;
using QMSFlowDoc.Infrastructure.Auditing;
using QMSFlowDoc.Infrastructure.Persistence;
using QMSFlowDoc.Infrastructure.Services.Documents;

namespace QMSFlowDoc.Web.Services;

public sealed record CriticalCompetencySource(Guid Id,string Code,string Name,bool Active,string RoleScope,string Area,int ReassessmentMonths);
public sealed record CriticalIdentity(Guid StaffId,Guid? UserId);
public sealed record CriticalActivitySource(Guid AuthorizationId,string Code,string Name,string? Description,string RoleScope,bool Active,bool RequiresCompetency,int? ValidityMonths,IReadOnlyList<CriticalCompetencySource> Competencies,CriticalIdentity? Primary,CriticalIdentity? Backup);
public sealed record CriticalPersonCheck(Guid StaffId,Guid? UserId,string Name,bool NominalEvidence,IReadOnlyList<string> Details);
public sealed record CriticalActivityCard(Guid Id,string Code,Guid Token,CriticalActivityForm Requirement,bool Retired,bool DefinitionCurrent,int NominalPeople,IReadOnlyList<string> Gaps,IReadOnlyList<CriticalPersonCheck> People,IReadOnlyList<CriticalActivityEntry> History);
public sealed record CriticalActivityView(DateTime CaptureUtc,DateTime LocalDay,string Laboratory,IReadOnlyList<CriticalActivityCard> Activities,IReadOnlyList<CoverageChoice> Authorizations,IReadOnlyList<CoverageChoice> Staff,IReadOnlyList<CoverageChoice> Documents,IReadOnlyList<CriticalActivitySource> CatalogSources,bool CanRecord,bool CanRetire,bool CanPrint,string NativeFingerprint);
public sealed record CriticalActivityPdf(byte[] Bytes,string FileName,ControlledRecordReport Report);

/// <summary>Declared technical requirements and current nominal evidence. Never grants authority or calculates I-09.</summary>
public sealed class CriticalActivityService(IDbContextFactory<QmsDbContext> contexts,UserManager<ApplicationUser> users,IDocumentStorageService storage,TimeProvider clock,IAuditIntegrityKeyProvider keys,IQualityPdfRenderer renderer)
{
    public const string Version="1.0-actividades-criticas";
    public const string Scope="Inventario LOCAL declarado de actividades técnicas críticas y evidencia nominal ACTUAL de Personal. No es porcentaje I-09, población institucional validada, cuadrante de disponibilidad ni nueva autorización clínica. Una designación organizativa no concede competencia técnica. La actividad se identifica por su código una sola vez; no se dividen personas entre actividades. Candidatos nominales requieren autorización vigente y evaluaciones explícitas vigentes de todas las competencias vinculadas. El laboratorio debe validar ámbito, criterios, dotación/suplencia, evidencia, inventario completo y custodia. No se modifican autorizaciones, evaluaciones, metas ni indicadores.";
    private DateTime Now=>clock.GetUtcNow().UtcDateTime;
    private DateTime Day=>TimeZoneInfo.ConvertTimeFromUtc(Now,TimeZoneInfo.FindSystemTimeZoneById("Europe/Madrid")).Date;
    private static string Json<T>(T x)=>JsonSerializer.Serialize(x);
    private static string Hash<T>(T x)=>Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(x)));
    public static CriticalActivityForm Form(CriticalActivityEntry e)=>JsonSerializer.Deserialize<CriticalActivityForm>(e.FormJson)??throw new DocumentWorkflowException("Requisito no interpretable.");
    public static string Kind(CriticalActivityKind kind)=>kind==CriticalActivityKind.REQUIREMENT_RECORDED?"Requisito registrado":"Actividad retirada";
    private static string RootStamp(CriticalActivityRecord r)=>Json(new{r.Id,r.Code});
    private static string Stamp(CriticalActivityEntry e)=>Json(new{e.Id,e.RecordId,e.Sequence,e.PreviousEntryId,e.TargetEntryId,e.Kind,e.FormJson,e.SourceJson,e.EvidenceJson,e.Reason,Ticks=e.RecordedUtc.Ticks,e.RecordedByUserId,e.RecordedByName});
    private static Task<bool> Admin(QmsDbContext db,Guid id)=>(from m in db.UserRoles join r in db.Roles on m.RoleId equals r.Id where m.UserId==id&&r.Name=="Administrador" select r.Id).AnyAsync();
    internal static async Task<ApplicationUser> Require(QmsDbContext db,ClaimsPrincipal p,Func<RolePermission,bool> allow,bool print=false)
    {
        if(p.Identity?.IsAuthenticated!=true||!Guid.TryParse(p.FindFirstValue(ClaimTypes.NameIdentifier),out var id))throw new UnauthorizedAccessException("Identifíquese.");
        var u=await DocumentControlSupport.PermissionAsync(db,id,"Staff",allow);await DocumentControlSupport.PermissionAsync(db,id,"Documents",x=>print?x.CanPrint:x.CanRead);
        if(u.LockoutEnabled&&u.LockoutEnd>DateTimeOffset.UtcNow)throw new UnauthorizedAccessException("Cuenta bloqueada.");return u;
    }
    private static async Task<bool> Has(QmsDbContext db,ClaimsPrincipal p,Func<RolePermission,bool> allow,bool print=false){try{await Require(db,p,allow,print);return true;}catch(DocumentWorkflowException){return false;}catch(UnauthorizedAccessException){return false;}}
    private static CriticalActivityEntry? Active(IReadOnlyCollection<CriticalActivityEntry> entries)
    {
        CriticalActivityEntry? active=null;Guid? previous=null;var sequence=0;
        foreach(var e in entries.OrderBy(e=>e.Sequence))
        {
            if(e.Sequence!=++sequence||e.PreviousEntryId!=previous||!Enum.IsDefined(e.Kind))throw new DocumentWorkflowException("Secuencia de actividad crítica incoherente.");
            if(e.Kind==CriticalActivityKind.REQUIREMENT_RECORDED){if(e.TargetEntryId.HasValue)throw new DocumentWorkflowException("Destino de requisito inesperado.");active=e;}
            else{if(active==null||e.TargetEntryId!=active.Id)throw new DocumentWorkflowException("Retirada sin requisito activo.");active=null;}
            previous=e.Id;
        }return active;
    }
    private async Task<List<CriticalActivityRecord>> History(QmsDbContext db)
    {
        var roots=await db.CriticalActivityRecords.Include(r=>r.Entries).AsSplitQuery().ToListAsync();
        var logs=await db.AuditLogs.AsNoTracking().Where(a=>a.Action=="CREATE_CRITICAL_ACTIVITY"&&a.EntityType==nameof(CriticalActivityRecord)||a.Action=="APPEND_CRITICAL_ACTIVITY"&&a.EntityType==nameof(CriticalActivityEntry)).ToListAsync();
        if(roots.Count==0&&logs.Count==0&&!await db.AuditLogs.AnyAsync())return roots;
        var integrity=await AuditChainIntegrityService.VerifyAsync(db,keys);if(!integrity.IsValid||!integrity.UsesAuthenticatedSequence)throw new DocumentWorkflowException("Historia de actividades no autenticable.");
        var creates=logs.Where(a=>a.Action=="CREATE_CRITICAL_ACTIVITY").ToArray();var entries=logs.Where(a=>a.Action=="APPEND_CRITICAL_ACTIVITY").ToArray();
        if(creates.Length!=roots.Count||entries.Length!=roots.Sum(r=>r.Entries.Count))throw new DocumentWorkflowException("Faltan requisitos/historia autenticados.");
        foreach(var r in roots)
        {
            if(creates.Count(a=>a.EntityId==r.Id&&a.Reason==RootStamp(r))!=1)throw new DocumentWorkflowException("Identidad de actividad alterada.");
            foreach(var e in r.Entries)if(e.RecordId!=r.Id||entries.Count(a=>a.EntityId==e.Id&&a.UserId==e.RecordedByUserId&&a.Reason==Stamp(e))!=1)throw new DocumentWorkflowException("Requisito distinto de su auditoría.");
            Active(r.Entries);if(r.Entries.Count==0||r.RevisionToken!=r.Entries.MaxBy(e=>e.Sequence)!.Id)throw new DocumentWorkflowException("Cabecera distinta de la última entrada autenticada.");
        }return roots;
    }
    private static async Task<CriticalActivitySource> Source(QmsDbContext db,CriticalActivityForm f)
    {
        var a=await db.AuthorizationCatalogs.AsNoTracking().SingleOrDefaultAsync(a=>a.Id==f.AuthorizationId)??throw new DocumentWorkflowException("Autorización del catálogo no localizada.");
        var ids=await db.AuthorizationRequiredCompetencies.AsNoTracking().Where(r=>r.AuthorizationId==a.Id).Select(r=>r.CompetencyId).OrderBy(id=>id).ToListAsync();var comps=await db.CompetencyCatalogs.AsNoTracking().Where(c=>ids.Contains(c.Id)).ToListAsync();
        var required=ids.Select(id=>{var c=comps.SingleOrDefault(c=>c.Id==id);return c==null?new CriticalCompetencySource(id,"No localizada","No localizada",false,"","",0):new(c.Id,c.Code,c.Name,c.IsActive,c.RoleScope,c.Area,c.DefaultReassessmentMonths);}).ToArray();
        async Task<CriticalIdentity?> Person(Guid? id){if(!id.HasValue)return null;var s=await db.StaffProfiles.AsNoTracking().SingleOrDefaultAsync(s=>s.Id==id);return new(id.Value,s?.UserId);}
        return new(a.Id,a.Code,a.Name,a.Description,a.RoleScope,a.IsActive,a.RequiresCompetency,a.ValidityMonths,required,await Person(f.PrimaryStaffId),await Person(f.BackupStaffId));
    }
    private bool EvidenceCurrent(Document d,DocumentVersion v)=>!d.IsDeleted&&d.Status==DocumentStatus.APPROVED&&v.IsCurrent&&!v.IsCandidate&&v.ApprovedByUserId.HasValue&&v.ApprovedByUserId!=Guid.Empty&&v.ApprovalDate.HasValue&&v.ApprovalDate<=Now&&v.EffectiveFrom.HasValue&&v.EffectiveFrom<=Now&&!v.UrgentValidUntil.HasValue&&(!d.NextReviewDue.HasValue||d.NextReviewDue.Value.Date>=Day)&&v.Sha256?.Length==64&&v.Sha256.All(Uri.IsHexDigit);
    internal async Task<string> Evidence(QmsDbContext db,Guid? id,bool verifyBytes)
    {
        var v=await db.DocumentVersions.AsNoTracking().SingleOrDefaultAsync(v=>v.Id==id)??throw new DocumentWorkflowException("Seleccione evidencia documental.");var d=await db.Documents.AsNoTracking().SingleOrDefaultAsync(d=>d.Id==v.DocumentId)??throw new DocumentWorkflowException("Documento no disponible.");
        if(!EvidenceCurrent(d,v))throw new DocumentWorkflowException("Evidencia no actual/aprobada/en vigor o revisión vencida.");if(verifyBytes)await DocumentControlSupport.VerifyFileAsync(storage,v);return Json(new CapaCoverageEvidence(d.DocCode,d.Title,v.Id,v.VersionLabel,v.Sha256!));
    }
    public static string EvidenceText(CriticalActivityEntry e)
    {
        var v=JsonSerializer.Deserialize<CapaCoverageEvidence>(e.EvidenceJson)??throw new DocumentWorkflowException("Evidencia no interpretable.");return $"{v.DocCode} · {v.Title}; versión {v.VersionLabel}\nID {v.Id}; SHA-256 {v.Sha256}";
    }
    private static bool Passed(string outcome)=>outcome is "PASS" or "COMPETENTE" or "APTO";
    private List<CriticalPersonCheck> Assess(CriticalActivityForm f,CriticalActivitySource source,List<StaffProfile> staff,List<StaffAuthorization> grants,List<CompetencyEvaluation> evaluations,DateTime now)
    {
        var rows=new List<CriticalPersonCheck>();
        foreach(var s in staff.OrderBy(s=>s.Id))
        {
            var details=new List<string>();var ok=true;void Gap(string text){ok=false;details.Add(text);}
            if(!s.IsActive||s.User==null||!s.User.IsActive)Gap("Perfil o cuenta no activos/no vinculados.");
            if(s.UserId.HasValue&&staff.Count(x=>x.IsActive&&x.UserId==s.UserId)>1)Gap("Identidad con varios perfiles activos: conciliar; no cuenta duplicada.");
            var auth=grants.Where(g=>g.StaffId==s.Id&&g.AuthorizationId==source.AuthorizationId).OrderBy(g=>g.Id).ToArray();
            var valid=auth.Where(g=>g.Status=="VIGENTE"&&g.GrantedAt<=now&&g.ValidFrom>DateTime.MinValue&&g.ValidFrom<=now&&(!g.ValidUntil.HasValue?!source.ValidityMonths.HasValue:g.ValidUntil>now)&&g.GrantedByUserId.HasValue&&g.GrantedByUserId!=Guid.Empty).ToArray();
            if(valid.Length!=1)Gap(valid.Length==0?"Sin autorización nominal vigente/fechas/otorgante inequívocos.":"Autorizaciones vigentes solapadas: conciliar, no elegir una favorable.");
            if(valid.Length==1&&auth.Any(g=>g.GrantedAt<=now&&g.GrantedAt>=valid[0].GrantedAt&&g.Id!=valid[0].Id&&g.Status!="VIGENTE"))Gap("Hay autorización posterior/simultánea no vigente: conciliar, no reutilizar una concesión antigua favorable.");
            foreach(var g in auth)details.Add($"Autorización {g.Id}: {g.Status}; desde {g.ValidFrom:O}; hasta {g.ValidUntil?.ToString("O")??"Sin límite expreso"}; otorgada {g.GrantedAt:O} por {g.GrantedByUserId}.");
            if(source.Competencies.Count==0)Gap("Sin competencia explícita vinculada a esta actividad/autorización; no se infiere desde el cargo.");
            foreach(var c in source.Competencies)
            {
                if(!c.Active)Gap($"Competencia {c.Code} inactiva/no localizada.");
                var ev=evaluations.Where(e=>e.StaffId==s.Id&&e.CompetencyId==c.Id&&e.Status=="ACTIVO"&&e.EvaluationDate<=now&&e.CreatedAt<=now).OrderByDescending(e=>e.EvaluationDate).ThenBy(e=>e.Id).ToArray();
                if(ev.Length==0){Gap($"{c.Code}: sin evaluación actual anterior al corte.");continue;}
                var last=ev[0];var tied=ev.Where(e=>e.EvaluationDate==last.EvaluationDate).ToArray();if(tied.Length>1)Gap($"{c.Code}: varias evaluaciones con la misma fecha; resolver ambigüedad.");
                if(evaluations.Any(e=>e.StaffId==s.Id&&e.CompetencyId==c.Id&&e.Status!="ANULADO"&&e.EvaluationDate<=now&&e.EvaluationDate>=last.EvaluationDate&&(e.Status!="ACTIVO"||e.CreatedAt>now)))Gap($"{c.Code}: evaluación posterior/simultánea con estado o fecha de registro incoherentes; no usar otra antigua favorable.");
                foreach(var e in tied)details.Add($"Evaluación {e.Id} · {c.Code}: {e.Outcome}; fecha {e.EvaluationDate:O}; válida hasta {e.ValidUntil?.ToString("O")??"No consta"}; revisión {e.NextDueDate?.ToString("O")??"No consta"}; evaluador {e.EvaluatorStaffId}.");
                if(!Passed(last.Outcome))Gap($"{c.Code}: última evaluación no favorable; no se reutiliza otra anterior.");
                if(!last.EvaluatorStaffId.HasValue||last.EvaluatorStaffId==Guid.Empty)Gap($"{c.Code}: evaluador no identificado.");
                if(!last.ValidUntil.HasValue&&!last.NextDueDate.HasValue||last.ValidUntil<=now||last.NextDueDate<=now)Gap($"{c.Code}: vigencia vencida/no explícita; se requiere fecha futura al instante UTC de corte.");
            }
            if(!source.Active)Gap("Autorización del catálogo inactiva.");
            rows.Add(new(s.Id,s.UserId,s.User==null?"Perfil sin cuenta · "+s.Id:DocumentControlSupport.Name(s.User),ok,details.AsReadOnly()));
        }return rows;
    }
    private Task<CriticalActivityView> Read(QmsDbContext db,ClaimsPrincipal p)=>ReadInTransactionAsync(db,p);
    internal async Task<CriticalActivityView> ReadInTransactionAsync(QmsDbContext db,ClaimsPrincipal p)
    {
        var actor=await Require(db,p,x=>x.CanRead);var roots=await History(db);var now=Now;var day=Day;
        var staff=await db.StaffProfiles.AsNoTracking().Include(s=>s.User).ToListAsync();var grants=await db.StaffAuthorizations.AsNoTracking().ToListAsync();var evaluations=await db.CompetencyEvaluations.AsNoTracking().ToListAsync();
        var knownUserIds=(await db.Users.AsNoTracking().Select(u=>u.Id).ToArrayAsync()).ToHashSet();var knownStaffIds=staff.Select(s=>s.Id).ToHashSet();
        // Existing personnel data may encode evaluator as StaffId or legacy UserId; unresolved IDs stay a gap.
        var unresolvedEvaluators=evaluations.Where(e=>e.EvaluatorStaffId.HasValue&&!knownUserIds.Contains(e.EvaluatorStaffId.Value)&&!knownStaffIds.Contains(e.EvaluatorStaffId.Value)).Select(e=>e.Id).ToHashSet();
        var cards=new List<CriticalActivityCard>();
        foreach(var r in roots.OrderBy(r=>r.Code))
        {
            var active=Active(r.Entries);var definition=active??r.Entries.Where(e=>e.Kind==CriticalActivityKind.REQUIREMENT_RECORDED).MaxBy(e=>e.Sequence)??throw new DocumentWorkflowException("Sin requisito original.");var f=Form(definition);var gaps=new List<string>();CriticalActivitySource? source=null;bool matching=false;
            try{source=await Source(db,f);matching=Json(source)==definition.SourceJson;}catch(DocumentWorkflowException){gaps.Add("Autorización/fuente del requisito no localizada.");}
            if(!matching)gaps.Add("Definición del catálogo o identidad designada cambiada: registre revisión tras cotejar.");
            if(!f.EffectiveFrom.HasValue||f.EffectiveFrom.Value.Date>day||!f.ReviewDue.HasValue||f.ReviewDue.Value.Date<day)gaps.Add("Requisito no en vigor o revisión vencida/sin fecha.");
            bool evidenceCurrent=false;try{evidenceCurrent=await Evidence(db,f.EvidenceVersionId,false)==definition.EvidenceJson;}catch(DocumentWorkflowException){}
            if(!evidenceCurrent)gaps.Add("Evidencia del requisito no actual/vigente o metadata distinta; revisar. No se certifican bytes en consulta.");
            if(source?.Competencies.Count==0||source?.Competencies.Any(c=>!c.Active)==true||source?.Active!=true)gaps.Add("Configuración de autorización/competencias incompleta o inactiva.");
            var current=active!=null&&gaps.Count==0;
            var frozen=JsonSerializer.Deserialize<CriticalActivitySource>(definition.SourceJson)??throw new DocumentWorkflowException("Fuente fijada no interpretable.");
            var people=Assess(f,frozen,staff,grants,evaluations,now);
            people=people.Select(person=>evaluations.Any(e=>e.StaffId==person.StaffId&&unresolvedEvaluators.Contains(e.Id)&&e.Status=="ACTIVO"&&e.EvaluationDate<=now&&frozen.Competencies.Any(c=>c.Id==e.CompetencyId)&&!evaluations.Any(other=>other.StaffId==e.StaffId&&other.CompetencyId==e.CompetencyId&&other.Status=="ACTIVO"&&other.EvaluationDate<=now&&other.EvaluationDate>e.EvaluationDate))?person with{NominalEvidence=false,Details=person.Details.Concat(new[]{"Evaluador de la evaluación vigente no localizado por perfil ni cuenta; conciliar identidad histórica."}).ToArray()}:person).ToList();
            if(!current)people=people.Select(person=>person with{NominalEvidence=false,Details=person.Details.Concat(new[]{"Requisito no actual/retirado: no se acredita evidencia nominal contra una configuración desactualizada."}).ToArray()}).ToList();
            var count=people.Where(x=>x.NominalEvidence&&x.UserId.HasValue).Select(x=>x.UserId).Distinct().Count();
            if(count<f.MinimumPeople)gaps.Add($"Evidencia nominal insuficiente: {count} personas distintas frente a mínimo declarado {f.MinimumPeople}.");
            bool Eligible(Guid? id)=>id.HasValue&&people.Any(x=>x.StaffId==id&&x.NominalEvidence);
            if(!Eligible(f.PrimaryStaffId))gaps.Add("Titular técnico sin asignación/evidencia nominal vigente.");
            if(f.DistinctBackupRequired&&(!Eligible(f.BackupStaffId)||source?.Primary?.UserId==source?.Backup?.UserId))gaps.Add("Suplencia distinta requerida sin asignación/evidencia nominal vigente.");
            if(active==null)gaps.Insert(0,"Actividad retirada; se conserva historia y no se reactiva una versión anterior.");
            gaps.Add("Validar alcance técnico y disponibilidad real: la evidencia nominal no acredita presencia, turno ni cobertura institucional I-09.");
            cards.Add(new(r.Id,r.Code,r.RevisionToken,f,active==null,current,count,gaps.AsReadOnly(),people.AsReadOnly(),r.Entries.OrderBy(e=>e.Sequence).ToArray()));
        }
        var authorizations=await db.AuthorizationCatalogs.AsNoTracking().OrderBy(a=>a.Code).Select(a=>new CoverageChoice(a.Id,a.Code+" · "+a.Name+(a.IsActive?"":" (inactiva)"),null)).ToListAsync();
        var catalogSources=new List<CriticalActivitySource>();foreach(var a in authorizations)catalogSources.Add(await Source(db,new(){AuthorizationId=a.Id}));
        var documents=await(from v in db.DocumentVersions.AsNoTracking() join d in db.Documents.AsNoTracking() on v.DocumentId equals d.Id where !d.IsDeleted&&d.Status==DocumentStatus.APPROVED&&v.IsCurrent&&!v.IsCandidate select new CoverageChoice(v.Id,d.DocCode+" · "+d.Title+" · "+v.VersionLabel,null)).ToListAsync();
        // Relevant native rows also participate, so a source edit during signing/export cannot be hidden by identical counts.
        var docIds=documents.Select(d=>d.Id).ToArray();var docStates=await db.DocumentVersions.AsNoTracking().Where(v=>docIds.Contains(v.Id)).Select(v=>new{v.Id,v.Sha256,v.ApprovalDate,v.EffectiveFrom,v.UrgentValidUntil,v.ApprovedByUserId}).ToArrayAsync();
        var raw=Hash(new{Staff=staff.OrderBy(s=>s.Id).Select(s=>new{s.Id,s.UserId,s.IsActive,s.HiredAt,Name=s.User?.FullName,UserActive=s.User?.IsActive}),Grants=grants.OrderBy(g=>g.Id).Select(g=>new{g.Id,g.StaffId,g.AuthorizationId,g.GrantedAt,g.GrantedByUserId,g.ValidFrom,g.ValidUntil,g.Status,g.UpdatedAt}),Evaluations=evaluations.OrderBy(e=>e.Id).Select(e=>new{e.Id,e.StaffId,e.CompetencyId,e.EvaluationDate,e.CreatedAt,e.Status,e.Outcome,e.EvaluatorStaffId,e.ValidUntil,e.NextDueDate}),Docs=docStates.OrderBy(d=>d.Id)});
        return new(now,day,await db.SystemSettings.Where(s=>s.Key=="Laboratory.OrganizationName").Select(s=>s.Value).FirstOrDefaultAsync()??"QMSFlowDoc",cards.AsReadOnly(),authorizations,staff.Where(s=>s.IsActive&&s.User?.IsActive==true).OrderBy(s=>s.User!.FullName).Select(s=>new CoverageChoice(s.Id,DocumentControlSupport.Name(s.User!)+" · "+s.Id,null)).ToArray(),documents,catalogSources,await Has(db,p,x=>x.CanEdit&&x.CanApprove),await Admin(db,actor.Id)&&await Has(db,p,x=>x.CanEdit&&x.CanApprove),await Has(db,p,x=>x.CanPrint,true),raw);
    }
    public static string Fingerprint(CriticalActivityView view)=>Hash(new{Version,view.LocalDay,view.Laboratory,view.NativeFingerprint,view.Activities,view.Authorizations,view.Staff,view.Documents,view.CatalogSources});
    public async Task<CriticalActivityView> ReadAsync(ClaimsPrincipal p)
    {
        await using var db=await contexts.CreateDbContextAsync();await using var tx=await db.Database.BeginTransactionAsync();var view=await Read(db,p);await tx.CommitAsync();await using(var fresh=await contexts.CreateDbContextAsync())await Require(fresh,p,x=>x.CanRead);return view;
    }
    public async Task RecordAsync(ClaimsPrincipal p,Guid? recordId,Guid token,string expectedFingerprint,CriticalActivityKind kind,CriticalActivityForm input,string password,string reason)
    {
        if(!Enum.IsDefined(kind))throw new DocumentWorkflowException("Operación no reconocida.");var f=JsonSerializer.Deserialize<CriticalActivityForm>(Json(input))!;DocumentReviewPolicy.Required(reason,"motivo",2000);DocumentReviewPolicy.Required(f.FollowUpAndOwner,"responsable y seguimiento",4000);
        await using var db=await contexts.CreateDbContextAsync();var actor=await Require(db,p,x=>x.CanEdit&&x.CanApprove);await DocumentControlSupport.ConfirmAsync(db,users,actor.Id,password);await using var tx=await db.Database.BeginTransactionAsync();actor=await Require(db,p,x=>x.CanEdit&&x.CanApprove);var view=await Read(db,p);if(Fingerprint(view)!=expectedFingerprint)throw new DbUpdateConcurrencyException("La fuente cambió: consulte de nuevo.");
        var roots=await History(db);var r=recordId.HasValue?roots.SingleOrDefault(r=>r.Id==recordId):null;if(recordId.HasValue&&r==null)throw new DocumentWorkflowException("Actividad no localizada.");if(r?.RevisionToken!=token&&!(r==null&&token==Guid.Empty))throw new DbUpdateConcurrencyException();var active=r==null?null:Active(r.Entries);var admin=await Admin(db,actor.Id);
        string source;Guid? target=null;
        if(kind==CriticalActivityKind.REQUIREMENT_RECORDED)
        {
            f.Code=(f.Code??"").Trim().ToUpperInvariant();if(!Regex.IsMatch(f.Code,"^[A-Z0-9][A-Z0-9._-]{1,79}$"))throw new DocumentWorkflowException("Código de 2 a 80 letras/números, punto, guion o subrayado.");
            DocumentReviewPolicy.Required(f.Name,"nombre",300);DocumentReviewPolicy.Required(f.ScopeAndCriticality,"ámbito y criticidad",5000);
            if(f.MinimumPeople is <1 or >1000||!f.EffectiveFrom.HasValue||f.EffectiveFrom.Value.Date>Day||!f.ReviewDue.HasValue||f.ReviewDue.Value.Date<Day||f.ReviewDue<f.EffectiveFrom)throw new DocumentWorkflowException("Declare mínimo 1-1000 (límite técnico), fecha de efecto no futura y revisión no vencida coherentes.");
            f.EffectiveFrom=f.EffectiveFrom.Value.Date;f.ReviewDue=f.ReviewDue.Value.Date;
            if(r!=null&&r.Code!=f.Code||r==null&&roots.Any(r=>r.Code==f.Code))throw new DocumentWorkflowException("El código es único e inmutable; revise la actividad existente.");
            if(r!=null&&active==null&&!admin)throw new UnauthorizedAccessException("Reactivación tras retirada solo para administrador.");
            foreach(var id in new[]{f.PrimaryStaffId,f.BackupStaffId}.Where(id=>id.HasValue))if(!await db.StaffProfiles.AnyAsync(s=>s.Id==id&&s.IsActive&&s.User!=null&&s.User.IsActive))throw new DocumentWorkflowException("La persona designada debe tener perfil y cuenta activos.");
            var observed=await Source(db,f);if(!observed.Active)throw new DocumentWorkflowException("Seleccione autorización activa.");if(f.PrimaryStaffId.HasValue&&f.BackupStaffId.HasValue&&(f.PrimaryStaffId==f.BackupStaffId||observed.Primary?.UserId==observed.Backup?.UserId))throw new DocumentWorkflowException("Titular y suplente deben ser personas distintas, no dos perfiles de la misma cuenta.");source=Json(observed);
        }
        else{if(!admin)throw new UnauthorizedAccessException("Retirada solo para administrador.");if(r==null||active==null)throw new DocumentWorkflowException("Sin actividad activa que retirar.");source=active.SourceJson;target=active.Id;f=new(){EvidenceVersionId=f.EvidenceVersionId,FollowUpAndOwner=f.FollowUpAndOwner};}
        var evidence=await Evidence(db,f.EvidenceVersionId,true);await Require(db,p,x=>x.CanEdit&&x.CanApprove);if((kind==CriticalActivityKind.RETIRED||r!=null&&active==null)&&!await Admin(db,actor.Id))throw new UnauthorizedAccessException();
        if(r==null){r=new(){Id=Guid.NewGuid(),Code=f.Code};db.CriticalActivityRecords.Add(r);DocumentControlSupport.Audit(db,actor.Id,DocumentControlSupport.Name(actor),"CREATE_CRITICAL_ACTIVITY",nameof(CriticalActivityRecord),r.Id,RootStamp(r));}
        var previous=r.Entries.MaxBy(e=>e.Sequence);var e=new CriticalActivityEntry{Id=Guid.NewGuid(),RecordId=r.Id,Sequence=(previous?.Sequence??0)+1,PreviousEntryId=previous?.Id,TargetEntryId=target,Kind=kind,FormJson=Json(f),SourceJson=source,EvidenceJson=evidence,Reason=reason,RecordedUtc=Now,RecordedByUserId=actor.Id,RecordedByName=DocumentControlSupport.Name(actor)};r.Entries.Add(e);db.CriticalActivityEntries.Add(e);r.RevisionToken=e.Id;DocumentControlSupport.Audit(db,actor.Id,DocumentControlSupport.Name(actor),"APPEND_CRITICAL_ACTIVITY",nameof(CriticalActivityEntry),e.Id,Stamp(e));await db.SaveChangesAsync();await tx.CommitAsync();
    }
    public static string Describe(CriticalActivityForm f)=>$"{f.Code} · {f.Name}\nÁmbito/criticidad: {f.ScopeAndCriticality}\nAutorización {f.AuthorizationId}; mínimo de personas distintas {f.MinimumPeople}; suplencia distinta requerida {(f.DistinctBackupRequired?"Sí":"No")}\nTitular {f.PrimaryStaffId}; suplente {f.BackupStaffId}\nEfecto declarado {f.EffectiveFrom:dd/MM/yyyy}; revisión {f.ReviewDue:dd/MM/yyyy}\nResponsable/seguimiento: {f.FollowUpAndOwner}";
    public static string DescribeEntry(CriticalActivityEntry e)=>e.Kind==CriticalActivityKind.RETIRED?$"Retirada sin nuevos requisitos ni reactivación de otra versión.\nResponsable/seguimiento: {Form(e).FollowUpAndOwner}":Describe(Form(e));
    public static string SourceText(CriticalActivityEntry e)
    {
        var source=JsonSerializer.Deserialize<CriticalActivitySource>(e.SourceJson)??throw new DocumentWorkflowException("Fuente fijada no interpretable.");
        var sha=Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(e.SourceJson)));
        return $"Autorización fijada: {source.Code} · {source.Name}; ID {source.AuthorizationId}; ámbito {source.RoleScope}\nCompetencias fijadas: {(source.Competencies.Count==0?"Ninguna (brecha)":string.Join("; ",source.Competencies.Select(c=>c.Code+" · "+c.Name+" ("+c.Id+")")))}\nSHA-256 de los bytes UTF-8 del JSON de fuente: {sha}";
    }
    public async Task<CriticalActivityPdf> ExportAsync(ClaimsPrincipal p,Guid? recordId=null,string? expectedFingerprint=null)
    {
        ApplicationUser actor;await using(var db=await contexts.CreateDbContextAsync())actor=await Require(db,p,x=>x.CanPrint,true);var view=await ReadAsync(p);var fingerprint=Fingerprint(view);if(expectedFingerprint!=null&&expectedFingerprint!=fingerprint)throw new DbUpdateConcurrencyException("Cambió la consulta mostrada.");var rows=recordId.HasValue?view.Activities.Where(r=>r.Id==recordId).ToArray():view.Activities.ToArray();if(recordId.HasValue&&rows.Length==0)throw new DocumentWorkflowException("Actividad no localizada.");var emission=Guid.NewGuid();
        var sections=new List<ControlledRecordSection>{new("ALCANCE","Inventario declarado y evidencia nominal actual",new ControlledRecordField[]{new("Emisión",$"Centro {view.Laboratory}; {DocumentControlSupport.Name(actor)} ({actor.Id})\nCaptura {view.CaptureUtc:O}; fecha local {view.LocalDay:dd/MM/yyyy}; actividades mostradas {rows.Length}\nConsulta SHA-256 {fingerprint}"),new("Límites",Scope),new("Reglas", "Vigencia de autorizaciones/evaluaciones: instante UTC exacto; no se alarga hasta fin del día. Última evaluación activa anterior al corte, sin elegir una favorable antigua ni resolver empates automáticamente. PASS, COMPETENTE y APTO son codificaciones positivas; otras no se homologan. Sin fecha explícita de vigencia de competencia no se acredita actualidad. Los datos de Personal son actuales y editables, no instantáneas firmadas históricas; no se certifican sus evidencias documentales ni identidad clínica por esta consulta.")})};
        foreach(var r in rows)
        {
            var fields=new List<ControlledRecordField>{new("Requisito conservado",Describe(r.Requirement),true),new("Situación actual",$"{(r.Retired?"Retirada":"Registrada; validar institucionalmente")}; definición/fuente actual {(r.DefinitionCurrent?"Sí según controles locales":"No / pendiente")}; personas con evidencia nominal {r.NominalPeople}\n{string.Join("\n",r.Gaps)}")};
            foreach(var person in r.People)fields.Add(new($"Persona · {person.Name}",$"Perfil {person.StaffId}; cuenta {person.UserId}; evidencia nominal {(person.NominalEvidence?"Sí, no disponibilidad real":"No / pendiente")}\n{string.Join("\n",person.Details)}",true));
            foreach(var e in r.History)fields.Add(new($"Historia {e.Sequence} · {Kind(e.Kind)}",$"Entrada {e.Id}; destino {e.TargetEntryId}; registro {e.RecordedUtc:O}; {e.RecordedByName} ({e.RecordedByUserId})\nMotivo {e.Reason}\n{DescribeEntry(e)}\n{SourceText(e)}\nEvidencia fijada: {EvidenceText(e)}",true));
            sections.Add(new(r.Code,r.Requirement.Name,fields));
        }
        if(rows.Length==0)sections.Add(new("VACÍO","Sin actividades registradas",new ControlledRecordField[]{new("Advertencia","No equivale a ausencia institucional de actividades críticas ni a cobertura completa.")}));
        var report=new ControlledRecordReport(view.Laboratory,"PER-CRIT / "+emission.ToString("N")[..12],"Actividades técnicas críticas y evidencia nominal","Consulta, no indicador I-09",Version,emission.ToString("N"),sections);var bytes=renderer.Render(report);
        await using(var db=await contexts.CreateDbContextAsync()){await using var tx=await db.Database.BeginTransactionAsync();var current=await Require(db,p,x=>x.CanPrint,true);if(Fingerprint(await Read(db,p))!=fingerprint)throw new DbUpdateConcurrencyException("Cambió la fuente o requisito durante la exportación.");DocumentControlSupport.Audit(db,current.Id,DocumentControlSupport.Name(current),"EXPORT_CRITICAL_ACTIVITY_PDF","CriticalActivityExport",emission,$"Actividad {recordId}; consulta {fingerprint}; SHA-256 PDF {Convert.ToHexString(SHA256.HashData(bytes))}");await db.SaveChangesAsync();await tx.CommitAsync();}return new(bytes,$"Personal_actividades_criticas_{emission:N}.pdf",report);
    }
}

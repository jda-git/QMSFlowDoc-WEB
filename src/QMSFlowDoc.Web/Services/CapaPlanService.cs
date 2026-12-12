using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using QMSFlowDoc.Application.Services.Documents;
using QMSFlowDoc.DocumentStorage;
using QMSFlowDoc.Domain.Entities;
using QMSFlowDoc.Domain.Identity;
using QMSFlowDoc.Infrastructure.Auditing;
using QMSFlowDoc.Infrastructure.Persistence;
using QMSFlowDoc.Infrastructure.Services.Documents;
using QMSFlowDoc.Infrastructure.Services.Quality;

namespace QMSFlowDoc.Web.Services;

public sealed record CapaPlanState(CapaPlanEntry? Plan, DateTime? OriginalImplementation, DateTime? OriginalFinal, DateTime? CurrentImplementation, DateTime? CurrentFinal, IReadOnlyList<CapaPlanEntry> Active)
{
    public CapaPlanEntry? Implementation => Active.SingleOrDefault(e=>e.Kind==CapaPlanKind.RECORD_IMPLEMENTATION);
    public CapaPlanEntry? Verification => Active.LastOrDefault(e=>e.Kind==CapaPlanKind.VERIFY_EFFECTIVENESS);
}
public sealed record CapaPlanCard(Guid CapaId, Guid? NCId, string NCTitle, string Description, CAPAStatus SourceStatus,
    DateTime? SourceDue, DateTime? SourceCompleted, string SourceHash, bool Archived, Guid? RecordId, Guid Token,
    CapaPlanState State, bool SourceMatches, IReadOnlyList<CapaPlanEntry> History, string PrimaryHash, bool PrimaryCurrent, CapaPrimarySnapshot Primary, CapaPrimarySnapshot? Proposed, bool ParentClosed,IReadOnlyList<CapaRecurrenceLink> Incoming,string IncomingDigest,bool NeedsRecurrenceReview);
public sealed record CapaPlanView(DateTime CaptureUtc, DateTime LocalDay, string Laboratory, IReadOnlyList<CapaPlanCard> Rows,
    IReadOnlyList<CoverageChoice> Documents, bool CanApprove, bool CanWithdraw, bool CanPrint, bool IncludeArchived, IReadOnlyList<CoverageChoice> People);
public sealed record CapaPlanPdf(byte[] Bytes, string FileName, ControlledRecordReport Report);

/// <summary>Protected deadlines and documentary execution/effectiveness. Not official I-08 or primary closure.</summary>
public sealed class CapaPlanService(IDbContextFactory<QmsDbContext> contexts, UserManager<ApplicationUser> users,
    IDocumentStorageService storage, TimeProvider clock, IAuditIntegrityKeyProvider keys, IQualityPdfRenderer renderer)
{
    public const string Version="1.3-recurrencias-seguimiento";
    public const string Scope="Originales protegidos, implantación y verificación independiente; conciliación EXPLÍCITA con la ficha, sin cambiar dueño/DueDate ni cerrar/reabrir la NC automáticamente. Las recurrencias entre expedientes se vinculan por decisión documentada, no por similitud de texto. Un vínculo nuevo exige revisar la eficacia del antecedente; no declara ineficacia ni reabre casos por sí solo. Se preservan historia y originales frente a prórrogas/retiradas. Las fechas reales son de calendario, sin hora acreditada. Seguimiento por periodo y pendientes, no reconstrucción histórica ni cálculo I-08. Faltan validar cobertura, población, fuentes reales y configuración institucional. Sin datos de pacientes.";
    private DateTime Now=>clock.GetUtcNow().UtcDateTime;
    private DateTime Day=>TimeZoneInfo.ConvertTimeFromUtc(Now,TimeZoneInfo.FindSystemTimeZoneById("Europe/Madrid")).Date;
    private static string Encode<T>(T x)=>JsonSerializer.Serialize(x);
    private static string Hash(string x)=>Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(x)));
    private static string Stamp(CapaPlanEntry e)=>Encode(new{e.Id,e.RecordId,e.CapaId,e.Sequence,e.PreviousEntryId,e.TargetEntryId,e.Kind,e.FormJson,e.SourcesJson,e.Reason,Ticks=e.RecordedUtc.Ticks,e.RecordedByUserId,e.RecordedByName});
    public static CapaPlanForm Form(CapaPlanEntry e)=>JsonSerializer.Deserialize<CapaPlanForm>(e.FormJson)??throw new DocumentWorkflowException("Plan CAPA no interpretable.");
    public static string Kind(CapaPlanKind k)=>k switch{CapaPlanKind.REGISTER_PLAN=>"Registrar plan y fechas originales",CapaPlanKind.EXTEND_IMPLEMENTATION=>"Prórroga de implantación",CapaPlanKind.EXTEND_FINAL=>"Prórroga de cierre con eficacia",CapaPlanKind.WITHDRAW_LAST=>"Retirada de última entrada por error factual",CapaPlanKind.RECORD_IMPLEMENTATION=>"Registrar implantación real",CapaPlanKind.VERIFY_EFFECTIVENESS=>"Verificar eficacia",CapaPlanKind.RECONCILE_PRIMARY=>"Conciliar ficha principal",CapaPlanKind.LINK_RECURRENCE=>"Vincular recurrencia a otro expediente",_=>"Entrada no reconocida"};
    public static string Result(CapaEffectivenessResult? r)=>r switch{CapaEffectivenessResult.EFFECTIVE=>"Eficaz",CapaEffectivenessResult.NOT_EFFECTIVE=>"No eficaz",CapaEffectivenessResult.INCONCLUSIVE=>"No concluyente",_=>"Sin verificar"};
    public static string Recurrence(CapaRecurrenceObservation? r)=>r switch{CapaRecurrenceObservation.NONE_OBSERVED=>"No observada en el periodo revisado",CapaRecurrenceObservation.OBSERVED=>"Observada",CapaRecurrenceObservation.NOT_ASSESSED=>"No valorada / evidencia insuficiente",_=>"No consta"};
    public static string Progress(CapaPlanState s)=>s.Plan==null?"Sin plan activo":s.Implementation==null?"Implantación pendiente; eficacia sin verificar":s.Verification==null?"Implantada; eficacia pendiente":$"Eficacia: {Result(Form(s.Verification).EffectivenessResult)} (no cierra la NC)";
    public static string DisplayProgress(CapaPlanCard c)=>c.NeedsRecurrenceReview?"Revisión de eficacia pendiente por recurrencias vinculadas; resultado anterior conservado":Progress(c.State);
    public static string Date(DateTime? d)=>d.HasValue?d.Value.ToString("dd/MM/yyyy"):"No consta";
    private static string Identity(CapaAction c)=>Encode(new{c.Id,c.NCId,c.ActionType,c.Description});
    private sealed record Sources(string Identity, DateTime? LegacyDue, CAPAStatus LegacyStatus, string DocumentCode, string DocumentVersion, Guid VersionId, string FileHash, DateTime? PreviousOperationalDue = null, string? ImplementationByName = null, CapaPrimaryTransition? PrimaryTransition = null,CapaPrimarySnapshot? RecurrenceAntecedent=null,Guid[]? ReviewedRecurrenceIds=null);
    internal static async Task<ApplicationUser> Require(QmsDbContext db,ClaimsPrincipal p,Func<RolePermission,bool> allow,bool print=false)
    {
        if(p.Identity?.IsAuthenticated!=true||!Guid.TryParse(p.FindFirstValue(ClaimTypes.NameIdentifier),out var id))throw new UnauthorizedAccessException("Identifíquese.");
        var u=await DocumentControlSupport.PermissionAsync(db,id,"Quality",allow);await DocumentControlSupport.PermissionAsync(db,id,"Documents",x=>print?x.CanPrint:x.CanRead);
        if(u.LockoutEnabled&&u.LockoutEnd>DateTimeOffset.UtcNow)throw new UnauthorizedAccessException("Cuenta bloqueada.");return u;
    }
    internal static Task<bool> Admin(QmsDbContext db,Guid id)=>(from m in db.UserRoles join r in db.Roles on m.RoleId equals r.Id where m.UserId==id&&r.Name=="Administrador" select r.Id).AnyAsync();
    private static async Task<bool> Has(QmsDbContext db,ClaimsPrincipal p,Func<RolePermission,bool> allow,bool print=false){try{await Require(db,p,allow,print);return true;}catch(DocumentWorkflowException){return false;}catch(UnauthorizedAccessException){return false;}}
    public static CapaPlanState State(IReadOnlyCollection<CapaPlanEntry> history)
    {
        var active=new List<CapaPlanEntry>();Guid? previous=null;int seq=0;
        foreach(var e in history.OrderBy(e=>e.Sequence))
        {
            if(e.Sequence!=++seq||e.PreviousEntryId!=previous||!Enum.IsDefined(e.Kind))throw new DocumentWorkflowException("Secuencia de plan CAPA incoherente.");
            if(e.Kind==CapaPlanKind.WITHDRAW_LAST)
            {
                if(active.Count==0||e.TargetEntryId!=active[^1].Id)throw new DocumentWorkflowException("Retirada CAPA incoherente.");active.RemoveAt(active.Count-1);
            }
            else if(e.Kind==CapaPlanKind.REGISTER_PLAN)
            {
                if(active.Count!=0||e.TargetEntryId.HasValue)throw new DocumentWorkflowException("Existe un plan original activo.");active.Add(e);
            }
            else if(e.Kind==CapaPlanKind.RECONCILE_PRIMARY)
            {
                if(active.Count==0||e.TargetEntryId!=CapaPlanTimeline.Decision(active)?.Id)throw new DocumentWorkflowException("Conciliación sin decisión vinculada.");
            }
            else if(e.Kind==CapaPlanKind.VERIFY_EFFECTIVENESS)
            {
                var executionEntry=active.SingleOrDefault(x=>x.Kind==CapaPlanKind.RECORD_IMPLEMENTATION);
                if(executionEntry==null||e.TargetEntryId!=executionEntry.Id||Form(executionEntry).ImplementationByUserId==e.RecordedByUserId)throw new DocumentWorkflowException("Verificación sin implantación vinculada o sin independencia.");
                active.Add(e);
            }
            else
            {
                if(active.Count==0||e.TargetEntryId!=active[0].Id)throw new DocumentWorkflowException("Prórroga sin plan de origen.");active.Add(e);
                if(e.Kind==CapaPlanKind.RECORD_IMPLEMENTATION&&active.Count(x=>x.Kind==CapaPlanKind.RECORD_IMPLEMENTATION)!=1)throw new DocumentWorkflowException("Implantación duplicada.");
            }
            previous=e.Id;
        }
        if(active.Count==0)return new(null,null,null,null,null,active.AsReadOnly());
        var plan=Form(active[0]);var implementation=plan.OriginalImplementationDue;var final=plan.OriginalFinalDue;
        foreach(var e in active.Where(e=>e.Kind==CapaPlanKind.EXTEND_IMPLEMENTATION||e.Kind==CapaPlanKind.EXTEND_FINAL))
        {
            var f=Form(e);var old=e.Kind==CapaPlanKind.EXTEND_IMPLEMENTATION?implementation:final;
            if(!old.HasValue||!f.NewDue.HasValue||f.NewDue.Value.Date<=old.Value.Date)throw new DocumentWorkflowException("Prórroga CAPA no progresiva.");
            if(e.Kind==CapaPlanKind.EXTEND_IMPLEMENTATION)implementation=f.NewDue;else final=f.NewDue;
        }
        return new(active[0],plan.OriginalImplementationDue,plan.OriginalFinalDue,implementation,final,active.AsReadOnly());
    }
    private async Task<List<CapaPlanRecord>> History(QmsDbContext db)
    {
        var roots=await CapaHistoryGuard.ReadAsync(db,keys);foreach(var r in roots)State(r.Entries);
        return roots;
    }
    public async Task<CapaPlanView> ReadAsync(ClaimsPrincipal p,bool archived=false)
    {
        await using var db=await contexts.CreateDbContextAsync();await using var tx=await db.Database.BeginTransactionAsync();var view=await ReadInTransactionAsync(db,p,archived);await tx.CommitAsync();
        await using(var fresh=await contexts.CreateDbContextAsync())await Require(fresh,p,x=>x.CanRead);return view;
    }
    internal async Task<CapaPlanView> ReadInTransactionAsync(QmsDbContext db,ClaimsPrincipal p,bool archived)
    {
        var u=await Require(db,p,x=>x.CanRead);var admin=await Admin(db,u.Id);if(archived&&!admin)throw new UnauthorizedAccessException("Papelera solo para administrador.");
        var roots=await History(db);var ncs=await db.Nonconformities.IgnoreQueryFilters().AsNoTracking().Select(n=>new{n.Id,n.Title,n.IsDeleted,n.Status}).ToDictionaryAsync(n=>n.Id);
        var actions=await db.CapaActions.IgnoreQueryFilters().AsNoTracking().ToListAsync();var rows=new List<CapaPlanCard>();
        foreach(var c in actions.OrderBy(c=>c.Id))
        {
            var hasParent=c.NCId.HasValue&&ncs.ContainsKey(c.NCId.Value);var hidden=c.IsDeleted||!hasParent||ncs[c.NCId!.Value].IsDeleted;if(hidden&&!archived)continue;
            var root=roots.SingleOrDefault(r=>r.CapaId==c.Id);var state=State(root?.Entries??[]);var matches=state.Plan==null||JsonSerializer.Deserialize<Sources>(state.Plan.SourcesJson)?.Identity==Identity(c);
            var incoming=CapaHistoryGuard.Incoming(roots,c.Id);
            rows.Add(new(c.Id,c.NCId,hasParent?ncs[c.NCId!.Value].Title:"NC no disponible",c.Description,c.Status,c.DueDate,c.CompletedAt,Hash(Identity(c)),hidden,root?.Id,root?.RevisionToken??Guid.Empty,state,matches,Array.AsReadOnly(root?.Entries.OrderBy(e=>e.Sequence).ToArray()??[]),CapaHistoryGuard.PrimaryHash(c),root!=null&&CapaHistoryGuard.IsCurrent(c,root,roots),CapaPrimarySnapshot.Capture(c),state.Plan!=null?CapaHistoryGuard.Project(c,root!,roots):null,hasParent&&ncs[c.NCId!.Value].Status==NCStatus.CLOSED,incoming,CapaHistoryGuard.RecurrenceDigest(incoming),incoming.Count>0&&(root==null||CapaHistoryGuard.NeedsRecurrenceReview(root,roots))));
        }
        var docs=await(from v in db.DocumentVersions.AsNoTracking() join d in db.Documents.AsNoTracking() on v.DocumentId equals d.Id where !d.IsDeleted&&d.Status==DocumentStatus.APPROVED&&v.IsCurrent&&!v.IsCandidate select new CoverageChoice(v.Id,d.DocCode+" · "+d.Title+" · v"+v.VersionLabel,null)).ToListAsync();
        var approve=await Has(db,p,x=>x.CanEdit&&x.CanApprove);var print=await Has(db,p,x=>x.CanPrint,true);
        var lab=await db.SystemSettings.Where(s=>s.Key=="Laboratory.OrganizationName").Select(s=>s.Value).FirstOrDefaultAsync()??"QMSFlowDoc";
        var people=await db.Users.AsNoTracking().OrderBy(u=>u.FullName).Select(u=>new CoverageChoice(u.Id,(u.FullName==""?u.UserName:u.FullName)+(u.IsActive?"":" (cuenta inactiva; solo referencia histórica)"),null)).ToListAsync();
        var capture=Now;var day=Day;
        return new(capture,day,lab,rows.AsReadOnly(),docs.AsReadOnly(),approve,admin&&approve,print,archived,people.AsReadOnly());
    }
    private async Task<Sources> Evidence(QmsDbContext db,CapaAction c,CapaPlanForm f)
    {
        var v=await db.DocumentVersions.AsNoTracking().SingleOrDefaultAsync(v=>v.Id==f.EvidenceVersionId)??throw new DocumentWorkflowException("Seleccione la versión de evidencia.");
        var d=await db.Documents.AsNoTracking().SingleOrDefaultAsync(d=>d.Id==v.DocumentId)??throw new DocumentWorkflowException("Documento no disponible.");
        if(d.IsDeleted||d.Status!=DocumentStatus.APPROVED||!v.IsCurrent||v.IsCandidate||v.ApprovedByUserId==null||v.ApprovalDate==null||v.ApprovalDate>Now||v.EffectiveFrom==null||v.EffectiveFrom>Now||v.UrgentValidUntil.HasValue||d.NextReviewDue?.Date<Day||v.Sha256?.Length!=64||!v.Sha256.All(Uri.IsHexDigit))throw new DocumentWorkflowException("Evidencia actual aprobada/en vigor, con huella y sin revisión vencida o autorización urgente requerida.");
        await DocumentControlSupport.VerifyFileAsync(storage,v);return new(Identity(c),c.DueDate,c.Status,d.DocCode,v.VersionLabel,v.Id,v.Sha256!);
    }
    public async Task RecordAsync(ClaimsPrincipal p,Guid capaId,Guid token,string expectedSourceHash,CapaPlanKind kind,CapaPlanForm input,string password,string reason)
    {
        if(!Enum.IsDefined(kind))throw new DocumentWorkflowException("Operación no reconocida.");var f=JsonSerializer.Deserialize<CapaPlanForm>(Encode(input))!;DocumentReviewPolicy.Required(reason,"motivo documentado",2000);
        foreach(var s in new[]{f.EffectivenessCriteria,f.VerificationMethod,f.ImpactAndInterimMeasures,f.FollowUpAndCommunication,f.ImplementationDetails,f.Findings,f.RelationshipAssessment})if(s==null||s.Length>6000)throw new DocumentWorkflowException("Textos de hasta 6000 caracteres.");
        var implementing=kind==CapaPlanKind.RECORD_IMPLEMENTATION;var verifying=kind==CapaPlanKind.VERIFY_EFFECTIVENESS;
        var linking=kind==CapaPlanKind.LINK_RECURRENCE;
        if(!linking&&(f.RelatedCapaId.HasValue||f.OccurrenceDate.HasValue||!string.IsNullOrEmpty(f.RelatedSourceHash)||!string.IsNullOrWhiteSpace(f.RelationshipAssessment))||!verifying&&(f.RecurrenceLinksReviewed||!string.IsNullOrEmpty(f.RecurrenceReviewHash)))throw new DocumentWorkflowException("No mezcle vínculo/valoración de recurrencias con otra operación.");
        var reconciling=kind==CapaPlanKind.RECONCILE_PRIMARY;
        if(!reconciling&&(f.PrimaryReviewed||!string.IsNullOrEmpty(f.PrimarySourceHash)))throw new DocumentWorkflowException("No mezcle una conciliación con otra decisión.");
        if(!implementing&&(f.ImplementationDate.HasValue||f.ImplementationByUserId.HasValue||!string.IsNullOrWhiteSpace(f.ImplementationDetails))
            ||!verifying&&(f.ObservationStart.HasValue||f.ObservationEnd.HasValue||f.VerificationDate.HasValue||f.EffectivenessResult.HasValue||f.RecurrenceObservation.HasValue||f.CriteriaReviewed||!string.IsNullOrWhiteSpace(f.Findings)))throw new DocumentWorkflowException("No mezcle campos de implantación, verificación y planificación.");
        f.ImplementationDate=f.ImplementationDate?.Date;f.ObservationStart=f.ObservationStart?.Date;f.ObservationEnd=f.ObservationEnd?.Date;f.VerificationDate=f.VerificationDate?.Date;
        await using var db=await contexts.CreateDbContextAsync();var u=await Require(db,p,x=>x.CanEdit&&x.CanApprove);if(kind==CapaPlanKind.WITHDRAW_LAST&&!await Admin(db,u.Id))throw new UnauthorizedAccessException("Retirada solo para administrador.");
        await DocumentControlSupport.ConfirmAsync(db,users,u.Id,password);await using var tx=await db.Database.BeginTransactionAsync();u=await Require(db,p,x=>x.CanEdit&&x.CanApprove);if(kind==CapaPlanKind.WITHDRAW_LAST&&!await Admin(db,u.Id))throw new UnauthorizedAccessException();
        var c=await db.CapaActions.AsNoTracking().SingleOrDefaultAsync(c=>c.Id==capaId&&!c.IsDeleted)??throw new DocumentWorkflowException("CAPA no disponible.");
        var parent=c.NCId.HasValue?await db.Nonconformities.AsNoTracking().SingleOrDefaultAsync(n=>n.Id==c.NCId.Value&&!n.IsDeleted):null;
        if(parent==null)throw new DocumentWorkflowException("Regularice la NC de origen antes de registrar un plan.");
        if(Hash(Identity(c))!=expectedSourceHash)throw new DbUpdateConcurrencyException("La ficha CAPA ha cambiado.");
        var roots=await History(db);var root=roots.SingleOrDefault(r=>r.CapaId==capaId);if(root!=null&&root.RevisionToken!=token||root==null&&token!=Guid.Empty)throw new DbUpdateConcurrencyException();
        var state=State(root?.Entries??[]);Guid? target=null;
        if(parent.Status==NCStatus.CLOSED&&(linking||reconciling||root?.Entries.Any(e=>e.Kind==CapaPlanKind.RECONCILE_PRIMARY)==true))throw new DocumentWorkflowException("La NC está cerrada. Valore y documente su reapertura en el circuito principal antes de cambiar/conciliar este control.");
        CapaPrimaryTransition? transition=null;
        CapaPrimarySnapshot? antecedent=null;Guid[]? reviewedLinks=null;
        if(kind==CapaPlanKind.REGISTER_PLAN)
        {
            if(state.Plan!=null)throw new DocumentWorkflowException("El original está protegido. No se sustituye registrando otro plan.");
            if(!f.OriginalDatesChecked||!f.OriginalPlanDate.HasValue||f.OriginalPlanDate.Value.Date==DateTime.MinValue.Date||f.OriginalPlanDate.Value.Date>Day||!f.OriginalFinalDue.HasValue||f.OriginalFinalDue.Value.Date<f.OriginalPlanDate.Value.Date
                ||f.OriginalImplementationDue.HasValue&&(f.OriginalImplementationDue.Value.Date<f.OriginalPlanDate.Value.Date||f.OriginalImplementationDue.Value.Date>f.OriginalFinalDue.Value.Date)||f.NewDue.HasValue)throw new DocumentWorkflowException("Confirme fechas originales coherentes desde el plan aprobado; no se infieren del plazo heredado.");
            DocumentReviewPolicy.Required(f.EffectivenessCriteria,"criterios medibles de eficacia",6000);DocumentReviewPolicy.Required(f.VerificationMethod,"método/fuente y seguimiento de verificación",6000);
        }
        else
        {
            if(state.Plan==null)throw new DocumentWorkflowException("Primero registre el plan original.");target=kind==CapaPlanKind.WITHDRAW_LAST?state.Active[^1].Id:state.Plan.Id;
            if(f.OriginalPlanDate.HasValue||f.OriginalFinalDue.HasValue||f.OriginalImplementationDue.HasValue||f.OriginalDatesChecked||!string.IsNullOrWhiteSpace(f.EffectivenessCriteria)||!string.IsNullOrWhiteSpace(f.VerificationMethod))throw new DocumentWorkflowException("Esta operación no reescribe el plan original.");
            if(!implementing)DocumentReviewPolicy.Required(f.ImpactAndInterimMeasures,kind==CapaPlanKind.WITHDRAW_LAST?"evidencia y valoración del error factual":"impacto y medidas provisionales",6000);DocumentReviewPolicy.Required(f.FollowUpAndCommunication,"seguimiento y comunicación a responsables",6000);
            if(linking)
            {
                if(f.NewDue.HasValue||!f.RelatedCapaId.HasValue||f.RelatedCapaId==c.Id||!f.OccurrenceDate.HasValue||f.OccurrenceDate.Value.Date==DateTime.MinValue.Date||f.OccurrenceDate.Value.Date>Day)throw new DocumentWorkflowException("Identifique otro antecedente y fecha de ocurrencia real hasta hoy; no se cambian plazos.");
                if(JsonSerializer.Deserialize<Sources>(state.Plan.SourcesJson)?.Identity!=Identity(c))throw new DocumentWorkflowException("Cambió el alcance de la CAPA recurrente.");
                var other=await db.CapaActions.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==f.RelatedCapaId.Value&&!x.IsDeleted)??throw new DocumentWorkflowException("Antecedente no disponible; regularice su archivo antes de vincular.");
                if(!other.NCId.HasValue||other.NCId==c.NCId||!await db.Nonconformities.AnyAsync(n=>n.Id==other.NCId.Value&&!n.IsDeleted))throw new DocumentWorkflowException("El antecedente debe pertenecer a otro expediente NC disponible.");
                if(CapaHistoryGuard.PrimaryHash(other)!=f.RelatedSourceHash)throw new DbUpdateConcurrencyException("El antecedente cambió. Actualice y vuelva a contrastar.");
                if(CapaHistoryGuard.Links(roots).Any(l=>l.OriginCapaId==c.Id&&l.RelatedCapaId==other.Id)||CapaHistoryGuard.WouldCycle(roots,c.Id,other.Id))throw new DocumentWorkflowException("No se duplican vínculos activos ni se permiten ciclos de recurrencia.");
                DocumentReviewPolicy.Required(f.RelationshipAssessment,"criterio y evidencia de relación con el antecedente, no mera similitud de texto",6000);
                f.OccurrenceDate=f.OccurrenceDate.Value.Date;antecedent=CapaPrimarySnapshot.Capture(other);
            }
            else if(reconciling)
            {
                if(!f.PrimaryReviewed||f.PrimarySourceHash!=CapaHistoryGuard.PrimaryHash(c))throw new DbUpdateConcurrencyException("Revise y confirme la ficha primaria actual antes de conciliar.");
                if(f.NewDue.HasValue)throw new DocumentWorkflowException("La conciliación no cambia plazos.");
                if(JsonSerializer.Deserialize<Sources>(state.Plan.SourcesJson)?.Identity!=Identity(c))throw new DocumentWorkflowException("Cambió el alcance de la acción. Revise el original antes de conciliar.");
                if(c.Status==CAPAStatus.CANCELLED&&!await Admin(db,u.Id))throw new UnauthorizedAccessException("Reactivar una CAPA cancelada requiere administrador, motivo y evidencia.");
                if(CapaHistoryGuard.IsCurrent(c,root!,roots))throw new DocumentWorkflowException("La ficha ya está conciliada con la decisión actual.");
                target=CapaPlanTimeline.Decision(state.Active)!.Id;
                transition=new(CapaPrimarySnapshot.Capture(c),CapaHistoryGuard.Project(c,root!,roots));
                if (transition.After.Status == CAPAStatus.VERIFIED)
                {
                    try
                    {
                        AmfeHistoryGuard.RequireNcReassessment(await AmfeHistoryGuard.ReadAsync(db, keys), parent, new[] { c },
                            CapaHistoryGuard.Incoming(roots, c.Id).Count > 0,
                            root!.Entries.Where(e => e.Kind is CapaPlanKind.VERIFY_EFFECTIVENESS or CapaPlanKind.LINK_RECURRENCE)
                                .Select(e => (DateTime?)e.RecordedUtc).Max());
                    }
                    catch (AmfeIntegrityException ex) { throw new DocumentWorkflowException(ex.Message); }
                }
            }
            else if(implementing||verifying)
            {
                if(f.NewDue.HasValue)throw new DocumentWorkflowException("Una ejecución/verificación no prorroga plazos.");
                if(JsonSerializer.Deserialize<Sources>(state.Plan.SourcesJson)?.Identity!=Identity(c))throw new DocumentWorkflowException("Cambió el alcance de la CAPA; revise el plan antes de documentar ejecución/eficacia.");
                if(c.Status==CAPAStatus.CANCELLED)throw new DocumentWorkflowException("La acción fuente está cancelada; concilie el circuito primario antes de registrar ejecución/eficacia.");
                if(implementing)
                {
                    if(state.Implementation!=null)throw new DocumentWorkflowException("La implantación activa ya está registrada. No se sobrescribe.");
                    if(!f.ImplementationDate.HasValue||f.ImplementationDate.Value<Form(state.Plan).OriginalPlanDate!.Value.Date||f.ImplementationDate.Value>Day||!f.ImplementationByUserId.HasValue||!await db.Users.AnyAsync(x=>x.Id==f.ImplementationByUserId.Value))throw new DocumentWorkflowException("Indique fecha real entre el plan original y hoy, y una persona ejecutora identificada en el sistema.");
                    DocumentReviewPolicy.Required(f.ImplementationDetails,"actuaciones realizadas y evidencia de implantación",6000);
                }
                else
                {
                    var execution=state.Implementation??throw new DocumentWorkflowException("Registre primero la implantación real; DONE/CompletedAt no la sustituyen.");
                    target=execution.Id;
                    if(Form(execution).ImplementationByUserId==u.Id)throw new DocumentWorkflowException("La verificación debe realizarla una persona distinta de la ejecutora, también si es administrador.");
                    if(!f.CriteriaReviewed||!f.EffectivenessResult.HasValue||!Enum.IsDefined(f.EffectivenessResult.Value)||!f.RecurrenceObservation.HasValue||!Enum.IsDefined(f.RecurrenceObservation.Value))throw new DocumentWorkflowException("Revise los criterios del plan y declare resultado y valoración de recurrencia.");
                    if(!f.ObservationStart.HasValue||!f.ObservationEnd.HasValue||!f.VerificationDate.HasValue||f.ObservationStart.Value<Form(execution).ImplementationDate!.Value.Date||f.ObservationEnd.Value<f.ObservationStart.Value||f.VerificationDate.Value<f.ObservationEnd.Value||f.VerificationDate.Value>Day)throw new DocumentWorkflowException("Fechas incoherentes: implantación, inicio, fin de observación y verificación hasta hoy, en ese orden.");
                    if(state.Verification!=null&&f.VerificationDate.Value<Form(state.Verification).VerificationDate!.Value.Date)throw new DocumentWorkflowException("No se retrofecha una nueva verificación por delante de la anterior conservada.");
                    if(f.EffectivenessResult==CapaEffectivenessResult.EFFECTIVE&&f.RecurrenceObservation!=CapaRecurrenceObservation.NONE_OBSERVED)throw new DocumentWorkflowException("No declare eficaz con recurrencia observada o sin valorar. Registre un resultado no eficaz/no concluyente y seguimiento.");
                    DocumentReviewPolicy.Required(f.Findings,"hallazgos y comparación con cada criterio del plan",6000);
                    var incoming=CapaHistoryGuard.Incoming(roots,c.Id);
                    if(incoming.Count>0)
                    {
                        if(!f.RecurrenceLinksReviewed||f.RecurrenceReviewHash!=CapaHistoryGuard.RecurrenceDigest(incoming))throw new DbUpdateConcurrencyException("Revise todas las recurrencias vinculadas actuales; no se hereda una valoración anterior.");
                        if(f.VerificationDate.Value<incoming.Max(l=>l.OccurredOn))throw new DocumentWorkflowException("La verificación no puede ser anterior a una recurrencia que declara haber revisado.");
                        if(f.RecurrenceObservation==CapaRecurrenceObservation.NONE_OBSERVED&&incoming.Any(l=>l.OccurredOn>=f.ObservationStart.Value&&l.OccurredOn<=f.ObservationEnd.Value))throw new DocumentWorkflowException("Hay una recurrencia vinculada dentro del periodo observado: no declare ausencia de recurrencia. Revise resultado, periodo y evidencia sin ocultar el episodio.");
                        reviewedLinks=incoming.Select(l=>l.EntryId).ToArray();
                    }
                    else if(f.RecurrenceLinksReviewed||!string.IsNullOrEmpty(f.RecurrenceReviewHash))throw new DbUpdateConcurrencyException("Cambió el conjunto de recurrencias; actualice la consulta.");
                }
            }
            else if(kind==CapaPlanKind.WITHDRAW_LAST){if(f.NewDue.HasValue)throw new DocumentWorkflowException("Retirada sin nueva fecha; se conserva todo el historial.");}
            else
            {
                if(JsonSerializer.Deserialize<Sources>(state.Plan.SourcesJson)?.Identity!=Identity(c))throw new DocumentWorkflowException("Cambió el alcance de la CAPA; revise el plan, no amplíe un original de otra definición.");
                var old=kind==CapaPlanKind.EXTEND_IMPLEMENTATION?state.CurrentImplementation:state.CurrentFinal;
                if(kind==CapaPlanKind.EXTEND_IMPLEMENTATION&&state.Implementation!=null||state.Verification!=null&&Form(state.Verification).EffectivenessResult==CapaEffectivenessResult.EFFECTIVE)throw new DocumentWorkflowException("No prorrogue una implantación registrada ni un plan con eficacia declarada. Revise los hechos y el seguimiento.");
                if(!old.HasValue||!f.NewDue.HasValue||f.NewDue.Value.Date<=old.Value.Date)throw new DocumentWorkflowException("La prórroga requiere plazo previo documentado y nueva fecha posterior.");
                if(kind==CapaPlanKind.EXTEND_IMPLEMENTATION&&state.CurrentFinal.HasValue&&f.NewDue.Value.Date>state.CurrentFinal.Value.Date)throw new DocumentWorkflowException("La implantación no puede superar el plazo final vigente. Revise primero el final si procede.");
                if(c.Status==CAPAStatus.CANCELLED||c.Status==CAPAStatus.VERIFIED||kind==CapaPlanKind.EXTEND_IMPLEMENTATION&&(c.CompletedAt.HasValue||c.Status==CAPAStatus.DONE))throw new DocumentWorkflowException("La ficha fuente figura cancelada/verificada o la implantación terminada. Investigue el circuito de origen, no prorrogue una acción concluida.");
                if(parent.Status==NCStatus.CLOSED)throw new DocumentWorkflowException("La NC fuente está cerrada: no se prorroga sin valorar su reapertura en el circuito primario.");
            }
        }
        var source=await Evidence(db,c,f);source=source with{PreviousOperationalDue=kind==CapaPlanKind.EXTEND_IMPLEMENTATION?state.CurrentImplementation:kind==CapaPlanKind.EXTEND_FINAL?state.CurrentFinal:null,ImplementationByName=implementing?DocumentControlSupport.Name(await db.Users.AsNoTracking().SingleAsync(x=>x.Id==f.ImplementationByUserId)):null,PrimaryTransition=transition,RecurrenceAntecedent=antecedent,ReviewedRecurrenceIds=reviewedLinks};await Require(db,p,x=>x.CanEdit&&x.CanApprove);
        if(root==null){root=new(){Id=Guid.NewGuid(),CapaId=c.Id,RevisionToken=Guid.NewGuid()};db.CapaPlanRecords.Add(root);DocumentControlSupport.Audit(db,u.Id,DocumentControlSupport.Name(u),"CREATE_CAPA_PLAN",nameof(CapaPlanRecord),root.Id,Encode(new{root.Id,root.CapaId}));}
        var previous=root.Entries.OrderBy(e=>e.Sequence).LastOrDefault();var e=new CapaPlanEntry{Id=Guid.NewGuid(),RecordId=root.Id,CapaId=c.Id,Sequence=(previous?.Sequence??0)+1,PreviousEntryId=previous?.Id,TargetEntryId=target,Kind=kind,FormJson=Encode(f),SourcesJson=Encode(source),Reason=reason,RecordedUtc=Now,RecordedByUserId=u.Id,RecordedByName=DocumentControlSupport.Name(u)};
        root.Entries.Add(e);db.CapaPlanEntries.Add(e);root.RevisionToken=Guid.NewGuid();DocumentControlSupport.Audit(db,u.Id,DocumentControlSupport.Name(u),"APPEND_CAPA_PLAN",nameof(CapaPlanEntry),e.Id,Stamp(e));
        if(transition!=null)
        {
            db.CapaActions.Attach(c);transition.After.Apply(c);
            DocumentControlSupport.Audit(db,u.Id,DocumentControlSupport.Name(u),"RECONCILE_CONTROLLED_CAPA",nameof(CapaAction),c.Id,$"Entrada {e.Id}; motivo {reason}; antes/después {Encode(transition)}");
        }
        await db.SaveChangesAsync();await tx.CommitAsync();
    }
    public async Task<CapaPlanPdf> ExportAsync(ClaimsPrincipal p,Guid capaId,bool archived=false)
    {
        ApplicationUser emitter;await using(var db=await contexts.CreateDbContextAsync())emitter=await Require(db,p,x=>x.CanPrint,true);
        var v=await ReadAsync(p,archived);var c=v.Rows.SingleOrDefault(c=>c.CapaId==capaId)??throw new DocumentWorkflowException("CAPA no disponible en la consulta.");
        var fields=new List<ControlledRecordField>{new("Identificación",$"CAPA {c.CapaId}; NC {c.NCId} · {c.NCTitle}\nDescripción actual: {c.Description}\nCaptura: {v.CaptureUtc:O}; emisor: {DocumentControlSupport.Name(emitter)} ({emitter.Id})\nFuente heredada: estado {c.SourceStatus}, plazo {Date(c.SourceDue)}, finalización {Date(c.SourceCompleted)}. No es eficacia acreditada.\nAlcance actual coincide con plan registrado: {(c.SourceMatches?"Sí":"No")}; papelera: {(c.Archived?"Sí":"No")}"),new("Alcance",Scope),new("Plazos separados",$"Original implantación: {Date(c.State.OriginalImplementation)}; operativo controlado: {Date(c.State.CurrentImplementation)}\nOriginal cierre CON eficacia: {Date(c.State.OriginalFinal)}; operativo controlado: {Date(c.State.CurrentFinal)}\nLos plazos heredados de la ficha y la planificación controlada no se sincronizan automáticamente. No se homologan prórrogas previas ni cumplimiento original.")};
        fields.Add(new("Seguimiento estructurado",DisplayProgress(c)+"\nLa última verificación activa no sustituye ni borra los intentos previos. Un resultado no eficaz/no concluyente sigue pendiente; el cierre primario se concilia por separado."));
        fields.Add(new("Conciliación de ficha principal",$"Conciliación actual autenticada y coincidente: {(c.PrimaryCurrent?"Sí":"No / pendiente")}; NC fuente cerrada: {(c.ParentClosed?"Sí":"No")}\nFicha actual: {PrimaryDescription(c.Primary)}\nPropuesta según control: {(c.Proposed==null?"Sin plan activo":PrimaryDescription(c.Proposed))}\nNo se traslada ningún dato al emitir este PDF. DueDate y dueño no se sincronizan con plazos/ejecutor; cierre de NC separado."));
        fields.Add(new("Recurrencias vinculadas desde otros expedientes",$"Vínculos activos recibidos: {c.Incoming.Count}; revisión específica pendiente: {(c.NeedsRecurrenceReview?"Sí":"No / no consta vínculo activo")}\n"+string.Join("\n",c.Incoming.Select(l=>$"Entrada {l.EntryId}; origen CAPA {l.OriginCapaId}; ocurrencia declarada {Date(l.OccurredOn)}; registrado {l.RecordedUtc:O}"))+"\nSon declaraciones explícitas documentadas, no detección exhaustiva ni clasificación automática de ineficacia. Los orígenes archivados no se eliminan del seguimiento.",true));
        if(c.State.Plan!=null)fields.Add(new("Plan original activo",Describe(c.State.Plan),true));
        if(c.State.Implementation!=null)fields.Add(new("Implantación activa",Describe(c.State.Implementation),true));
        if(c.State.Verification!=null)fields.Add(new("Última verificación activa",Describe(c.State.Verification),true));
        var history=c.History.Select(e=>new ControlledRecordField($"Entrada {e.Sequence} · {Kind(e.Kind)}",Describe(e),true)).DefaultIfEmpty(new("Sin control registrado","No consta fecha original contrastada; no se infiere desde DueDate.")).ToArray();
        var report=new ControlledRecordReport(v.Laboratory,"CAPA-PLAN / "+capaId.ToString("N")[..12],"Control de plazos, ejecución y eficacia CAPA",c.NeedsRecurrenceReview?"Revisión de eficacia pendiente":Progress(c.State),Version,c.Token.ToString("N"),new[]{new ControlledRecordSection("PLAN","Fechas, fuente y alcance",fields),new ControlledRecordSection("HISTORIA","Todas las entradas conservadas",history)});
        var bytes=renderer.Render(report);await using(var db=await contexts.CreateDbContextAsync()){await using var tx=await db.Database.BeginTransactionAsync();var u=await Require(db,p,x=>x.CanPrint,true);if(archived&&!await Admin(db,u.Id))throw new UnauthorizedAccessException();var all=await History(db);var root=all.SingleOrDefault(r=>r.CapaId==capaId);var primary=await db.CapaActions.IgnoreQueryFilters().AsNoTracking().SingleOrDefaultAsync(x=>x.Id==capaId);if((root?.RevisionToken??Guid.Empty)!=c.Token||primary==null||CapaHistoryGuard.PrimaryHash(primary)!=c.PrimaryHash||CapaHistoryGuard.RecurrenceDigest(CapaHistoryGuard.Incoming(all,capaId))!=c.IncomingDigest)throw new DbUpdateConcurrencyException();DocumentControlSupport.Audit(db,u.Id,DocumentControlSupport.Name(u),"EXPORT_CAPA_PLAN_PDF","CapaPlanExport",capaId,$"Captura {v.CaptureUtc:O}; revisión {c.Token}; SHA-256 PDF {Convert.ToHexString(SHA256.HashData(bytes))}");await db.SaveChangesAsync();await tx.CommitAsync();}
        return new(bytes,$"CAPA_plan_plazos_{capaId:N}.pdf",report);
    }
    public static string Describe(CapaPlanEntry e)
    {
        var f=Form(e);var s=JsonSerializer.Deserialize<Sources>(e.SourcesJson)??throw new DocumentWorkflowException("Fuentes de plan no interpretables.");
        var recordedDay=TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(e.RecordedUtc,DateTimeKind.Utc),TimeZoneInfo.FindSystemTimeZoneById("Europe/Madrid")).Date;
        var late=s.PreviousOperationalDue.HasValue&&recordedDay>s.PreviousOperationalDue.Value.Date?"Sí: el vencimiento previo ya había pasado al registrar. No se regulariza el cumplimiento original.":"No / no procede";
        var details=e.Kind switch
        {
            CapaPlanKind.LINK_RECURRENCE=>$"CAPA recurrente {e.CapaId} -> antecedente {f.RelatedCapaId}; ocurrencia declarada {Date(f.OccurrenceDate)}\nCriterio y justificación de relación: {f.RelationshipAssessment}\nAntecedente fijado al declarar: NC {s.RecurrenceAntecedent?.NCId}; CAPA {s.RecurrenceAntecedent?.Id}; descripción {s.RecurrenceAntecedent?.Description}\nNo acredita que dos casos sean equivalentes ni reabre el antecedente; exige valoración de eficacia y seguimiento.",
            CapaPlanKind.RECONCILE_PRIMARY=>s.PrimaryTransition==null?"Conciliación no interpretable":$"Ficha ANTES: {PrimaryDescription(s.PrimaryTransition.Before)}\nFicha DESPUÉS: {PrimaryDescription(s.PrimaryTransition.After)}\nSe preservan dueño y DueDate. No cierra/reabre la NC. Una decisión posterior exige nueva conciliación; esta entrada no se retira para deshacer hechos.",
            CapaPlanKind.RECORD_IMPLEMENTATION=>$"Implantación real: {Date(f.ImplementationDate)}; ejecutor: {s.ImplementationByName} ({f.ImplementationByUserId})\nActuaciones realizadas: {f.ImplementationDetails}\nNo es verificación de eficacia ni cierre de NC.",
            CapaPlanKind.VERIFY_EFFECTIVENESS=>$"Observación: {Date(f.ObservationStart)} a {Date(f.ObservationEnd)}; verificación real: {Date(f.VerificationDate)}\nResultado: {Result(f.EffectivenessResult)}; recurrencia: {Recurrence(f.RecurrenceObservation)}\nCriterios del plan contrastados: {(f.CriteriaReviewed?"Sí":"No")}\nHallazgos frente a criterios: {f.Findings}\nVerificador: {e.RecordedByName} ({e.RecordedByUserId}); distinto del ejecutor. No cierra la NC ni calcula I-08.",
            _=>$"Campos de esta entrada (una prórroga no sobrescribe el original):\nPlan original fechado: {Date(f.OriginalPlanDate)}; implantación original: {Date(f.OriginalImplementationDue)}; cierre con eficacia original: {Date(f.OriginalFinalDue)}\nCriterios de eficacia: {f.EffectivenessCriteria}\nMétodo/fuente de verificación: {f.VerificationMethod}\nPlazo operativo previo: {Date(s.PreviousOperationalDue)}; nueva fecha operativa: {Date(f.NewDue)}\nRegistro posterior al vencimiento previo: {late}"
        };
        var reviewed=e.Kind==CapaPlanKind.VERIFY_EFFECTIVENESS?$"\nVínculos externos contrastados: {(f.RecurrenceLinksReviewed?"Sí":"No / no declarados")}; entradas {string.Join(", ",s.ReviewedRecurrenceIds??[])}; valoración específica: {f.Findings}":"";
        return $"{Kind(e.Kind)}; entrada {e.Id}; previa {e.PreviousEntryId}; referencia {e.TargetEntryId}\nRegistrado: {e.RecordedUtc:dd/MM/yyyy HH:mm:ss} UTC por {e.RecordedByName} ({e.RecordedByUserId})\nMotivo: {e.Reason}\n{details}{reviewed}\nImpacto/medidas o error factual: {f.ImpactAndInterimMeasures}\nSeguimiento/comunicación: {f.FollowUpAndCommunication}\nFuente al registrar: plazo heredado {Date(s.LegacyDue)}, estado {s.LegacyStatus}; no se atribuye a este dato condición de original.\nEvidencia fijada: {s.DocumentCode} · v{s.DocumentVersion}; versión ID {s.VersionId}; SHA-256 archivo comprobado: {s.FileHash}\nSHA-256 de metadatos fijados: {Hash(e.SourcesJson)}. Entrada contrastada con auditoría HMAC; estas huellas sin clave no son firma digital.";
    }
    public static string PrimaryDescription(CapaPrimarySnapshot p)=>$"Estado {p.Status}; implantación {Date(p.CompletedAt)} (fecha, sin hora acreditada); ejecutor/ClosedByUserId {p.ClosedByUserId?.ToString()??"No consta"}; dueño {p.OwnerUserId?.ToString()??"No consta"}; DueDate heredado {Date(p.DueDate)}; texto/referencia: {p.EffectivenessCheck}";
}

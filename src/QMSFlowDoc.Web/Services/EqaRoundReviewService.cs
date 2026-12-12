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

namespace QMSFlowDoc.Web.Services;

public sealed record EqaRoundReviewCard(Guid RoundId, string ProgramCode, int StoredYear, int Number, string ExternalCode,
    DateTime? Receipt, DateTime? Submission, DateTime? Evaluation, EQARoundStatus Status, EQAPerformance Outcome, bool Archived,
    Guid? RecordId, Guid Token, EqaRoundReviewEntry? Draft, EqaRoundReviewEntry? Approval, bool Current, string State, IReadOnlyList<EqaRoundReviewEntry> History);
public sealed record EqaRoundReviewSummary(int Received, int Unreviewed, int Evaluable, int NotEvaluable, int Satisfactory,
    int Unsatisfactory, int PendingResult, int NonParticipation, int UnresolvedUndatedAll, int JustifiedNotReceivedAll, int Future, int ArchivedReceived)
{
    public decimal? Percentage => Unreviewed != 0 || PendingResult != 0 || UnresolvedUndatedAll != 0 || ArchivedReceived != 0 || Evaluable == 0 ? null : Math.Round(100m*Satisfactory/Evaluable,2);
}
public sealed record EqaRoundReviewView(int Year, DateTime CaptureUtc, DateTime LocalDay, string Laboratory,
    IReadOnlyList<EqaRoundReviewCard> Rows, EqaRoundReviewSummary Summary, IReadOnlyList<CoverageChoice> Documents,
    bool CanEdit, bool CanApprove, bool CanWithdraw, bool CanPrint, bool IncludeArchived);
public sealed record EqaRoundReviewPdf(byte[] Bytes, string FileName, ControlledRecordReport Report);

public sealed class EqaRoundReviewService(IDbContextFactory<QmsDbContext> contexts, UserManager<ApplicationUser> users,
    IDocumentStorageService storage, TimeProvider clock, IAuditIntegrityKeyProvider keys, IEqaIndicatorRenderer renderer)
{
    public const string Version="1.0-evaluabilidad-rondas";
    public const string Scope="Registro local de participación y evaluabilidad, independiente del resultado original. No modifica rondas, envíos, evaluaciones, indicadores, metas ni CAPA. Las tres categorías satisfactorias confirmadas se conservan separadas de no participación y no evaluabilidad. La proporción local exige revisar todas las recibidas, resolver fechas ausentes/papelera y disponer de resultados computables para todas las evaluables. No convierte pendientes en fallos ni exclusiones en satisfactorias. No acredita universo completo, cierre histórico o I-05 institucional aprobado. Sin pacientes ni credenciales.";
    private DateTime Now=>clock.GetUtcNow().UtcDateTime;
    private DateTime Day=>TimeZoneInfo.ConvertTimeFromUtc(Now,TimeZoneInfo.FindSystemTimeZoneById("Europe/Madrid")).Date;
    private static string Encode<T>(T o)=>JsonSerializer.Serialize(o);
    private static string EntryStamp(EqaRoundReviewEntry e)=>Encode(new{e.Id,e.RecordId,e.RoundId,e.Sequence,e.PreviousEntryId,e.TargetEntryId,e.Kind,e.FormJson,e.SourcesJson,e.Reason,Ticks=e.RecordedUtc.Ticks,e.RecordedByUserId,e.RecordedByName});
    public static EqaRoundReviewForm Form(EqaRoundReviewEntry e)=>JsonSerializer.Deserialize<EqaRoundReviewForm>(e.FormJson)??throw new DocumentWorkflowException("Formato de revisión EQA no interpretable.");
    public static string Participation(EqaParticipation x)=>x switch{EqaParticipation.PARTICIPATED=>"Participó",EqaParticipation.NOT_PARTICIPATED=>"No participó",_=>"Sin verificar"};
    public static string Evaluability(EqaEvaluability x)=>x switch{EqaEvaluability.EVALUABLE=>"Evaluable",EqaEvaluability.NOT_EVALUABLE=>"No evaluable justificada",_=>"Sin clasificación de recepción"};
    public static string Cause(EqaReviewCause c)=>c switch{EqaReviewCause.PROVIDER_CANCELLATION=>"Cancelación del proveedor",EqaReviewCause.MATERIAL_NOT_RECEIVED=>"Material no recibido",EqaReviewCause.MATERIAL_UNSUITABLE=>"Material no adecuado",EqaReviewCause.TECHNICAL=>"Causa técnica",EqaReviewCause.ORGANIZATIONAL=>"Causa organizativa",EqaReviewCause.OTHER=>"Otra (especificar)",_=>"No procede / sin causa"};
    public static string Kind(EqaRoundReviewKind k)=>k switch{EqaRoundReviewKind.DRAFT_SAVED=>"Borrador sin aprobación",EqaRoundReviewKind.APPROVED=>"Revisión aprobada",EqaRoundReviewKind.WITHDRAWN=>"Retirada administrativa",_=>"Entrada desconocida"};
    private static bool Dated(DateTime? d)=>d.HasValue&&d!=DateTime.MinValue;
    private static bool NoReceiptJustified(EQARound r,EqaRoundReviewForm f)=>!Dated(r.RealReceiptDate)&&f.Participation==EqaParticipation.NOT_PARTICIPATED&&f.Evaluability==EqaEvaluability.UNREVIEWED
        &&(f.NonParticipationCause==EqaReviewCause.MATERIAL_NOT_RECEIVED||r.Status==EQARoundStatus.CANCELLED&&f.NonParticipationCause==EqaReviewCause.PROVIDER_CANCELLATION);
    private static async Task<ApplicationUser> Require(QmsDbContext db,ClaimsPrincipal p,Func<RolePermission,bool> allow,bool print=false)
    {
        if(p.Identity?.IsAuthenticated!=true||!Guid.TryParse(p.FindFirstValue(ClaimTypes.NameIdentifier),out var id))throw new UnauthorizedAccessException("Identifíquese.");
        var u=await DocumentControlSupport.PermissionAsync(db,id,"EQA",allow);
        foreach(var s in new[]{"Quality","Documents"})await DocumentControlSupport.PermissionAsync(db,id,s,x=>print?x.CanPrint:x.CanRead);
        if(u.LockoutEnabled&&u.LockoutEnd>DateTimeOffset.UtcNow)throw new UnauthorizedAccessException("Cuenta bloqueada.");return u;
    }
    private static Task<bool> Admin(QmsDbContext db,Guid user)=>(from m in db.UserRoles join r in db.Roles on m.RoleId equals r.Id where m.UserId==user&&r.Name=="Administrador" select r.Id).AnyAsync();
    private static async Task<bool> Has(QmsDbContext db,ClaimsPrincipal p,Func<RolePermission,bool> allow,bool print=false){try{await Require(db,p,allow,print);return true;}catch(DocumentWorkflowException){return false;}catch(UnauthorizedAccessException){return false;}}
    private async Task<List<EqaRoundReviewRecord>> History(QmsDbContext db)
    {
        var roots=await db.EqaRoundReviewRecords.Include(r=>r.Entries).AsSplitQuery().ToListAsync();
        var logs=await db.AuditLogs.AsNoTracking().Where(a=>a.EntityType==nameof(EqaRoundReviewRecord)&&a.Action=="CREATE_EQA_ROUND_REVIEW"||a.EntityType==nameof(EqaRoundReviewEntry)&&a.Action=="APPEND_EQA_ROUND_REVIEW").ToListAsync();
        if(roots.Count==0&&logs.Count==0&&!await db.AuditLogs.AnyAsync())return roots;
        var integrity=await AuditChainIntegrityService.VerifyAsync(db,keys);if(!integrity.IsValid||!integrity.UsesAuthenticatedSequence)throw new DocumentWorkflowException("No se puede autenticar la auditoría de evaluabilidad.");
        var creates=logs.Where(a=>a.Action=="CREATE_EQA_ROUND_REVIEW").ToArray();var changes=logs.Where(a=>a.Action=="APPEND_EQA_ROUND_REVIEW").ToArray();
        if(creates.Length!=roots.Count||changes.Length!=roots.Sum(r=>r.Entries.Count))throw new DocumentWorkflowException("Faltan expedientes/entradas de evaluabilidad autenticados.");
        foreach(var root in roots)
        {
            if(creates.Count(a=>a.EntityId==root.Id&&a.Reason==Encode(new{root.Id,root.RoundId}))!=1)throw new DocumentWorkflowException("Identidad de expediente EQA incoherente.");
            Guid? prev=null;int seq=0;EqaRoundReviewEntry? approved=null;
            foreach(var e in root.Entries.OrderBy(e=>e.Sequence))
            {
                if(e.RecordId!=root.Id||e.RoundId!=root.RoundId||e.Sequence!=++seq||e.PreviousEntryId!=prev||!Enum.IsDefined(e.Kind)||changes.Count(a=>a.EntityId==e.Id&&a.UserId==e.RecordedByUserId&&a.Reason==EntryStamp(e))!=1)throw new DocumentWorkflowException("La historia de evaluabilidad no coincide con su evidencia autenticada.");
                if(e.Kind==EqaRoundReviewKind.APPROVED)
                {
                    var draft=root.Entries.SingleOrDefault(d=>d.Id==prev);
                    if(draft?.Kind!=EqaRoundReviewKind.DRAFT_SAVED||e.TargetEntryId!=draft.Id||e.FormJson!=draft.FormJson)throw new DocumentWorkflowException("Aprobación de evaluabilidad incoherente.");approved=e;
                }
                if(e.Kind==EqaRoundReviewKind.WITHDRAWN)
                {
                    if(approved==null||e.TargetEntryId!=approved.Id||e.FormJson!=approved.FormJson||e.SourcesJson!=approved.SourcesJson)throw new DocumentWorkflowException("Retirada de evaluabilidad incoherente.");approved=null;
                }
                prev=e.Id;
            }
        }
        return roots;
    }
    private static EqaRoundReviewEntry? Approval(EqaRoundReviewRecord? r)
    {
        EqaRoundReviewEntry? a=null;foreach(var e in r?.Entries.OrderBy(e=>e.Sequence)??Enumerable.Empty<EqaRoundReviewEntry>()){if(e.Kind==EqaRoundReviewKind.APPROVED)a=e;if(e.Kind==EqaRoundReviewKind.WITHDRAWN)a=null;}return a;
    }
    private static string RoundStamp(EQARound r,EQAProgram p)=>Encode(new{r.Id,r.ProgramId,r.Year,r.RoundNumber,r.ExternalCode,r.RoundType,r.Status,r.GlobalOutcome,ReceiptTicks=r.RealReceiptDate?.Ticks,SubmissionTicks=r.RealSubmissionDate?.Ticks,EvaluationTicks=r.InternalEvaluationDate?.Ticks,p.InternalCode,p.Provider,p.GeneralAcceptanceCriteria});
    private sealed record Sources(string Round,string DocumentCode,string Version,Guid VersionId,string Hash,string DocumentStamp);
    private async Task<string> SourcesAsync(QmsDbContext db,EQARound r,EQAProgram p,EqaRoundReviewForm f,bool bytes)
    {
        var v=await db.DocumentVersions.AsNoTracking().SingleOrDefaultAsync(v=>v.Id==f.EvidenceVersionId)??throw new DocumentWorkflowException("Seleccione evidencia del Gestor Documental.");
        var d=await db.Documents.AsNoTracking().SingleOrDefaultAsync(d=>d.Id==v.DocumentId)??throw new DocumentWorkflowException("Evidencia no disponible.");
        if(d.IsDeleted||d.Status!=DocumentStatus.APPROVED||!v.IsCurrent||v.IsCandidate||v.ApprovedByUserId==null||v.ApprovalDate==null||v.ApprovalDate>Now||v.EffectiveFrom==null||v.EffectiveFrom>Now||v.UrgentValidUntil.HasValue||d.NextReviewDue?.Date<Day||v.Sha256?.Length!=64||!v.Sha256.All(Uri.IsHexDigit))throw new DocumentWorkflowException("La evidencia necesita versión actual, aprobada y en vigor, con huella y sin revisión vencida ni autorización urgente.");
        if(bytes)await DocumentControlSupport.VerifyFileAsync(storage,v);
        return Encode(new Sources(RoundStamp(r,p),d.DocCode,v.VersionLabel,v.Id,v.Sha256!,Encode(new{DocumentId=d.Id,d.DocCode,VersionId=v.Id,v.VersionLabel,v.Sha256,v.ApprovedByUserId,ApprovalTicks=v.ApprovalDate?.Ticks,EffectiveTicks=v.EffectiveFrom?.Ticks})));
    }
    private void Validate(EqaRoundReviewForm f,EQARound? r=null)
    {
        if(!Enum.IsDefined(f.Participation)||!Enum.IsDefined(f.Evaluability)||!Enum.IsDefined(f.NonParticipationCause)||!Enum.IsDefined(f.NonEvaluableCause))throw new DocumentWorkflowException("Clasificación o causa no reconocida.");
        foreach(var s in new[]{f.NonParticipationReason,f.NonEvaluableReason,f.CriteriaAndAssessment,f.EvidenceAndExecution,f.FollowUpReferences})if(s==null||s.Length>6000)throw new DocumentWorkflowException("Los textos admiten hasta 6000 caracteres.");
        if(r==null)return;
        if(!Enum.IsDefined(r.Status)||!Enum.IsDefined(r.GlobalOutcome))throw new DocumentWorkflowException("Regularice los códigos de estado/resultado de la ronda.");
        if(f.Participation==EqaParticipation.UNKNOWN)throw new DocumentWorkflowException("Verifique si se participó; la ausencia de fecha de envío no lo demuestra.");
        DocumentReviewPolicy.Required(f.CriteriaAndAssessment,"criterios y evaluación de evaluabilidad",6000);DocumentReviewPolicy.Required(f.EvidenceAndExecution,"referencia de evidencia/ejecución comprobada",6000);
        if(!f.EvidenceChecked||!f.EvidenceVersionId.HasValue)throw new DocumentWorkflowException("Debe contrastar la evidencia y fijar una versión documental.");
        if(f.Participation==EqaParticipation.NOT_PARTICIPATED)
        {
            if(EqaIndicatorService.IsSatisfactory(r.GlobalOutcome))throw new DocumentWorkflowException("La no participación contradice una conclusión satisfactoria: investigue la fuente.");
            if(Dated(r.RealSubmissionDate))throw new DocumentWorkflowException("Consta un envío real: investigue/corrija su origen antes de declarar no participación.");
            if(f.NonParticipationCause==EqaReviewCause.NONE)throw new DocumentWorkflowException("Indique causa de no participación.");DocumentReviewPolicy.Required(f.NonParticipationReason,"justificación de no participación",6000);DocumentReviewPolicy.Required(f.FollowUpReferences,"seguimiento/valoración o motivo de no precisar acciones",6000);
        }
        else if(f.NonParticipationCause!=EqaReviewCause.NONE||!string.IsNullOrWhiteSpace(f.NonParticipationReason))throw new DocumentWorkflowException("Si participó, no asigne una causa de no participación.");
        if(!Dated(r.RealReceiptDate))
        {
            if(EqaIndicatorService.IsSatisfactory(r.GlobalOutcome)||r.GlobalOutcome==EQAPerformance.UNSATISFACTORY)throw new DocumentWorkflowException("Hay resultado evaluado sin recepción real: regularice la fecha de origen, no lo excluya como no recibido.");
            if(!NoReceiptJustified(r,f))throw new DocumentWorkflowException("Sin recepción real no se asigna una cohorte. Corrija la fecha o documente no recepción/cancelación sin clasificarla como recibida.");
        }
        else
        {
            if(r.RealReceiptDate!.Value.Date>Day)throw new DocumentWorkflowException("La recepción es futura; no se aprueba antes de que ocurra.");
            if(f.Evaluability==EqaEvaluability.UNREVIEWED)throw new DocumentWorkflowException("Clasifique si la ronda recibida es evaluable.");
        }
        if(f.Evaluability==EqaEvaluability.NOT_EVALUABLE)
        {
            if(EqaIndicatorService.IsSatisfactory(r.GlobalOutcome)||r.GlobalOutcome==EQAPerformance.UNSATISFACTORY)throw new DocumentWorkflowException("Un resultado evaluado no se excluye desde esta revisión. Investigue su fuente sin ocultar resultados desfavorables.");
            if(r.GlobalOutcome!=EQAPerformance.NOT_EVALUABLE&&r.Status!=EQARoundStatus.CANCELLED)throw new DocumentWorkflowException("Documente primero en la ronda la conclusión no evaluable/cancelación de origen.");
            if(f.NonEvaluableCause==EqaReviewCause.NONE)throw new DocumentWorkflowException("Indique la causa de no evaluabilidad.");DocumentReviewPolicy.Required(f.NonEvaluableReason,"justificación de no evaluabilidad",6000);DocumentReviewPolicy.Required(f.FollowUpReferences,"seguimiento/valoración o motivo de no precisar acciones",6000);
        }
        else if(f.NonEvaluableCause!=EqaReviewCause.NONE||!string.IsNullOrWhiteSpace(f.NonEvaluableReason))throw new DocumentWorkflowException("No asigne causa de no evaluabilidad a una ronda evaluable/no recibida.");
        if(f.Evaluability==EqaEvaluability.EVALUABLE&&(r.GlobalOutcome==EQAPerformance.NOT_EVALUABLE||r.Status==EQARoundStatus.CANCELLED))throw new DocumentWorkflowException("La clasificación evaluable contradice el estado/resultado de origen.");
    }
    public async Task<EqaRoundReviewView> ReadAsync(ClaimsPrincipal p,int year,bool includeArchived=false)
    {
        if(year is <2000 or >2100)throw new DocumentWorkflowException("Seleccione año entre 2000 y 2100.");
        var capture=Now;var day=TimeZoneInfo.ConvertTimeFromUtc(capture,TimeZoneInfo.FindSystemTimeZoneById("Europe/Madrid")).Date;
        await using var db=await contexts.CreateDbContextAsync();await using var tx=await db.Database.BeginTransactionAsync();var u=await Require(db,p,x=>x.CanRead);var admin=await Admin(db,u.Id);if(includeArchived&&!admin)throw new UnauthorizedAccessException("La papelera requiere administrador.");
        var roots=await History(db);var rounds=await db.EQARounds.IgnoreQueryFilters().AsNoTracking().ToListAsync();var programs=await db.EQAPrograms.IgnoreQueryFilters().AsNoTracking().ToDictionaryAsync(p=>p.Id);
        var all=new List<EqaRoundReviewCard>();int justifiedUndated=0,unknownUndated=0;
        foreach(var r in rounds)
        {
            programs.TryGetValue(r.ProgramId,out var program);
            var archived=r.IsDeleted||program==null||program.IsDeleted;
            if(archived&&!includeArchived)continue;
            var root=roots.SingleOrDefault(x=>x.RoundId==r.Id);var a=Approval(root);var last=root?.Entries.OrderBy(e=>e.Sequence).LastOrDefault();bool current=false;var state="Sin revisión aprobada";
            if(a!=null&&!archived)
            {
                try
                {
                    if(a.RecordedUtc>capture)throw new DocumentWorkflowException("Aprobación con fecha futura.");
                    if(await SourcesAsync(db,r,program!,Form(a),false)!=a.SourcesJson)throw new DocumentWorkflowException("Cambió la ronda o la evidencia fijada: nueva revisión necesaria.");
                    Validate(Form(a),r);current=true;state=Participation(Form(a).Participation)+" · "+Evaluability(Form(a).Evaluability);
                }
                catch(DocumentWorkflowException ex){state="Revisión no aplicable: "+ex.Message;}
            }
            if(archived)state="Papelera/padre ausente: solo historia, no evaluable desde aquí";
            if(!archived&&!Dated(r.RealReceiptDate)){if(current&&NoReceiptJustified(r,Form(a!)))justifiedUndated++;else unknownUndated++;}
            all.Add(new(r.Id,program?.InternalCode??"Padre no disponible",r.Year,r.RoundNumber,r.ExternalCode,r.RealReceiptDate,r.RealSubmissionDate,r.InternalEvaluationDate,r.Status,r.GlobalOutcome,archived,root?.Id,root?.RevisionToken??Guid.Empty,last?.Kind==EqaRoundReviewKind.DRAFT_SAVED?last:null,a,current,state,Array.AsReadOnly(root?.Entries.OrderBy(e=>e.Sequence).ToArray()??[])));
        }
        var received=all.Where(c=>!c.Archived&&Dated(c.Receipt)&&c.Receipt!.Value.Year==year&&c.Receipt.Value.Date<=day).ToArray();
        int N(Func<EqaRoundReviewCard,bool> f)=>received.Count(f);
        bool Eval(EqaRoundReviewCard c)=>c.Current&&Form(c.Approval!).Evaluability==EqaEvaluability.EVALUABLE;
        EqaReceiptBucket Bucket(EqaRoundReviewCard c)=>EqaIndicatorService.Bucket(new(c.RoundId,Guid.Empty,c.ProgramCode,EQAStatus.ACTIVE,c.StoredYear,c.Receipt!.Value,c.Evaluation,c.Submission,c.Status,c.Outcome),DateOnly.FromDateTime(day));
        var sat=N(c=>Eval(c)&&Bucket(c)==EqaReceiptBucket.SATISFACTORY);var unsat=N(c=>Eval(c)&&Bucket(c)==EqaReceiptBucket.UNSATISFACTORY);var evaluable=N(Eval);
        // Archived counts are independent of whether their content was requested.
        var archivedCount=rounds.Count(r=>(!Dated(r.RealReceiptDate)||r.RealReceiptDate!.Value.Year==year&&r.RealReceiptDate.Value.Date<=day)&&(r.IsDeleted||!programs.TryGetValue(r.ProgramId,out var pr)||pr.IsDeleted));
        var summary=new EqaRoundReviewSummary(received.Length,N(c=>!c.Current),evaluable,N(c=>c.Current&&Form(c.Approval!).Evaluability==EqaEvaluability.NOT_EVALUABLE),sat,unsat,evaluable-sat-unsat,N(c=>c.Current&&Form(c.Approval!).Participation==EqaParticipation.NOT_PARTICIPATED),unknownUndated,justifiedUndated,all.Count(c=>!c.Archived&&Dated(c.Receipt)&&c.Receipt!.Value.Year==year&&c.Receipt.Value.Date>day),archivedCount);
        var docs=await(from v in db.DocumentVersions.AsNoTracking() join d in db.Documents.AsNoTracking() on v.DocumentId equals d.Id where !d.IsDeleted&&d.Status==DocumentStatus.APPROVED&&v.IsCurrent&&!v.IsCandidate select new CoverageChoice(v.Id,d.DocCode+" · "+d.Title+" · v"+v.VersionLabel,null)).ToListAsync();
        var lab=await db.SystemSettings.Where(s=>s.Key=="Laboratory.OrganizationName").Select(s=>s.Value).FirstOrDefaultAsync()??"QMSFlowDoc";var edit=await Has(db,p,x=>x.CanEdit);var approve=edit&&await Has(db,p,x=>x.CanApprove);var print=await Has(db,p,x=>x.CanPrint,true);
        var shown=all.Where(c=>!Dated(c.Receipt)||c.Receipt!.Value.Year==year).OrderBy(c=>c.Receipt??DateTime.MaxValue).ThenBy(c=>c.RoundId).ToArray();
        await tx.CommitAsync();await using(var fresh=await contexts.CreateDbContextAsync())await Require(fresh,p,x=>x.CanRead);
        return new(year,capture,day,lab,Array.AsReadOnly(shown),summary,docs.AsReadOnly(),edit,approve,admin&&approve,print,includeArchived);
    }
    public async Task SaveDraftAsync(ClaimsPrincipal p,Guid roundId,Guid token,EqaRoundReviewForm input,string reason)
    {
        var f=JsonSerializer.Deserialize<EqaRoundReviewForm>(Encode(input))!;Validate(f);DocumentReviewPolicy.Required(reason,"motivo del alta/cambio",2000);
        await using var db=await contexts.CreateDbContextAsync();await using var tx=await db.Database.BeginTransactionAsync();var u=await Require(db,p,x=>x.CanEdit);var(sourceRound,sourceProgram)=await Live(db,roundId);
        var root=(await History(db)).SingleOrDefault(r=>r.RoundId==roundId);
        if(root==null){if(token!=Guid.Empty)throw new DbUpdateConcurrencyException();root=new(){Id=Guid.NewGuid(),RoundId=roundId,RevisionToken=Guid.NewGuid()};db.EqaRoundReviewRecords.Add(root);DocumentControlSupport.Audit(db,u.Id,DocumentControlSupport.Name(u),"CREATE_EQA_ROUND_REVIEW",nameof(EqaRoundReviewRecord),root.Id,Encode(new{root.Id,root.RoundId}));}
        else if(root.RevisionToken!=token)throw new DbUpdateConcurrencyException();
        Append(db,root,u,EqaRoundReviewKind.DRAFT_SAVED,Encode(f),Encode(new{Round=RoundStamp(sourceRound,sourceProgram)}),reason,null);await db.SaveChangesAsync();await tx.CommitAsync();
    }
    public async Task ApproveAsync(ClaimsPrincipal p,Guid roundId,Guid token,string password,string reason)=>await ConfirmAction(p,roundId,token,password,reason,false);
    public async Task WithdrawAsync(ClaimsPrincipal p,Guid roundId,Guid token,string password,string reason)=>await ConfirmAction(p,roundId,token,password,reason,true);
    private async Task ConfirmAction(ClaimsPrincipal p,Guid roundId,Guid token,string password,string reason,bool withdraw)
    {
        DocumentReviewPolicy.Required(reason,"motivo/conclusión",2000);await using var db=await contexts.CreateDbContextAsync();var u=await Require(db,p,x=>x.CanEdit&&x.CanApprove);if(withdraw&&!await Admin(db,u.Id))throw new UnauthorizedAccessException("Retirada solo para administrador.");
        await DocumentControlSupport.ConfirmAsync(db,users,u.Id,password);await using var tx=await db.Database.BeginTransactionAsync();u=await Require(db,p,x=>x.CanEdit&&x.CanApprove);if(withdraw&&!await Admin(db,u.Id))throw new UnauthorizedAccessException();
        var root=(await History(db)).SingleOrDefault(r=>r.RoundId==roundId)??throw new DocumentWorkflowException("Guarde primero un borrador.");if(root.RevisionToken!=token)throw new DbUpdateConcurrencyException();
        if(withdraw){var a=Approval(root)??throw new DocumentWorkflowException("No hay revisión aprobada actual.");Append(db,root,u,EqaRoundReviewKind.WITHDRAWN,a.FormJson,a.SourcesJson,reason,a.Id);}
        else
        {
            var draft=root.Entries.OrderBy(e=>e.Sequence).LastOrDefault();if(draft?.Kind!=EqaRoundReviewKind.DRAFT_SAVED)throw new DocumentWorkflowException("Se requiere un borrador nuevo.");
            var(r,pr)=await Live(db,roundId);if(draft.SourcesJson!=Encode(new{Round=RoundStamp(r,pr)}))throw new DocumentWorkflowException("La ronda cambió desde el guardado del borrador. Actualice, contraste las fuentes y guarde una nueva revisión antes de aprobar.");var f=Form(draft);Validate(f,r);var source=await SourcesAsync(db,r,pr,f,true);await Require(db,p,x=>x.CanEdit&&x.CanApprove);Append(db,root,u,EqaRoundReviewKind.APPROVED,draft.FormJson,source,reason,draft.Id);
        }
        await db.SaveChangesAsync();await tx.CommitAsync();
    }
    private static async Task<(EQARound,EQAProgram)> Live(QmsDbContext db,Guid id)
    {
        var r=await db.EQARounds.AsNoTracking().SingleOrDefaultAsync(r=>r.Id==id&&!r.IsDeleted)??throw new DocumentWorkflowException("Ronda no disponible; no se edita la papelera.");
        var p=await db.EQAPrograms.AsNoTracking().SingleOrDefaultAsync(p=>p.Id==r.ProgramId&&!p.IsDeleted)??throw new DocumentWorkflowException("Programa no disponible.");return(r,p);
    }
    private void Append(QmsDbContext db,EqaRoundReviewRecord root,ApplicationUser u,EqaRoundReviewKind kind,string form,string source,string reason,Guid? target)
    {
        var last=root.Entries.OrderBy(e=>e.Sequence).LastOrDefault();var e=new EqaRoundReviewEntry{Id=Guid.NewGuid(),RecordId=root.Id,RoundId=root.RoundId,Sequence=(last?.Sequence??0)+1,PreviousEntryId=last?.Id,TargetEntryId=target,Kind=kind,FormJson=form,SourcesJson=source,Reason=reason,RecordedUtc=Now,RecordedByUserId=u.Id,RecordedByName=DocumentControlSupport.Name(u)};
        root.Entries.Add(e);db.EqaRoundReviewEntries.Add(e);root.RevisionToken=Guid.NewGuid();DocumentControlSupport.Audit(db,u.Id,DocumentControlSupport.Name(u),"APPEND_EQA_ROUND_REVIEW",nameof(EqaRoundReviewEntry),e.Id,EntryStamp(e));
    }
    public async Task<EqaRoundReviewPdf> ExportAsync(ClaimsPrincipal p,Guid roundId,int year,bool archived=false)
    {
        ApplicationUser emitter;await using(var db=await contexts.CreateDbContextAsync())emitter=await Require(db,p,x=>x.CanPrint,true);
        var v=await ReadAsync(p,year,archived);var c=v.Rows.SingleOrDefault(c=>c.RoundId==roundId)??throw new DocumentWorkflowException("Ronda fuera de la consulta; actualice año/ámbito.");
        var fields=new List<ControlledRecordField>{new("Identificación y corte",$"Centro: {v.Laboratory}\nPrograma: {c.ProgramCode}; ronda {c.Number} · {c.ExternalCode}; ID {c.RoundId}\nRecepción: {EqaIndicatorService.Date(c.Receipt)}; Year guardado: {c.StoredYear} (no sustituye recepción)\nEstado: {c.Status}; resultado: {c.Outcome}; envío: {EqaIndicatorService.Date(c.Submission)}; evaluación: {EqaIndicatorService.Date(c.Evaluation)}\nCorte: {v.LocalDay:dd/MM/yyyy}; captura: {v.CaptureUtc:O}\nEmisor: {DocumentControlSupport.Name(emitter)} ({emitter.Id})\nRevisión aplicable actualmente: {(c.Current?"Sí":"No")}; {c.State}"),new("Alcance",Scope)};
        if(c.Approval!=null)fields.Add(new("Revisión aprobada conservada",Describe(c.Approval)));if(c.Draft!=null)fields.Add(new("Borrador: no sustituye la revisión",Describe(c.Draft)));
        var report=new ControlledRecordReport(v.Laboratory,"EQA-EVAL / "+roundId.ToString("N")[..12],"Participación y evaluabilidad de ronda EQA",c.State,Version,c.Token.ToString("N"),new[]{new ControlledRecordSection("RONDA","Identificación, fuentes y decisión",fields),new ControlledRecordSection("HISTORIA","Entradas completas conservadas",c.History.Select(e=>new ControlledRecordField($"Entrada {e.Sequence} · {Kind(e.Kind)}",Describe(e),true)).DefaultIfEmpty(new("Sin entradas","No consta revisión; no se infiere participación o exclusión.")).ToArray())});
        var bytes=renderer.Render(report);await using(var db=await contexts.CreateDbContextAsync()){await using var tx=await db.Database.BeginTransactionAsync();var u=await Require(db,p,x=>x.CanPrint,true);if(archived&&!await Admin(db,u.Id))throw new UnauthorizedAccessException();var root=(await History(db)).SingleOrDefault(r=>r.RoundId==roundId);if((root?.RevisionToken??Guid.Empty)!=c.Token)throw new DbUpdateConcurrencyException();DocumentControlSupport.Audit(db,u.Id,DocumentControlSupport.Name(u),"EXPORT_EQA_ROUND_REVIEW_PDF","EqaRoundReviewExport",roundId,$"Captura {v.CaptureUtc:O}; revisión {c.Token}; SHA-256 PDF {Convert.ToHexString(SHA256.HashData(bytes))}");await db.SaveChangesAsync();await tx.CommitAsync();}
        return new(bytes,$"EQA_evaluabilidad_{roundId:N}.pdf",report);
    }
    public static string Describe(EqaRoundReviewEntry e)
    {
        var f=Form(e);var source=e.Kind==EqaRoundReviewKind.DRAFT_SAVED?"Borrador: ronda vinculada al guardar; evidencia aún no aprobada/verificada.":DescribeSource(e.SourcesJson);
        return $"Entrada {e.Id}; anterior: {e.PreviousEntryId}; referencia: {e.TargetEntryId}\n{Kind(e.Kind)}; por {e.RecordedByName} ({e.RecordedByUserId}), {e.RecordedUtc:dd/MM/yyyy HH:mm:ss} UTC\nMotivo: {e.Reason}\nParticipación: {Participation(f.Participation)}; evaluabilidad: {Evaluability(f.Evaluability)}\nNo participación: {Cause(f.NonParticipationCause)}; {f.NonParticipationReason}\nNo evaluabilidad: {Cause(f.NonEvaluableCause)}; {f.NonEvaluableReason}\nCriterios y evaluación: {f.CriteriaAndAssessment}\nEvidencia y ejecución: {f.EvidenceAndExecution}\nSeguimiento/referencias: {f.FollowUpReferences}\nEvidencia contrastada: {(f.EvidenceChecked?"Sí":"No")}; versión ID: {f.EvidenceVersionId}\n{source}";
    }
    private static string DescribeSource(string json)
    {
        var s=JsonSerializer.Deserialize<Sources>(json)??throw new DocumentWorkflowException("Fuentes no interpretables.");
        using var round=JsonDocument.Parse(s.Round);var r=round.RootElement;
        string Date(string name)=>r.GetProperty(name).ValueKind==JsonValueKind.Null?"No consta":EqaIndicatorService.Date(new DateTime(r.GetProperty(name).GetInt64()));
        return $"Fuente ORIGINAL al aprobar: {r.GetProperty("InternalCode").GetString()}, ronda {r.GetProperty("RoundNumber").GetInt32()} · {r.GetProperty("ExternalCode").GetString()}; Year {r.GetProperty("Year").GetInt32()}\nEstado original: {(EQARoundStatus)r.GetProperty("Status").GetInt32()}; resultado original: {(EQAPerformance)r.GetProperty("GlobalOutcome").GetInt32()}\nRecepción original: {Date("ReceiptTicks")}; envío original: {Date("SubmissionTicks")}; evaluación original: {Date("EvaluationTicks")} (calendario guardado)\nEvidencia fijada: {s.DocumentCode} · v{s.Version}; versión ID {s.VersionId}\nSHA-256 del archivo comprobado al aprobar: {s.Hash}\nSHA-256 de todos los metadatos fijados: {Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(json)))}\nMetadatos de ronda y documento conservados y contrastados con auditoría HMAC; estas huellas sin clave no son firma digital.";
    }
}

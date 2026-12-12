using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using QMSFlowDoc.Application.Services.Documents;
using QMSFlowDoc.Domain.Entities;
using QMSFlowDoc.Domain.Identity;
using QMSFlowDoc.Infrastructure.Auditing;
using QMSFlowDoc.Infrastructure.Persistence;
using QMSFlowDoc.Infrastructure.Services.Documents;
namespace QMSFlowDoc.Web.Services;

// Safe projection: no native clinical narratives, patient/study references or copied free-text facts.
public sealed record ContinuityCaseSource(string Key,string Type,Guid Id,string Code,DateTime? Original,DateTime? FirstOriginal,string Cohort,Guid? CorrectionId,Guid? BasisId,Guid? FactsId,Guid? ReviewId,bool ReviewCurrent,bool Withdrawn,string Outcome,string Measures,DateTime? SignedReviewUtc,IReadOnlyList<string> Gaps);
public sealed record ContinuityReconciliationSource(string Version,DateTime From,DateTime To,DateTime CapturedUtc,string Fingerprint,IReadOnlyList<ContinuityCaseSource> Cases);
public sealed record ContinuityReconciliationPeriod(DateTime From,DateTime To);
public sealed record ContinuityReconciliationView(ActivationRecoveryView Operational,ContinuityReconciliationSource Source,Guid? Id,Guid Token,ContinuityReconciliationEntry? Declaration,ContinuityReconciliationEntry? Review,bool SourceMatches,bool EvidenceCurrent,bool ReviewCurrent,IReadOnlyList<string> Notices,IReadOnlyList<ContinuityReconciliationEntry> History,IReadOnlyList<ContinuityReconciliationPeriod> Periods);
public sealed record ContinuityReconciliationPdf(byte[] Bytes,string FileName,ControlledRecordReport Report);

public sealed class ContinuityReconciliationService(ContingencyRecoveryService recoveries,ContinuityDrillService documents,IDbContextFactory<QmsDbContext> contexts,UserManager<ApplicationUser> users,TimeProvider clock,IAuditIntegrityKeyProvider keys,IQualityPdfRenderer renderer)
{
    public const string Version="1.0-conciliacion-conjunta";
    public const string Scope="Conciliación DOCUMENTAL LOCAL de casos conocidos, no denominador completo, aprobación institucional ni porcentaje I-11. Captura activaciones reales y simulacros por separado, incluidos sin original, anteriores/posteriores, cancelados/retirados, no realizados y no recuperados. Cohorte por original aplicable con primero registrado identificado; no por prórroga/alta/cierre. Cero casos no acredita ausencia. Contraste de maestro externo, omisiones/duplicados y población es declaración humana con evidencia, no completitud verificada automáticamente. Brechas y resultados desfavorables se conservan incluso revisados. Cambios de fuente/declaración invalidan actualidad, sin reescribir historia. No modifica fuentes ni cierra episodios/planes ni calcula metas/indicadores; periodos solapados no se suman. No reconstruye cierre histórico ni libera actividad clínica.";
    private DateTime Now=>clock.GetUtcNow().UtcDateTime;
    private static string Json<T>(T x)=>JsonSerializer.Serialize(x);
    private static string Hash<T>(T x)=>Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(x)));
    public static ContinuityReconciliationForm Declaration(ContinuityReconciliationEntry e)=>JsonSerializer.Deserialize<ContinuityReconciliationForm>(e.FormJson)??throw new DocumentWorkflowException("Declaración no interpretable.");
    public static ContinuityReconciliationReview Review(ContinuityReconciliationEntry e)=>JsonSerializer.Deserialize<ContinuityReconciliationReview>(e.FormJson)??throw new DocumentWorkflowException("Revisión no interpretable.");
    public static ContinuityReconciliationSource Source(ContinuityReconciliationEntry e)=>JsonSerializer.Deserialize<ContinuityReconciliationSource>(e.SourceJson)??throw new DocumentWorkflowException("Captura no interpretable.");
    public static string Kind(ContinuityReconciliationKind k)=>k switch{ContinuityReconciliationKind.DECLARATION_RECORDED=>"Declaración de conciliación",ContinuityReconciliationKind.REVIEW_RECORDED=>"Revisión firmada",_=>"Revisión retirada"};
    public static string Decision(ContinuityReconciliationDecision d)=>d==ContinuityReconciliationDecision.REVIEWED_WITH_LIMITATIONS?"Registro local revisado CON LIMITACIONES, no aprobación ni cierre I-11":"Requiere seguimiento";
    private static string RootStamp(ContinuityReconciliation r)=>Json(new{r.Id,FromTicks=r.From.Ticks,ToTicks=r.To.Ticks});
    private static string Stamp(ContinuityReconciliationEntry e)=>Json(new{e.Id,e.RecordId,e.Sequence,e.PreviousEntryId,e.TargetEntryId,e.Kind,e.FormJson,e.SourceJson,e.EvidenceJson,e.Reason,Ticks=e.RecordedUtc.Ticks,e.RecordedByUserId,e.RecordedByName});
    private static (ContinuityReconciliationEntry? Declaration,ContinuityReconciliationEntry? Review) State(IReadOnlyCollection<ContinuityReconciliationEntry> entries)
    {
        ContinuityReconciliationEntry? declaration=null,review=null;Guid? prior=null;var seq=0;
        foreach(var e in entries.OrderBy(e=>e.Sequence))
        {
            if(e.Sequence!=++seq||e.PreviousEntryId!=prior||!Enum.IsDefined(e.Kind))throw new DocumentWorkflowException("Secuencia de conciliación incoherente.");
            switch(e.Kind)
            {
                case ContinuityReconciliationKind.DECLARATION_RECORDED:if(e.TargetEntryId.HasValue)throw new DocumentWorkflowException("Destino inesperado de declaración.");declaration=e;review=null;break;
                case ContinuityReconciliationKind.REVIEW_RECORDED:if(declaration==null||e.TargetEntryId!=declaration.Id||e.SourceJson!=declaration.SourceJson)throw new DocumentWorkflowException("Revisión sin declaración/captura ligada.");review=e;break;
                case ContinuityReconciliationKind.REVIEW_WITHDRAWN:if(review==null||e.TargetEntryId!=review.Id||e.SourceJson!=review.SourceJson)throw new DocumentWorkflowException("Retirada sin revisión activa ligada.");review=null;break;
            }
            prior=e.Id;
        }
        if(declaration==null)throw new DocumentWorkflowException("Conciliación sin declaración.");return(declaration,review);
    }
    private async Task<List<ContinuityReconciliation>> History(QmsDbContext db)
    {
        var roots=await db.ContinuityReconciliations.Include(r=>r.Entries).AsSplitQuery().ToListAsync();
        var logs=await db.AuditLogs.AsNoTracking().Where(a=>a.Action=="CREATE_CONTINUITY_RECONCILIATION"&&a.EntityType==nameof(ContinuityReconciliation)||a.Action=="APPEND_CONTINUITY_RECONCILIATION"&&a.EntityType==nameof(ContinuityReconciliationEntry)).ToListAsync();
        if(roots.Count==0&&logs.Count==0&&!await db.AuditLogs.AnyAsync())return roots;
        var integrity=await AuditChainIntegrityService.VerifyAsync(db,keys);if(!integrity.IsValid||!integrity.UsesAuthenticatedSequence)throw new DocumentWorkflowException("Historia de conciliación no autenticable.");
        var creates=logs.Where(a=>a.Action=="CREATE_CONTINUITY_RECONCILIATION").ToArray();var items=logs.Where(a=>a.Action=="APPEND_CONTINUITY_RECONCILIATION").ToArray();
        if(creates.Length!=roots.Count||items.Length!=roots.Sum(r=>r.Entries.Count))throw new DocumentWorkflowException("Faltan conciliaciones/entradas autenticadas.");
        foreach(var r in roots)
        {
            if(creates.Count(a=>a.EntityId==r.Id&&a.Reason==RootStamp(r))!=1)throw new DocumentWorkflowException("Identidad/periodo de conciliación alterados.");
            foreach(var e in r.Entries){if(e.RecordId!=r.Id||items.Count(a=>a.EntityId==e.Id&&a.UserId==e.RecordedByUserId&&a.Reason==Stamp(e))!=1)throw new DocumentWorkflowException("Entrada de conciliación distinta de auditoría.");var s=Source(e);if(s.From!=r.From||s.To!=r.To)throw new DocumentWorkflowException("Captura de otro periodo.");}
            State(r.Entries);if(r.RevisionToken!=r.Entries.MaxBy(e=>e.Sequence)!.Id)throw new DocumentWorkflowException("Cabecera de conciliación distinta de última entrada autenticada.");
        }
        return roots;
    }
    public static ContinuityReconciliationSource Snapshot(ActivationRecoveryView v)
    {
        var p=v.Followup.Drills.Planning;var rows=new List<ContinuityCaseSource>();
        foreach(var c in v.Activations)
        {
            var a=c.Activation;var gaps=new List<string>();if(!a.OriginalReviewDue.HasValue)gaps.Add("Sin original documentado");if(a.Withdrawn)gaps.Add("Base retirada, no exclusión automática");if(!a.SourceMatches||!a.EvidenceCurrent)gaps.Add("Base/fuente no actual o pendiente");if(c.Facts==null)gaps.Add("Sin hechos de recuperación");if(!c.ReviewCurrent)gaps.Add("Sin revisión actual de recuperación");if(a.Incident.PendingManualCount>0)gaps.Add($"Manuales pendientes de conciliación: {a.Incident.PendingManualCount}");if(a.Incident.Status!=ContingencyIncidentStatus.CLOSED)gaps.Add("Expediente nativo no cerrado (no excluir cancelados)");
            var outcome=c.Facts==null?"Sin hechos":ActivationRecoveryRules.State(ContingencyRecoveryService.Facts(c.Facts).State);var measures="No medidas inferidas";
            if(c.Facts!=null){var f=ContingencyRecoveryService.Facts(c.Facts);var b=ContingencyRecoveryService.Basis(c.Facts);measures=$"RTO {f.RtoMinutes?.ToString("0.####")??"No medido"} min: {ActivationRecoveryRules.RtoResult(f,b)}; RPO {f.RpoMinutes?.ToString("0.####")??"No medido"} min: {DrillExecutionRules.Compare(b.RpoApplicability,b.RpoMinutes,f.RpoMinutes)}; originales FIJADOS {b.OriginalReviewDue:dd/MM/yyyy}";if(f.State is ActivationRecoveryState.NOT_ASSESSED or ActivationRecoveryState.RECOVERING)gaps.Add("Recuperación pendiente/en curso");}
            if(c.Review!=null&&ContingencyRecoveryService.Review(c.Review).Decision==DrillReviewDecision.FOLLOW_UP_REQUIRED)gaps.Add("Revisión de recuperación requiere seguimiento");
            rows.Add(new($"ACT/{a.Incident.Id:D}","ACTIVACIÓN REAL",a.Incident.Id,a.Incident.Number,a.OriginalReviewDue,a.InitiallyRecordedOriginal,a.Cohort,a.OriginalCorrectionEntryId,ContinuityFollowupService.LatestBasis(a.History)?.Id,c.Facts?.Id,c.Review?.Id,c.ReviewCurrent,a.Withdrawn,outcome+"; "+ContinuityFollowupService.Status(a.Incident.Status),measures,c.Review?.RecordedUtc,gaps));
        }
        foreach(var c in v.Followup.Drills.Evaluations)
        {
            var d=c.Plan;var gaps=new List<string>();if(d.Withdrawn)gaps.Add("Plan retirado, no exclusión automática");if(!d.EvidenceCurrent||!c.PlanMatches)gaps.Add("Plan/fuente pendiente o cambiado");if(c.Facts==null)gaps.Add("Sin hechos de ejecución");if(!c.ReviewCurrent)gaps.Add("Sin revisión actual de simulacro");var outcome=c.Facts==null?"Sin hechos":DrillEvaluationService.StateLabel(DrillEvaluationService.Facts(c.Facts).State);var measures="No medidas inferidas";
            if(c.Facts!=null){var f=DrillEvaluationService.Facts(c.Facts);var b=DrillEvaluationService.Plan(c.Facts);measures=$"RTO {f.RtoMinutes?.ToString("0.####")??"No medido"} min: {DrillExecutionRules.Compare(b.RtoApplicability,b.RtoMinutes,f.RtoMinutes)}; RPO {f.RpoMinutes?.ToString("0.####")??"No medido"} min: {DrillExecutionRules.Compare(b.RpoApplicability,b.RpoMinutes,f.RpoMinutes)}; originales FIJADOS ejecución {b.OriginalExecutionDate:dd/MM/yyyy}, revisión {b.OriginalReviewDue:dd/MM/yyyy}. {DrillEvaluationService.ExecutionTimeliness(f,b)}";if(f.State is DrillExecutionState.NOT_ASSESSED or DrillExecutionState.IN_PROGRESS)gaps.Add("Ejecución pendiente/en curso");}
            if(c.Review!=null&&DrillEvaluationService.Review(c.Review).Decision==DrillReviewDecision.FOLLOW_UP_REQUIRED)gaps.Add("Revisión del simulacro requiere seguimiento");
            rows.Add(new($"SIM/{d.Id:D}","SIMULACRO",d.Id,d.Code,d.OriginalReviewDue,d.InitiallyRecordedReviewDue,d.Cohort,d.OriginalCorrectionEntryId,ContinuityDrillService.LatestPlan(d.History)?.Id,c.Facts?.Id,c.Review?.Id,c.ReviewCurrent,d.Withdrawn,outcome,measures,c.Review?.RecordedUtc,gaps));
        }
        // Content identity excludes capture clock, presentation notices, permissions and unrelated document choices.
        // Histories are hashed here, not copied into the safe frozen projection.
        var fingerprint=Hash(new{Version,p.From,p.To,p.Laboratory,
            Activations=v.Activations.Select(c=>new{c.Activation.Incident,c.Activation.Token,c.Activation.OriginalReviewDue,c.Activation.InitiallyRecordedOriginal,c.Activation.OriginalCorrectionEntryId,c.Activation.Withdrawn,BasisSourceMatches=c.Activation.SourceMatches,c.Activation.EvidenceCurrent,Bases=c.Activation.History,RecoverySourceMatches=c.SourceMatches,c.ReviewCurrent,Recovery=c.History}),
            Drills=v.Followup.Drills.Evaluations.Select(c=>new{c.Plan.Id,c.Plan.Code,c.Plan.Token,c.Plan.OriginalExecutionDate,c.Plan.OriginalReviewDue,c.Plan.InitiallyRecordedExecution,c.Plan.InitiallyRecordedReviewDue,c.Plan.OriginalCorrectionEntryId,c.Plan.Withdrawn,c.Plan.EvidenceCurrent,Plans=c.Plan.History,c.PlanMatches,c.ReviewCurrent,Evaluations=c.History})});
        return new(Version,p.From,p.To,p.CaptureUtc,fingerprint,rows.OrderBy(c=>c.Key,StringComparer.Ordinal).ToArray());
    }
    private async Task<bool> EvidenceCurrent(QmsDbContext db,ContinuityReconciliationEntry? e)
    {
        if(e==null)return false;try{return await documents.Evidence(db,e.Kind==ContinuityReconciliationKind.DECLARATION_RECORDED?Declaration(e).EvidenceVersionId:Review(e).EvidenceVersionId,false)==e.EvidenceJson;}catch(DocumentWorkflowException){return false;}
    }
    private Task<ContinuityReconciliationView> Read(QmsDbContext db,ClaimsPrincipal p,DateTime from,DateTime to)=>ReadInTransactionAsync(db,p,from,to);
    internal async Task<ContinuityReconciliationView> ReadInTransactionAsync(QmsDbContext db,ClaimsPrincipal p,DateTime from,DateTime to)
    {
        var operational=await recoveries.ReadInTransactionAsync(db,p,from,to);var source=Snapshot(operational);var roots=await History(db);var r=roots.SingleOrDefault(r=>r.From==source.From&&r.To==source.To);var state=r==null?default:State(r.Entries);
        var frozen=state.Declaration==null?null:Source(state.Declaration);var matches=frozen!=null&&frozen.Version==Version&&frozen.Fingerprint==source.Fingerprint&&Hash(frozen.Cases)==Hash(source.Cases);var evidence=await EvidenceCurrent(db,state.Declaration);var current=state.Review!=null&&matches&&evidence&&await EvidenceCurrent(db,state.Review);var notices=new List<string>();
        if(source.Cases.Count==0)notices.Add("Sin casos conocidos: no demuestra ausencia ni completitud; contrastar maestro externo.");if(state.Declaration==null)notices.Add("Sin declaración de conciliación para este periodo.");else{if(!matches)notices.Add("Fuente/inventario cambió: nueva declaración cotejada y revisión; capturas previas no se reescriben.");if(!evidence)notices.Add("Evidencia de declaración no actual/vigente o metadata cambiada.");if(state.Review==null)notices.Add("Declaración sin revisión activa; no revive una revisión anterior.");else{if(!current)notices.Add("Revisión conservada, pero no actual por fuente/declaración/evidencia pendiente.");notices.Add(state.Review.RecordedByUserId==state.Declaration.RecordedByUserId?"Mismo firmante: no acredita revisión independiente.":"Firmantes distintos; validar competencia/independencia institucionalmente.");}}
        notices.Add("Revisión actual significa referencia documental actual, no población completa, aprobación I-11 ni conformidad de los casos. Brechas y resultados se leen siempre aparte.");
        return new(operational,source,r?.Id,r?.RevisionToken??Guid.Empty,state.Declaration,state.Review,matches,evidence,current,notices,r?.Entries.OrderBy(e=>e.Sequence).ToArray()??[],roots.OrderByDescending(r=>r.From).Select(r=>new ContinuityReconciliationPeriod(r.From,r.To)).ToArray());
    }
    public static string Fingerprint(ContinuityReconciliationView v)=>Hash(new{Version,v.Source.Fingerprint,v.Source.Cases,DocumentChoices=v.Operational.Followup.Drills.Planning.EvidenceFingerprint,v.Id,v.Token,v.Declaration,v.Review,v.SourceMatches,v.EvidenceCurrent,v.ReviewCurrent,v.History});
    public async Task<ContinuityReconciliationView> ReadAsync(ClaimsPrincipal p,DateTime? from=null,DateTime? to=null)
    {
        var day=TimeZoneInfo.ConvertTimeFromUtc(Now,TimeZoneInfo.FindSystemTimeZoneById(ServiceCalendarMath.TimeZoneId)).Date;var month=new DateTime(day.Year,day.Month,1);await using var db=await contexts.CreateDbContextAsync();await using var tx=await db.Database.BeginTransactionAsync();var v=await Read(db,p,from??month,to??month.AddMonths(1).AddDays(-1));await tx.CommitAsync();await using(var fresh=await contexts.CreateDbContextAsync())await ContinuityDrillService.Require(fresh,p,x=>x.CanRead);return v;
    }
    public static ContinuityReconciliationForm Draft(ContinuityReconciliationView v)
    {
        var f=v.Declaration==null?new():JsonSerializer.Deserialize<ContinuityReconciliationForm>(v.Declaration.FormJson)!;var old=f.Cases;f.Cases=v.Source.Cases.Select(c=>new ContinuityCaseAssessment{Key=c.Key,AssessmentAndActions=old.SingleOrDefault(x=>x.Key==c.Key)?.AssessmentAndActions??""}).ToList();f.UniverseContrasted=false;f.SourceChangeAssessment="";return f;
    }
    private static void Validate(ContinuityReconciliationForm f,ContinuityReconciliationSource source)
    {
        DocumentReviewPolicy.Required(f.MasterSourcesAndScope,"maestro/fuentes externas, periodo y alcance contrastados o pendientes",5000);DocumentReviewPolicy.Required(f.OmissionsDuplicatesAndCancellations,"omisiones/duplicados/cancelaciones, retiradas y limitaciones",5000);DocumentReviewPolicy.Required(f.PriorOpenAndDeadlineAssessment,"anteriores/abiertos/vencidos, originales/correcciones y puntualidad",5000);DocumentReviewPolicy.Required(f.ResponsibleActionsAndCustody,"responsables, acciones, plazos y custodia",5000);
        if(f.SourceChangeAssessment?.Length>4000)throw new DocumentWorkflowException("Cotejo de cambios demasiado extenso.");
        if(f.Cases==null||f.Cases.Count!=source.Cases.Count||f.Cases.Any(c=>c==null)||f.Cases.Select(c=>c.Key).Distinct().Count()!=source.Cases.Count||f.Cases.Any(c=>source.Cases.All(s=>s.Key!=c.Key)))throw new DocumentWorkflowException("Conserve exactamente todos los casos conocidos de la captura, sin omitir, duplicar ni inventar IDs.");
        foreach(var c in f.Cases){if(c.SourceCompared)DocumentReviewPolicy.Required(c.AssessmentAndActions,"valoración/acciones del caso contrastado",4000);else if(c.AssessmentAndActions?.Length>4000)throw new DocumentWorkflowException("Valoración del caso demasiado extensa.");}
        f.Cases=f.Cases.OrderBy(c=>c.Key,StringComparer.Ordinal).ToList();
    }
    public async Task RecordAsync(ClaimsPrincipal p,DateTime from,DateTime to,Guid token,string expectedFingerprint,ContinuityReconciliationKind kind,ContinuityReconciliationForm declaration,ContinuityReconciliationReview review,string password,string reason)
    {
        if(!Enum.IsDefined(kind))throw new DocumentWorkflowException("Operación inválida.");declaration=JsonSerializer.Deserialize<ContinuityReconciliationForm>(Json(declaration))!;review=JsonSerializer.Deserialize<ContinuityReconciliationReview>(Json(review))!;DocumentReviewPolicy.Required(reason,"motivo de entrada/corrección/retirada",2000);
        await using var db=await contexts.CreateDbContextAsync();var actor=await ContinuityDrillService.Require(db,p,x=>kind==ContinuityReconciliationKind.DECLARATION_RECORDED?x.CanEdit&&x.CanApprove:x.CanApprove);await DocumentControlSupport.ConfirmAsync(db,users,actor.Id,password);await using var tx=await db.Database.BeginTransactionAsync();actor=await ContinuityDrillService.Require(db,p,x=>kind==ContinuityReconciliationKind.DECLARATION_RECORDED?x.CanEdit&&x.CanApprove:x.CanApprove);
        var v=await Read(db,p,from,to);if(Fingerprint(v)!=expectedFingerprint||v.Token!=token)throw new DbUpdateConcurrencyException("Consulta/fuente/conciliación cambió.");var roots=await History(db);var r=roots.SingleOrDefault(r=>r.From==v.Source.From&&r.To==v.Source.To);Guid? target=null;string formJson,sourceJson,evidenceJson;
        if(kind==ContinuityReconciliationKind.DECLARATION_RECORDED)
        {
            Validate(declaration,v.Source);if(v.Declaration!=null&&!v.SourceMatches)DocumentReviewPolicy.Required(declaration.SourceChangeAssessment,"cotejo de cambios de fuente, casos y evaluaciones",4000);formJson=Json(declaration);sourceJson=Json(v.Source);evidenceJson=await documents.Evidence(db,declaration.EvidenceVersionId,true);
        }
        else
        {
            if(v.Declaration==null)throw new DocumentWorkflowException("Registre declaración antes de revisar.");sourceJson=v.Declaration.SourceJson;
            if(kind==ContinuityReconciliationKind.REVIEW_RECORDED)
            {
                if(!v.SourceMatches||!v.EvidenceCurrent)throw new DocumentWorkflowException("Fuente/captura/evidencia cambió: nueva declaración cotejada antes de revisar.");
                if(await documents.Evidence(db,Declaration(v.Declaration).EvidenceVersionId,true)!=v.Declaration.EvidenceJson)throw new DocumentWorkflowException("Evidencia de declaración distinta de la fijada.");
                if(!Enum.IsDefined(review.Decision))throw new DocumentWorkflowException("Decisión inválida.");DrillExecutionRules.Resolve(review.DeclaredReviewAt,"Revisión declarada de conciliación",Now);var earliest=v.Declaration.RecordedUtc.Ticks-v.Declaration.RecordedUtc.Ticks%TimeSpan.TicksPerMinute;if(review.DeclaredReviewAt.Utc!.Value.Ticks<earliest)throw new DocumentWorkflowException("Revisión declarada anterior al minuto de la captura/declaración; firma real aparte.");
                DocumentReviewPolicy.Required(review.Assessment,"valoración de fuentes, casos y limitaciones",5000);DocumentReviewPolicy.Required(review.ActionsAndCustody,"acciones, responsables, plazos y custodia",5000);if(!review.SourcesAndLimitationsReviewed)throw new DocumentWorkflowException("Confirme contraste de fuentes y limitaciones.");
                var f=Declaration(v.Declaration);if(review.Decision==ContinuityReconciliationDecision.REVIEWED_WITH_LIMITATIONS&&(!f.UniverseContrasted||f.Cases.Count==0||f.Cases.Any(c=>!c.SourceCompared)))throw new DocumentWorkflowException("Para revisar el registro local con limitaciones declare contraste del maestro y de todos los casos conocidos; no equivale a completitud. Si faltan, use seguimiento.");target=v.Declaration.Id;
            }
            else{if(!await ContinuityDrillService.Admin(db,actor.Id))throw new UnauthorizedAccessException("Retirada de revisión solo admin.");if(v.Review==null)throw new DocumentWorkflowException("Sin revisión activa que retirar.");target=v.Review.Id;review=new(){EvidenceVersionId=review.EvidenceVersionId};}
            formJson=Json(review);evidenceJson=await documents.Evidence(db,review.EvidenceVersionId,true);
        }
        await ContinuityDrillService.Require(db,p,x=>kind==ContinuityReconciliationKind.DECLARATION_RECORDED?x.CanEdit&&x.CanApprove:x.CanApprove);if(kind==ContinuityReconciliationKind.REVIEW_WITHDRAWN&&!await ContinuityDrillService.Admin(db,actor.Id))throw new UnauthorizedAccessException();
        if(r==null){r=new(){Id=Guid.NewGuid(),From=v.Source.From,To=v.Source.To};db.ContinuityReconciliations.Add(r);DocumentControlSupport.Audit(db,actor.Id,DocumentControlSupport.Name(actor),"CREATE_CONTINUITY_RECONCILIATION",nameof(ContinuityReconciliation),r.Id,RootStamp(r));}
        var prior=r.Entries.MaxBy(e=>e.Sequence);var e=new ContinuityReconciliationEntry{Id=Guid.NewGuid(),RecordId=r.Id,Sequence=(prior?.Sequence??0)+1,PreviousEntryId=prior?.Id,TargetEntryId=target,Kind=kind,FormJson=formJson,SourceJson=sourceJson,EvidenceJson=evidenceJson,Reason=reason,RecordedUtc=Now,RecordedByUserId=actor.Id,RecordedByName=DocumentControlSupport.Name(actor)};r.Entries.Add(e);db.ContinuityReconciliationEntries.Add(e);r.RevisionToken=e.Id;DocumentControlSupport.Audit(db,actor.Id,DocumentControlSupport.Name(actor),"APPEND_CONTINUITY_RECONCILIATION",nameof(ContinuityReconciliationEntry),e.Id,Stamp(e));await db.SaveChangesAsync();await tx.CommitAsync();
    }
    public static string DescribeCase(ContinuityCaseSource c)=>$"{c.Type} · {c.Code}; clave {c.Key}\n{c.Cohort}; original aplicable {c.Original:dd/MM/yyyy}; primero registrado {c.FirstOriginal:dd/MM/yyyy}; corrección {c.CorrectionId}\nBase/plan {c.BasisId}; hechos {c.FactsId}; revisión {c.ReviewId}; actual {(c.ReviewCurrent?"Sí, no éxito global":"No / pendiente")}; retirada {(c.Withdrawn?"Sí":"No")}\n{c.Outcome}; {c.Measures}\nFirma REAL de revisión {c.SignedReviewUtc:O}\nBrechas técnicas: {(c.Gaps.Count==0?"Sin brechas detectadas en esta proyección (no población completa)":string.Join("; ",c.Gaps))}";
    public static string DescribeEntry(ContinuityReconciliationEntry e)
    {
        if(e.Kind==ContinuityReconciliationKind.REVIEW_WITHDRAWN)return "Revisión retirada, no declaración ni fuentes; no revive otra revisión.";
        if(e.Kind==ContinuityReconciliationKind.REVIEW_RECORDED){var r=Review(e);return $"{Decision(r.Decision)}\nRevisión declarada {DrillEvaluationService.Instant(r.DeclaredReviewAt)}; fuentes/limitaciones cotejadas {(r.SourcesAndLimitationsReviewed?"Sí (declarado)":"No")}\n{r.Assessment}\nAcciones/custodia {r.ActionsAndCustody}";}
        var f=Declaration(e);return $"Maestro/universo contrastado {(f.UniverseContrasted?"Sí, declaración humana (no completitud automática)":"No / parcial")}\nFuentes/alcance: {f.MasterSourcesAndScope}\nOmisiones/duplicados/cancelaciones: {f.OmissionsDuplicatesAndCancellations}\nAnteriores/originales/puntualidad: {f.PriorOpenAndDeadlineAssessment}\nResponsables/acciones/custodia: {f.ResponsibleActionsAndCustody}\nCotejo de cambios: {f.SourceChangeAssessment}";
    }
    private static string EvidenceText(string json){var e=JsonSerializer.Deserialize<CapaCoverageEvidence>(json)??throw new DocumentWorkflowException("Evidencia no interpretable.");return $"{e.DocCode} · {e.Title}; v{e.VersionLabel}; ID {e.Id}; SHA-256 {e.Sha256}. Referencia fijada, no recertifica vigencia/bytes históricos actuales.";}
    public async Task<ContinuityReconciliationPdf> ExportAsync(ClaimsPrincipal p,DateTime from,DateTime to,string? expectedFingerprint=null)
    {
        ApplicationUser actor;await using(var db=await contexts.CreateDbContextAsync())actor=await ContinuityDrillService.Require(db,p,x=>x.CanPrint,true);var v=await ReadAsync(p,from,to);var fp=Fingerprint(v);if(expectedFingerprint!=null&&expectedFingerprint!=fp)throw new DbUpdateConcurrencyException("Consulta cambió.");var plan=v.Operational.Followup.Drills.Planning;var emission=Guid.NewGuid();
        var sections=new List<ControlledRecordSection>{new("ALCANCE","Conciliación local, no I-11 validado",new ControlledRecordField[]{new("Emisión",$"Centro {plan.Laboratory}; {DocumentControlSupport.Name(actor)} ({actor.Id}); captura ACTUAL {Now:O}\nPeriodo civil {v.Source.From:dd/MM/yyyy} a {v.Source.To:dd/MM/yyyy}, Madrid; fuente SHA-256 {v.Source.Fingerprint}\nHuella consulta {fp}"),new("Límites",Scope),new("Situación actual",$"Revisión documental actual {(v.ReviewCurrent?"Sí, no cierre/aprobación I-11":"No / pendiente")}\n{string.Join("\n",v.Notices)}")})};
        foreach(var c in v.Source.Cases)sections.Add(new(c.Code,c.Type+" · fuente ACTUAL",new ControlledRecordField[]{new("Caso conocido, sin exclusión automática",DescribeCase(c),true)}));if(v.Source.Cases.Count==0)sections.Add(new("VACÍO","Sin casos conocidos",new ControlledRecordField[]{new("Brecha","No demuestra ausencia/completitud. Contrastar maestro externo; no porcentaje.")}));
        foreach(var e in v.History)
        {
            var s=Source(e);var fields=new List<ControlledRecordField>{new("Firma, vínculo y captura fijados",$"ID {e.Id}; destino {e.TargetEntryId}; firma REAL {e.RecordedUtc:O}; {e.RecordedByName} ({e.RecordedByUserId})\nMotivo {e.Reason}\nCaptura fijada {s.CapturedUtc:O}; periodo {s.From:dd/MM/yyyy} a {s.To:dd/MM/yyyy}; fuente SHA-256 {s.Fingerprint}; versión {s.Version}\n{EvidenceText(e.EvidenceJson)}",true),new("Declaración/revisión conservada",DescribeEntry(e),true)};
            if(e.Kind==ContinuityReconciliationKind.DECLARATION_RECORDED){var f=Declaration(e);foreach(var c in s.Cases){var row=f.Cases.Single(x=>x.Key==c.Key);fields.Add(new(c.Type+" · "+c.Code,DescribeCase(c)+$"\nContraste individual {(row.SourceCompared?"Sí, declarado":"No / pendiente")}: {row.AssessmentAndActions}",true));}}
            sections.Add(new($"HISTORIA {e.Sequence}",Kind(e.Kind),fields));
        }
        var report=new ControlledRecordReport(plan.Laboratory,"CONT-CON / "+emission.ToString("N")[..12],"Conciliación conjunta de continuidad","Registro local, no indicador I-11",Version,emission.ToString("N"),sections);var bytes=renderer.Render(report);
        await using(var db=await contexts.CreateDbContextAsync()){await using var tx=await db.Database.BeginTransactionAsync();var current=await ContinuityDrillService.Require(db,p,x=>x.CanPrint,true);if(Fingerprint(await Read(db,p,from,to))!=fp)throw new DbUpdateConcurrencyException("Fuentes/declaración/revisión cambiaron durante exportación.");DocumentControlSupport.Audit(db,current.Id,DocumentControlSupport.Name(current),"EXPORT_CONTINUITY_RECONCILIATION_PDF","ContinuityReconciliationExport",emission,$"Fuente {fp}; SHA-256 PDF {Convert.ToHexString(SHA256.HashData(bytes))}");await db.SaveChangesAsync();await tx.CommitAsync();}
        return new(bytes,$"Continuidad_conciliacion_{v.Source.From:yyyyMMdd}_{v.Source.To:yyyyMMdd}_{emission:N}.pdf",report);
    }
}

using QMSFlowDoc.Application.Services.Documents;
using QMSFlowDoc.Domain.Entities;
namespace QMSFlowDoc.Web.Services;

public enum I11Measure { PENDING, NOT_APPLICABLE, NOT_MEASURED, WITHIN_OBJECTIVE, OUTSIDE_OBJECTIVE }
public enum I11Performance { PENDING, IN_PROGRESS, NOT_PERFORMED, NOT_RECOVERED, NOT_APPLICABLE, MEASURES_PENDING, APPLICABLE_MEASURES_WITHIN, APPLICABLE_MEASURES_OUTSIDE }
public sealed record I11RuleSet(string Version,string SourceReference,string SourceSha256,string Formula,string Timing,string NegativeOutcomes,string MissingData,string Publication);
public sealed record I11Input(ContinuityCaseSource Source,bool SourceCurrent,bool DocumentaryClosed,bool CriteriaAndCommunications,bool ObjectivesEvaluated,bool FrozenOriginalMatches,DateTime? DeclaredReviewUtc,I11Measure Rto,I11Measure Rpo,I11Performance Performance,IReadOnlyList<string> Blockers);
public sealed record I11CaseResult(ContinuityCaseSource Source,string Cohort,bool DocumentaryReviewed,bool ReviewOnTime,bool InDenominator,bool InNumerator,bool OriginalReached,DateTime? DeclaredReviewUtc,I11Measure Rto,I11Measure Rpo,I11Performance Performance,IReadOnlyList<string> Reasons);
public sealed record I11Context(DateTime From,DateTime To,DateTime CapturedUtc,bool ReconciliationCurrent,bool MasterReportedCompared,bool AllCasesReportedCompared,bool ReconciliationReviewedWithLimitations);
public sealed record I11Result(I11RuleSet Rules,DateTime From,DateTime To,DateTime CapturedUtc,int Numerator,int Denominator,decimal? ProvisionalPercent,int UnknownOriginals,int PriorOpen,int PriorLateReviews,int ScheduledNotDue,bool PeriodInProgress,IReadOnlyList<string> Blocks,IReadOnlyList<I11CaseResult> Cases);

/// <summary>Versioned TECHNICAL interpretation of the supplied draft, not an approved institutional definition.</summary>
public static class ContinuityI11Rules
{
    public static I11RuleSet Active { get; }=new("I11-TEC-1.0","IND-CIT-EVAL-001 2.1 BORRADOR, especificación aportada; no aprobación institucional","23CF7A55632F76F8748BE41229D36AB933F5C96871D91BCCC7AFEB8D42201D9A",
        "N: casos de la cohorte original con decisión/comunicación/evaluación aplicable y cierre DOCUMENTAL revisado en plazo. D: todos los casos conocidos cuyo original aplicable vence en el periodo, sin excluir cancelados/retirados/no ejecutados. N/D x100, provisional.",
        "Días civiles Madrid, extremos incluidos. Firma REAL y revisión declarada deben estar dentro del original fijado y no ser futuras. Fuente actual por cohorte, no reconstrucción al cierre histórico. Periodo en curso/futuros se identifican.",
        "No ejecutado/no recuperado pueden tener DOCUMENTACIÓN revisada en plazo si aplicabilidad resuelta y ausencia/limitación evaluada explícitamente; jamás equivalen a ejecución/recuperación satisfactoria. Si se aprueba otra interpretación deberá versionarse. Desempeño RTO/RPO se muestra aparte; un fallo medido no resta del cumplimiento documental por sí solo.",
        "Original desconocido bloquea porcentaje; D=0 no es 100%. Sin conciliación actual revisada con limitaciones, maestro/casos contrastados declarativamente, no se muestra porcentaje. Reprogramar no cambia cohorte; correcciones se contrastan con fuentes fijadas.",
        "SIEMPRE PROVISIONAL sobre casos conocidos. No verifica completitud, aprueba metas, acredita conformidad ISO, publica indicador institucional ni cierra fuentes. No se activan aprobaciones/umbrales por defecto.");
    private static readonly TimeZoneInfo Zone=TimeZoneInfo.FindSystemTimeZoneById(ServiceCalendarMath.TimeZoneId);
    private static DateTime Day(DateTime utc)=>TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc,DateTimeKind.Utc),Zone).Date;
    public static I11Measure Measure(RecoveryObjectiveApplicability a,decimal? goal,decimal? value)=>a==RecoveryObjectiveApplicability.NOT_APPLICABLE?I11Measure.NOT_APPLICABLE:a!=RecoveryObjectiveApplicability.APPLICABLE||!goal.HasValue?I11Measure.PENDING:!value.HasValue?I11Measure.NOT_MEASURED:value<=goal?I11Measure.WITHIN_OBJECTIVE:I11Measure.OUTSIDE_OBJECTIVE;
    public static I11Performance MeasuredPerformance(I11Measure rto,I11Measure rpo)=>rto==I11Measure.OUTSIDE_OBJECTIVE||rpo==I11Measure.OUTSIDE_OBJECTIVE?I11Performance.APPLICABLE_MEASURES_OUTSIDE:rto is I11Measure.PENDING or I11Measure.NOT_MEASURED||rpo is I11Measure.PENDING or I11Measure.NOT_MEASURED?I11Performance.MEASURES_PENDING:rto==I11Measure.NOT_APPLICABLE&&rpo==I11Measure.NOT_APPLICABLE?I11Performance.NOT_APPLICABLE:I11Performance.APPLICABLE_MEASURES_WITHIN;
    private static bool Resolved(RecoveryObjectiveApplicability rto,RecoveryObjectiveApplicability rpo)=>rto!=RecoveryObjectiveApplicability.NOT_ASSESSED&&rpo!=RecoveryObjectiveApplicability.NOT_ASSESSED;
    private static bool Has(string? s)=>!string.IsNullOrWhiteSpace(s);
    public static IReadOnlyList<I11Input> Inputs(ContinuityReconciliationView v)
    {
        var inputs=new List<I11Input>();
        foreach(var c in v.Operational.Activations)
        {
            var source=v.Source.Cases.Single(s=>s.Key==$"ACT/{c.Activation.Incident.Id:D}");var f=c.Facts==null?null:ContingencyRecoveryService.Facts(c.Facts);var b=c.Facts==null?null:ContingencyRecoveryService.Basis(c.Facts);var r=c.Review==null?null:ContingencyRecoveryService.Review(c.Review);
            var rto=b==null?I11Measure.PENDING:Measure(b.RtoApplicability,b.RtoMinutes,f!.RtoMinutes);var rpo=b==null?I11Measure.PENDING:Measure(b.RpoApplicability,b.RpoMinutes,f!.RpoMinutes);
            var performance=f?.State switch{ActivationRecoveryState.RECOVERING=>I11Performance.IN_PROGRESS,ActivationRecoveryState.NOT_RECOVERED=>I11Performance.NOT_RECOVERED,ActivationRecoveryState.RECOVERED=>MeasuredPerformance(rto,rpo),_=>I11Performance.PENDING};
            var evaluated=f!=null&&b!=null&&Resolved(b.RtoApplicability,b.RpoApplicability)&&Has(f.TimingAndSourceAssessment)&&Has(f.OutcomeAndLimitations)&&(f.State==ActivationRecoveryState.NOT_RECOVERED||f.State==ActivationRecoveryState.RECOVERED&&f.ObjectiveClocksConfirmed&&rto is not(I11Measure.PENDING or I11Measure.NOT_MEASURED)&&rpo is not(I11Measure.PENDING or I11Measure.NOT_MEASURED));
            var blockers=new List<string>();if(c.Activation.Incident.Status!=ContingencyIncidentStatus.CLOSED||!c.Activation.Incident.ClosedUtcTicks.HasValue)blockers.Add("Expediente nativo no cerrado con fecha confirmada");if(c.Activation.Incident.PendingManualCount>0)blockers.Add("Conciliaciones manuales nativas pendientes");
            inputs.Add(new(source,c.SourceMatches&&c.Activation.SourceMatches&&c.Activation.EvidenceCurrent&&!c.Activation.Withdrawn,c.ReviewCurrent&&r?.Decision==DrillReviewDecision.DOCUMENTARY_CLOSED,r?.CriteriaAndCommunicationsReviewed==true&&Has(f?.DecisionsAndCommunications),evaluated,b!=null&&b.OriginalReviewDue==source.Original,r?.DeclaredReviewAt.Utc,rto,rpo,performance,blockers));
        }
        foreach(var c in v.Operational.Followup.Drills.Evaluations)
        {
            var source=v.Source.Cases.Single(s=>s.Key==$"SIM/{c.Plan.Id:D}");var f=c.Facts==null?null:DrillEvaluationService.Facts(c.Facts);var b=c.Facts==null?null:DrillEvaluationService.Plan(c.Facts);var r=c.Review==null?null:DrillEvaluationService.Review(c.Review);
            var rto=b==null?I11Measure.PENDING:Measure(b.RtoApplicability,b.RtoMinutes,f!.RtoMinutes);var rpo=b==null?I11Measure.PENDING:Measure(b.RpoApplicability,b.RpoMinutes,f!.RpoMinutes);
            var performance=f?.State switch{DrillExecutionState.IN_PROGRESS=>I11Performance.IN_PROGRESS,DrillExecutionState.NOT_PERFORMED=>I11Performance.NOT_PERFORMED,DrillExecutionState.PERFORMED=>MeasuredPerformance(rto,rpo),_=>I11Performance.PENDING};
            var evaluated=f!=null&&b!=null&&Resolved(b.RtoApplicability,b.RpoApplicability)&&Has(f.ClockAndEvidenceAssessment)&&Has(f.OutcomeAndLimitations)&&(f.State==DrillExecutionState.NOT_PERFORMED||f.State==DrillExecutionState.PERFORMED&&f.ObjectiveClocksConfirmed&&rto is not(I11Measure.PENDING or I11Measure.NOT_MEASURED)&&rpo is not(I11Measure.PENDING or I11Measure.NOT_MEASURED));
            inputs.Add(new(source,c.PlanMatches&&c.Plan.EvidenceCurrent&&!c.Plan.Withdrawn,c.ReviewCurrent&&r?.Decision==DrillReviewDecision.DOCUMENTARY_CLOSED,r?.CriteriaAndCommunicationsReviewed==true&&Has(f?.DecisionsAndCommunications),evaluated,b!=null&&b.OriginalReviewDue==source.Original&&b.OriginalExecutionDate==c.Plan.OriginalExecutionDate,r?.DeclaredReviewAt.Utc,rto,rpo,performance,Array.Empty<string>()));
        }
        return inputs.OrderBy(c=>c.Source.Key,StringComparer.Ordinal).ToArray();
    }
    public static I11Result Evaluate(I11Context context,IReadOnlyList<I11Input> inputs)
    {
        ServiceCalendarMath.Period(context.From,context.To);if(inputs.Select(x=>x.Source.Key).Distinct(StringComparer.Ordinal).Count()!=inputs.Count)throw new DocumentWorkflowException("Casos duplicados en cálculo I-11.");
        var today=Day(context.CapturedUtc);var cases=new List<I11CaseResult>();
        foreach(var c in inputs)
        {
            var due=c.Source.Original?.Date;var cohort=ContinuityFollowupService.Cohort(due,context.From,context.To);var included=due>=context.From&&due<=context.To;var reasons=c.Blockers.ToList();
            if(!due.HasValue)reasons.Add("Original desconocido: no asignar cohorte ni excluir silenciosamente");if(!c.SourceCurrent||c.Source.Withdrawn)reasons.Add("Fuente/base/plan no actual o retirado");if(!c.Source.ReviewCurrent||!c.DocumentaryClosed)reasons.Add("Sin cierre DOCUMENTAL revisado actual");if(!c.CriteriaAndCommunications)reasons.Add("Decisión/criterios/comunicación sin evaluación explícita");if(!c.ObjectivesEvaluated)reasons.Add("Evaluación RTO/RPO aplicable pendiente");if(!c.FrozenOriginalMatches)reasons.Add("Originales fijados no coinciden con fuente aplicable actual");
            var signed=c.Source.SignedReviewUtc;var declared=c.DeclaredReviewUtc;var dates=signed.HasValue&&declared.HasValue&&signed<=context.CapturedUtc&&declared<=context.CapturedUtc;
            if(!dates)reasons.Add("Fechas de revisión/firma ausentes o futuras");var documented=reasons.Count==0;var timely=dates&&due.HasValue&&Day(signed!.Value)<=due&&Day(declared!.Value)<=due;
            if(dates&&due.HasValue&&!timely)reasons.Add("Revisión/firma posterior al original aplicable; no retrofechar");
            cases.Add(new(c.Source,cohort,documented,timely,included,included&&documented&&timely,due<=today,declared,c.Rto,c.Rpo,c.Performance,reasons));
        }
        var denominator=cases.Count(c=>c.InDenominator);var numerator=cases.Count(c=>c.InNumerator);var unknown=cases.Count(c=>!c.Source.Original.HasValue);var blocks=new List<string>();
        if(denominator==0)blocks.Add("Sin denominador conocido del periodo; no 100% ni cero conforme");if(unknown>0)blocks.Add($"{unknown} casos sin original: cohorte/denominador sin resolver");if(!context.ReconciliationCurrent||!context.ReconciliationReviewedWithLimitations)blocks.Add("Conciliación actual revisada con limitaciones pendiente");if(!context.MasterReportedCompared||!context.AllCasesReportedCompared)blocks.Add("Contraste declarado del maestro/casos pendiente");
        decimal? percent=blocks.Count==0?decimal.Round(numerator*100m/denominator,2,MidpointRounding.AwayFromZero):null;
        return new(Active,context.From,context.To,context.CapturedUtc,numerator,denominator,percent,unknown,cases.Count(c=>c.Source.Original<context.From&&!c.DocumentaryReviewed),cases.Count(c=>c.Source.Original<context.From&&c.DocumentaryReviewed&&!c.ReviewOnTime),cases.Count(c=>c.InDenominator&&c.Source.Original>today),context.To>=today,blocks,cases);
    }
    public static I11Result Calculate(ContinuityReconciliationView v,DateTime utc)
    {
        var f=v.Declaration==null?null:ContinuityReconciliationService.Declaration(v.Declaration);var reviewed=v.Review!=null&&ContinuityReconciliationService.Review(v.Review).Decision==ContinuityReconciliationDecision.REVIEWED_WITH_LIMITATIONS;
        return Evaluate(new(v.Source.From,v.Source.To,utc,v.ReviewCurrent,f?.UniverseContrasted==true,f!=null&&f.Cases.Count==v.Source.Cases.Count&&f.Cases.All(c=>c.SourceCompared),reviewed),Inputs(v));
    }
    public static string Performance(I11Performance p)=>p switch{I11Performance.IN_PROGRESS=>"En curso",I11Performance.NOT_PERFORMED=>"NO ejecutado",I11Performance.NOT_RECOVERED=>"NO recuperado",I11Performance.NOT_APPLICABLE=>"Métricas no aplicables, no éxito inferido",I11Performance.MEASURES_PENDING=>"Medidas/aplicabilidad pendientes",I11Performance.APPLICABLE_MEASURES_WITHIN=>"Métricas aplicables dentro de objetivo, no éxito global",I11Performance.APPLICABLE_MEASURES_OUTSIDE=>"Métrica aplicable FUERA de objetivo",_=>"Desempeño pendiente"};
    public static string MeasureLabel(I11Measure m)=>m switch{I11Measure.NOT_APPLICABLE=>"No aplicable",I11Measure.NOT_MEASURED=>"No medido",I11Measure.WITHIN_OBJECTIVE=>"Dentro del objetivo",I11Measure.OUTSIDE_OBJECTIVE=>"FUERA del objetivo",_=>"Aplicabilidad/objetivo pendiente"};
}

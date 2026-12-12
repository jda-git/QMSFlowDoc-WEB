using QMSFlowDoc.Application.Services.Documents;
using QMSFlowDoc.Domain.Entities;
namespace QMSFlowDoc.Web.Services;

public static class DrillExecutionRules
{
    public static void Resolve(DrillInstant instant,string label,DateTime now)
    {
        var value=ServiceDisruptionMath.Resolve(instant.Local,instant.OffsetMinutes,label);if(value.Utc>now)throw new DocumentWorkflowException($"{label}: no se admiten hechos futuros.");instant.Local=DateTime.SpecifyKind(instant.Local!.Value,DateTimeKind.Unspecified);instant.Utc=value.Utc;instant.OffsetMinutes=value.OffsetMinutes;
    }
    private static void Empty(DrillInstant i,string label){if(i.Local.HasValue||i.OffsetMinutes.HasValue)throw new DocumentWorkflowException($"{label}: retire horas/desplazamientos que no aplican.");i.Utc=null;}
    public static void Validate(DrillExecutionForm f,ContinuityDrillForm plan,DateTime now)
    {
        if(!Enum.IsDefined(f.State))throw new DocumentWorkflowException("Estado de ejecución inválido.");DocumentReviewPolicy.Required(f.OutcomeAndLimitations,"resultado/limitaciones o motivo de no ejecución/pendiente",5000);DocumentReviewPolicy.Required(f.DecisionsAndCommunications,"decisiones/comunicaciones reales",4000);DocumentReviewPolicy.Required(f.ResponsibleAndActions,"responsable y acciones",4000);DocumentReviewPolicy.Required(f.ClockAndEvidenceAssessment,"valoración de relojes, evidencia y medidas/ausencias",4000);Resolve(f.ObservedAt,"Fecha de constatación/decisión",now);
        var ran=f.State is DrillExecutionState.PERFORMED or DrillExecutionState.IN_PROGRESS;
        if(ran){Resolve(f.ExecutionStart,"Inicio de ejecución",now);if(f.ExecutionStart.Utc>f.ObservedAt.Utc)throw new DocumentWorkflowException("La constatación no puede preceder al inicio de ejecución.");if(f.State==DrillExecutionState.PERFORMED){Resolve(f.ExecutionEnd,"Fin de ejecución",now);if(f.ExecutionEnd.Utc<f.ExecutionStart.Utc||f.ExecutionEnd.Utc>f.ObservedAt.Utc)throw new DocumentWorkflowException("Fin fuera del intervalo inicio-constatación.");}else Empty(f.ExecutionEnd,"Fin: ejecución aún en curso");}
        else{Empty(f.ExecutionStart,"Inicio sin ejecución constatada");Empty(f.ExecutionEnd,"Fin sin ejecución constatada");if(f.RtoMeasured||f.RpoMeasured)throw new DocumentWorkflowException("Sin ejecución constatada no se registran medidas ni ceros ficticios.");}
        f.RtoMinutes=null;f.RpoMinutes=null;
        void InExecution(DrillInstant i){if(i.Utc<f.ExecutionStart.Utc||i.Utc>(f.ExecutionEnd.Utc??f.ObservedAt.Utc))throw new DocumentWorkflowException("El hito debe estar dentro de la ejecución observada.");}
        if(f.RtoMeasured){if(plan.RtoApplicability!=RecoveryObjectiveApplicability.APPLICABLE||!f.ObjectiveClocksConfirmed)throw new DocumentWorkflowException("RTO medido exige aplicabilidad y cotejo de reloj/alcance con el plan fijado.");Resolve(f.RtoStart,"Hito inicial RTO",now);Resolve(f.RecoveryVerified,"Recuperación verificada",now);InExecution(f.RtoStart);InExecution(f.RecoveryVerified);if(f.RecoveryVerified.Utc<f.RtoStart.Utc)throw new DocumentWorkflowException("Recuperación anterior al hito RTO.");f.RtoMinutes=(f.RecoveryVerified.Utc!.Value.Ticks-f.RtoStart.Utc!.Value.Ticks)/(decimal)TimeSpan.TicksPerMinute;}
        else{Empty(f.RtoStart,"Hito RTO sin medida");Empty(f.RecoveryVerified,"Recuperación sin medida RTO");}
        if(f.RpoMeasured){if(plan.RpoApplicability!=RecoveryObjectiveApplicability.APPLICABLE||!f.ObjectiveClocksConfirmed)throw new DocumentWorkflowException("RPO medido exige aplicabilidad y cotejo de reloj/alcance con el plan fijado.");Resolve(f.RpoReference,"Hito de referencia RPO",now);Resolve(f.LastRecoverableData,"Último dato recuperable verificado",now);InExecution(f.RpoReference);if(f.LastRecoverableData.Utc>f.RpoReference.Utc)throw new DocumentWorkflowException("El dato recuperable no puede ser posterior a la referencia de pérdida.");f.RpoMinutes=(f.RpoReference.Utc!.Value.Ticks-f.LastRecoverableData.Utc!.Value.Ticks)/(decimal)TimeSpan.TicksPerMinute;}
        else{Empty(f.RpoReference,"Referencia RPO sin medida");Empty(f.LastRecoverableData,"Dato recuperable sin medida RPO");}
    }
    public static void Review(DrillReviewForm r,DrillExecutionForm f,ContinuityDrillForm plan,DateTime now)
    {
        if(!Enum.IsDefined(r.Decision))throw new DocumentWorkflowException("Decisión de revisión inválida.");Resolve(r.DeclaredReviewAt,"Revisión declarada",now);if(r.DeclaredReviewAt.Utc<f.ObservedAt.Utc)throw new DocumentWorkflowException("La revisión declarada no puede preceder a la constatación de los hechos.");DocumentReviewPolicy.Required(r.CriteriaAssessment,"valoración de criterios y comunicaciones",5000);DocumentReviewPolicy.Required(r.ImpactAndActions,"impacto, brechas y acciones/seguimiento",5000);DocumentReviewPolicy.Required(r.ReconciliationAndConclusion,"conciliación y conclusión documental",5000);if(!r.CriteriaAndCommunicationsReviewed)throw new DocumentWorkflowException("Coteje expresamente criterios, decisiones y comunicaciones.");
        if(r.Decision!=DrillReviewDecision.DOCUMENTARY_CLOSED)return;
        if(f.State is DrillExecutionState.NOT_ASSESSED or DrillExecutionState.IN_PROGRESS)throw new DocumentWorkflowException("No cerrar documentalmente una ejecución pendiente o en curso.");
        if(f.State==DrillExecutionState.PERFORMED&&(plan.RtoApplicability==RecoveryObjectiveApplicability.NOT_ASSESSED||plan.RpoApplicability==RecoveryObjectiveApplicability.NOT_ASSESSED||plan.RtoApplicability==RecoveryObjectiveApplicability.APPLICABLE&&!f.RtoMeasured||plan.RpoApplicability==RecoveryObjectiveApplicability.APPLICABLE&&!f.RpoMeasured))throw new DocumentWorkflowException("Cierre de ejecutado exige aplicabilidad resuelta y medidas de los objetivos aplicables; el resultado desfavorable se conserva.");
    }
    public static string Compare(RecoveryObjectiveApplicability a,decimal? goal,decimal? actual)=>a==RecoveryObjectiveApplicability.NOT_APPLICABLE?"No aplicable según plan fijado (no es éxito)":a!=RecoveryObjectiveApplicability.APPLICABLE||!goal.HasValue?"Objetivo/aplicabilidad pendientes":!actual.HasValue?"No medido: desempeño pendiente":actual<=goal?"Dentro del objetivo fijado; no equivale a éxito global":"FUERA del objetivo fijado: conservar e investigar";
}

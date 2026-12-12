using QMSFlowDoc.Application.Services.Documents;
using QMSFlowDoc.Domain.Entities;
namespace QMSFlowDoc.Web.Services;

public static class ActivationRecoveryRules
{
    // Transient adapter for shared clock/measurement rules only. Never creates a drill/plan record.
    private static ContinuityDrillForm Objectives(ContingencyFollowupForm b)=>new(){RtoApplicability=b.RtoApplicability,RtoMinutes=b.RtoMinutes,RtoDefinition=b.RtoDefinition,RpoApplicability=b.RpoApplicability,RpoMinutes=b.RpoMinutes,RpoDefinition=b.RpoDefinition};
    private static DrillExecutionForm MeasurementInput(ActivationRecoveryForm f)=>new(){State=f.State==ActivationRecoveryState.NOT_ASSESSED?DrillExecutionState.NOT_ASSESSED:f.State==ActivationRecoveryState.RECOVERING?DrillExecutionState.IN_PROGRESS:DrillExecutionState.PERFORMED,ObservedAt=f.ObservedAt,ExecutionStart=f.ResponseStart,ExecutionEnd=f.ResponseEnd,RtoMeasured=f.RtoMeasured,RtoStart=f.RtoStart,RecoveryVerified=f.RtoMeasured?f.RecoveryConfirmedAt:new(),RpoMeasured=f.RpoMeasured,RpoReference=f.RpoReference,LastRecoverableData=f.LastRecoverableData,ObjectiveClocksConfirmed=f.ObjectiveClocksConfirmed,ClockAndEvidenceAssessment=f.TimingAndSourceAssessment,OutcomeAndLimitations=f.OutcomeAndLimitations,DecisionsAndCommunications=f.DecisionsAndCommunications,ResponsibleAndActions=f.ResponsibleAndActions};
    public static void Validate(ActivationRecoveryForm f,ContingencyFollowupForm b,DateTime now)
    {
        if(!Enum.IsDefined(f.State))throw new DocumentWorkflowException("Estado de recuperación inválido.");
        if(f.State!=ActivationRecoveryState.RECOVERED&&(f.RecoveryConfirmedAt.Local.HasValue||f.RecoveryConfirmedAt.OffsetMinutes.HasValue||f.RtoMeasured))throw new DocumentWorkflowException("Sin recuperación confirmada no se declara su hora ni RTO final.");
        if(f.State==ActivationRecoveryState.RECOVERED){DrillExecutionRules.Resolve(f.RecoveryConfirmedAt,"Recuperación real verificada",now);}
        else f.RecoveryConfirmedAt.Utc=null;
        var measured=MeasurementInput(f);DrillExecutionRules.Validate(measured,Objectives(b),now);f.RtoMinutes=measured.RtoMinutes;f.RpoMinutes=measured.RpoMinutes;
        if(f.State==ActivationRecoveryState.RECOVERED&&(f.RecoveryConfirmedAt.Utc<f.ResponseStart.Utc||f.RecoveryConfirmedAt.Utc>f.ResponseEnd.Utc))throw new DocumentWorkflowException("Recuperación verificada fuera del intervalo de actuación/observación confirmado.");
    }
    public static void Review(DrillReviewForm r,ActivationRecoveryForm f,ContingencyFollowupForm b,ContingencyFollowupSource source,DateTime now)
    {
        // Follow-up review shares documentary requirements, not a fictitious drill lifecycle.
        var input=MeasurementInput(f);if(f.State==ActivationRecoveryState.NOT_RECOVERED)input.State=DrillExecutionState.NOT_PERFORMED;
        DrillExecutionRules.Review(r,input,Objectives(b),now);
        if(r.Decision==DrillReviewDecision.DOCUMENTARY_CLOSED&&(source.Status!=ContingencyIncidentStatus.CLOSED||source.PendingManualCount!=0))throw new DocumentWorkflowException("Cierre documental de activación exige expediente nativo cerrado y sin conciliaciones manuales pendientes; no lo cierra esta pantalla.");
        if(r.Decision==DrillReviewDecision.DOCUMENTARY_CLOSED&&(!source.ClosedUtcTicks.HasValue||r.DeclaredReviewAt.Utc!.Value.Ticks<source.ClosedUtcTicks.Value))throw new DocumentWorkflowException("La revisión de cierre declarada no puede preceder al cierre nativo confirmado; si falta su fecha, debe contrastarse antes.");
    }
    public static string State(ActivationRecoveryState s)=>s switch{ActivationRecoveryState.RECOVERING=>"Recuperación en curso (declarada)",ActivationRecoveryState.RECOVERED=>"Recuperación verificada (declarada)",ActivationRecoveryState.NOT_RECOVERED=>"No recuperado al fin de observación (declarado)",_=>"Recuperación pendiente de evaluar"};
    public static string RtoResult(ActivationRecoveryForm f,ContingencyFollowupForm b)=>f.State==ActivationRecoveryState.NOT_RECOVERED?"NO recuperado al corte; no hay RTO final ni éxito inferido":DrillExecutionRules.Compare(b.RtoApplicability,b.RtoMinutes,f.RtoMinutes);
}

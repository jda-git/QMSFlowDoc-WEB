using System.Text.Json.Serialization;
namespace QMSFlowDoc.Domain.Entities;

public enum DrillExecutionState { NOT_ASSESSED, IN_PROGRESS, PERFORMED, NOT_PERFORMED }
public enum DrillEvaluationKind { FACTS_RECORDED, REVIEW_RECORDED, REVIEW_WITHDRAWN }
public enum DrillReviewDecision { FOLLOW_UP_REQUIRED, DOCUMENTARY_CLOSED }
public sealed class DrillInstant
{
    public DateTime? Local { get; set; }
    public int? OffsetMinutes { get; set; }
    public DateTime? Utc { get; set; }
}
public sealed class DrillExecutionForm
{
    public DrillExecutionState State { get; set; }
    public DrillInstant ObservedAt { get; set; }=new();
    public DrillInstant ExecutionStart { get; set; }=new();
    public DrillInstant ExecutionEnd { get; set; }=new();
    public bool RtoMeasured { get; set; }
    public DrillInstant RtoStart { get; set; }=new();
    public DrillInstant RecoveryVerified { get; set; }=new();
    public decimal? RtoMinutes { get; set; }
    public bool RpoMeasured { get; set; }
    public DrillInstant RpoReference { get; set; }=new();
    public DrillInstant LastRecoverableData { get; set; }=new();
    public decimal? RpoMinutes { get; set; }
    public bool ObjectiveClocksConfirmed { get; set; }
    public string ClockAndEvidenceAssessment { get; set; }="";
    public string OutcomeAndLimitations { get; set; }="";
    public string DecisionsAndCommunications { get; set; }="";
    public string ResponsibleAndActions { get; set; }="";
    public string PlanChangeAssessment { get; set; }="";
    public Guid? EvidenceVersionId { get; set; }
}
public sealed class DrillReviewForm
{
    public DrillReviewDecision Decision { get; set; }
    public DrillInstant DeclaredReviewAt { get; set; }=new();
    public bool CriteriaAndCommunicationsReviewed { get; set; }
    public string CriteriaAssessment { get; set; }="";
    public string ImpactAndActions { get; set; }="";
    public string ReconciliationAndConclusion { get; set; }="";
    public Guid? EvidenceVersionId { get; set; }
}
public sealed class ContinuityDrillEvaluation
{
    public Guid Id { get; set; }
    public Guid PlanRecordId { get; set; }
    public Guid RevisionToken { get; set; }
    [JsonIgnore]public List<ContinuityDrillEvaluationEntry> Entries { get; set; }=new();
}
public sealed class ContinuityDrillEvaluationEntry
{
    public Guid Id { get; set; }
    public Guid RecordId { get; set; }
    public int Sequence { get; set; }
    public Guid? PreviousEntryId { get; set; }
    public Guid? TargetEntryId { get; set; }
    public DrillEvaluationKind Kind { get; set; }
    public string FormJson { get; set; }="{}";
    public string SourceJson { get; set; }="{}";
    public string Reason { get; set; }="";
    public DateTime RecordedUtc { get; set; }
    public Guid RecordedByUserId { get; set; }
    public string RecordedByName { get; set; }="";
}

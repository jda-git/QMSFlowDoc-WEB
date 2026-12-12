using System.Text.Json.Serialization;
namespace QMSFlowDoc.Domain.Entities;

public enum ContinuityDrillKind { PLAN_RECORDED, WITHDRAWN, ORIGINALS_CORRECTED }
public enum RecoveryObjectiveApplicability { NOT_ASSESSED, APPLICABLE, NOT_APPLICABLE }
public sealed class ContinuityDrillForm
{
    public string Code { get; set; }="";
    public string Name { get; set; }="";
    public string ScenarioAndScope { get; set; }="";
    public string MasterPlanReference { get; set; }="";
    public string SafetyAndCommunications { get; set; }="";
    public string SuccessCriteriaAndEvidencePlan { get; set; }="";
    public string ResponsibleAndFollowUp { get; set; }="";
    public DateTime? OriginalExecutionDate { get; set; }
    public DateTime? OriginalReviewDue { get; set; }
    public DateTime? PlannedExecutionDate { get; set; }
    public DateTime? ReviewDue { get; set; }
    public string ReschedulingAssessment { get; set; }="";
    public RecoveryObjectiveApplicability RtoApplicability { get; set; }
    public decimal? RtoMinutes { get; set; }
    public string RtoDefinition { get; set; }="";
    public RecoveryObjectiveApplicability RpoApplicability { get; set; }
    public decimal? RpoMinutes { get; set; }
    public string RpoDefinition { get; set; }="";
    public Guid? EvidenceVersionId { get; set; }
    public bool OriginalCorrectionConfirmed { get; set; }
    public string OriginalCorrectionSource { get; set; }="";
    public string OriginalCorrectionAssessment { get; set; }="";
    public string OriginalCorrectionImpact { get; set; }="";
}
public sealed class ContinuityDrillRecord
{
    public Guid Id { get; set; }
    public string Code { get; set; }="";
    public DateTime OriginalExecutionDate { get; set; }
    public DateTime OriginalReviewDue { get; set; }
    public Guid RevisionToken { get; set; }
    [JsonIgnore]public List<ContinuityDrillEntry> Entries { get; set; }=new();
}
public sealed class ContinuityDrillEntry
{
    public Guid Id { get; set; }
    public Guid RecordId { get; set; }
    public int Sequence { get; set; }
    public Guid? PreviousEntryId { get; set; }
    public Guid? TargetEntryId { get; set; }
    public ContinuityDrillKind Kind { get; set; }
    public string FormJson { get; set; }="{}";
    public string EvidenceJson { get; set; }="{}";
    public string Reason { get; set; }="";
    public DateTime RecordedUtc { get; set; }
    public Guid RecordedByUserId { get; set; }
    public string RecordedByName { get; set; }="";
}

using System.Text.Json.Serialization;

namespace QMSFlowDoc.Domain.Entities;

public enum EqaParticipation { UNKNOWN, PARTICIPATED, NOT_PARTICIPATED }
public enum EqaEvaluability { UNREVIEWED, EVALUABLE, NOT_EVALUABLE }
// Operational choices, not an approved institutional/normative catalogue.
public enum EqaReviewCause { NONE, PROVIDER_CANCELLATION, MATERIAL_NOT_RECEIVED, MATERIAL_UNSUITABLE, TECHNICAL, ORGANIZATIONAL, OTHER }
public enum EqaRoundReviewKind { DRAFT_SAVED, APPROVED, WITHDRAWN }
public sealed class EqaRoundReviewForm
{
    public EqaParticipation Participation { get; set; }
    public EqaEvaluability Evaluability { get; set; }
    public EqaReviewCause NonParticipationCause { get; set; }
    public string NonParticipationReason { get; set; } = "";
    public EqaReviewCause NonEvaluableCause { get; set; }
    public string NonEvaluableReason { get; set; } = "";
    public string CriteriaAndAssessment { get; set; } = "";
    public string EvidenceAndExecution { get; set; } = "";
    public string FollowUpReferences { get; set; } = "";
    public Guid? EvidenceVersionId { get; set; }
    public bool EvidenceChecked { get; set; }
}
public sealed class EqaRoundReviewRecord
{
    public Guid Id { get; set; }
    public Guid RoundId { get; set; }
    public Guid RevisionToken { get; set; }
    [JsonIgnore] public List<EqaRoundReviewEntry> Entries { get; set; } = new();
}
public sealed class EqaRoundReviewEntry
{
    public Guid Id { get; set; }
    public Guid RecordId { get; set; }
    public Guid RoundId { get; set; }
    public int Sequence { get; set; }
    public Guid? PreviousEntryId { get; set; }
    public Guid? TargetEntryId { get; set; }
    public EqaRoundReviewKind Kind { get; set; }
    public string FormJson { get; set; } = "{}";
    public string SourcesJson { get; set; } = "";
    public string Reason { get; set; } = "";
    public DateTime RecordedUtc { get; set; }
    public Guid RecordedByUserId { get; set; }
    public string RecordedByName { get; set; } = "";
}

using System.Text.Json.Serialization;
namespace QMSFlowDoc.Domain.Entities;

// Persisted numeric values: append only; never reorder the original schema-1 kinds.
public enum CapaPlanKind { REGISTER_PLAN = 0, EXTEND_IMPLEMENTATION = 1, EXTEND_FINAL = 2, WITHDRAW_LAST = 3, RECORD_IMPLEMENTATION = 4, VERIFY_EFFECTIVENESS = 5, RECONCILE_PRIMARY = 6, LINK_RECURRENCE = 7 }
public enum CapaEffectivenessResult { EFFECTIVE, NOT_EFFECTIVE, INCONCLUSIVE }
public enum CapaRecurrenceObservation { NONE_OBSERVED, OBSERVED, NOT_ASSESSED }
public sealed class CapaPlanForm
{
    public DateTime? OriginalPlanDate { get; set; }
    public DateTime? OriginalImplementationDue { get; set; }
    public DateTime? OriginalFinalDue { get; set; }
    public string EffectivenessCriteria { get; set; } = "";
    public string VerificationMethod { get; set; } = "";
    public bool OriginalDatesChecked { get; set; }
    public DateTime? NewDue { get; set; }
    public string ImpactAndInterimMeasures { get; set; } = "";
    public string FollowUpAndCommunication { get; set; } = "";
    public Guid? EvidenceVersionId { get; set; }
    // Optional additions to the JSON form. Existing FormJson snapshots are never reserialized.
    public DateTime? ImplementationDate { get; set; }
    public Guid? ImplementationByUserId { get; set; }
    public string ImplementationDetails { get; set; } = "";
    public DateTime? ObservationStart { get; set; }
    public DateTime? ObservationEnd { get; set; }
    public DateTime? VerificationDate { get; set; }
    public CapaEffectivenessResult? EffectivenessResult { get; set; }
    public CapaRecurrenceObservation? RecurrenceObservation { get; set; }
    public string Findings { get; set; } = "";
    public bool CriteriaReviewed { get; set; }
    public bool PrimaryReviewed { get; set; }
    public string PrimarySourceHash { get; set; } = "";
    public Guid? RelatedCapaId { get; set; }
    public string RelatedSourceHash { get; set; } = "";
    public DateTime? OccurrenceDate { get; set; }
    public string RelationshipAssessment { get; set; } = "";
    public bool RecurrenceLinksReviewed { get; set; }
    public string RecurrenceReviewHash { get; set; } = "";
}
public sealed class CapaPlanRecord
{
    public Guid Id { get; set; }
    public Guid CapaId { get; set; }
    public Guid RevisionToken { get; set; }
    [JsonIgnore] public List<CapaPlanEntry> Entries { get; set; } = new();
}
/// <summary>Schema-1 immutable events. Audit HMAC authenticates their complete snapshots.</summary>
public sealed class CapaPlanEntry
{
    public Guid Id { get; set; }
    public Guid RecordId { get; set; }
    public Guid CapaId { get; set; }
    public int Sequence { get; set; }
    public Guid? PreviousEntryId { get; set; }
    public Guid? TargetEntryId { get; set; }
    public CapaPlanKind Kind { get; set; }
    public string FormJson { get; set; } = "{}";
    public string SourcesJson { get; set; } = "";
    public string Reason { get; set; } = "";
    public DateTime RecordedUtc { get; set; }
    public Guid RecordedByUserId { get; set; }
    public string RecordedByName { get; set; } = "";
}

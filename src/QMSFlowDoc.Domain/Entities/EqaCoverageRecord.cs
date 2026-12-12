using System.Text.Json.Serialization;

namespace QMSFlowDoc.Domain.Entities;

public enum EqaCoverageRequirement { UNREVIEWED, REQUIRED, NOT_REQUIRED }
public enum EqaCoverageRoute { NONE, EQA, ALTERNATIVE }
public enum EqaCoverageConclusion { NOT_ASSESSED, CONFORMING, NOT_CONFORMING }
public enum EqaCoverageEntryKind { DRAFT_SAVED, APPROVED, WITHDRAWN }

public sealed class EqaCoverageForm
{
    public EqaCoverageRequirement Requirement { get; set; }
    public EqaCoverageRoute Route { get; set; }
    public EqaCoverageConclusion Conclusion { get; set; }
    public string Rationale { get; set; } = "";
    public string Scope { get; set; } = "";
    public string FrequencyAndPlan { get; set; } = "";
    public string ParticipationEvidence { get; set; } = "";
    public string AcceptanceCriteria { get; set; } = "";
    public string Evaluation { get; set; } = "";
    public DateTime? ValidFrom { get; set; }
    public DateTime? ValidUntil { get; set; }
    public DateTime? ReviewDueOn { get; set; }
    public Guid? MappingId { get; set; }
    public Guid? EvidenceVersionId { get; set; }
    public bool EvidenceChecked { get; set; }
}

/// <summary>One ledger per method. No inferred requirement or imported approval.</summary>
public sealed class EqaCoverageRecord
{
    public Guid Id { get; set; }
    public Guid MethodId { get; set; }
    public Guid RevisionToken { get; set; }
    [JsonIgnore] public List<EqaCoverageEntry> Entries { get; set; } = new();
}

/// <summary>Append-only snapshots. Authentication comes from the external-key audit, not SHA-256 alone.</summary>
public sealed class EqaCoverageEntry
{
    public Guid Id { get; set; }
    public Guid RecordId { get; set; }
    public Guid MethodId { get; set; }
    public int Sequence { get; set; }
    public Guid? PreviousEntryId { get; set; }
    public Guid? TargetEntryId { get; set; }
    public EqaCoverageEntryKind Kind { get; set; }
    public string FormJson { get; set; } = "{}";
    public string SourcesJson { get; set; } = "";
    public string Reason { get; set; } = "";
    public DateTime RecordedUtc { get; set; }
    public Guid RecordedByUserId { get; set; }
    public string RecordedByName { get; set; } = "";
}

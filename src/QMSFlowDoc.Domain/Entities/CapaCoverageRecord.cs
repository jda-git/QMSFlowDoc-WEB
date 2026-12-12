using System.Text.Json.Serialization;

namespace QMSFlowDoc.Domain.Entities;

public enum CapaCoverageConclusion { GAPS_IDENTIFIED, LOCAL_INVENTORY_RECONCILED }
public enum CapaCoverageKind { REVIEW_RECORDED, REVIEW_WITHDRAWN }
public sealed class CapaCoverageForm
{
    public CapaCoverageConclusion? Conclusion { get; set; }
    public string MasterReference { get; set; } = "";
    public string ScopeAndSources { get; set; } = "";
    public int? MasterCount { get; set; }
    public int? MissingExternalCount { get; set; }
    public string Findings { get; set; } = "";
    public string Differences { get; set; } = "";
    public string FollowUpAndOwner { get; set; } = "";
    public bool OriginalsChecked { get; set; }
    public bool EarlierPendingChecked { get; set; }
    public bool RecurrencesChecked { get; set; }
    public bool ArchivedCancelledChecked { get; set; }
    public bool DuplicatesChecked { get; set; }
    public bool NoActivityChecked { get; set; }
    public Guid? EvidenceVersionId { get; set; }
}
public sealed class CapaCoverageRecord
{
    public Guid Id { get; set; }
    public DateTime PeriodFrom { get; set; }
    public DateTime PeriodTo { get; set; }
    public bool IncludeArchived { get; set; }
    public Guid RevisionToken { get; set; }
    [JsonIgnore] public List<CapaCoverageEntry> Entries { get; set; } = new();
}
public sealed class CapaCoverageEntry
{
    public Guid Id { get; set; }
    public Guid RecordId { get; set; }
    public int Sequence { get; set; }
    public Guid? PreviousEntryId { get; set; }
    public Guid? TargetEntryId { get; set; }
    public CapaCoverageKind Kind { get; set; }
    public string FormJson { get; set; } = "{}";
    public string SnapshotJson { get; set; } = "{}";
    public string EvidenceJson { get; set; } = "{}";
    public string Reason { get; set; } = "";
    public DateTime RecordedUtc { get; set; }
    public Guid RecordedByUserId { get; set; }
    public string RecordedByName { get; set; } = "";
}

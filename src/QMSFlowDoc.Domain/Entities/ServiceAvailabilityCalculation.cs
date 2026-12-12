namespace QMSFlowDoc.Domain.Entities;

// Frozen technical interpretation, not an institutional indicator approval.
public sealed class ServiceAvailabilityCalculation
{
    public Guid Id { get; set; }
    public DateTime From { get; set; }
    public DateTime To { get; set; }
    public DateTime CutoffUtc { get; set; }
    public string RuleVersion { get; set; } = "";
    public string RulesJson { get; set; } = "{}";
    public string SourceFingerprint { get; set; } = "";
    public string SourceJson { get; set; } = "{}";
    public string ReviewJson { get; set; } = "{}";
    public string ResultJson { get; set; } = "{}";
    public string EvidenceJson { get; set; } = "{}";
    public string Reason { get; set; } = "";
    public DateTime RecordedUtc { get; set; }
    public Guid RecordedByUserId { get; set; }
    public string RecordedByName { get; set; } = "";
}

public sealed class I10ServiceReview
{
    public Guid ServiceId { get; set; }
    public bool SourceCompared { get; set; }
    public string AssessmentAndActions { get; set; } = "";
}
public sealed class I10ReviewForm
{
    public bool MasterCompared { get; set; }
    public string MasterScopeAndLimits { get; set; } = "";
    public string OmissionsAndChanges { get; set; } = "";
    public List<I10ServiceReview> Services { get; set; } = new();
    public Guid? EvidenceVersionId { get; set; }
}

namespace QMSFlowDoc.Domain.Entities;

public enum I09RequirementDecision { PENDING, REQUIRED, NOT_REQUIRED }
public enum I09ActualCoverage { NOT_ASSESSED, COVERED, NOT_COVERED }
public sealed class I09ActivityReview
{
    public Guid ActivityId { get; set; }
    public I09RequirementDecision Requirement { get; set; }
    public bool SourceCompared { get; set; }
    public I09ActualCoverage ActualCoverage { get; set; }
    public string AssessmentAndActions { get; set; } = "";
}
public sealed class I09ReviewForm
{
    public bool MasterCompared { get; set; }
    public string MasterScopeAndLimits { get; set; } = "";
    public string OmissionsAndChanges { get; set; } = "";
    public List<I09ActivityReview> Activities { get; set; } = new();
    public Guid? EvidenceVersionId { get; set; }
}
// Immutable technical capture, never grants authority or approves an institutional indicator.
public sealed class CriticalCoverageCalculation
{
    public Guid Id { get; set; }
    public DateTime CapturedUtc { get; set; }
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

namespace QMSFlowDoc.Domain.Entities;

public enum I08ClosureBasis { NOT_DEFINED, EFFECTIVENESS_AND_RECONCILIATION, SPECIFIC_CLOSURE_RECORD }
public enum I08ClosureState { NOT_ASSESSED, OPEN, CLOSED }
public sealed class I08CaseReview
{
    public Guid CapaId { get; set; }
    public bool SourceCompared { get; set; }
    public I08ClosureState Closure { get; set; }
    public DateTime? ClosureDate { get; set; }
    public Guid? ClosureEvidenceVersionId { get; set; }
    public string AssessmentAndActions { get; set; } = "";
}
public sealed class I08ReviewForm
{
    public I08ClosureBasis ClosureBasis { get; set; }
    public string DefinitionAndLimits { get; set; } = "";
    public List<I08CaseReview> Cases { get; set; } = new();
    public Guid? EvidenceVersionId { get; set; }
}
public sealed class CapaIndicatorCalculation
{
    public Guid Id { get; set; }
    public DateTime From { get; set; }
    public DateTime To { get; set; }
    public bool IncludeArchived { get; set; }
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

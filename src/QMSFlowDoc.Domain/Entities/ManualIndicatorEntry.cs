namespace QMSFlowDoc.Domain.Entities;

public enum ManualIndicatorKind { CAPTURE, WITHDRAWAL }
public enum ManualIndicatorDataState { PENDING, CONTRASTED, NOT_APPLICABLE }

public sealed class ManualIndicatorForm
{
    public string Code { get; set; } = "I-01";
    public DateTime? From { get; set; }
    public DateTime? To { get; set; }
    public DateTime? CutoffUtc { get; set; }
    public string Scope { get; set; } = "";
    public string Service { get; set; } = "";
    public string Urgency { get; set; } = "";
    public string Channel { get; set; } = "";
    public string ContactType { get; set; } = "";
    public ManualIndicatorDataState? State { get; set; }
    public Dictionary<string,int?> Counts { get; set; } = new();
    public decimal? MedianHours { get; set; }
    public decimal? P90Hours { get; set; }
    public string SourceAndMethod { get; set; } = "";
    public string InterpretationAndActions { get; set; } = "";
    public Guid? ContractEntryId { get; set; }
    public Guid? EvidenceVersionId { get; set; }
    public bool PopulationChecked { get; set; }
    public bool DeduplicationChecked { get; set; }
    public bool TimingChecked { get; set; }
    public bool ComponentsChecked { get; set; }
    public bool EvidenceChecked { get; set; }
    public bool PrivacyChecked { get; set; }
}

/// <summary>Append-only manual aggregate, frozen method/evidence/result and real signature. No patient rows.</summary>
public sealed class ManualIndicatorEntry
{
    public Guid Id { get; set; }
    public Guid RecordId { get; set; }
    public string ScopeKey { get; set; } = "";
    public string Code { get; set; } = "";
    public int Sequence { get; set; }
    public Guid? PreviousEntryId { get; set; }
    public ManualIndicatorKind Kind { get; set; }
    public string RulesVersion { get; set; } = "";
    public string RulesJson { get; set; } = "{}";
    public string FormJson { get; set; } = "{}";
    public string ResultJson { get; set; } = "{}";
    public string ContractJson { get; set; } = "null";
    public string EvidenceJson { get; set; } = "null";
    public string Reason { get; set; } = "";
    public DateTime RecordedUtc { get; set; }
    public Guid RecordedByUserId { get; set; }
    public string RecordedByName { get; set; } = "";
}

namespace QMSFlowDoc.Domain.Entities;

public enum SourceContractKind { DEFINITION_RECORDED, DEFINITION_WITHDRAWN }
public enum SourceContractConclusion { GAPS_PENDING, DOCUMENTARY_RECONCILED }

public sealed class SourceContractForm
{
    public SourceContractConclusion? Conclusion { get; set; }
    public string SourceSystem { get; set; } = "";
    public string ResponsibleAndFrequency { get; set; } = "";
    public string PopulationAndScope { get; set; } = "";
    public string UnitAndDeduplication { get; set; } = "";
    public string PeriodAndClock { get; set; } = "";
    public string InclusionExclusion { get; set; } = "";
    public string FieldMapping { get; set; } = "";
    public string QualityControls { get; set; } = "";
    public string ComponentsAndRules { get; set; } = "";
    public string PrivacyAndAccess { get; set; } = "";
    public string EvidenceAndCustody { get; set; } = "";
    public string GapsAndActions { get; set; } = "";
    public DateTime? ReviewDue { get; set; }
    public bool PopulationChecked { get; set; }
    public bool MappingChecked { get; set; }
    public bool DeduplicationChecked { get; set; }
    public bool TimingChecked { get; set; }
    public bool ComponentsChecked { get; set; }
    public bool PrivacyChecked { get; set; }
    public bool SampleChecked { get; set; }
    public Guid? EvidenceVersionId { get; set; }
}

/// <summary>Append-only documentary specification. It contains no clinical observations or indicator results.</summary>
public sealed class IndicatorSourceContractEntry
{
    public Guid Id { get; set; }
    public string IndicatorCode { get; set; } = "";
    public int Sequence { get; set; }
    public Guid? PreviousEntryId { get; set; }
    public Guid? TargetEntryId { get; set; }
    public SourceContractKind Kind { get; set; }
    public string TemplateVersion { get; set; } = "";
    public string FormJson { get; set; } = "{}";
    public string RequirementsJson { get; set; } = "{}";
    public string EvidenceJson { get; set; } = "null";
    public string Reason { get; set; } = "";
    public DateTime RecordedUtc { get; set; }
    public Guid RecordedByUserId { get; set; }
    public string RecordedByName { get; set; } = "";
}

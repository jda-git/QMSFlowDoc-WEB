namespace QMSFlowDoc.Domain.Entities;

// Immutable technical draft, never an institutional approval or an operational source update.
public sealed class ContinuityIndicatorCalculation
{
    public Guid Id { get; set; }
    public DateTime From { get; set; }
    public DateTime To { get; set; }
    public string RuleVersion { get; set; }="";
    public string RulesJson { get; set; }="{}";
    public string SourceFingerprint { get; set; }="";
    public string SourceJson { get; set; }="{}";
    public string ResultJson { get; set; }="{}";
    public string EvidenceJson { get; set; }="{}";
    public string Reason { get; set; }="";
    public DateTime RecordedUtc { get; set; }
    public Guid RecordedByUserId { get; set; }
    public string RecordedByName { get; set; }="";
}

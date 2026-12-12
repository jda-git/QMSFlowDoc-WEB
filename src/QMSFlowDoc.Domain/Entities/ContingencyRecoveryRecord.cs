using System.Text.Json.Serialization;
namespace QMSFlowDoc.Domain.Entities;

public enum ActivationRecoveryState { NOT_ASSESSED, RECOVERING, RECOVERED, NOT_RECOVERED }
public enum ActivationRecoveryKind { FACTS_RECORDED, REVIEW_RECORDED, REVIEW_WITHDRAWN }
public sealed class ActivationRecoveryForm
{
    public ActivationRecoveryState State { get; set; }
    public DrillInstant ObservedAt { get; set; }=new();
    public DrillInstant ResponseStart { get; set; }=new();
    public DrillInstant ResponseEnd { get; set; }=new();
    public DrillInstant RecoveryConfirmedAt { get; set; }=new();
    public bool RtoMeasured { get; set; }
    public DrillInstant RtoStart { get; set; }=new();
    public decimal? RtoMinutes { get; set; }
    public bool RpoMeasured { get; set; }
    public DrillInstant RpoReference { get; set; }=new();
    public DrillInstant LastRecoverableData { get; set; }=new();
    public decimal? RpoMinutes { get; set; }
    public bool ObjectiveClocksConfirmed { get; set; }
    public string TimingAndSourceAssessment { get; set; }="";
    public string OutcomeAndLimitations { get; set; }="";
    public string DecisionsAndCommunications { get; set; }="";
    public string ResponsibleAndActions { get; set; }="";
    public string SourceChangeAssessment { get; set; }="";
    public Guid? EvidenceVersionId { get; set; }
}
public sealed class ContingencyRecoveryRecord
{
    public Guid Id { get; set; }
    public Guid FollowupRecordId { get; set; }
    public Guid RevisionToken { get; set; }
    [JsonIgnore]public List<ContingencyRecoveryEntry> Entries { get; set; }=new();
}
public sealed class ContingencyRecoveryEntry
{
    public Guid Id { get; set; }
    public Guid RecordId { get; set; }
    public int Sequence { get; set; }
    public Guid? PreviousEntryId { get; set; }
    public Guid? TargetEntryId { get; set; }
    public ActivationRecoveryKind Kind { get; set; }
    public string FormJson { get; set; }="{}";
    public string SourceJson { get; set; }="{}";
    public string Reason { get; set; }="";
    public DateTime RecordedUtc { get; set; }
    public Guid RecordedByUserId { get; set; }
    public string RecordedByName { get; set; }="";
}

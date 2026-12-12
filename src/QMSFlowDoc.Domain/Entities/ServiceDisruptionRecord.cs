using System.Text.Json.Serialization;
namespace QMSFlowDoc.Domain.Entities;

public enum ServiceDisruptionKind { RECORDED, WITHDRAWN }
public enum ServiceDisruptionClass { UNKNOWN, UNPLANNED, PLANNED }
public enum ServiceAlternativeStatus { NOT_ASSESSED, PROPOSED_NOT_EFFECTIVE, AUTHORIZED_NOT_EFFECTIVE, AUTHORIZED_EFFECTIVE }
public sealed class ServiceAlternativePeriod
{
    public string Code { get; set; }="";
    public string Description { get; set; }="";
    public ServiceAlternativeStatus Status { get; set; }
    public DateTime? StartLocal { get; set; }
    public int? StartOffsetMinutes { get; set; }
    public DateTime? EndLocal { get; set; }
    public int? EndOffsetMinutes { get; set; }
    public DateTime? StartUtc { get; set; }
    public DateTime? EndUtc { get; set; }
    public string AuthorizationReference { get; set; }="";
    public DateTime? AuthorizationLocal { get; set; }
    public int? AuthorizationOffsetMinutes { get; set; }
    public DateTime? AuthorizationUtc { get; set; }
    public bool FullScopeConfirmed { get; set; }
    public Guid? AuthorizationEvidenceVersionId { get; set; }
    public Guid? EffectivenessEvidenceVersionId { get; set; }
    public string Assessment { get; set; }="";
}
public sealed class ServiceDisruptionForm
{
    public string Reference { get; set; }="";
    public string CauseAndImpact { get; set; }="";
    public ServiceDisruptionClass Classification { get; set; }
    public DateTime? StartLocal { get; set; }
    public int? StartOffsetMinutes { get; set; }
    public DateTime? EndLocal { get; set; }
    public int? EndOffsetMinutes { get; set; }
    public DateTime? StartUtc { get; set; }
    public DateTime? EndUtc { get; set; }
    public Guid? ContingencyIncidentId { get; set; }
    public bool AlternativesReviewed { get; set; }
    public List<ServiceAlternativePeriod> Alternatives { get; set; }=new();
    public bool CalendarReviewed { get; set; }
    public string CalendarChangeAssessment { get; set; }="";
    public string ResponsibleAndFollowUp { get; set; }="";
    public Guid? EvidenceVersionId { get; set; }
}
public sealed class ServiceDisruptionRecord
{
    public Guid Id { get; set; }
    public Guid ServiceCalendarRecordId { get; set; }
    public string Reference { get; set; }="";
    public Guid RevisionToken { get; set; }
    [JsonIgnore]public List<ServiceDisruptionEntry> Entries { get; set; }=new();
}
public sealed class ServiceDisruptionEntry
{
    public Guid Id { get; set; }
    public Guid RecordId { get; set; }
    public int Sequence { get; set; }
    public Guid? PreviousEntryId { get; set; }
    public Guid? TargetEntryId { get; set; }
    public ServiceDisruptionKind Kind { get; set; }
    public string FormJson { get; set; }="{}";
    public string SourcesJson { get; set; }="{}";
    public string Reason { get; set; }="";
    public DateTime RecordedUtc { get; set; }
    public Guid RecordedByUserId { get; set; }
    public string RecordedByName { get; set; }="";
}

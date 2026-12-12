using System.Text.Json.Serialization;
namespace QMSFlowDoc.Domain.Entities;

public enum ServiceCalendarKind { CALENDAR_RECORDED, RETIRED }
public sealed class ServiceWeeklyWindow
{
    public DayOfWeek Day { get; set; }
    public int StartMinute { get; set; }
    public int EndMinute { get; set; }
    public bool EndsNextDay { get; set; }
}
public sealed class ServiceCalendarForm
{
    public string Code { get; set; }="";
    public string Name { get; set; }="";
    public string ScopeAndCriticality { get; set; }="";
    public string MasterReference { get; set; }="";
    public string ResponsibleAndFollowUp { get; set; }="";
    public DateTime? ValidFrom { get; set; }
    public DateTime? ValidTo { get; set; }
    public DateTime? ReviewDue { get; set; }
    public List<ServiceWeeklyWindow> Windows { get; set; }=new();
    public List<DateTime> ExcludedDates { get; set; }=new();
    public string ExceptionsRationale { get; set; }="";
    public Guid? EvidenceVersionId { get; set; }
}
public sealed class ServiceCalendarRecord
{
    public Guid Id { get; set; }
    public string Code { get; set; }="";
    public Guid RevisionToken { get; set; }
    [JsonIgnore]public List<ServiceCalendarEntry> Entries { get; set; }=new();
}
public sealed class ServiceCalendarEntry
{
    public Guid Id { get; set; }
    public Guid RecordId { get; set; }
    public int Sequence { get; set; }
    public Guid? PreviousEntryId { get; set; }
    public Guid? TargetEntryId { get; set; }
    public ServiceCalendarKind Kind { get; set; }
    public string FormJson { get; set; }="{}";
    public string EvidenceJson { get; set; }="{}";
    public string Reason { get; set; }="";
    public DateTime RecordedUtc { get; set; }
    public Guid RecordedByUserId { get; set; }
    public string RecordedByName { get; set; }="";
}

using System.Text.Json.Serialization;
namespace QMSFlowDoc.Domain.Entities;

public enum CriticalActivityKind { REQUIREMENT_RECORDED, RETIRED }
public sealed class CriticalActivityForm
{
    public string Code { get; set; }="";
    public string Name { get; set; }="";
    public string ScopeAndCriticality { get; set; }="";
    public Guid? AuthorizationId { get; set; }
    public int MinimumPeople { get; set; }=1;
    public bool DistinctBackupRequired { get; set; }=true;
    public Guid? PrimaryStaffId { get; set; }
    public Guid? BackupStaffId { get; set; }
    public DateTime? EffectiveFrom { get; set; }
    public DateTime? ReviewDue { get; set; }
    public Guid? EvidenceVersionId { get; set; }
    public string FollowUpAndOwner { get; set; }="";
}
public sealed class CriticalActivityRecord
{
    public Guid Id { get; set; }
    public string Code { get; set; }="";
    public Guid RevisionToken { get; set; }
    [JsonIgnore]public List<CriticalActivityEntry> Entries { get; set; }=new();
}
public sealed class CriticalActivityEntry
{
    public Guid Id { get; set; }
    public Guid RecordId { get; set; }
    public int Sequence { get; set; }
    public Guid? PreviousEntryId { get; set; }
    public Guid? TargetEntryId { get; set; }
    public CriticalActivityKind Kind { get; set; }
    public string FormJson { get; set; }="{}";
    public string SourceJson { get; set; }="{}";
    public string EvidenceJson { get; set; }="{}";
    public string Reason { get; set; }="";
    public DateTime RecordedUtc { get; set; }
    public Guid RecordedByUserId { get; set; }
    public string RecordedByName { get; set; }="";
}

using System.Text.Json.Serialization;
namespace QMSFlowDoc.Domain.Entities;

public enum ContingencyFollowupKind { BASIS_RECORDED, WITHDRAWN, ORIGINAL_CORRECTED }
public sealed class ContingencyFollowupForm
{
    public DateTime? OriginalReviewDue { get; set; }
    public DateTime? CurrentReviewDue { get; set; }
    public string DeadlineSourceAndAssessment { get; set; }="";
    public string MasterReferenceAndScope { get; set; }="";
    public string ReschedulingAssessment { get; set; }="";
    public RecoveryObjectiveApplicability RtoApplicability { get; set; }
    public decimal? RtoMinutes { get; set; }
    public string RtoDefinition { get; set; }="";
    public RecoveryObjectiveApplicability RpoApplicability { get; set; }
    public decimal? RpoMinutes { get; set; }
    public string RpoDefinition { get; set; }="";
    public string ResponsibleAndFollowUp { get; set; }="";
    public Guid? EvidenceVersionId { get; set; }
    public bool OriginalCorrectionConfirmed { get; set; }
    public string OriginalCorrectionAssessment { get; set; }="";
    public string OriginalCorrectionImpact { get; set; }="";
}
public sealed class ContingencyFollowupRecord
{
    public Guid Id { get; set; }
    public Guid IncidentId { get; set; }
    public DateTime OriginalReviewDue { get; set; }
    public Guid RevisionToken { get; set; }
    [JsonIgnore]public List<ContingencyFollowupEntry> Entries { get; set; }=new();
}
public sealed class ContingencyFollowupEntry
{
    public Guid Id { get; set; }
    public Guid RecordId { get; set; }
    public int Sequence { get; set; }
    public Guid? PreviousEntryId { get; set; }
    public Guid? TargetEntryId { get; set; }
    public ContingencyFollowupKind Kind { get; set; }
    public string FormJson { get; set; }="{}";
    public string SourceJson { get; set; }="{}";
    public string Reason { get; set; }="";
    public DateTime RecordedUtc { get; set; }
    public Guid RecordedByUserId { get; set; }
    public string RecordedByName { get; set; }="";
}

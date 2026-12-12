using System.Text.Json.Serialization;
namespace QMSFlowDoc.Domain.Entities;

public enum ContinuityReconciliationKind { DECLARATION_RECORDED, REVIEW_RECORDED, REVIEW_WITHDRAWN }
public enum ContinuityReconciliationDecision { FOLLOW_UP_REQUIRED, REVIEWED_WITH_LIMITATIONS }
public sealed class ContinuityCaseAssessment
{
    public string Key { get; set; }="";
    public bool SourceCompared { get; set; }
    public string AssessmentAndActions { get; set; }="";
}
public sealed class ContinuityReconciliationForm
{
    public bool UniverseContrasted { get; set; }
    public string MasterSourcesAndScope { get; set; }="";
    public string OmissionsDuplicatesAndCancellations { get; set; }="";
    public string PriorOpenAndDeadlineAssessment { get; set; }="";
    public string ResponsibleActionsAndCustody { get; set; }="";
    public string SourceChangeAssessment { get; set; }="";
    public Guid? EvidenceVersionId { get; set; }
    public List<ContinuityCaseAssessment> Cases { get; set; }=new();
}
public sealed class ContinuityReconciliationReview
{
    public ContinuityReconciliationDecision Decision { get; set; }
    public DrillInstant DeclaredReviewAt { get; set; }=new();
    public bool SourcesAndLimitationsReviewed { get; set; }
    public string Assessment { get; set; }="";
    public string ActionsAndCustody { get; set; }="";
    public Guid? EvidenceVersionId { get; set; }
}
public sealed class ContinuityReconciliation
{
    public Guid Id { get; set; }
    public DateTime From { get; set; }
    public DateTime To { get; set; }
    public Guid RevisionToken { get; set; }
    [JsonIgnore]public List<ContinuityReconciliationEntry> Entries { get; set; }=new();
}
public sealed class ContinuityReconciliationEntry
{
    public Guid Id { get; set; }
    public Guid RecordId { get; set; }
    public int Sequence { get; set; }
    public Guid? PreviousEntryId { get; set; }
    public Guid? TargetEntryId { get; set; }
    public ContinuityReconciliationKind Kind { get; set; }
    public string FormJson { get; set; }="{}";
    public string SourceJson { get; set; }="{}";
    public string EvidenceJson { get; set; }="{}";
    public string Reason { get; set; }="";
    public DateTime RecordedUtc { get; set; }
    public Guid RecordedByUserId { get; set; }
    public string RecordedByName { get; set; }="";
}

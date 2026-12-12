namespace QMSFlowDoc.Domain.Entities;

public enum DocumentPublicationStatus { PREPARING, APPROVED_PENDING, PUBLISHED, CANCELLED }
public sealed class DocumentPublication
{
    public Guid Id { get; set; }
    public Guid RevisionToken { get; set; } = Guid.NewGuid();
    public string RecordNumber { get; set; } = "";
    public Guid DocumentId { get; set; }
    public Guid? BaseVersionId { get; set; }
    public Guid CandidateVersionId { get; set; }
    public string? OpenSlot { get; set; } = "OPEN";
    public DocumentPublicationStatus Status { get; set; }
    public string BaseFingerprint { get; set; } = "";
    public string BaseSnapshot { get; set; } = "";
    public string CandidateSnapshot { get; set; } = "";
    public string CandidateFingerprint { get; set; } = "";
    public string Instructions { get; set; } = "";
    public string RequiredReadersJson { get; set; } = "[]";
    public DateTime? PlannedEffectiveOn { get; set; }
    public DateTime? NextReviewOn { get; set; }
    public Guid CreatedByUserId { get; set; }
    public string CreatedByName { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Guid? ApprovedByUserId { get; set; }
    public string? ApprovedByName { get; set; }
    public DateTime? ApprovedAt { get; set; }
    public Guid? PublishedByUserId { get; set; }
    public string? PublishedByName { get; set; }
    public DateTime? PublishedAt { get; set; }
    public string? PublicationEvidence { get; set; }
    public string? UrgencyPlanJson { get; set; }
    public DateTime? RegularizedAt { get; set; }
    public Guid? RegularizedByUserId { get; set; }
    public string? RegularizedByName { get; set; }
    public string? RegularizationJson { get; set; }
    public List<DocumentPublicationAction> Actions { get; set; } = new();
}
public sealed class DocumentPublicationAction
{
    public Guid Id { get; set; }
    public Guid PublicationId { get; set; }
    public DocumentPublication? Publication { get; set; }
    public Guid UserId { get; set; }
    public string UserName { get; set; } = "";
    public DateTime At { get; set; } = DateTime.UtcNow;
    public string Action { get; set; } = "";
    public string Notes { get; set; } = "";
}
public sealed record PublicationReader(Guid StaffProfileId, Guid UserId, string Name);

public sealed class DocumentUrgencyPlan
{
    public string ReasonAndRisk { get; set; } = "";
    public string Scope { get; set; } = "";
    public string SafetyAndCompetence { get; set; } = "";
    public string EssentialCommunicationEvidence { get; set; } = "";
    public string PendingFormalities { get; set; } = "";
    public Guid ResponsibleStaffId { get; set; }
    public Guid ResponsibleUserId { get; set; }
    public string ResponsibleName { get; set; } = "";
    public DateTime ValidUntil { get; set; } = DateTime.Today.AddDays(7);
    public DateTime RegularizeBy { get; set; } = DateTime.Today.AddDays(7);
    public bool EssentialSafetyConfirmed { get; set; }
}
public sealed class DocumentUrgencyClosure
{
    public string TrainingAndCommunication { get; set; } = "";
    public string IndexCopiesAndEffectiveness { get; set; } = "";
    public string Conclusion { get; set; } = "";
    public RestrictedEvidenceReference Evidence { get; set; } = new();
    public bool EndedByWithdrawalOrReplacement { get; set; }
}

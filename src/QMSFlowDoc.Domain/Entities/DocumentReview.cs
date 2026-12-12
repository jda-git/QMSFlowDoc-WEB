namespace QMSFlowDoc.Domain.Entities;

public enum DocumentReviewKind { VERSION_APPROVAL, PERIODIC_NO_CHANGE }
public enum DocumentChangeKind { INITIAL, MAJOR, MINOR }
public enum DocumentReviewStatus { DRAFT, TECHNICALLY_REVIEWED, READY_FOR_APPROVAL, COMPLETED, REJECTED, ANNULLED }
public enum DocumentReviewCheck { IDENTITY, SCOPE_NO_DUPLICATION, RESPONSIBILITIES, PRACTICAL_APPLICABILITY, RECORDS_AND_REPOSITORIES, CROSS_REFERENCES, TRAINING_ASSESSMENT, TECHNICAL_IMPACT, EFFECT_AND_WITHDRAWAL }
public enum DocumentReviewOutcome { NOT_CHECKED, PASS, FAIL, NOT_APPLICABLE }
public sealed class DocumentReviewCheckResult
{
    public DocumentReviewCheck Kind { get; set; }
    public DocumentReviewOutcome Outcome { get; set; }
    public string Notes { get; set; } = "";
}
public sealed class DocumentReviewForm
{
    public DocumentChangeKind ChangeKind { get; set; }
    public DateTime ActivityOn { get; set; } = DateTime.Today;
    public DateTime NextReviewOn { get; set; } = DateTime.Today.AddYears(1);
    public string Reason { get; set; } = "";
    public string PracticeAndScope { get; set; } = "";
    public string Responsibilities { get; set; } = "";
    public string RecordsAndRepositories { get; set; } = "";
    public string ReferencesAndSources { get; set; } = "";
    public string ImpactAssessment { get; set; } = "";
    public bool TrainingRequired { get; set; }
    public bool NominalReadingPlanned { get; set; }
    public string TrainingAssessmentAndAudience { get; set; } = "";
    public RestrictedEvidenceReference TrainingEvidence { get; set; } = new();
    public bool SpecialistReviewRequired { get; set; }
    public RestrictedEvidenceReference SpecialistEvidence { get; set; } = new();
    public string PublicationAndWithdrawalReadiness { get; set; } = "";
    public string Conclusion { get; set; } = "";
    public List<DocumentReviewCheckResult> Checks { get; set; } = Enum.GetValues<DocumentReviewCheck>().Select(k => new DocumentReviewCheckResult { Kind = k }).ToList();
}
public sealed class DocumentReviewRecord
{
    public Guid Id { get; set; }
    public Guid RevisionToken { get; set; } = Guid.NewGuid();
    public string RecordNumber { get; set; } = "";
    public Guid DocumentId { get; set; }
    public Document? Document { get; set; }
    public Guid DocumentVersionId { get; set; }
    public DocumentVersion? DocumentVersion { get; set; }
    public DocumentReviewKind Kind { get; set; }
    public DocumentReviewStatus Status { get; set; } = DocumentReviewStatus.DRAFT;
    public string? OpenSlot { get; set; } = "OPEN";
    public string FormJson { get; set; } = "{}";
    public string SourceFingerprint { get; set; } = "";
    public string SourceSnapshot { get; set; } = "";
    public DateTime? PreviousReviewDue { get; set; }
    public Guid CreatedByUserId { get; set; }
    public string CreatedByName { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Guid? TechnicalReviewerUserId { get; set; }
    public string? TechnicalReviewerName { get; set; }
    public DateTime? TechnicalReviewedAt { get; set; }
    public Guid? QualityReviewerUserId { get; set; }
    public string? QualityReviewerName { get; set; }
    public DateTime? QualityReviewedAt { get; set; }
    public Guid? CompletedByUserId { get; set; }
    public string? CompletedByName { get; set; }
    public DateTime? CompletedAt { get; set; }
    public string? CompletionNotes { get; set; }
    public List<DocumentReviewAction> Actions { get; set; } = new();
}
public sealed class DocumentReviewAction
{
    public Guid Id { get; set; }
    public Guid RecordId { get; set; }
    public DocumentReviewRecord? Record { get; set; }
    public string Action { get; set; } = "";
    public Guid UserId { get; set; }
    public string UserName { get; set; } = "";
    public DateTime At { get; set; } = DateTime.UtcNow;
    public string Notes { get; set; } = "";
    public string FormSnapshot { get; set; } = "{}";
}

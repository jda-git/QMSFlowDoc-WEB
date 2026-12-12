namespace QMSFlowDoc.Domain.Entities;

public enum ImpartialityCaseStatus { DRAFT, SUBMITTED, ASSESSED, REVIEW_CLOSED, ANNULLED }
public enum DeclarationReason { ENTRY, ANNUAL, CHANGE }
public enum ImpartialityRiskLevel { NONE, LOW, MODERATE, HIGH }
public enum ImpartialityMeasure { DECLARATION_ONLY, SUPERVISION, ABSTENTION, WITHDRAWAL, ESCALATION }

// Solo metadatos de una evidencia custodiada externamente con acceso restringido.
// QMS no publica ni descarga su archivo; la comprobación corresponde al custodio.
public sealed class RestrictedEvidenceReference
{
    public string Code { get; set; } = "";
    public string Version { get; set; } = "";
    public string RepositoryReference { get; set; } = "";
    public string Sha256 { get; set; } = "";
    public string ApprovedBy { get; set; } = "";
    public DateTime? ApprovedOn { get; set; }
}

public sealed class ImpartialityStatement
{
    public Guid? DeclarantStaffId { get; set; }
    public DeclarationReason Reason { get; set; } = DeclarationReason.ANNUAL;
    public DateTime DeclarationDate { get; set; } = DateTime.Today;
    public DateTime NextDeclarationDate { get; set; } = DateTime.Today.AddYears(1);
    public string Scope { get; set; } = "";
    public bool HasConflict { get; set; }
    public string Description { get; set; } = "";
    public bool AffectsLeadership { get; set; }
    public List<Guid> InvolvedStaffIds { get; set; } = new();
    public Guid? SignedEvidenceVersionId { get; set; }
    public RestrictedEvidenceReference ExternalSignedEvidence { get; set; } = new();
    public bool TruthfulnessAcknowledged { get; set; }
}

public sealed class ImpartialityCase
{
    public Guid Id { get; set; }
    public string CaseNumber { get; set; } = "";
    public string TemplateVersion { get; set; } = "1.0";
    public Guid RevisionToken { get; set; } = Guid.NewGuid();
    public ImpartialityCaseStatus Status { get; set; }
    public string StatementJson { get; set; } = "{}";
    public Guid DeclarantUserId { get; set; }
    public string DeclarantName { get; set; } = "";
    public string? DeclarantPosition { get; set; }
    public string? DeclarantDepartment { get; set; }
    public string InvolvedUsersJson { get; set; } = "[]";
    public string? InvolvedPeopleSnapshot { get; set; }
    public string? SignedEvidenceSnapshot { get; set; }
    public bool RequiresInstitutionalReview { get; set; }
    public string ChangeReason { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Guid CreatedByUserId { get; set; }
    public string CreatedByName { get; set; } = "";
    public DateTime? SubmittedAt { get; set; }
    public string? SubmittedByName { get; set; }
    public bool SubmittedByDeclarant { get; set; }
    public DateTime? AnnulledAt { get; set; }
    public string? AnnulledByName { get; set; }
    public string? AnnulmentReason { get; set; }
    public List<ImpartialityCaseReview> Reviews { get; set; } = new();
}

public sealed class ImpartialityAssessment
{
    public ImpartialityRiskLevel InitialRisk { get; set; }
    public ImpartialityRiskLevel PlannedResidualRisk { get; set; }
    public string ImpactRationale { get; set; } = "";
    public ImpartialityMeasure Measure { get; set; }
    public string Measures { get; set; } = "";
    public Guid? OwnerStaffId { get; set; }
    public DateTime? ActionDueDate { get; set; }
    public DateTime NextReviewDate { get; set; } = DateTime.Today.AddYears(1);
    public string IndependenceStatement { get; set; } = "";
    public bool WithdrawalConfirmed { get; set; }
    public string InstitutionalAuthority { get; set; } = "";
    public Guid? InstitutionalEvidenceVersionId { get; set; }
    public RestrictedEvidenceReference ExternalInstitutionalEvidence { get; set; } = new();
    public List<RestrictedEvidenceReference> ExternalEvidence { get; set; } = new();
    public List<Guid> EvidenceVersionIds { get; set; } = new();
}

public sealed class ImpartialityCaseReview
{
    public Guid Id { get; set; }
    public Guid CaseId { get; set; }
    public ImpartialityCase? Case { get; set; }
    public int Number { get; set; }
    public Guid RevisionToken { get; set; } = Guid.NewGuid();
    public string AssessmentJson { get; set; } = "{}";
    public string OwnerName { get; set; } = "";
    public string? EvidenceSnapshot { get; set; }
    public DateTime AssessedAt { get; set; } = DateTime.UtcNow;
    public Guid AssessedByUserId { get; set; }
    public string AssessedByName { get; set; } = "";
    public string? AssessedByRoles { get; set; }
    public DateTime? ClosedAt { get; set; }
    public string? ClosedByName { get; set; }
    public ImpartialityRiskLevel? ActualResidualRisk { get; set; }
    public string? EffectivenessVerification { get; set; }
    public string? ClosureEvidenceSnapshot { get; set; }
    public bool MeasuresContinue { get; set; }
    public DateTime? MeasureReviewDate { get; set; }
    public DateTime? MeasuresEndedAt { get; set; }
    public string? MeasuresEndedByName { get; set; }
    public string? MeasuresEndReason { get; set; }
}

public sealed class ImpartialityClosure
{
    public ImpartialityRiskLevel ActualResidualRisk { get; set; }
    public string Effectiveness { get; set; } = "";
    public bool MeasuresContinue { get; set; }
    public DateTime? MeasureReviewDate { get; set; }
    public List<Guid> EvidenceVersionIds { get; set; } = new();
    public List<RestrictedEvidenceReference> ExternalEvidence { get; set; } = new();
}

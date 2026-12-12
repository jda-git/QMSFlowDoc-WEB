namespace QMSFlowDoc.Domain.Entities;

public enum SupplierCriterionResult { PENDING, CONFORMING, NONCONFORMING, NOT_APPLICABLE }
public enum SupplierQualificationStatus { DRAFT, DECIDED, CANCELLED }
public enum SupplierQualificationDecision { PENDING, APPROVED, CONDITIONAL, SUSPENDED, NOT_APPROVED, WITHDRAWN }
public enum SupplierQualificationKind { INITIAL, RETROSPECTIVE, PERIODIC, EXTRAORDINARY }
public enum SupplierServiceFamily { REAGENTS, EQUIPMENT, MAINTENANCE_CALIBRATION, SOFTWARE_DATA, EQA, REFERENCE_LAB_CONSULTANT, TRANSPORT, OTHER }

public sealed class SupplierCriterion
{
    public string Key { get; set; } = "";
    public SupplierCriterionResult Result { get; set; }
    public string Requirement { get; set; } = "";
    public string EvidenceAndConclusion { get; set; } = "";
}

// Persisted inside the evaluation snapshot, not as a pointer to the latest edition.
public sealed class SupplierDocumentEvidence
{
    public Guid VersionId { get; set; }
    public string LocationInPdf { get; set; } = "";
    public string Code { get; set; } = "";
    public string Title { get; set; } = "";
    public string Version { get; set; } = "";
    public string Sha256 { get; set; } = "";
}

public sealed class SupplierQualificationData
{
    public string SupplierSnapshot { get; set; } = "";
    public string ScopeDescription { get; set; } = "";
    public string AffectedArea { get; set; } = "";
    public SupplierServiceFamily Family { get; set; }
    public SupplierQualificationKind Kind { get; set; }
    public string Criticality { get; set; } = "";
    public string CriticalityReason { get; set; } = "";
    public DateTime EvaluationOn { get; set; } = DateTime.Today;
    public string PeriodAndHistoricalEvidence { get; set; } = "";
    public List<SupplierCriterion> Criteria { get; set; } = new();
    public string SpecificTechnicalRequirements { get; set; } = "";
    public string RequirementsCommunication { get; set; } = "";
    public string ContractResponsibilitiesAndConfidentiality { get; set; } = "";
    public string ChangesRemoteAccessAndRecovery { get; set; } = "";
    public string AlternativesDependencyAndContingency { get; set; } = "";
    public string IncidentsRisksAndActionReferences { get; set; } = "";
    public string ImpartialityAndIndependentReview { get; set; } = "";
    public string ReferralActivityMatrixAndCompetence { get; set; } = "";
    public bool ReferralInAccreditedScope { get; set; }
    public DateTime? AccreditationCheckedOn { get; set; }
    public string AccreditationOfficialSourceAndExactScope { get; set; } = "";
    public string ReferralAgreementTatCriticalResultsReports { get; set; } = "";
    public string NonAccreditedCompetenceAndReportDisclosure { get; set; } = "";
    public RestrictedEvidenceReference Dossier { get; set; } = new();
    public RestrictedEvidenceReference TechnicalReview { get; set; } = new();
    public RestrictedEvidenceReference QualityReview { get; set; } = new();
    public SupplierDocumentEvidence? DossierPdf { get; set; }
    public SupplierDocumentEvidence? TechnicalReviewPdf { get; set; }
    public SupplierDocumentEvidence? QualityReviewPdf { get; set; }
    public SupplierQualificationDecision Decision { get; set; }
    public string Conclusion { get; set; } = "";
    public string RestrictionsActionsAndCommunication { get; set; } = "";
    public Guid ActionOwnerStaffId { get; set; }
    public Guid ActionOwnerUserId { get; set; }
    public string ActionOwnerName { get; set; } = "";
    public DateTime? ActionDueOn { get; set; }
    public DateTime NextReviewOn { get; set; } = DateTime.Today.AddYears(1);
    public bool RiskControlledAndLocalAcceptanceComplete { get; set; }
    public bool InstitutionalReviewsAndImpartialityChecked { get; set; }
}

public sealed class SupplierQualificationScope
{
    public Guid Id { get; set; }
    public Guid SupplierId { get; set; }
    public string Code { get; set; } = "";
    public Guid RevisionToken { get; set; } = Guid.NewGuid();
    public Guid? CurrentAssessmentId { get; set; }
    public bool Suspended { get; set; }
    public string SuspensionReason { get; set; } = "";
    public DateTime? SuspendedAt { get; set; }
    public string? SuspendedByName { get; set; }
    public List<SupplierQualification> Assessments { get; set; } = new();
    public List<SupplierQualificationAction> Actions { get; set; } = new();
}

public sealed class SupplierQualification
{
    public Guid Id { get; set; }
    public Guid ScopeId { get; set; }
    public SupplierQualificationScope? Scope { get; set; }
    public int Version { get; set; }
    public string? Slot { get; set; } = "DRAFT";
    public SupplierQualificationStatus Status { get; set; }
    public Guid RevisionToken { get; set; } = Guid.NewGuid();
    public string DataJson { get; set; } = "{}";
    public string DefinitionHash { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public string CreatedByName { get; set; } = "";
    public DateTime? ConfirmedAt { get; set; }
    public Guid? ConfirmedByUserId { get; set; }
    public string? ConfirmedByName { get; set; }
}

public sealed class SupplierQualificationAction
{
    public Guid Id { get; set; }
    public Guid ScopeId { get; set; }
    public SupplierQualificationScope? Scope { get; set; }
    public Guid? AssessmentId { get; set; }
    public string Kind { get; set; } = "";
    public string Notes { get; set; } = "";
    public string? Snapshot { get; set; }
    public Guid UserId { get; set; }
    public string UserName { get; set; } = "";
    public DateTime At { get; set; } = DateTime.UtcNow;
}

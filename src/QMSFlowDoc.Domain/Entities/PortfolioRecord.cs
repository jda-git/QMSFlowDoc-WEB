namespace QMSFlowDoc.Domain.Entities;

public enum PortfolioRecordKind { ANNUAL_REVIEW, CHANGE_CONTROL }
public enum PortfolioRecordStatus { DRAFT, APPROVED, CLOSED, ANNULLED, SUPERSEDED }
public enum PortfolioDecision { APPROVED, REJECTED, PENDING, PILOT, EXCEPTIONAL }
public enum PortfolioChangeKind { ADDITION, MODIFICATION, SUSPENSION, REFERRAL, WITHDRAWAL, ACCREDITATION }
public enum PortfolioAction { MAINTAIN, MODIFY, ADD, ACCREDITATION_PLAN, SUSPEND, REFER, RETIRE }
public enum ServiceAvailability { ACT, EXC, DES, EXT, SUS, RET, PC }
public enum ServiceEvaluation { APPROVED, IN_PROGRESS, PENDING_CHECK }
public enum ServiceAccreditation { NAC, ACR }
public enum PortfolioValidationNeed { NONE, PARTIAL, FULL }
public enum PortfolioCommunication { NOT_APPLICABLE, REQUIRED, COMPLETED }

// Instantáneas de evaluación: ANX-CIT-008 sigue siendo la fuente maestra del estado oficial.
public sealed class PortfolioServiceState
{
    public ServiceAvailability Availability { get; set; } = ServiceAvailability.PC;
    public ServiceEvaluation Evaluation { get; set; } = ServiceEvaluation.PENDING_CHECK;
    public ServiceAccreditation Accreditation { get; set; } = ServiceAccreditation.NAC;
    public string DossierReference { get; set; } = "";
    public string AccreditationPlan { get; set; } = "";
    public Guid? AccreditationEvidenceVersionId { get; set; }
    public string? AccreditationEvidenceSnapshot { get; set; }
}

public sealed class PortfolioReviewItem
{
    public Guid? MethodId { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string DiagnosticArea { get; set; } = "";
    public string Matrix { get; set; } = "";
    public string IntendedUse { get; set; } = "";
    public PortfolioServiceState Before { get; set; } = new();
    public PortfolioServiceState After { get; set; } = new();
    public PortfolioAction Action { get; set; }
    public string Rationale { get; set; } = "";
    public string Actions { get; set; } = "";
    public Guid? OwnerStaffId { get; set; }
    public string? OwnerName { get; set; }
    public DateTime? DueDate { get; set; }
    public string? MethodSnapshot { get; set; }
}

public sealed class PortfolioPayload
{
    public DateTime ReviewDate { get; set; } = DateTime.Today;
    public DateTime PeriodFrom { get; set; } = new(DateTime.Today.Year, 1, 1);
    public DateTime PeriodTo { get; set; } = DateTime.Today;
    public DateTime NextReviewDate { get; set; } = DateTime.Today.AddYears(1);
    public Guid? TechnicalLeadStaffId { get; set; }
    public Guid? QualityLeadStaffId { get; set; }
    public Guid? ClinicalLeadStaffId { get; set; }
    public string? ParticipantsSnapshot { get; set; }
    public string OtherParticipants { get; set; } = "";
    public string ActivityAndTat { get; set; } = "";
    public string QualityAndIncidents { get; set; } = "";
    public string ValidationAndPanels { get; set; } = "";
    public string ResourcesAndFeedback { get; set; } = "";
    public string RisksAndActions { get; set; } = "";
    public string ScopeReconciliation { get; set; } = "";
    public PortfolioChangeKind ChangeKind { get; set; } = PortfolioChangeKind.MODIFICATION;
    public string Reason { get; set; } = "";
    public string ChangeDescription { get; set; } = "";
    public string ImpactAssessment { get; set; } = "";
    public PortfolioValidationNeed ValidationNeed { get; set; }
    public string ValidationPlan { get; set; } = "";
    public string DocumentsAffected { get; set; } = "";
    public PortfolioCommunication Communication { get; set; } = PortfolioCommunication.REQUIRED;
    public string CommunicationPlan { get; set; } = "";
    public string ReleaseConditions { get; set; } = "";
    public PortfolioDecision Decision { get; set; } = PortfolioDecision.PENDING;
    public Guid? MasterDocumentVersionId { get; set; }
    public List<Guid> EvidenceVersionIds { get; set; } = new();
    public string? DocumentsSnapshot { get; set; }
    public List<PortfolioReviewItem> Items { get; set; } = new();
}

public sealed class PortfolioRecord
{
    public Guid Id { get; set; }
    public string RecordNumber { get; set; } = "";
    public int EvaluationVersion { get; set; } = 1;
    public PortfolioRecordKind Kind { get; set; }
    public string Title { get; set; } = "";
    public string TemplateVersion { get; set; } = "1.0";
    public PortfolioRecordStatus Status { get; set; } = PortfolioRecordStatus.DRAFT;
    public Guid RevisionToken { get; set; } = Guid.NewGuid();
    public string PayloadJson { get; set; } = "{}";
    public Guid? PreviousRecordId { get; set; }
    public PortfolioRecord? PreviousRecord { get; set; }
    public string ChangeReason { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public string CreatedByName { get; set; } = "";
    public DateTime? UpdatedAt { get; set; }
    public DateTime? ApprovedAt { get; set; }
    public Guid? ApprovedByUserId { get; set; }
    public string? ApprovedByName { get; set; }
    public string? ApprovalNotes { get; set; }
    public DateTime? ClosedAt { get; set; }
    public string? ClosedByName { get; set; }
    public string? ClosureVerification { get; set; }
    public string? ReconciliationEvidence { get; set; }
    public string? CommunicationEvidence { get; set; }
    public string? ReleaseVerification { get; set; }
    public string? ClosureDocumentsSnapshot { get; set; }
    public DateTime? AnnulledAt { get; set; }
    public string? AnnulledByName { get; set; }
    public string? AnnulmentReason { get; set; }
}

public sealed class PortfolioClosureInput
{
    public string Verification { get; set; } = "";
    public string Reconciliation { get; set; } = "";
    public string CommunicationEvidence { get; set; } = "";
    public string ReleaseVerification { get; set; } = "";
    public List<Guid> EvidenceVersionIds { get; set; } = new();
}

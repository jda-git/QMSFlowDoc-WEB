namespace QMSFlowDoc.Domain.Entities;

public enum SecondaryUsePurpose { QUALITY, VALIDATION, INTERNAL_TEACHING, PUBLICATION, RESEARCH, AI_DEVELOPMENT }
public enum SecondaryUseMaterial { DATA, FCS, IMAGES_REPORTS, SAMPLES, MIXED }
public enum SecondaryUseProtection { ANONYMISED, PSEUDONYMISED, IDENTIFIABLE }
public enum SecondaryUseStatus { DRAFT, AUTHORISED, SUPERSEDED, SUSPENDED, CLOSED, REJECTED, ANNULLED }
public enum SecondaryApprovalKind { TECHNICAL, QUALITY, PROCESS_OWNER, TEACHING_FACULTY, INSTITUTION, ETHICS_COMMITTEE, DATA_PROTECTION, DATA_SHARING }
public enum SecondaryApprovalOutcome { PENDING, OBTAINED, NOT_REQUIRED }
public enum SecondaryBatchStatus { DRAFT, AWAITING_REVIEW, RELEASED, BLOCKED }
public enum SecondaryCheckOutcome { NOT_CHECKED, PASS, FAIL, NOT_APPLICABLE }
public enum SecondaryCheckKind { DIRECT_IDENTIFIERS, FILENAMES, FINAL_METADATA, INDIRECT_IDENTIFIERS, RESTRICTED_REPOSITORY, AUTHORISATIONS, DATES_MINIMISED, ANALYTICAL_INTEGRITY, VERIFIED_FCS_CONFIGURATION, ORIGINALS_PRESERVED, KEY_SEPARATION }
public enum SecondaryResidualRisk { LOW, MEDIUM, HIGH }
public enum SecondaryEventKind { USE, DELIVERY, INCIDENT, DISPOSITION }
public enum SecondaryDisposition { ARCHIVE, RETURN, DESTRUCTION }

public sealed class SecondaryUseApproval
{
    public SecondaryApprovalKind Kind { get; set; }
    public SecondaryApprovalOutcome Outcome { get; set; }
    public string Rationale { get; set; } = "";
    public RestrictedEvidenceReference Evidence { get; set; } = new();
}

public sealed class SecondaryUsePlan
{
    public Guid? RequesterStaffId { get; set; }
    public List<Guid> ParticipantStaffIds { get; set; } = new();
    public SecondaryUsePurpose Purpose { get; set; }
    public SecondaryUseMaterial Material { get; set; }
    public SecondaryUseProtection Protection { get; set; } = SecondaryUseProtection.PSEUDONYMISED;
    public DateTime RequestedOn { get; set; } = DateTime.Today;
    public DateTime StartsOn { get; set; } = DateTime.Today;
    public DateTime EndsOn { get; set; } = DateTime.Today.AddMonths(6);
    public DateTime ReviewDueOn { get; set; } = DateTime.Today.AddMonths(6);
    public string PurposeAndScope { get; set; } = "";
    public string MaterialsDescription { get; set; } = "";
    public RestrictedEvidenceReference SourceInventory { get; set; } = new();
    public RestrictedEvidenceReference EquivalentDossier { get; set; } = new();
    public string OriginalRepository { get; set; } = "";
    public List<string> Recipients { get; set; } = new();
    public List<string> Destinations { get; set; } = new();
    public bool ExternalRecipients { get; set; }
    public bool ClassificationWasUncertain { get; set; }
    public bool ResearchOrProductTriggers { get; set; }
    public string ActivityClassification { get; set; } = "";
    public string LegalBasisAndConsent { get; set; } = "";
    public string MinimisationProcedure { get; set; } = "";
    public string ReidentificationAssessment { get; set; } = "";
    public bool HasLinkageKey { get; set; }
    public string SeparateKeyCustodyAssurance { get; set; } = "";
    public bool ClinicalPriorityProtected { get; set; }
    public string ClinicalPriorityAndResources { get; set; } = "";
    public bool IncludesFcs { get; set; }
    public string FcsSoftwareVersion { get; set; } = "";
    public string FcsConfiguration { get; set; } = "";
    public string FcsExportInstructions { get; set; } = "";
    public string FinalInspectionMethod { get; set; } = "";
    public RestrictedEvidenceReference FcsLocalVerification { get; set; } = new();
    public SecondaryResidualRisk MaximumResidualRisk { get; set; } = SecondaryResidualRisk.LOW;
    public string RiskAcceptanceCriteria { get; set; } = "";
    public DateTime RetentionUntil { get; set; } = DateTime.Today.AddYears(1);
    public bool RetentionHold { get; set; }
    public string RetentionRule { get; set; } = "";
    public string FinalDispositionPlan { get; set; } = "";
    public List<SecondaryUseApproval> Approvals { get; set; } = Enum.GetValues<SecondaryApprovalKind>().Select(k => new SecondaryUseApproval { Kind = k }).ToList();
}

public sealed class SecondaryUseCase
{
    public Guid Id { get; set; }
    public string CaseNumber { get; set; } = "";
    public int Version { get; set; } = 1;
    public Guid? PreviousCaseId { get; set; }
    public SecondaryUseCase? PreviousCase { get; set; }
    public string Title { get; set; } = "";
    public string TemplateVersion { get; set; } = "1.0";
    public Guid RevisionToken { get; set; } = Guid.NewGuid();
    public SecondaryUseStatus Status { get; set; }
    public string PlanJson { get; set; } = "{}";
    public Guid RequesterUserId { get; set; }
    public string RequesterName { get; set; } = "";
    public string ParticipantUsersJson { get; set; } = "[]";
    public string? ParticipantsSnapshot { get; set; }
    public string? AuthorisationEvidenceSnapshot { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public string CreatedByName { get; set; } = "";
    public string ChangeReason { get; set; } = "";
    public DateTime? AuthorisedAt { get; set; }
    public string? AuthorisedByName { get; set; }
    public string? AuthorisationNotes { get; set; }
    public DateTime? EndedAt { get; set; }
    public string? EndedByName { get; set; }
    public string? EndReason { get; set; }
    public List<SecondaryUseBatch> Batches { get; set; } = new();
    public List<SecondaryUseEvent> Events { get; set; } = new();
}

public sealed class SecondaryUseCheck
{
    public SecondaryCheckKind Kind { get; set; }
    public SecondaryCheckOutcome Outcome { get; set; }
    public string Notes { get; set; } = "";
}
public sealed class SecondaryUseBatchData
{
    public string Code { get; set; } = "";
    public string PreviousAttemptCode { get; set; } = "";
    public DateTime PreparedOn { get; set; } = DateTime.Today;
    public int ElementCount { get; set; }
    public RestrictedEvidenceReference FinalInventory { get; set; } = new();
    public string Destination { get; set; } = "";
    public string FcsSoftwareVersion { get; set; } = "";
    public string FcsConfiguration { get; set; } = "";
    public string InspectionAndAnalyticalComparison { get; set; } = "";
    public SecondaryResidualRisk ResidualRisk { get; set; }
    public string ResidualRiskRationale { get; set; } = "";
    public List<SecondaryUseCheck> Checks { get; set; } = Enum.GetValues<SecondaryCheckKind>().Select(k => new SecondaryUseCheck { Kind = k }).ToList();
}
public sealed class SecondaryUseBatch
{
    public Guid Id { get; set; }
    public Guid CaseId { get; set; }
    public SecondaryUseCase? Case { get; set; }
    public Guid RevisionToken { get; set; } = Guid.NewGuid();
    public string Code { get; set; } = "";
    public SecondaryBatchStatus Status { get; set; }
    public string DataJson { get; set; } = "{}";
    public Guid PreparedByUserId { get; set; }
    public string PreparedByName { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? CheckedAt { get; set; }
    public Guid? CheckedByUserId { get; set; }
    public string? CheckedByName { get; set; }
    public DateTime? ReleasedAt { get; set; }
    public string? ReleasedByName { get; set; }
    public string? ReleaseDecision { get; set; }
    public DateTime? BlockedAt { get; set; }
    public string? BlockedByName { get; set; }
    public string? BlockReason { get; set; }
}

public sealed class SecondaryUseEventData
{
    public Guid BatchId { get; set; }
    public SecondaryEventKind Kind { get; set; }
    public DateTime OnDate { get; set; } = DateTime.Today;
    public List<string> Recipients { get; set; } = new();
    public string Destination { get; set; } = "";
    public bool ExternalDelivery { get; set; }
    public bool WithinAuthorisedScope { get; set; }
    public SecondaryDisposition Disposition { get; set; }
    public string Notes { get; set; } = "";
    public string IncidentReference { get; set; } = "";
    public RestrictedEvidenceReference Evidence { get; set; } = new();
}
public sealed class SecondaryUseEvent
{
    public Guid Id { get; set; }
    public Guid RevisionToken { get; set; } = Guid.NewGuid();
    public Guid CaseId { get; set; }
    public SecondaryUseCase? Case { get; set; }
    public Guid BatchId { get; set; }
    public SecondaryUseBatch? Batch { get; set; }
    public string DataJson { get; set; } = "{}";
    public DateTime RecordedAt { get; set; } = DateTime.UtcNow;
    public Guid RecordedByUserId { get; set; }
    public string RecordedByName { get; set; } = "";
    public DateTime? VoidedAt { get; set; }
    public string? VoidedByName { get; set; }
    public string? VoidReason { get; set; }
}

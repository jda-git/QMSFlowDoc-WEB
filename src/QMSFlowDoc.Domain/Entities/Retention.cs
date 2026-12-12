namespace QMSFlowDoc.Domain.Entities;

public enum RetentionRuleStatus { DRAFT, APPROVED, SUPERSEDED, WITHDRAWN }
public enum RetentionCaseStatus { DRAFT, IN_CUSTODY, DISPOSITION_AUTHORIZED, EXTERNAL_ACTION_RECORDED, CANCELLED }
public enum RetentionHoldKind { LEGAL, AUDIT, INVESTIGATION, INCIDENT, CLINICAL_NEED, OTHER }
public enum RetentionDispositionKind { CUSTODY_TRANSFER, EXTERNAL_SECURE_DESTRUCTION }
public sealed class RetentionRuleData
{
    public string Category { get; set; } = "";
    public string CriticalityAndScope { get; set; } = "";
    public string Trigger { get; set; } = "";
    public int? Months { get; set; }
    public bool Indefinite { get; set; }
    public string Justification { get; set; } = "";
    public string Repository { get; set; } = "";
    public string AccessProfiles { get; set; } = "";
    public string BackupAndRecoveryReference { get; set; } = "";
    public string RecoveryProcedure { get; set; } = "";
    public int RecoveryCheckMonths { get; set; } = 12;
    public string DispositionProcedure { get; set; } = "";
    public Guid OwnerStaffId { get; set; }
    public Guid OwnerUserId { get; set; }
    public string OwnerName { get; set; } = "";
    public RestrictedEvidenceReference InstitutionalApproval { get; set; } = new();
}
public sealed class RetentionRule
{
    public Guid Id { get; set; }
    public string Code { get; set; } = "";
    public int Version { get; set; } = 1;
    public string? Slot { get; set; } = "DRAFT";
    public Guid RevisionToken { get; set; } = Guid.NewGuid();
    public RetentionRuleStatus Status { get; set; }
    public string DataJson { get; set; } = "{}";
    public string DefinitionHash { get; set; } = "";
    public DateTime NextReviewOn { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Guid CreatedByUserId { get; set; }
    public string CreatedByName { get; set; } = "";
    public DateTime? ApprovedAt { get; set; }
    public string? ApprovedByName { get; set; }
    public Guid? ApprovedByUserId { get; set; }
    public List<RetentionAction> Actions { get; set; } = new();
}
public sealed class RetentionCaseData
{
    public string OriginModule { get; set; } = "";
    public string OriginalReference { get; set; } = "";
    public Guid? DocumentVersionId { get; set; }
    public string SourceSnapshot { get; set; } = "";
    public string SourceFingerprint { get; set; } = "";
    public string Inventory { get; set; } = "";
    public DateTime PeriodFrom { get; set; } = DateTime.Today;
    public DateTime PeriodTo { get; set; } = DateTime.Today;
    public long Quantity { get; set; }
    public string QuantityUnit { get; set; } = "";
    public DateTime TriggerOn { get; set; } = DateTime.Today;
    public string TriggerEvidence { get; set; } = "";
    public string RepositoriesAndDerivedCopies { get; set; } = "";
    public string CustodyAndAccessEvidence { get; set; } = "";
    public DateTime NextReviewOn { get; set; } = DateTime.Today.AddYears(1);
    public RestrictedEvidenceReference ArchiveEvidence { get; set; } = new();
}
public sealed class RetentionCase
{
    public Guid Id { get; set; }
    public string RecordNumber { get; set; } = "";
    public Guid RevisionToken { get; set; } = Guid.NewGuid();
    public Guid InitialRuleId { get; set; }
    public Guid RuleId { get; set; }
    public RetentionRule? Rule { get; set; }
    public string RuleSnapshot { get; set; } = "";
    public string DataJson { get; set; } = "{}";
    public string DefinitionHash { get; set; } = "";
    public Guid? DocumentVersionId { get; set; }
    public string SourceKey { get; set; } = "";
    public string? Slot { get; set; } = "OPEN";
    public RetentionCaseStatus Status { get; set; }
    public DateTime? RetainThrough { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Guid CreatedByUserId { get; set; }
    public string CreatedByName { get; set; } = "";
    public DateTime? CustodyConfirmedAt { get; set; }
    public string? CustodyConfirmedByName { get; set; }
    public Guid? ActiveAuthorizationId { get; set; }
    public string? AuthorizationJson { get; set; }
    public string? ExecutionJson { get; set; }
    public List<RetentionHold> Holds { get; set; } = new();
    public List<RetentionAction> Actions { get; set; } = new();
}
public sealed class RetentionHold
{
    public Guid Id { get; set; }
    public Guid CaseId { get; set; }
    public RetentionCase? Case { get; set; }
    public RetentionHoldKind Kind { get; set; }
    public string Reason { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public string CreatedByName { get; set; } = "";
    public DateTime? ReleasedAt { get; set; }
    public string? ReleasedByName { get; set; }
    public string? ReleaseEvidenceJson { get; set; }
    public string? ReleaseReason { get; set; }
}
public sealed class RetentionAction
{
    public Guid Id { get; set; }
    public Guid? RuleId { get; set; }
    public RetentionRule? Rule { get; set; }
    public Guid? CaseId { get; set; }
    public RetentionCase? Case { get; set; }
    public string Kind { get; set; } = "";
    public string Details { get; set; } = "";
    public string? PayloadJson { get; set; }
    public DateTime At { get; set; } = DateTime.UtcNow;
    public Guid UserId { get; set; }
    public string UserName { get; set; } = "";
}
public sealed class RetentionRecoveryData
{
    public DateTime OnDate { get; set; } = DateTime.Today;
    public DateTime NextCheckOn { get; set; } = DateTime.Today.AddYears(1);
    public string ScopeAndApplicability { get; set; } = "";
    public string ConclusionAndActions { get; set; } = "";
    public bool Successful { get; set; }
    public bool IntegrityReadabilityAndAccessChecked { get; set; }
    public RestrictedEvidenceReference Evidence { get; set; } = new();
}
public sealed class RetentionAuthorization
{
    public Guid Id { get; set; }
    public RetentionDispositionKind Kind { get; set; }
    public DateTime AuthorizedAt { get; set; }
    public DateTime ValidThrough { get; set; }
    public Guid OwnerUserId { get; set; }
    public string OwnerName { get; set; } = "";
    public string PlanMethodDestinationAndCopies { get; set; } = "";
    public string NoOutstandingObligationsEvidence { get; set; } = "";
    public bool NoLegalAuditInvestigationIncidentOrClinicalNeed { get; set; }
}
public sealed class RetentionExecution
{
    public DateTime ActivityOn { get; set; } = DateTime.Today;
    public string ExecutorAndOrganization { get; set; } = "";
    public string MethodDestinationAndCopies { get; set; } = "";
    public string ResultAndVerification { get; set; } = "";
    public RestrictedEvidenceReference Evidence { get; set; } = new();
    public bool CorporateActionConfirmed { get; set; }
    public DateTime RecordedAt { get; set; }
    public string RecordedByName { get; set; } = "";
}

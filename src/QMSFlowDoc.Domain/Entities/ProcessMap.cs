namespace QMSFlowDoc.Domain.Entities;

public enum ProcessMapStatus { DRAFT, APPROVED, SUPERSEDED, OBSOLETE, ANNULLED }
public enum ProcessCategory { STRATEGIC, PREANALYTICAL, ANALYTICAL, POSTANALYTICAL, SUPPORT, IMPROVEMENT }
public enum ProcessReviewDecision { NO_CHANGES, CHANGES_REQUIRED }

/// <summary>Fila de la matriz ANX-CIT-GEN-002-02; se conserva atómicamente dentro de una revisión del mapa.</summary>
public sealed class ProcessMapRow
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public ProcessCategory Category { get; set; }
    public Guid? OwnerStaffId { get; set; }
    public string OwnerName { get; set; } = string.Empty;
    public string Inputs { get; set; } = string.Empty;
    public string Outputs { get; set; } = string.Empty;
    public string Interfaces { get; set; } = string.Empty;
    public string RisksAndControls { get; set; } = string.Empty;
    public string EvidenceReferences { get; set; } = string.Empty;
    public Guid? GoverningDocumentVersionId { get; set; }
    public List<Guid> RelatedDocumentVersionIds { get; set; } = new();
    public List<Guid> IndicatorIds { get; set; } = new();
    public string? ExternalIndicatorReferences { get; set; }
    public string? DocumentsSnapshot { get; set; }
    public string? IndicatorsSnapshot { get; set; }
}

public sealed class ProcessMapRecord
{
    public Guid Id { get; set; }
    public string MapNumber { get; set; } = string.Empty;
    public int Version { get; set; } = 1;
    public string TemplateVersion { get; set; } = "1.0";
    public Guid RevisionToken { get; set; } = Guid.NewGuid();
    public string Title { get; set; } = string.Empty;
    public string Scope { get; set; } = string.Empty;
    public string MatrixJson { get; set; } = "[]";
    public ProcessMapStatus Status { get; set; } = ProcessMapStatus.DRAFT;
    public Guid? PreviousMapId { get; set; }
    public ProcessMapRecord? PreviousMap { get; set; }
    public Guid? GraphDocumentVersionId { get; set; }
    public DocumentVersion? GraphDocumentVersion { get; set; }
    public string? GraphEvidenceSnapshot { get; set; }
    public DateTime EffectiveFrom { get; set; } = DateTime.Today;
    public DateTime InitialReviewDueDate { get; set; } = DateTime.Today.AddYears(1);
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public string CreatedByName { get; set; } = string.Empty;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public string? ChangeReason { get; set; }
    public DateTime? ApprovedAt { get; set; }
    public Guid? ApprovedByUserId { get; set; }
    public string? ApprovedByName { get; set; }
    public string? ApprovalNotes { get; set; }
    public DateTime? EndedAt { get; set; }
    public string? EndedByName { get; set; }
    public string? EndReason { get; set; }
    public List<ProcessMapReview> Reviews { get; set; } = new();
}

/// <summary>Constancia de revisión del mapa, incluida revisión anual sin cambios. No modifica su definición aprobada.</summary>
public sealed class ProcessMapReview
{
    public Guid Id { get; set; }
    public Guid ProcessMapRecordId { get; set; }
    public ProcessMapRecord? ProcessMapRecord { get; set; }
    public string ReviewNumber { get; set; } = string.Empty;
    public Guid RevisionToken { get; set; } = Guid.NewGuid();
    public DateTime ReviewDate { get; set; } = DateTime.Today;
    public string Participants { get; set; } = string.Empty;
    public ProcessReviewDecision Decision { get; set; }
    public string Conclusions { get; set; } = string.Empty;
    public string? ActionPlan { get; set; }
    public Guid? ActionOwnerStaffId { get; set; }
    public StaffProfile? ActionOwnerStaff { get; set; }
    public string? ActionOwnerName { get; set; }
    public DateTime? ActionDueDate { get; set; }
    public DateTime NextReviewDate { get; set; } = DateTime.Today.AddYears(1);
    public string ReviewedVersionSnapshot { get; set; } = string.Empty;
    public Guid? EvidenceDocumentVersionId { get; set; }
    public DocumentVersion? EvidenceDocumentVersion { get; set; }
    public string? EvidenceSnapshot { get; set; }
    public DateTime ConfirmedAt { get; set; } = DateTime.UtcNow;
    public string ConfirmedByName { get; set; } = string.Empty;
    public Guid ConfirmedByUserId { get; set; }
    public DateTime? ActionsCompletedAt { get; set; }
    public string? EffectivenessReview { get; set; }
    public string? ActionsCompletedByName { get; set; }
    public bool IsAnnulled { get; set; }
    public string? AnnulmentReason { get; set; }
    public string? AnnulledByName { get; set; }
    public DateTime? AnnulledAt { get; set; }
}

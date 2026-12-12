namespace QMSFlowDoc.Domain.Entities;

public enum OrganizationAssignmentStatus { DRAFT, APPROVED, SUPERSEDED, REVOKED, ANNULLED }
public enum OrganizationAssignmentType { PERMANENT, TEMPORARY }

/// <summary>REG-CIT-GEN-001-01. No concede autorizaciones técnicas por actividad.</summary>
public sealed class OrganizationAssignment
{
    public Guid Id { get; set; }
    public string RecordNumber { get; set; } = string.Empty;
    public int Version { get; set; } = 1;
    public string TemplateVersion { get; set; } = "1.0";
    public Guid RevisionToken { get; set; } = Guid.NewGuid();
    public Guid? PreviousAssignmentId { get; set; }
    public OrganizationAssignment? PreviousAssignment { get; set; }
    public OrganizationAssignmentStatus Status { get; set; } = OrganizationAssignmentStatus.DRAFT;
    public OrganizationAssignmentType Type { get; set; }
    public string FunctionName { get; set; } = string.Empty;
    public string AuthorityScope { get; set; } = string.Empty;
    public string Duties { get; set; } = string.Empty;
    public string? Limitations { get; set; }
    public string? SubstitutionReason { get; set; }
    public string AppointmentReference { get; set; } = string.Empty;
    public Guid HolderStaffId { get; set; }
    public StaffProfile? HolderStaff { get; set; }
    public string HolderName { get; set; } = string.Empty;
    public Guid? SubstituteStaffId { get; set; }
    public StaffProfile? SubstituteStaff { get; set; }
    public string? SubstituteName { get; set; }
    public DateTime EffectiveFrom { get; set; } = DateTime.Today;
    public DateTime? EffectiveUntil { get; set; }
    public DateTime ReviewDueDate { get; set; } = DateTime.Today.AddYears(1);
    public DateTime? HolderAcceptedOn { get; set; }
    public DateTime? SubstituteAcceptedOn { get; set; }
    // Se fijan versiones, no el documento mutable ni una ruta de archivo.
    public Guid? AppointmentEvidenceVersionId { get; set; }
    public DocumentVersion? AppointmentEvidenceVersion { get; set; }
    public Guid? HolderAcceptanceVersionId { get; set; }
    public DocumentVersion? HolderAcceptanceVersion { get; set; }
    public Guid? SubstituteAcceptanceVersionId { get; set; }
    public DocumentVersion? SubstituteAcceptanceVersion { get; set; }
    public string? EvidenceSnapshot { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public string CreatedByName { get; set; } = string.Empty;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public string? ChangeReason { get; set; }
    public Guid? ApprovedByUserId { get; set; }
    public string? ApprovedByName { get; set; }
    public DateTime? ApprovedAt { get; set; }
    public string? ApprovalNotes { get; set; }
    public string? EndReason { get; set; }
    public string? EndedByName { get; set; }
    public DateTime? EndedAt { get; set; }
    public List<OrganizationPeriodicReview> PeriodicReviews { get; set; } = new();
    [System.ComponentModel.DataAnnotations.Schema.NotMapped] public DateTime? FollowUpDueOn { get; set; }
    [System.ComponentModel.DataAnnotations.Schema.NotMapped] public string FollowUpWarning { get; set; } = "";
}

namespace QMSFlowDoc.Domain.Entities;

public enum DocumentReadingStatus { PENDING, CLARIFICATION, ACKNOWLEDGED, CANCELLED }

public sealed class DocumentReadingAssignment
{
    public Guid Id { get; set; }
    public Guid RevisionToken { get; set; } = Guid.NewGuid();
    public string RecordNumber { get; set; } = "";
    public Guid DocumentId { get; set; }
    public Document? Document { get; set; }
    public Guid DocumentVersionId { get; set; }
    public Guid? PreparationPublicationId { get; set; }
    public DocumentVersion? DocumentVersion { get; set; }
    public Guid StaffProfileId { get; set; }
    public StaffProfile? StaffProfile { get; set; }
    public Guid ReaderUserId { get; set; }
    public string ReaderName { get; set; } = "";
    public string ReaderPosition { get; set; } = "";
    public string SourceLabel { get; set; } = "";
    public string SourceSnapshot { get; set; } = "";
    public string SourceFingerprint { get; set; } = "";
    public Guid AssignedByUserId { get; set; }
    public string AssignedByName { get; set; } = "";
    public DateTime AssignedAt { get; set; } = DateTime.UtcNow;
    public DateTime DueOn { get; set; }
    public string Instructions { get; set; } = "";
    public DocumentReadingStatus Status { get; set; }
    public string? OpenSlot { get; set; } = "OPEN";
    public DateTime? AcknowledgedAt { get; set; }
    public string? Acknowledgement { get; set; }
    public List<DocumentReadingAction> Actions { get; set; } = new();
}

public sealed class DocumentReadingAction
{
    public Guid Id { get; set; }
    public Guid AssignmentId { get; set; }
    public DocumentReadingAssignment? Assignment { get; set; }
    public Guid UserId { get; set; }
    public string UserName { get; set; } = "";
    public DateTime At { get; set; } = DateTime.UtcNow;
    public string Action { get; set; } = "";
    public string Notes { get; set; } = "";
}

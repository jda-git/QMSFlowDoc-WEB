namespace QMSFlowDoc.Domain.Entities;

public enum ControlledCopyStatus { REQUESTED, AUTHORISED, AWAITING_PLACEMENT, ACTIVE, WITHDRAWAL_REQUIRED, WITHDRAWN, REJECTED, ANNULLED }
public enum ControlledCopyCheck { LOCATION, IDENTIFICATION, CURRENT_VERSION, LEGIBILITY, NO_UNAUTHORISED_ANNOTATIONS, STILL_NEEDED, REGISTER_UPDATED }
public sealed class ControlledCopyCheckResult
{
    public ControlledCopyCheck Kind { get; set; }
    public bool Passed { get; set; }
    public string Notes { get; set; } = "";
}
public sealed class ControlledCopyRequest
{
    public Guid DocumentVersionId { get; set; }
    public Guid CustodianStaffId { get; set; }
    public string Location { get; set; } = "";
    public string Reason { get; set; } = "";
    public string WithdrawalProcedure { get; set; } = "";
    public DateTime ReviewDueOn { get; set; } = DateTime.Today.AddMonths(3);
    public DateTime? ValidUntil { get; set; }
}
public sealed class ControlledCopyReviewData
{
    public DateTime OnDate { get; set; } = DateTime.Today;
    public DateTime NextReviewOn { get; set; } = DateTime.Today.AddMonths(3);
    public string Conclusion { get; set; } = "";
    public List<ControlledCopyCheckResult> Checks { get; set; } = Enum.GetValues<ControlledCopyCheck>().Select(k => new ControlledCopyCheckResult { Kind = k }).ToList();
}
/// <summary>Módulo de copias dentro del flujo equivalente de REG-CIT-GEN-006-02.</summary>
public sealed class ControlledCopy
{
    public Guid Id { get; set; }
    public Guid RevisionToken { get; set; } = Guid.NewGuid();
    public string CopyNumber { get; set; } = "";
    public Guid DocumentId { get; set; }
    public Document? Document { get; set; }
    public Guid DocumentVersionId { get; set; }
    public DocumentVersion? DocumentVersion { get; set; }
    public Guid CustodianStaffId { get; set; }
    public Guid CustodianUserId { get; set; }
    public string CustodianName { get; set; } = "";
    public Guid RequestedByUserId { get; set; }
    public string RequestedByName { get; set; } = "";
    public DateTime RequestedAt { get; set; } = DateTime.UtcNow;
    public ControlledCopyStatus Status { get; set; } = ControlledCopyStatus.REQUESTED;
    public string RequestJson { get; set; } = "{}";
    public string SourceSnapshot { get; set; } = "";
    public string SourceSha256 { get; set; } = "";
    public DateTime? AuthorisedAt { get; set; }
    public string? AuthorisedByName { get; set; }
    public string? AuthorisationNotes { get; set; }
    public DateTime? GeneratedAt { get; set; }
    public string? GeneratedByName { get; set; }
    public string? GeneratedPdfSha256 { get; set; }
    public DateTime? PrintedOn { get; set; }
    public DateTime? PlacedAt { get; set; }
    public string? PlacedByName { get; set; }
    public string? PlacementNotes { get; set; }
    public DateTime NextReviewOn { get; set; }
    public DateTime? EndedAt { get; set; }
    public string? EndedByName { get; set; }
    public string? EndReason { get; set; }
    public string? WithdrawalEvidenceSnapshot { get; set; }
    public List<ControlledCopyReview> Reviews { get; set; } = new();
}
public sealed class ControlledCopyReview
{
    public Guid Id { get; set; }
    public Guid CopyId { get; set; }
    public ControlledCopy? Copy { get; set; }
    public DateTime RecordedAt { get; set; } = DateTime.UtcNow;
    public Guid RecordedByUserId { get; set; }
    public string RecordedByName { get; set; } = "";
    public string DataJson { get; set; } = "{}";
    public string SourceStateSnapshot { get; set; } = "";
    public bool Accepted { get; set; }
}

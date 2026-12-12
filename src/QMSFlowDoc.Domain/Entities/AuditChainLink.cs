namespace QMSFlowDoc.Domain.Entities;

/// <summary>Authenticated persistence order, independent of event timestamps.</summary>
public sealed class AuditChainLink
{
    public Guid AuditLogId { get; set; }
    public AuditLog? AuditLog { get; set; }
    public long Sequence { get; set; }
    public int FormatVersion { get; set; } = 1;
    public int EventIntegrityVersion { get; set; }
    public string EventHash { get; set; } = "";
    public string EventDigest { get; set; } = "";
    public string PreviousEventHash { get; set; } = "";
    public string PreviousLinkHash { get; set; } = "";
    public string LinkHash { get; set; } = "";
    public Guid? RecoveryId { get; set; }
}

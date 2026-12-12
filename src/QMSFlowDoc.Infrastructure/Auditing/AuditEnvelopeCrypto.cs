using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using QMSFlowDoc.Domain.Entities;

namespace QMSFlowDoc.Infrastructure.Auditing;

public sealed class AuditRecoveryEntry
{
    public long Sequence { get; set; }
    public Guid AuditLogId { get; set; }
    public string EventHash { get; set; } = "";
    public string EventDigest { get; set; } = "";
    public string OriginalPreviousEventHash { get; set; } = "";
}
/// <summary>Signed recovery evidence stored outside the database beside, but not inside, the key file.</summary>
public sealed class AuditRecoveryAnchor
{
    public int FormatVersion { get; set; } = 1;
    public Guid RecoveryId { get; set; }
    public string RecordedAtUtc { get; set; } = "";
    public string AuthorisedBy { get; set; } = "";
    public string Reason { get; set; } = "";
    public string OriginalBackupReference { get; set; } = "";
    public string OriginalBackupSha256 { get; set; } = "";
    public int OriginalRecordCount { get; set; }
    public int OriginalForkCount { get; set; }
    public string ManifestHash { get; set; } = "";
    public string LastRecoveredLinkHash { get; set; } = "";
    public List<AuditRecoveryEntry> Entries { get; set; } = new();
    public string Signature { get; set; } = "";
}

public static class AuditEnvelopeCrypto
{
    public static string EventDigest(AuditLog e) => Sha(JsonSerializer.Serialize(new {
        e.Id, Timestamp = AuditLog.GetNormalizedTimestampString(e.Timestamp), e.UserId, e.UserName, e.Action, e.EntityType, e.EntityId,
        e.Details, e.Reason, e.BeforeSnapshot, e.AfterSnapshot, e.IntegrityHash, e.IntegrityVersion, e.Result, e.MachineName
    }));
    private static string LinkPayload(AuditChainLink l) => "QMS-AUDIT-LINK-v1\0" + JsonSerializer.Serialize(new {
        l.FormatVersion, l.AuditLogId, l.Sequence, l.EventIntegrityVersion, l.EventHash, l.EventDigest, l.PreviousEventHash, l.PreviousLinkHash, l.RecoveryId
    });
    public static AuditChainLink CreateLink(AuditLog e, long sequence, string previousEventHash, string previousLinkHash, byte[] key, Guid? recoveryId = null)
    {
        var link = new AuditChainLink { AuditLogId = e.Id, Sequence = sequence, EventIntegrityVersion = e.IntegrityVersion, EventHash = e.IntegrityHash ?? "", EventDigest = EventDigest(e), PreviousEventHash = previousEventHash, PreviousLinkHash = previousLinkHash, RecoveryId = recoveryId };
        link.LinkHash = Mac(LinkPayload(link), key); return link;
    }
    public static bool VerifyLink(AuditChainLink l, AuditLog e, IAuditIntegrityKeyProvider keys) => l.FormatVersion == 1 && l.AuditLogId == e.Id && l.EventIntegrityVersion == e.IntegrityVersion && l.EventHash == e.IntegrityHash &&
        l.EventDigest == EventDigest(e) && VerifyEvent(e, l.PreviousEventHash, keys) && ValidMac(LinkPayload(l), l.LinkHash, keys);
    public static bool VerifyEvent(AuditLog e, string previousHash, IAuditIntegrityKeyProvider? keys)
    {
        if (!Hex(e.IntegrityHash) || e.IntegrityVersion is < 1 or > 3) return false;
        var payload = e.IntegrityVersion >= 2 ? AuditLog.BuildPayloadV2(previousHash, e) : AuditLog.BuildPayload(previousHash, e);
        return e.IntegrityVersion == 3 ? keys != null && ValidMac(payload, e.IntegrityHash!, keys) : string.Equals(Sha(payload), e.IntegrityHash, StringComparison.OrdinalIgnoreCase);
    }
    public static string ComputeEventMac(AuditLog e, string previousHash, byte[] key) => Mac(AuditLog.BuildPayloadV2(previousHash, e), key);
    public static string ManifestHash(IReadOnlyList<AuditRecoveryEntry> entries) => Sha(JsonSerializer.Serialize(entries));
    private static string AnchorPayload(AuditRecoveryAnchor a) => "QMS-AUDIT-RECOVERY-v1\0" + JsonSerializer.Serialize(new {
        a.FormatVersion, a.RecoveryId, a.RecordedAtUtc, a.AuthorisedBy, a.Reason, a.OriginalBackupReference, a.OriginalBackupSha256,
        a.OriginalRecordCount, a.OriginalForkCount, a.ManifestHash, a.LastRecoveredLinkHash, a.Entries
    });
    public static void SignAnchor(AuditRecoveryAnchor a, byte[] key) => a.Signature = Mac(AnchorPayload(a), key);
    public static bool VerifyAnchor(AuditRecoveryAnchor a, IAuditIntegrityKeyProvider keys) => a.FormatVersion == 1 && a.RecoveryId != Guid.Empty && a.OriginalRecordCount is > 0 and <= 1000 &&
        a.Entries != null && a.Entries.Count == a.OriginalRecordCount && a.Entries.Select(e => e.AuditLogId).Distinct().Count() == a.OriginalRecordCount &&
        a.Entries.Select((e, i) => e.Sequence == i + 1 && Hex(e.EventHash) && Hex(e.EventDigest) && (e.OriginalPreviousEventHash == "" || Hex(e.OriginalPreviousEventHash))).All(x => x) &&
        Hex(a.OriginalBackupSha256) && Hex(a.LastRecoveredLinkHash) && a.ManifestHash == ManifestHash(a.Entries) && !string.IsNullOrWhiteSpace(a.AuthorisedBy) && !string.IsNullOrWhiteSpace(a.Reason) &&
        DateTime.TryParse(a.RecordedAtUtc, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.RoundtripKind, out _) && ValidMac(AnchorPayload(a), a.Signature, keys);
    public static bool Hex(string? value) => value?.Length == 64 && value.All(Uri.IsHexDigit);
    public static string Sha(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value))).ToLowerInvariant();
    private static string Mac(string value, byte[] key) => Convert.ToHexString(HMACSHA256.HashData(key, Encoding.UTF8.GetBytes(value))).ToLowerInvariant();
    private static bool ValidMac(string payload, string hash, IAuditIntegrityKeyProvider keys) => Hex(hash) && keys.VerificationKeys.Any(k => CryptographicOperations.FixedTimeEquals(Convert.FromHexString(hash), HMACSHA256.HashData(k, Encoding.UTF8.GetBytes(payload))));
}

using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using QMSFlowDoc.Domain.Entities;

namespace QMSFlowDoc.Infrastructure.Auditing;

public static class AmfeAuditStamp
{
    private static string Digest<T>(T value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(value))));
    public static string Root(AmfeRecord r) => Digest(new { r.Id, r.Code, r.Kind, r.LegacyRiskId, Ticks=r.CreatedUtc.Ticks, r.CreatedByUserId });
    public static string Revision(AmfeRevision r) => Digest(new { r.Id, r.RecordId, r.Sequence, r.PreviousRevisionId, r.Action, r.SnapshotJson, r.Reason, Ticks=r.RecordedUtc.Ticks, r.RecordedByUserId, r.RecordedByName });
}

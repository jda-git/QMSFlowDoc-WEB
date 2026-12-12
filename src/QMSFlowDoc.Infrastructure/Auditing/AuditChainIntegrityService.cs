using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Data.Sqlite;
using QMSFlowDoc.Domain.Entities;
using QMSFlowDoc.Infrastructure.Persistence;

namespace QMSFlowDoc.Infrastructure.Auditing;

public sealed class AuditChainVerificationResult
{
    public bool IsValid { get; init; }
    public int VerifiedEntries { get; init; }
    public int UnprotectedLegacyEntries { get; init; }
    public int RecoveredHistoricalEntries { get; init; }
    public Guid? RecoveryId { get; init; }
    public bool UsesAuthenticatedSequence { get; init; }
    public string? Error { get; init; }
}

/// <summary>
/// Independently recomputes the append-only audit hash chain. Version 1 audit
/// rows remain verifiable; version 2 additionally protects their snapshots.
/// </summary>
public static class AuditChainIntegrityService
{
    public static async Task<AuditChainVerificationResult> VerifyAsync(
        QmsDbContext context,
        IAuditIntegrityKeyProvider? keyProvider = null,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (context.Database.CurrentTransaction == null)
        {
            var connection = context.Database.GetDbConnection(); var opened = connection.State != System.Data.ConnectionState.Open;
            if (connection is SqliteConnection sqlite)
            {
                if (opened) await context.Database.OpenConnectionAsync(ct);
                try
                {
                    using var snapshot = sqlite.BeginTransaction(System.Data.IsolationLevel.Serializable, deferred: true);
                    using var attached = context.Database.UseTransaction(snapshot);
                    var result = await ReadAsync(context, keyProvider, ct); snapshot.Commit(); return result;
                }
                finally { if (opened) await context.Database.CloseConnectionAsync(); }
            }
            await using var transaction = await context.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
            var verified = await ReadAsync(context, keyProvider, ct); await transaction.CommitAsync(ct); return verified;
        }
        return await ReadAsync(context, keyProvider, ct);
    }
    private static async Task<AuditChainVerificationResult> ReadAsync(QmsDbContext context, IAuditIntegrityKeyProvider? keyProvider, CancellationToken ct)
    {
        var logs = await context.AuditLogs
            .AsNoTracking()
            .OrderBy(log => log.Timestamp)
            .ThenBy(log => log.Id)
            .ToListAsync(ct);

        var links = await context.AuditChainLinks.AsNoTracking().OrderBy(l => l.Sequence).ToListAsync(ct);
        return Verify(logs, links, keyProvider, ct);
    }

    public static AuditChainVerificationResult Verify(IReadOnlyList<AuditLog> logs, IReadOnlyList<AuditChainLink> links, IAuditIntegrityKeyProvider? keys, CancellationToken ct = default)
    {
        var anchor = keys?.RecoveryAnchor;
        if (links.Count == 0)
        {
            if (anchor != null) return Invalid("Faltan los enlaces de la recuperación acreditada externamente.");
            return VerifyLegacy(logs, keys, ct);
        }
        if (keys == null) return Invalid("Se requiere la clave externa para verificar el orden autenticado de auditoría.");
        if (links.Count != logs.Count || links.Select(l => l.AuditLogId).Distinct().Count() != logs.Count) return Invalid("Faltan eventos o enlaces de auditoría, o existen duplicados.");
        if (anchor != null && !AuditEnvelopeCrypto.VerifyAnchor(anchor, keys)) return Invalid("La evidencia externa de recuperación no es válida.");
        if (anchor != null && links.Count < anchor.OriginalRecordCount) return Invalid("Se han perdido eventos del historial original recuperado.");
        var byId = logs.ToDictionary(l => l.Id); var ordered = links.OrderBy(l => l.Sequence).ToList();
        string previousLink = "", previousEvent = ""; var verified = 0;
        foreach (var link in ordered)
        {
            ct.ThrowIfCancellationRequested();
            if (link.Sequence != verified + 1 || link.PreviousLinkHash != previousLink || !byId.TryGetValue(link.AuditLogId, out var log)) return Invalid("El orden autenticado contiene un salto, duplicado o enlace roto.", verified);
            if (!AuditEnvelopeCrypto.VerifyLink(link, log, keys)) return Invalid($"La integridad de auditoría no coincide en el registro {link.AuditLogId}.", verified);
            if (anchor != null && link.Sequence <= anchor.OriginalRecordCount)
            {
                var original = anchor.Entries[verified];
                if (link.RecoveryId != anchor.RecoveryId || original.AuditLogId != link.AuditLogId || original.EventHash != link.EventHash || original.EventDigest != link.EventDigest || original.OriginalPreviousEventHash != link.PreviousEventHash)
                    return Invalid("El historial no coincide con el manifiesto original de recuperación.", verified);
                if (link.Sequence == anchor.OriginalRecordCount && link.LinkHash != anchor.LastRecoveredLinkHash) return Invalid("El cierre del historial recuperado no coincide con el anclaje externo.", verified);
            }
            else if (link.RecoveryId != null || link.PreviousEventHash != previousEvent)
                return Invalid("Enlace histórico excepcional sin autorización externa o bifurcación posterior a la recuperación.", verified);
            previousLink = link.LinkHash; previousEvent = link.EventHash; verified++;
        }
        return new() { IsValid = true, VerifiedEntries = verified, RecoveredHistoricalEntries = anchor?.OriginalRecordCount ?? 0, RecoveryId = anchor?.RecoveryId, UsesAuthenticatedSequence = true };
    }

    public static AuditChainVerificationResult VerifyLegacy(IReadOnlyList<AuditLog> logs, IAuditIntegrityKeyProvider? keys, CancellationToken ct = default)
    {
        string previous = ""; int verified = 0, unhashed = 0; bool started = false;
        foreach (var log in logs.OrderBy(l => l.Timestamp).ThenBy(l => l.Id))
        {
            ct.ThrowIfCancellationRequested();
            if (string.IsNullOrWhiteSpace(log.IntegrityHash))
            {
                unhashed++; if (started) return Invalid("Se ha detectado un registro sin hash dentro de una cadena ya iniciada.", verified, unhashed); continue;
            }
            started = true;
            if (!AuditEnvelopeCrypto.VerifyEvent(log, previous, keys)) return Invalid($"La cadena de auditoría no coincide en el registro {log.Id}.", verified, unhashed);
            previous = log.IntegrityHash!; verified++;
        }
        return new() { IsValid = true, VerifiedEntries = verified, UnprotectedLegacyEntries = unhashed };
    }

    private static AuditChainVerificationResult Invalid(string error, int verifiedEntries = 0, int unprotectedLegacyEntries = 0) => new()
    {
        IsValid = false,
        Error = error,
        VerifiedEntries = verifiedEntries,
        UnprotectedLegacyEntries = unprotectedLegacyEntries
    };

    private static string ComputeSha256(string payload)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(payload));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    internal static byte[] ComputeHmac(string payload, byte[] key) =>
        HMACSHA256.HashData(key, Encoding.UTF8.GetBytes(payload));
}

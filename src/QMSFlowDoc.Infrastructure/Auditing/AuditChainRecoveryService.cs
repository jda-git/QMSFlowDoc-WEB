using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using QMSFlowDoc.Domain.Entities;
using QMSFlowDoc.Infrastructure.Persistence;

namespace QMSFlowDoc.Infrastructure.Auditing;

public sealed record AuditRecoveryPlan(AuditRecoveryAnchor Anchor, IReadOnlyList<AuditChainLink> Links);

/// <summary>Explicit maintenance operation; never called by startup or exposed over HTTP.</summary>
public static class AuditChainRecoveryService
{
    public static AuditRecoveryPlan Plan(IReadOnlyList<AuditLog> original, IAuditIntegrityKeyProvider keys, string backupReference, string backupSha256, string authorisedBy, string reason)
    {
        if (keys.RecoveryAnchor != null || original.Count is < 1 or > 1000 || original.Any(l => l.IntegrityVersion != 3 || !AuditEnvelopeCrypto.Hex(l.IntegrityHash)) || original.Select(l => l.IntegrityHash).Distinct().Count() != original.Count)
            throw new InvalidOperationException("La recuperación requiere de 1 a 1000 eventos HMAC originales, únicos, sin recuperación previa.");
        if (string.IsNullOrWhiteSpace(authorisedBy) || authorisedBy.Length > 300 || string.IsNullOrWhiteSpace(reason) || reason.Length > 4000 || !AuditEnvelopeCrypto.Hex(backupSha256)) throw new InvalidOperationException("Faltan autorización, motivo o huella de la copia original.");
        if (AuditChainIntegrityService.VerifyLegacy(original, keys).IsValid) throw new InvalidOperationException("La cadena original ya es lineal y verificable; no requiere esta reparación excepcional.");
        var ordered = original.OrderBy(l => l.Timestamp).ThenBy(l => l.Id).ToList();
        var candidates = new[] { "" }.Concat(original.Select(l => l.IntegrityHash!)).ToList();
        var predecessors = new Dictionary<Guid, string>();
        foreach (var log in ordered)
        {
            var matches = candidates.Where(h => h != log.IntegrityHash && AuditEnvelopeCrypto.VerifyEvent(log, h, keys)).ToList();
            if (matches.Count != 1) throw new InvalidOperationException($"No se puede autenticar de forma unívoca el predecesor original del evento {log.Id}; no se ha modificado nada.");
            predecessors.Add(log.Id, matches[0]);
        }
        var children = ordered.GroupBy(l => predecessors[l.Id]).ToDictionary(g => g.Key, g => g.ToList());
        if (!children.TryGetValue("", out var roots) || roots.Count != 1) throw new InvalidOperationException("El historial no tiene una única raíz autenticada.");
        var visited = new HashSet<Guid>(); var queue = new Queue<AuditLog>(roots);
        while (queue.TryDequeue(out var node))
        {
            if (!visited.Add(node.Id)) throw new InvalidOperationException("Se detecta un ciclo o duplicación de la evidencia original.");
            if (children.TryGetValue(node.IntegrityHash!, out var next)) foreach (var child in next) queue.Enqueue(child);
        }
        if (visited.Count != ordered.Count) throw new InvalidOperationException("Hay eventos desconectados; no se puede certificar la recuperación.");
        var anchor = new AuditRecoveryAnchor { RecoveryId = Guid.NewGuid(), RecordedAtUtc = DateTime.UtcNow.ToString("O", System.Globalization.CultureInfo.InvariantCulture), AuthorisedBy = authorisedBy.Trim(), Reason = reason.Trim(),
            OriginalBackupReference = backupReference, OriginalBackupSha256 = backupSha256.ToLowerInvariant(), OriginalRecordCount = original.Count, OriginalForkCount = children.Count(p => p.Value.Count > 1) };
        var links = new List<AuditChainLink>(); string previousLink = "";
        foreach (var log in ordered)
        {
            var link = AuditEnvelopeCrypto.CreateLink(log, links.Count + 1, predecessors[log.Id], previousLink, keys.PrimaryKey, anchor.RecoveryId); links.Add(link); previousLink = link.LinkHash;
            anchor.Entries.Add(new() { Sequence = link.Sequence, AuditLogId = link.AuditLogId, EventHash = link.EventHash, EventDigest = link.EventDigest, OriginalPreviousEventHash = link.PreviousEventHash });
        }
        anchor.ManifestHash = AuditEnvelopeCrypto.ManifestHash(anchor.Entries); anchor.LastRecoveredLinkHash = previousLink; AuditEnvelopeCrypto.SignAnchor(anchor, keys.PrimaryKey);
        var check = AuditChainIntegrityService.Verify(original, links, new RecoveryKeys(keys, anchor));
        if (!check.IsValid) throw new InvalidOperationException("El plan de recuperación no supera su propia verificación: " + check.Error);
        return new(anchor, links);
    }

    public static async Task<AuditRecoveryAnchor> RecoverAsync(QmsDbContext context, IAuditIntegrityKeyProvider keys, string anchorPath, string originalBackup, int expectedRecordCount, string authorisedBy, string reason, CancellationToken ct = default)
    {
        anchorPath = Path.GetFullPath(anchorPath); originalBackup = Path.GetFullPath(originalBackup);
        if (File.Exists(anchorPath) || keys.RecoveryAnchor != null) throw new InvalidOperationException("Ya existe una evidencia de recuperación. No se sobrescribe; verifique o revise el estado de la operación anterior.");
        if (keys is AuditIntegrityKeyProvider configured && !string.Equals(anchorPath, configured.RecoveryAnchorPath, StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("El destino de evidencia no coincide con la configuración externa.");
        if (context.Database.CurrentTransaction != null || string.Equals(Path.GetFullPath(context.Database.GetDbConnection().DataSource), originalBackup, StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("Utilice conexión de mantenimiento independiente y una copia previa distinta de la base activa.");
        using var backupStream = File.OpenRead(originalBackup); var backupHash = Convert.ToHexString(await SHA256.HashDataAsync(backupStream, ct)).ToLowerInvariant();
        var backupConnection = new SqliteConnectionStringBuilder { DataSource = originalBackup, Mode = SqliteOpenMode.ReadOnly, Pooling = false };
        await using var backupDb = new QmsDbContext(new DbContextOptionsBuilder<QmsDbContext>().UseSqlite(backupConnection.ToString()).Options);
        var backupLogs = await backupDb.AuditLogs.AsNoTracking().ToListAsync(ct);
        await using var transaction = await context.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        if (await context.AuditChainLinks.AnyAsync(ct)) throw new InvalidOperationException("Ya existen enlaces; no se repara encima de otro historial autenticado.");
        var original = await context.AuditLogs.AsNoTracking().ToListAsync(ct);
        if (original.Count != expectedRecordCount || backupLogs.Count != expectedRecordCount ||
            !original.OrderBy(l => l.Id).Select(AuditEnvelopeCrypto.EventDigest).SequenceEqual(backupLogs.OrderBy(l => l.Id).Select(AuditEnvelopeCrypto.EventDigest)))
            throw new InvalidOperationException("La base no coincide exactamente con la copia y el recuento autorizado; no se procede.");
        var plan = Plan(original, keys, originalBackup, backupHash, authorisedBy, reason);
        foreach (var l in plan.Links)
        {
            await context.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO AuditChainLinks (AuditLogId, Sequence, FormatVersion, EventIntegrityVersion, EventHash, EventDigest, PreviousEventHash, PreviousLinkHash, LinkHash, RecoveryId) VALUES ({l.AuditLogId.ToString()}, {l.Sequence}, {l.FormatVersion}, {l.EventIntegrityVersion}, {l.EventHash}, {l.EventDigest}, {l.PreviousEventHash}, {l.PreviousLinkHash}, {l.LinkHash}, {l.RecoveryId!.Value.ToString()})", ct);
        }
        var stored = await context.AuditChainLinks.AsNoTracking().OrderBy(l => l.Sequence).ToListAsync(ct);
        var verification = AuditChainIntegrityService.Verify(original, stored, new RecoveryKeys(keys, plan.Anchor));
        if (!verification.IsValid) throw new InvalidOperationException("La recuperación almacenada no es verificable: " + verification.Error);
        Directory.CreateDirectory(Path.GetDirectoryName(anchorPath)!);
        var staging = anchorPath + ".pending-" + plan.Anchor.RecoveryId.ToString("N");
        await using (var output = new FileStream(staging, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough))
        {
            await JsonSerializer.SerializeAsync(output, plan.Anchor, new JsonSerializerOptions { WriteIndented = true }, ct); output.Flush(true);
        }
        // Fail closed if interrupted between the external checkpoint and database commit.
        // The checkpoint is never overwritten/deleted to conceal an interrupted recovery.
        File.Move(staging, anchorPath, false);
        await transaction.CommitAsync(ct);
        return plan.Anchor;
    }
    private sealed class RecoveryKeys(IAuditIntegrityKeyProvider source, AuditRecoveryAnchor anchor) : IAuditIntegrityKeyProvider
    {
        public byte[] PrimaryKey => source.PrimaryKey;
        public IReadOnlyList<byte[]> VerificationKeys => source.VerificationKeys;
        public AuditRecoveryAnchor? RecoveryAnchor => anchor;
    }
}

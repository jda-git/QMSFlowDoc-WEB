using Microsoft.EntityFrameworkCore;
using QMSFlowDoc.Domain.Entities;
using QMSFlowDoc.Infrastructure.Persistence;

namespace QMSFlowDoc.Infrastructure.Auditing;

public static class AuditChainWriter
{
    public static void Guard(QmsDbContext db)
    {
        if (db.ChangeTracker.Entries<AuditLog>().Any(e => e.State is EntityState.Modified or EntityState.Deleted) || db.ChangeTracker.Entries<AuditChainLink>().Any(e => e.State != EntityState.Unchanged))
            throw new InvalidOperationException("La auditoría autenticada es de solo anexado. No se pueden editar, eliminar ni introducir enlaces manualmente.");
    }
    public static void Append(QmsDbContext db, IAuditIntegrityKeyProvider keys) => AppendAsync(db, keys).GetAwaiter().GetResult();
    public static async Task AppendAsync(QmsDbContext db, IAuditIntegrityKeyProvider keys, CancellationToken ct = default)
    {
        var pending = db.ChangeTracker.Entries<AuditLog>().Where(e => e.State == EntityState.Added).Select(e => e.Entity).OrderBy(l => l.Timestamp).ThenBy(l => l.Id).ToList();
        if (pending.Count == 0) return;
        var tail = await db.AuditChainLinks.AsNoTracking().OrderByDescending(l => l.Sequence).FirstOrDefaultAsync(ct).ConfigureAwait(false);
        long sequence = 0; string previousEvent = "", previousLink = "";
        if (tail == null)
        {
            var original = await db.AuditLogs.AsNoTracking().OrderBy(l => l.Timestamp).ThenBy(l => l.Id).ToListAsync(ct).ConfigureAwait(false);
            if (keys.RecoveryAnchor != null) throw new InvalidOperationException("Faltan los enlaces de recuperación; se requiere revisión de integridad.");
            var result = AuditChainIntegrityService.VerifyLegacy(original, keys, ct);
            if (!result.IsValid || result.UnprotectedLegacyEntries != 0) throw new InvalidOperationException("No se puede ampliar un historial no verificable o sin protección. Se requiere recuperación autorizada, sin omitir registros.");
            foreach (var old in original)
            {
                var link = AuditEnvelopeCrypto.CreateLink(old, ++sequence, previousEvent, previousLink, keys.PrimaryKey);
                db.AuditChainLinks.Add(link); previousEvent = link.EventHash; previousLink = link.LinkHash;
            }
        }
        else
        {
            var count = await db.AuditChainLinks.CountAsync(ct).ConfigureAwait(false); var events = await db.AuditLogs.CountAsync(ct).ConfigureAwait(false);
            var log = await db.AuditLogs.AsNoTracking().SingleOrDefaultAsync(l => l.Id == tail.AuditLogId, ct).ConfigureAwait(false);
            if (count != events || count != tail.Sequence || log == null || !AuditEnvelopeCrypto.VerifyLink(tail, log, keys)) throw new InvalidOperationException("La cola de auditoría no es verificable; se bloquea la escritura.");
            if (keys.RecoveryAnchor is { } anchor)
            {
                if (!AuditEnvelopeCrypto.VerifyAnchor(anchor, keys)) throw new InvalidOperationException("Anclaje externo no válido.");
                var checkpoint = await db.AuditChainLinks.AsNoTracking().SingleOrDefaultAsync(l => l.Sequence == anchor.OriginalRecordCount, ct).ConfigureAwait(false);
                if (checkpoint?.LinkHash != anchor.LastRecoveredLinkHash) throw new InvalidOperationException("No coincide el historial recuperado con el anclaje externo.");
            }
            else if (await db.AuditChainLinks.AnyAsync(l => l.RecoveryId != null, ct).ConfigureAwait(false)) throw new InvalidOperationException("Falta la evidencia externa de la recuperación.");
            sequence = tail.Sequence; previousEvent = tail.EventHash; previousLink = tail.LinkHash;
        }
        foreach (var log in pending)
        {
            // Timestamp is the event time, not the persistence order. Never rewrite it.
            log.IntegrityVersion = 3; log.IntegrityHash = AuditEnvelopeCrypto.ComputeEventMac(log, previousEvent, keys.PrimaryKey);
            var link = AuditEnvelopeCrypto.CreateLink(log, ++sequence, previousEvent, previousLink, keys.PrimaryKey);
            db.AuditChainLinks.Add(link); previousEvent = link.EventHash; previousLink = link.LinkHash;
        }
    }
}

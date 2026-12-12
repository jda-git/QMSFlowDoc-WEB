using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using QMSFlowDoc.Domain.Entities;
using QMSFlowDoc.Infrastructure.Persistence;

namespace QMSFlowDoc.Infrastructure.Auditing;

public sealed class AmfeIntegrityException(string message) : InvalidOperationException(message);

public static class AmfeHistoryGuard
{
    public static async Task<List<AmfeRecord>> ReadAsync(QmsDbContext db, IAuditIntegrityKeyProvider? keys)
    {
        var roots = await db.AmfeRecords.AsNoTracking().Include(r => r.Revisions).AsSplitQuery().ToListAsync();
        var logs = await db.AuditLogs.AsNoTracking().Where(a => a.Action == "AMFE_CREATE" || a.Action == "AMFE_APPEND").ToListAsync();
        if (roots.Count == 0 && logs.Count == 0) return roots;
        var integrity = await AuditChainIntegrityService.VerifyAsync(db, keys);
        if (!integrity.IsValid || !integrity.UsesAuthenticatedSequence)
            throw new AmfeIntegrityException("La historia AMFE no es autenticable. Solicite revisión de integridad.");
        if (logs.Count != roots.Count + roots.Sum(r => r.Revisions.Count))
            throw new AmfeIntegrityException("Faltan expedientes o revisiones autenticadas de AMFE.");
        foreach (var root in roots)
        {
            if (logs.Count(a => a.Action == "AMFE_CREATE" && a.EntityId == root.Id && a.Reason == AmfeAuditStamp.Root(root) &&
                a.UserId == root.CreatedByUserId) != 1) throw new AmfeIntegrityException("Cabecera AMFE distinta de auditoría.");
            Guid? previous = null;
            int seq = 0;
            foreach (var entry in root.Revisions.OrderBy(e => e.Sequence))
            {
                if (entry.Sequence != ++seq || entry.PreviousRevisionId != previous || entry.RecordId != root.Id ||
                    logs.Count(a => a.Action == "AMFE_APPEND" && a.EntityId == entry.Id &&
                        a.UserId == entry.RecordedByUserId && a.Reason == AmfeAuditStamp.Revision(entry)) != 1)
                    throw new AmfeIntegrityException("Secuencia o contenido de revisiones AMFE distinto de auditoría.");
                var f = JsonSerializer.Deserialize<AmfeSnapshot>(entry.SnapshotJson)
                    ?? throw new AmfeIntegrityException("Instantánea AMFE no interpretable.");
                if (!Enum.IsDefined(f.State) || (root.Kind == AmfeRecordKind.Method ? f.Method == null || f.Risk != null || f.Opportunity != null :
                    root.Kind == AmfeRecordKind.Risk ? f.Risk == null || f.Method != null || f.Opportunity != null :
                    root.Kind == AmfeRecordKind.Opportunity ? f.Opportunity == null || f.Method != null || f.Risk != null : true))
                    throw new AmfeIntegrityException("Tipo de ficha AMFE incoherente.");
                previous = entry.Id;
            }
            if (previous != root.RevisionToken || previous == null) throw new AmfeIntegrityException("Revisión actual AMFE incoherente.");
        }
        return roots;
    }

    /// <summary>Applies after the laboratory formally approves its first AMFE methodology, not at installation.</summary>
    public static void RequireNcReassessment(List<AmfeRecord> roots, Nonconformity nc,
        IReadOnlyCollection<CapaAction> actions, bool recurrence, DateTime? lastCapaDecisionUtc = null)
    {
        if (!roots.Any(r => r.Kind == AmfeRecordKind.Method && r.Revisions.Any(e => e.Action == "APPROVE_METHOD"))) return;
        var actionIds = actions.Select(a => a.Id).ToHashSet();
        var relevant = roots.Where(r => r.Kind == AmfeRecordKind.Risk).Select(r =>
        {
            var last = r.Revisions.MaxBy(e => e.Sequence)!;
            var snapshot = JsonSerializer.Deserialize<AmfeSnapshot>(last.SnapshotJson)!;
            return (Last:last, Form:snapshot);
        }).Where(c => c.Form.Risk!.Links.Any(l => l.Type == "NC" && l.RecordId == nc.Id ||
            l.Type == "CAPA" && actionIds.Contains(l.RecordId))).ToList();
        if (nc.Severity != NCSeverity.CRITICAL && !recurrence && relevant.Count == 0) return;
        var trigger = new[] { nc.UpdatedAt, nc.DetectedAt, lastCapaDecisionUtc ?? DateTime.MinValue,
            actions.Select(a => a.CompletedAt ?? DateTime.MinValue).DefaultIfEmpty().Max() }.Max();
        if (relevant.Count == 0 || relevant.Any(c => c.Form.State is not (AmfeState.Approved or AmfeState.Accepted) ||
            c.Last.RecordedUtc < trigger))
            throw new AmfeIntegrityException("Antes de cerrar esta NC crítica/recurrente o vinculada, actualice y apruebe su evaluación AMFE después del incidente y de la decisión CAPA. Vincule el expediente por su ID; no duplique el plan.");
    }
}

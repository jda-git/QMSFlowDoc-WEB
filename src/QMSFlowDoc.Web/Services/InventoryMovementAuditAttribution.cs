using System.Globalization;
using Microsoft.EntityFrameworkCore;
using QMSFlowDoc.Domain.Entities;
using QMSFlowDoc.Infrastructure.Auditing;
using QMSFlowDoc.Infrastructure.Persistence;

namespace QMSFlowDoc.Web.Services;

/// <summary>Read-only reconciliation of old inventory events that lacked an explicit movement ID.</summary>
internal static class InventoryMovementAuditAttribution
{
    private static readonly TimeSpan Window = TimeSpan.FromSeconds(3);
    private static readonly CultureInfo Spanish = CultureInfo.GetCultureInfo("es-ES");
    private static readonly HashSet<string> StatusChanges = Enum.GetValues<LotStatus>()
        .SelectMany(from => Enum.GetValues<LotStatus>().Select(to => $"Estado de lote cambiado de {from} a {to}"))
        .ToHashSet(StringComparer.Ordinal);
    private static readonly HashSet<string> StockTransitions = Enum.GetValues<LotStatus>()
        .SelectMany(from => Enum.GetValues<LotStatus>().Where(to => to != from).Select(to => $". Estado: {from} → {to}."))
        .ToHashSet(StringComparer.Ordinal);
    private static readonly string[] Actions =
        ["REGISTER_LOT", "REGISTER_LOT_ADDITION", "RELEASE_LOT", "LOT_STATUS_CHANGE", "ADJUST_STOCK"];

    public static async Task<Dictionary<Guid, AuditLog>> ResolveAsync(QmsDbContext db,
        IAuditIntegrityKeyProvider keys, IReadOnlyList<InventoryMovement> rows, IReadOnlyDictionary<Guid, ReagentLot> lots)
    {
        var pending = rows.Where(m => (!m.UserId.HasValue || m.UserId == Guid.Empty) &&
            m.ReagentLotId is { } lotId && lots.TryGetValue(lotId, out var lot) && lot.ReagentId == m.ReagentId).ToList();
        if (pending.Count == 0) return [];

        var lotIds = pending.Select(m => m.ReagentLotId!.Value).Distinct().ToList();
        var pendingIds = pending.Select(m => m.Id).ToHashSet();
        var start = pending.Min(m => m.MovedAt);
        var last = pending.Max(m => m.MovedAt);
        var end = last.Ticks <= DateTime.MaxValue.Ticks - Window.Ticks ? last + Window : DateTime.MaxValue;
        var events = await db.AuditLogs.AsNoTracking()
            .Where(a => a.EntityType == nameof(ReagentLot) && a.EntityId.HasValue && lotIds.Contains(a.EntityId.Value) &&
                a.Timestamp >= start && a.Timestamp <= end && a.Result == "Success" && Actions.Contains(a.Action))
            .ToListAsync();
        if (events.Count == 0) return [];

        // Include neighbors outside the report filters, even if they already have an author.
        // A matching event cannot safely be assigned if it could also describe one of them.
        var first = events.Min(a => a.Timestamp);
        var neighborStart = first.Ticks >= Window.Ticks ? first - Window : DateTime.MinValue;
        var neighbors = await db.InventoryMovements.IgnoreQueryFilters().AsNoTracking()
            .Where(m => m.ReagentLotId.HasValue && lotIds.Contains(m.ReagentLotId.Value) &&
                m.MovedAt >= neighborStart && m.MovedAt <= end)
            .ToListAsync();
        var byLot = neighbors.Where(m => m.ReagentId == lots[m.ReagentLotId!.Value].ReagentId)
            .GroupBy(m => m.ReagentLotId!.Value).ToDictionary(g => g.Key, g => g.OrderBy(m => m.MovedAt).ToArray());
        var candidates = new Dictionary<Guid, List<(AuditLog Audit, bool UniqueMovement)>>();
        foreach (var audit in events)
        {
            var lotId = audit.EntityId!.Value;
            if (!byLot.TryGetValue(lotId, out var lotMovements)) continue;
            var matches = Nearby(lotMovements, audit.Timestamp).Where(m => Matches(m, lots[lotId], audit)).ToList();
            foreach (var match in matches.Where(m => pendingIds.Contains(m.Id)))
            {
                if (!candidates.TryGetValue(match.Id, out var list)) candidates[match.Id] = list = [];
                list.Add((audit, matches.Count == 1));
            }
        }

        var resolved = candidates.Where(kv => kv.Value is [{ UniqueMovement: true }] &&
                kv.Value[0].Audit.UserId is { } author && author != Guid.Empty)
            .ToDictionary(kv => kv.Key, kv => kv.Value[0].Audit);
        if (resolved.Count == 0) return resolved;

        // An unkeyed legacy hash (or a damaged authenticated sequence) is not attribution evidence.
        var integrity = await AuditChainIntegrityService.VerifyAsync(db, keys);
        return integrity.IsValid && integrity.UsesAuthenticatedSequence ? resolved : [];
    }

    private static IEnumerable<InventoryMovement> Nearby(InventoryMovement[] sorted, DateTime timestamp)
    {
        var lower = timestamp.Ticks - Window.Ticks;
        int lo = 0, hi = sorted.Length;
        while (lo < hi)
        {
            int mid = lo + (hi - lo) / 2;
            if (sorted[mid].MovedAt.Ticks < lower) lo = mid + 1;
            else hi = mid;
        }
        for (int i = lo; i < sorted.Length && sorted[i].MovedAt <= timestamp; i++) yield return sorted[i];
    }

    private static bool Matches(InventoryMovement movement, ReagentLot lot, AuditLog audit)
    {
        var adjustment = movement.MovementType == InventoryMovementType.ADJUST && movement.Qty == 0;
        var receipt = movement.MovementType == InventoryMovementType.IN && movement.Qty > 0;
        var reason = movement.Reason ?? "";
        const string release = "Liberación de cuarentena. Criterios: ";
        var registration = $"Lote registrado en cuarentena: {lot.LotNumber} para reactivo {movement.ReagentId}";
        return audit.Action switch
        {
            "RELEASE_LOT" => adjustment && reason.StartsWith(release, StringComparison.Ordinal) &&
                audit.Details == $"Lote {lot.LotNumber} liberado de cuarentena. Criterios: {reason[release.Length..]}",
            "LOT_STATUS_CHANGE" => adjustment && StatusChanges.Contains(reason) && audit.Details == reason,
            "REGISTER_LOT" => receipt && reason == $"Lote {lot.LotNumber} registrado en cuarentena - pendiente de liberación" &&
                RegistrationMatches(audit.Details, registration),
            "REGISTER_LOT_ADDITION" => receipt && reason == $"Lote {lot.LotNumber} adicionado (Fusión con lote existente)" &&
                QuantityMatches(audit.Details, $"Adición de stock a lote existente: {lot.LotNumber} (+", " uds.)", movement.Qty, false),
            "ADJUST_STOCK" => QuantityMatches(audit.Details, "Stock ajustado en ",
                $" unidades ({movement.MovementType}). Motivo: {reason}", movement.Qty, true),
            _ => false
        };
    }

    private static bool RegistrationMatches(string details, string prefix)
    {
        if (details == prefix || details == prefix + ".") return true;
        prefix += ". Ubicación: ";
        if (!details.StartsWith(prefix, StringComparison.Ordinal) || !details.EndsWith('.')) return false;
        var location = details[prefix.Length..^1];
        return location == "sin asignar" || Guid.TryParseExact(location, "D", out _);
    }

    private static bool QuantityMatches(string details, string prefix, string suffix, decimal qty, bool allowTransition)
    {
        if (!details.StartsWith(prefix, StringComparison.Ordinal)) return false;
        var split = details.IndexOf(suffix, prefix.Length, StringComparison.Ordinal);
        if (split < 0) return false;
        var quantity = details.AsSpan(prefix.Length, split - prefix.Length);
        const NumberStyles styles = NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint;
        if (!(decimal.TryParse(quantity, styles, CultureInfo.InvariantCulture, out var parsed) && parsed == qty) &&
            !(decimal.TryParse(quantity, styles, Spanish, out parsed) && parsed == qty)) return false;
        var tail = details[(split + suffix.Length)..];
        return tail.Length == 0 || allowTransition && (tail == "." || StockTransitions.Contains(tail));
    }
}

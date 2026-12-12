using System.Globalization;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using QMSFlowDoc.Application.Services.Documents;
using QMSFlowDoc.Domain.Entities;
using QMSFlowDoc.Infrastructure.Auditing;
using QMSFlowDoc.Infrastructure.Persistence;
using QMSFlowDoc.Infrastructure.Services.Documents;

namespace QMSFlowDoc.Web.Services;

public enum InventoryPdfKind { CATALOG, IN, OUT, ORDER, ACTIVE_AT_DATE, REAGENT, MOVEMENTS }
public sealed record InventoryPdfRequest(InventoryPdfKind Kind, Guid? ReagentId = null,
    DateOnly? From = null, DateOnly? To = null, DateOnly? AtDate = null,
    string Search = "", string StockFilter = "all");
public sealed record InventoryPdfResult(byte[] Bytes, string FileName, string SnapshotHash, ControlledRecordReport Report);
public interface IInventoryPdfRenderer { byte[] Render(ControlledRecordReport report); }
public sealed class InventoryPdfRenderer : IInventoryPdfRenderer
{
    public byte[] Render(ControlledRecordReport report) => new ControlledRecordPdfService().Create(report);
}

/// <summary>Read-only inventory reports; current values are never presented as a certified historical ledger.</summary>
public sealed class InventoryPdfExportService(IDbContextFactory<QmsDbContext> contexts,
    ControlledRecordAccessService access, IInventoryPdfRenderer renderer, IAuditIntegrityKeyProvider keys)
{
    public async Task<InventoryPdfResult> ExportAsync(ClaimsPrincipal principal, InventoryPdfRequest request)
    {
        request = request with { Search = request.Search ?? "" };
        Validate(request);
        var actor = await access.RequireAsync(principal, "Inventory", p => p.CanPrint);
        var issued = DateTime.UtcNow;
        var emission = Guid.NewGuid();
        var code = "QMS-INV-" + request.Kind;
        string laboratory;
        List<ControlledRecordSection> sections;
        await using (var db = await contexts.CreateDbContextAsync())
        {
            await using var tx = await db.Database.BeginTransactionAsync();
            await RequireAsync(db, actor.UserId);
            laboratory = await db.SystemSettings.AsNoTracking().Where(s => s.Key == "Laboratory.OrganizationName")
                .Select(s => s.Value).FirstOrDefaultAsync() ?? "QMSFlowDoc";
            sections = await new Builder(db, issued, keys).BuildAsync(request);
            await tx.CommitAsync();
        }
        var hash = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new { Schema = 1, request, CapturedAt = issued.Ticks, sections })));
        var metadata = new ControlledRecordField("Consulta y trazabilidad de emisión",
            $"Consulta {issued:dd/MM/yyyy HH:mm:ss} UTC; emisión {emission}\nEmisor {actor.Name}; cuenta {actor.UserId}\nHuella de instantánea: {hash}\n" + Limits);
        sections[0] = sections[0] with { Fields = new[] { metadata }.Concat(sections[0].Fields).ToList() };
        var report = new ControlledRecordReport(laboratory, code + " / " + emission.ToString("N")[..12],
            Title(request.Kind), "Consulta, no liberación", "1.0", emission.ToString("N"), sections);
        var bytes = renderer.Render(report);
        await using (var db = await contexts.CreateDbContextAsync())
        {
            await using var tx = await db.Database.BeginTransactionAsync();
            var user = await RequireAsync(db, actor.UserId); // Recheck after rendering, before delivery.
            DocumentControlSupport.Audit(db, actor.UserId, DocumentControlSupport.Name(user), "EXPORT_INVENTORY_PDF",
                request.Kind == InventoryPdfKind.REAGENT ? nameof(Reagent) : "InventoryPdf", request.ReagentId ?? Guid.Empty,
                $"Tipo {request.Kind}; emisión {emission}; solicitud {JsonSerializer.Serialize(request)}; instantánea SHA-256 {hash}; PDF SHA-256 {Convert.ToHexString(SHA256.HashData(bytes))}");
            await db.SaveChangesAsync();
            await tx.CommitAsync();
        }
        return new(bytes, code + "_" + emission.ToString("N") + ".pdf", hash, report);
    }

    // Existing CSV layout remains unchanged; cached UI contents are explicitly identified, never called a consistent DB snapshot.
    public async Task LogLegacyCsvAsync(ClaimsPrincipal principal, string reportType, string csv)
    {
        if (reportType is not ("ALL" or "IN" or "OUT" or "ORDER" or "ACTIVE"))
            throw new DocumentWorkflowException("Seleccione una exportación de inventario válida.");
        var actor = await access.RequireAsync(principal, "Inventory", p => p.CanPrint);
        await using var db = await contexts.CreateDbContextAsync();
        await using var tx = await db.Database.BeginTransactionAsync();
        var user = await RequireAsync(db, actor.UserId);
        DocumentControlSupport.Audit(db, actor.UserId, DocumentControlSupport.Name(user), "EXPORT_INVENTORY_CSV",
            "InventoryCsv", Guid.Empty, $"Formato anterior {reportType}; contenido de consulta UI, no instantánea histórica certificada; CSV UTF-8 con BOM SHA-256 {Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes("\uFEFF"+csv)))}");
        await db.SaveChangesAsync(); await tx.CommitAsync();
    }

    private static async Task<QMSFlowDoc.Domain.Identity.ApplicationUser> RequireAsync(QmsDbContext db, Guid id)
    {
        var user = await DocumentControlSupport.PermissionAsync(db, id, "Inventory", p => p.CanPrint);
        if (user.LockoutEnabled && user.LockoutEnd > DateTimeOffset.UtcNow) throw new UnauthorizedAccessException("Cuenta bloqueada.");
        return user;
    }
    private static void Validate(InventoryPdfRequest r)
    {
        if (!Enum.IsDefined(r.Kind) || r.Search.Length > 500 || r.StockFilter is not ("all" or "active" or "low" or "order"))
            throw new DocumentWorkflowException("Informe o filtros no válidos; la búsqueda admite 500 caracteres.");
        var dated = r.Kind is InventoryPdfKind.IN or InventoryPdfKind.OUT;
        if (dated && (!r.From.HasValue || !r.To.HasValue || r.From > r.To || r.To == DateOnly.MaxValue))
            throw new DocumentWorkflowException("Indique un intervalo de fechas válido, con inicio anterior o igual al fin.");
        if (!dated && (r.From.HasValue || r.To.HasValue)) throw new DocumentWorkflowException("Ese informe no utiliza un intervalo de movimientos.");
        if (r.Kind == InventoryPdfKind.ACTIVE_AT_DATE ? !r.AtDate.HasValue || r.AtDate == DateOnly.MaxValue : r.AtDate.HasValue)
            throw new DocumentWorkflowException("Indique una fecha de consulta únicamente en Reactivos por fecha.");
        if (r.Kind == InventoryPdfKind.REAGENT ? !r.ReagentId.HasValue || r.ReagentId == Guid.Empty : r.ReagentId.HasValue)
            throw new DocumentWorkflowException("Indique un reactivo únicamente para su ficha individual.");
        if (r.Kind is not (InventoryPdfKind.CATALOG or InventoryPdfKind.ACTIVE_AT_DATE) && r.Search != "" || r.Kind != InventoryPdfKind.CATALOG && r.StockFilter != "all")
            throw new DocumentWorkflowException("Ese informe no admite la búsqueda o filtro de catálogo indicados.");
    }
    public const string Limits = "Copia de consulta de registros existentes. No aprueba compras, libera lotes, certifica disponibilidad clínica ni modifica cantidades/estados. Nombres, ubicaciones y metadatos son los actuales, no firmas o versiones históricas reconstruidas. No comprueba anexos ni acredita cualificación del proveedor. Valide modelos y custodia en el centro.";
    private static string Title(InventoryPdfKind kind) => kind switch
    {
        InventoryPdfKind.CATALOG => "Catálogo de reactivos y existencias",
        InventoryPdfKind.IN => "Entradas de inventario",
        InventoryPdfKind.OUT => "Salidas y residuos de inventario",
        InventoryPdfKind.ORDER => "Propuesta de reposición, no pedido aprobado",
        InventoryPdfKind.ACTIVE_AT_DATE => "Reactivos por fecha: referencias de consumo",
        InventoryPdfKind.REAGENT => "Ficha de reactivo, lotes y movimientos",
        _ => "Historial completo de movimientos"
    };

    private sealed class Builder(QmsDbContext db, DateTime capturedAt, IAuditIntegrityKeyProvider keys)
    {
        private readonly Dictionary<Guid, string> identities = new();
        private IQueryable<Reagent> Reagents() => db.Reagents.IgnoreQueryFilters().AsNoTracking()
            .Include(r => r.Supplier).Include(r => r.DefaultLocation).Include(r => r.Lots).ThenInclude(l => l.Location).AsSplitQuery();
        private static decimal Stock(Reagent r) => r.Lots.Where(l => l.AvailableQty > 0 && l.Status != LotStatus.CONSUMED).Sum(l => l.AvailableQty);
        public async Task<List<ControlledRecordSection>> BuildAsync(InventoryPdfRequest request)
        {
            if (request.Kind is InventoryPdfKind.IN or InventoryPdfKind.OUT or InventoryPdfKind.MOVEMENTS)
            {
                var query = db.InventoryMovements.IgnoreQueryFilters().AsNoTracking();
                if (request.Kind is InventoryPdfKind.IN or InventoryPdfKind.OUT)
                {
                    var start = LocalStartUtc(request.From!.Value); var end = LocalStartUtc(request.To!.Value.AddDays(1));
                    query = query.Where(m => m.MovedAt >= start && m.MovedAt < end);
                    query = request.Kind == InventoryPdfKind.IN ? query.Where(m => m.MovementType == InventoryMovementType.IN)
                        : query.Where(m => m.MovementType == InventoryMovementType.OUT || m.MovementType == InventoryMovementType.WASTE);
                }
                var movements = await query.OrderBy(m => m.MovedAt).ThenBy(m => m.Id).ToListAsync();
                var reagentIds = movements.Select(m => m.ReagentId).Distinct().ToList();
                var lotIds = movements.Where(m=>m.ReagentLotId.HasValue).Select(m=>m.ReagentLotId!.Value).Distinct().ToList();
                var reagents = await Reagents().Where(r => reagentIds.Contains(r.Id) || r.Lots.Any(l=>lotIds.Contains(l.Id))).ToListAsync();
                var range = request.Kind == InventoryPdfKind.MOVEMENTS ? "Toda la historia registrada, sin límite de 500 filas ni filtro del catálogo." :
                    $"Días locales {request.From:dd/MM/yyyy} a {request.To:dd/MM/yyyy}, ambos incluidos. Zona del servidor: {TimeZoneInfo.Local.Id}. Se filtran timestamps UTC por intervalo semiabierto [inicio, día siguiente al fin).";
                return new() { new("QMS-INV-MOV", Title(request.Kind), await MovementFieldsAsync(movements, reagents, range)) };
            }
            if (request.Kind == InventoryPdfKind.REAGENT)
            {
                var r = await Reagents().SingleOrDefaultAsync(r => r.Id == request.ReagentId) ?? throw new DocumentWorkflowException("No existe el reactivo seleccionado.");
                var lotIds = r.Lots.Select(l=>l.Id).ToList();
                var movements = await db.InventoryMovements.IgnoreQueryFilters().AsNoTracking().Where(m => m.ReagentId == r.Id || (m.ReagentLotId.HasValue && lotIds.Contains(m.ReagentLotId.Value)))
                    .OrderBy(m => m.MovedAt).ThenBy(m => m.Id).ToListAsync();
                var reagentIds = movements.Select(m=>m.ReagentId).Append(r.Id).Distinct().ToList();
                var movementLotIds = movements.Where(m=>m.ReagentLotId.HasValue).Select(m=>m.ReagentLotId!.Value).Distinct().ToList();
                var allReferenced = await Reagents().Where(x => reagentIds.Contains(x.Id) || x.Lots.Any(l=>movementLotIds.Contains(l.Id))).ToListAsync();
                return new()
                {
                    new("QMS-INV-FICHA", "Definición y situación actual", new[]{new ControlledRecordField("Reactivo de origen", ReagentText(r))}),
                    new("QMS-INV-LOTES", "Todos los lotes, incluidos consumidos y bloqueados", await LotFieldsAsync(r, r.Lots)),
                    new("QMS-INV-MOV", "Historia completa vinculada, no libro mayor certificado", await MovementFieldsAsync(movements, allReferenced, "Toda la historia del reactivo y sus lotes; no se ocultan vacíos, consumidos ni fuentes en papelera."))
                };
            }
            var rows = await Reagents().Where(r => !r.IsDeleted).OrderBy(r => r.InternalCode ?? r.Name).ThenBy(r => r.Id).ToListAsync();
            if (request.Kind == InventoryPdfKind.ACTIVE_AT_DATE) return await AtDateAsync(request, rows);
            if (request.Kind == InventoryPdfKind.CATALOG)
                rows = rows.Where(r => Match(r, request.Search) && (request.StockFilter == "all" || request.StockFilter == "active" && r.Status == ReagentStatus.ACTIVO ||
                    request.StockFilter == "low" && Stock(r) <= r.MinStock || request.StockFilter == "order" && Order(r))).ToList();
            else rows = rows.Where(Order).ToList();
            var fields = new List<ControlledRecordField>
            {
                new("Selección y reglas", $"Reactivos no situados en papelera; filas: {rows.Count}. Búsqueda {Text(request.Search)}; filtro {request.StockFilter}. Orden por código/nombre e ID.\nSaldo mostrado según la pantalla: suma de cantidades positivas en lotes no CONSUMED; incluye bloqueados, cuarentena o caducados y NO es stock utilizable clínicamente.\n" +
                    (request.Kind == InventoryPdfKind.ORDER ? "Propuesta: estado ACTIVO, saldo <= umbral de reorden y objetivo - saldo > 0. Cantidad sugerida = objetivo - saldo; no es orden de compra, aceptación de proveedor ni autorización de uso." : "El listado completo incluye todos los estados del reactivo, no solo ACTIVO. Los filtros de pantalla solo se aplican en el botón de listado filtrado."))
            };
            foreach (var r in rows)
            {
                fields.Add(new("Reactivo · " + (r.InternalCode ?? r.Name), ReagentText(r) + (request.Kind == InventoryPdfKind.ORDER ? $"\nCantidad sugerida para valorar: {Number(r.TargetStock - Stock(r))}; no pedido aprobado." : ""), true));
                foreach (var l in r.Lots.Where(l => l.AvailableQty > 0 && l.Status != LotStatus.CONSUMED).OrderBy(l => l.ExpiryDate).ThenBy(l => l.Id))
                    fields.Add(new("Lote con saldo · " + l.LotNumber, await LotTextAsync(l), true));
            }
            Empty(fields, rows.Count, "No hay reactivos que cumplan esta selección.");
            return new(){new("QMS-INV-CATALOGO", Title(request.Kind), fields)};
        }
        private async Task<List<ControlledRecordSection>> AtDateAsync(InventoryPdfRequest request, List<Reagent> rows)
        {
            var start = LocalStartUtc(request.AtDate!.Value); var end = LocalStartUtc(request.AtDate.Value.AddDays(1));
            var outs = await db.InventoryMovements.IgnoreQueryFilters().AsNoTracking().Where(m => m.MovementType == InventoryMovementType.OUT && m.MovedAt < end)
                .OrderByDescending(m => m.MovedAt).ThenBy(m => m.Id).ToListAsync();
            var fields = new List<ControlledRecordField>{new("Fecha y limitaciones de la consulta", $"Día local {request.AtDate:dd/MM/yyyy}; zona {TimeZoneInfo.Local.Id}; búsqueda {Text(request.Search)}.\nPor reactivo se muestran todos los lotes con OUT ese día o, si no hay OUT, la referencia del último OUT anterior. No se infiere uso el día seleccionado a partir de un consumo anterior. No reconstruye cantidad histórica, disponibilidad, liberación, cambios de estado, recepción ni aptitud clínica; los saldos y metadatos de lote son ACTUALES. No se suman movimientos de signo ambiguo para inventar un saldo histórico.")};
            var count = 0;
            foreach (var r in rows)
            {
                var lotIds = r.Lots.Select(l => l.Id).ToHashSet();
                var history = outs.Where(m => m.ReagentId == r.Id || m.ReagentLotId.HasValue && lotIds.Contains(m.ReagentLotId.Value)).ToList();
                var day = history.Where(m => m.MovedAt >= start).ToList();
                var selected = day.Count > 0 ? day : history.Take(1).ToList();
                if (selected.Count == 0)
                {
                    if (!ActiveMatch(r, null, request.Search)) continue;
                    fields.Add(new("Sin evidencia de consumo · " + r.Name, $"Reactivo ID {r.Id}; código {Text(r.InternalCode)}. No consta OUT anterior al final del día seleccionado; no se infiere lote activo ni cantidad cero histórica.", true)); count++; continue;
                }
                foreach (var group in selected.GroupBy(m => m.ReagentLotId))
                {
                    var l = r.Lots.FirstOrDefault(l => l.Id == group.Key);
                    if (!ActiveMatch(r, l, request.Search)) continue;
                    fields.Add(new("Referencia de consumo · " + r.Name, $"Reactivo ID {r.Id}; código {Text(r.InternalCode)}; fabricante {Text(r.Manufacturer)}\n" +
                        (day.Count > 0 ? "OUT registrado dentro del día seleccionado." : "Último OUT anterior: solo referencia previa, NO prueba de consumo ese día.") +
                        $"\nMovimientos de referencia: {string.Join("; ",group.Select(m=>$"ID {m.Id}; {Utc(m.MovedAt)}; cantidad firmada {Number(m.Qty)}"))}\n" +
                        (l == null ? $"Lote de referencia {group.Key}: sin identificación o no pertenece a este reactivo; investigar. No se sustituye por otro lote." : await LotTextAsync(l)), true)); count++;
                }
            }
            fields.Insert(1, new("Resultado de la selección", $"Referencias incluidas: {count}. No equivale a número de productos aptos o usados clínicamente."));
            Empty(fields, count, "No hay referencias que cumplan esta búsqueda.");
            return new(){new("QMS-INV-FECHA", "Referencias de consumo y metadatos actuales", fields)};
        }
        private async Task<List<ControlledRecordField>> MovementFieldsAsync(List<InventoryMovement> rows, List<Reagent> reagents, string scope)
        {
            var fields = new List<ControlledRecordField>{new("Alcance de movimientos", $"{scope}\nMovimientos: {rows.Count}. Cantidad firmada tal como está almacenada; el tipo no se utiliza para reescribir su signo. IN es entrada; salidas incluye OUT y WASTE; ajustes, transferencias y devoluciones permanecen en el historial completo. No se agregan magnitudes de productos con unidades no definidas.")};
            var lots = reagents.SelectMany(r => r.Lots).ToDictionary(l => l.Id);
            var attributed = await InventoryMovementAuditAttribution.ResolveAsync(db, keys, rows, lots);
            if (attributed.Count > 0)
                fields.Add(new("Origen del autor histórico", "«Según auditoría» indica una coincidencia única con un evento de la cadena autenticada. El autor no consta en el movimiento original y esta consulta no lo modifica."));
            foreach (var m in rows)
            {
                var r = reagents.FirstOrDefault(r => r.Id == m.ReagentId);
                var lot = m.ReagentLotId is { } lotId ? lots.GetValueOrDefault(lotId) : null;
                var author = attributed.TryGetValue(m.Id, out var audit)
                    ? $"Autor según auditoría: {await IdentityAsync(audit.UserId)}\nEvento de auditoría {audit.Id}"
                    : $"Autor registrado {await IdentityAsync(m.UserId)}";
                fields.Add(new("Movimiento · " + m.Id, $"Fecha {Utc(m.MovedAt)}; tipo {m.MovementType}; cantidad firmada {Number(m.Qty)}\nReactivo ID {m.ReagentId}; {r?.InternalCode} · {r?.Name}; papelera {(r==null?"Origen no localizado":Yes(r.IsDeleted))}\nLote ID {m.ReagentLotId?.ToString()??"No consta"}; número {Text(lot?.LotNumber)}\n{(lot!=null&&lot.ReagentId!=m.ReagentId?"ADVERTENCIA: lote vinculado a otro reactivo, revisar relación.\n":"")}{author}\nMotivo {Text(m.Reason)}\nReferencia tipo {Text(m.ReferenceType)}; ID {m.ReferenceId?.ToString()??"No consta"}\nNotas {Text(m.Notes)}", true));
            }
            Empty(fields, rows.Count, "No hay movimientos que cumplan esta selección."); return fields;
        }
        private async Task<List<ControlledRecordField>> LotFieldsAsync(Reagent r, IEnumerable<ReagentLot> lots)
        {
            var fields = new List<ControlledRecordField>{new("Alcance de lotes", $"Reactivo ID {r.Id}; {r.Lots.Count} lotes registrados. Incluye todo estado y cualquier cantidad; no se excluyen consumidos, saldo cero o negativo.")};
            foreach (var l in lots.OrderBy(l => l.ReceivedDate).ThenBy(l => l.Id)) fields.Add(new("Lote · " + l.LotNumber, await LotTextAsync(l), true));
            Empty(fields, r.Lots.Count, "No hay lotes registrados."); return fields;
        }
        private string ReagentText(Reagent r) => $"ID {r.Id}; nombre {Text(r.Name)}; código interno {Text(r.InternalCode)}; estado {r.Status}; papelera {Yes(r.IsDeleted)}\nFabricante {Text(r.Manufacturer)}; código fabricante {Text(r.ManufacturerCode)}; referencia {Text(r.Reference)}\nTipo {Text(r.ReagentType)}; clasificación {Text(r.Classification)}; fluorescencia {Text(r.Fluorescence)}\nProveedor ID {r.SupplierId?.ToString()??"No consta"}; nombre actual {Text(r.Supplier?.Name)}; papelera proveedor {(r.Supplier==null?"No consta":Yes(r.Supplier.IsDeleted))}. No se infiere cualificación por alcance.\nAlmacenamiento declarado {Text(r.StorageConditions)}; ubicación por defecto {Text(r.DefaultLocation?.Name)}; ID {r.DefaultLocationId}\nVida útil abierta configurada {r.OpenShelfLifeDays?.ToString()??"No consta"} días; ausencia no significa sin restricción.\nSaldo mostrado {Number(Stock(r))}; mínimo {Number(r.MinStock)}; objetivo {Number(r.TargetStock)}; umbral de reorden {Number(r.ReorderQty)}\nCreación {Utc(r.CreatedAt)}; actualización {Utc(r.UpdatedAt)}";
        private async Task<string> LotTextAsync(ReagentLot l)
        {
            var warnings = new List<string>();
            if (InventoryPdfCalendar.IsPastExpiry(l.ExpiryDate, capturedAt, TimeZoneInfo.Local)) warnings.Add("Caducidad de fabricante transcurrida.");
            if (InventoryPdfCalendar.IsPastExpiry(l.OpenExpiryDate, capturedAt, TimeZoneInfo.Local)) warnings.Add("Caducidad tras apertura transcurrida.");
            if (l.Status is not (LotStatus.RELEASED or LotStatus.IN_USE)) warnings.Add("Estado registrado no disponible para uso ordinario.");
            if (l.AvailableQty <= 0) warnings.Add("Saldo actual no positivo.");
            if (!l.ReleaseByUserId.HasValue || !l.ReleaseAt.HasValue) warnings.Add("Evidencia nominal/fecha de liberación incompleta; el estado por sí solo no la acredita.");
            return $"Lote ID {l.Id}; reactivo ID {l.ReagentId}; número {Text(l.LotNumber)}; estado registrado {l.Status}\nRecepción {Day(l.ReceivedDate)}; cantidad recibida {Number(l.ReceivedQty)}; saldo ACTUAL {Number(l.AvailableQty)}\nCaducidad fabricante {Day(l.ExpiryDate)}; apertura {Day(l.OpenedDate)}; caducidad abierta {Day(l.OpenExpiryDate)}\nUbicación actual {Text(l.Location?.Name)}; ID {l.LocationId}; panel ID {l.PanelId}\nLiberador registrado {await IdentityAsync(l.ReleaseByUserId)}; liberación {Utc(l.ReleaseAt)}; alta {Utc(l.CreatedAt)}\nAdvertencias de consulta: {(warnings.Count==0?"Sin advertencias calculadas; no certifica aptitud.":string.Join(" ",warnings))}";
        }
        private async Task<string> IdentityAsync(Guid? id)
        {
            if (!id.HasValue || id==Guid.Empty) return "No consta identidad.";
            if (identities.TryGetValue(id.Value, out var name)) return name;
            var u = await db.Users.AsNoTracking().Where(u => u.Id == id).Select(u => new{u.FullName,u.IsActive}).SingleOrDefaultAsync();
            name = $"cuenta ID {id}; " + (u==null?"No localizada":$"nombre actual {Text(u.FullName)}; activa {Yes(u.IsActive)}") + " (consulta actual, no firma histórica)";
            identities[id.Value] = name; return name;
        }
        private static bool Match(Reagent r, string s) => s=="" || new[]{r.Name,r.InternalCode,r.Manufacturer}.Any(v => v?.Contains(s,StringComparison.OrdinalIgnoreCase)==true);
        private static bool ActiveMatch(Reagent r, ReagentLot? l, string s) => string.IsNullOrWhiteSpace(s) || Match(r,s) || l?.LotNumber.Contains(s,StringComparison.OrdinalIgnoreCase)==true;
        private static bool Order(Reagent r) => r.Status==ReagentStatus.ACTIVO && Stock(r)<=r.ReorderQty && r.TargetStock-Stock(r)>0;
        private static DateTime LocalStartUtc(DateOnly day) => TimeZoneInfo.ConvertTimeToUtc(day.ToDateTime(TimeOnly.MinValue,DateTimeKind.Unspecified),TimeZoneInfo.Local);
        private static string Text(string? value) => string.IsNullOrWhiteSpace(value)?"No consta":value;
        private static string Yes(bool value) => value?"Sí":"No";
        private static string Number(decimal value) => value.ToString("0.############################",CultureInfo.GetCultureInfo("es-ES"));
        private static string Day(DateTime? value) => !value.HasValue || value.Value==default?"No consta":value.Value.ToString("dd/MM/yyyy");
        private static string Utc(DateTime? value) => !value.HasValue || value.Value==default?"No consta":value.Value.ToString("dd/MM/yyyy HH:mm:ss 'UTC'");
        private static void Empty(List<ControlledRecordField> fields, int count, string text) { if(count==0) fields.Add(new("Resultado",text)); }
    }
}

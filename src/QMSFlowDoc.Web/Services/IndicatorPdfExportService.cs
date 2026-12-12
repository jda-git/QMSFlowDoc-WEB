using System.Globalization;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using QMSFlowDoc.Application.Services.Documents;
using QMSFlowDoc.Domain.Entities;
using QMSFlowDoc.Infrastructure.Persistence;
using QMSFlowDoc.Infrastructure.Services.Documents;

namespace QMSFlowDoc.Web.Services;

public sealed record IndicatorPdfRequest(Guid? IndicatorId = null, string Search = "", string Period = "", string TargetFilter = "all");
public sealed record IndicatorPdfResult(byte[] Bytes, string FileName, string SnapshotHash, ControlledRecordReport Report);
public interface IIndicatorPdfRenderer { byte[] Render(ControlledRecordReport report); }
public sealed class IndicatorPdfRenderer : IIndicatorPdfRenderer
{
    public byte[] Render(ControlledRecordReport report) => new ControlledRecordPdfService().Create(report);
}

/// <summary>Read-only indicator snapshots, with stored values distinct from informational comparisons.</summary>
public sealed class IndicatorPdfExportService(IDbContextFactory<QmsDbContext> contexts,
    ControlledRecordAccessService access, IIndicatorPdfRenderer renderer)
{
    public const string Limits = "Copia de consulta: no aprueba, cierra, recalcula ni modifica el indicador. Los valores, periodo, tendencia, responsables y aprobación son los registrados; no se validan frente a datos primarios ni se infiere identidad o firma del texto libre. La comparación aritmética es informativa, no sustituye el cumplimiento almacenado ni la revisión del laboratorio. No se recalculan porcentajes, denominadores ni indicadores automáticos de otros módulos. Las referencias no incorporan anexos, contenido ni versiones históricas. Fechas de origen sin conversión ni zona inferida; emisión UTC. No certifica conformidad ISO ni es copia firmada/cifrada o custodiada automáticamente. Controle información personal/clínica de los textos y destinatarios.";

    public async Task<IndicatorPdfResult> ExportAsync(ClaimsPrincipal principal, IndicatorPdfRequest request)
    {
        request = Normalize(request); Validate(request);
        var actor = await access.RequireAsync(principal, "Quality", p => p.CanPrint);
        var captured = DateTime.UtcNow; var emission = Guid.NewGuid();
        List<ControlledRecordSection> sections; string laboratory; bool documentMetadata = false;
        await using (var db = await contexts.CreateDbContextAsync())
        {
            await using var tx = await db.Database.BeginTransactionAsync();
            await Require(db, actor.UserId, "Quality");
            laboratory = await db.SystemSettings.AsNoTracking().Where(x => x.Key == "Laboratory.OrganizationName").Select(x => x.Value).FirstOrDefaultAsync() ?? "QMSFlowDoc";
            var rows = await db.QualityIndicators.AsNoTracking().OrderByDescending(x => x.CreatedAt).ThenBy(x => x.Name).ThenBy(x => x.Id).ToListAsync();
            rows = Select(rows, request);
            if (request.IndicatorId.HasValue && rows.Count == 0) throw new DocumentWorkflowException("No existe el indicador seleccionado.");
            var references = rows.Where(x => x.EvidenceDocumentId.HasValue).Select(x => x.EvidenceDocumentId!.Value).Distinct().ToList();
            var documents = new Dictionary<Guid, DocumentLabel>();
            if (references.Count > 0)
            {
                try { await Require(db, actor.UserId, "Documents"); documentMetadata = true; }
                catch (DocumentWorkflowException) { /* Quality printing does not grant access to document metadata. */ }
                if (documentMetadata) documents = await db.Documents.IgnoreQueryFilters().AsNoTracking().Where(d => references.Contains(d.Id))
                    .Select(d => new DocumentLabel(d.Id, d.DocCode, d.Title, d.Status, d.IsDeleted)).ToDictionaryAsync(d => d.Id);
            }
            string Evidence(QualityIndicator i)
            {
                if (!i.EvidenceDocumentId.HasValue) return "No consta referencia documental.";
                var id = i.EvidenceDocumentId.Value;
                if (!documentMetadata) return $"Documento ID: {id}. Metadatos omitidos: requieren lectura e impresión vigentes de Documents. No se ha consultado su existencia ni contenido.";
                return documents.TryGetValue(id, out var d) ? $"Documento ID: {id}\nCódigo actual: {V(d.Code)}\nTítulo actual: {V(d.Title)}\nEstado actual: {d.Status}; papelera: {V(d.Deleted)}\nReferencia al catálogo actual, no versión histórica ni validación del archivo o de su firma." : $"Documento ID: {id}. No localizado en el catálogo consultado; no se infiere eliminación ni se sustituye la referencia.";
            }
            var fields = new List<ControlledRecordField> { new("Selección y alcance", $"Búsqueda nombre/área/periodo: {V(request.Search)}; periodo exacto (texto, no intervalo de fechas): {V(request.Period)}; cumplimiento almacenado: {request.TargetFilter}\nRegistros: {rows.Count}. Sin límite de filas; orden por alta descendente, nombre e ID. No se agregan valores de distintos indicadores/unidades ni se infiere una serie temporal. No se incluye auditoría global.") };
            if (request.IndicatorId.HasValue)
            {
                var i = rows.Single();
                fields.Add(new("Identificación y medida", $"ID: {i.Id}\nNombre: {V(i.Name)}\nÁrea/proceso: {V(i.Area)}\nPeriodo registrado: {V(i.Period)}\nAlta: {V(i.CreatedAt)}\nObjetivo: {V(i.TargetValue)}; regla almacenada: {V(i.TargetRule)}\nResultado: {V(i.ActualValue)}; unidad: {V(i.Unit)}\nCumplimiento almacenado: {V(i.MeetsTarget)}\n{Comparison(i)}\nTendencia declarada: {V(i.Trend)}"));
                fields.Add(new("Análisis y seguimiento", $"Análisis: {V(i.Analysis)}\nPlan de acción: {V(i.ActionPlan)}\nResponsable declarado (texto): {V(i.Responsible)}\nPlazo: {V(i.DueDate)}\nRevisión de eficacia: {V(i.EffectivenessReview)}\nFecha de revisión de eficacia: {V(i.EffectivenessReviewDate)}\nSeguimiento informativo: {FollowUp(i, DateOnly.FromDateTime(captured.ToLocalTime()))}\nUna revisión en texto libre no acredita por sí misma cierre, eficacia favorable ni verificación independiente."));
                fields.Add(new("Aprobación registrada", $"Nombre declarado: {V(i.ApprovedByName)}\nFecha registrada: {V(i.ApprovedAt)}\nNotas: {V(i.ApprovalNotes)}\nLa fecha/nombre no se presentan como aprobación nueva, firma digital o identidad autenticada. Campos incompletos no se rellenan automáticamente. La aprobación almacenada no fija una versión inmutable del indicador; esta copia no comprueba ediciones posteriores.", true));
                fields.Add(new("Referencia documental", Evidence(i), true));
            }
            else
            {
                foreach (var i in rows) fields.Add(new("Indicador · " + i.Id, $"Nombre: {V(i.Name)}; área: {V(i.Area)}\nPeriodo: {V(i.Period)}; alta: {V(i.CreatedAt)}\nObjetivo: {V(i.TargetValue)}; regla: {V(i.TargetRule)}; resultado: {V(i.ActualValue)}; unidad: {V(i.Unit)}\nCumplimiento almacenado: {V(i.MeetsTarget)}; tendencia declarada: {V(i.Trend)}\n{Comparison(i)}\nResponsable declarado: {V(i.Responsible)}; plazo: {V(i.DueDate)}\nSeguimiento informativo: {FollowUp(i, DateOnly.FromDateTime(captured.ToLocalTime()))}\nAprobación almacenada: {V(i.ApprovedByName)}; fecha: {V(i.ApprovedAt)}\nReferencia: {Evidence(i)}\nEl detalle de análisis, acción, eficacia y notas de aprobación está en la ficha individual.", true));
                if (rows.Count == 0) fields.Add(new("Resultado", "No hay indicadores con estos filtros."));
            }
            sections = new() { new(request.IndicatorId.HasValue ? "QMS-IND-FICHA" : "QMS-IND-LISTADO", request.IndicatorId.HasValue ? "Ficha y seguimiento del indicador" : "Indicadores seleccionados", fields) };
            await tx.CommitAsync();
        }
        var hash = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new { Schema = 1, request, captured, sections })));
        sections[0] = sections[0] with { Fields = new[] { new ControlledRecordField("Emisión y límites", $"Centro: {laboratory}\nConsulta: {captured:dd/MM/yyyy HH:mm:ss} UTC; emisión: {emission}\nEmisor actual: {actor.Name}; cuenta: {actor.UserId}\nHuella de instantánea SHA-256: {hash}\nZona del servidor para seguimiento: {TimeZoneInfo.Local.Id}\n{Limits}") }.Concat(sections[0].Fields).ToList() };
        var report = new ControlledRecordReport("QMSFlowDoc", "QMS-IND / " + emission.ToString("N")[..12], request.IndicatorId.HasValue ? "Ficha de indicador de calidad" : "Listado de indicadores de calidad", "Copia de consulta", "1.0", emission.ToString("N"), sections);
        var bytes = renderer.Render(report);
        await using (var db = await contexts.CreateDbContextAsync())
        {
            await using var tx = await db.Database.BeginTransactionAsync();
            var user = await Require(db, actor.UserId, "Quality");
            if (documentMetadata) await Require(db, actor.UserId, "Documents");
            DocumentControlSupport.Audit(db, actor.UserId, DocumentControlSupport.Name(user), "EXPORT_INDICATOR_PDF", request.IndicatorId.HasValue ? nameof(QualityIndicator) : "IndicatorPdf", request.IndicatorId ?? Guid.Empty,
                $"Emisión {emission}; solicitud {JsonSerializer.Serialize(request)}; consulta {captured:O}; instantánea SHA-256 {hash}; PDF SHA-256 {Convert.ToHexString(SHA256.HashData(bytes))}");
            await db.SaveChangesAsync(); await tx.CommitAsync();
        }
        return new(bytes, "QMS-IND_" + emission.ToString("N") + ".pdf", hash, report);
    }
    private sealed record DocumentLabel(Guid Id, string Code, string Title, DocumentStatus Status, bool Deleted);
    private static async Task<QMSFlowDoc.Domain.Identity.ApplicationUser> Require(QmsDbContext db, Guid id, string section)
    {
        var user = await DocumentControlSupport.PermissionAsync(db, id, section, p => p.CanPrint);
        if (user.LockoutEnabled && user.LockoutEnd > DateTimeOffset.UtcNow) throw new UnauthorizedAccessException("Cuenta bloqueada.");
        return user;
    }
    private static IndicatorPdfRequest Normalize(IndicatorPdfRequest q) => q with { Search = q.Search ?? "", Period = q.Period ?? "", TargetFilter = q.TargetFilter ?? "all" };
    private static void Validate(IndicatorPdfRequest q)
    {
        if (q.Search.Length > 500 || q.Period.Length > 500 || q.TargetFilter is not ("all" or "met" or "notmet") || q.IndicatorId == Guid.Empty || q.IndicatorId.HasValue && (q.Search != "" || q.Period != "" || q.TargetFilter != "all")) throw new DocumentWorkflowException("Seleccione un indicador o filtros válidos (máximo 500 caracteres por texto).");
    }
    public static List<QualityIndicator> Select(IEnumerable<QualityIndicator> rows, IndicatorPdfRequest query)
    {
        var q = Normalize(query); Validate(q);
        return rows.Where(i => (!q.IndicatorId.HasValue || i.Id == q.IndicatorId) && (string.IsNullOrWhiteSpace(q.Search) || new[] { i.Name, i.Area, i.Period }.Any(s => s.Contains(q.Search, StringComparison.OrdinalIgnoreCase))) &&
            (q.Period == "" || i.Period.Equals(q.Period, StringComparison.OrdinalIgnoreCase)) && (q.TargetFilter == "all" || i.MeetsTarget == (q.TargetFilter == "met")))
            .OrderByDescending(i => i.CreatedAt).ThenBy(i => i.Name, StringComparer.Ordinal).ThenBy(i => i.Id).ToList();
    }
    public static bool? Arithmetic(QualityIndicator i) => i.TargetRule switch { "Maximo" => i.ActualValue <= i.TargetValue, "Minimo" => i.ActualValue >= i.TargetValue, "Igual" => i.ActualValue == i.TargetValue, _ => null };
    public static string Comparison(QualityIndicator i)
    {
        var value = Arithmetic(i);
        return value.HasValue ? $"Comparación aritmética informativa: {V(value.Value)}; coincide con cumplimiento almacenado: {V(value.Value == i.MeetsTarget)}. No se actualiza el registro." : "Comparación aritmética no evaluable: regla desconocida o no informada. No se aplica una regla por defecto ni se actualiza el registro.";
    }
    public static string FollowUp(QualityIndicator i, DateOnly today)
    {
        if (i.MeetsTarget) return "Cumple declarado; no implica cierre de cualquier acción asociada.";
        if (!string.IsNullOrWhiteSpace(i.EffectivenessReview)) return i.EffectivenessReviewDate.HasValue ? "Texto y fecha de revisión de eficacia registrados; no se infiere eficacia favorable ni cierre formal." : "Texto de eficacia sin fecha registrada; seguimiento incompleto.";
        if (i.EffectivenessReviewDate.HasValue) return "Fecha de eficacia sin revisión en texto; seguimiento incompleto.";
        return i.DueDate.HasValue ? DateOnly.FromDateTime(i.DueDate.Value) < today ? $"Plazo vencido a {today:dd/MM/yyyy}, sin revisión de eficacia registrada." : $"Plazo no vencido a {today:dd/MM/yyyy}, sin revisión de eficacia registrada." : "Sin plazo ni revisión de eficacia registrados.";
    }
    private static string V(object? v) => v switch { null => "No consta", string s when string.IsNullOrWhiteSpace(s) => "No consta", DateTime d when d == DateTime.MinValue => "No consta (fecha sin informar)", DateTime d => d.ToString("dd/MM/yyyy HH:mm:ss", CultureInfo.InvariantCulture), bool b => b ? "Sí" : "No", _ => Convert.ToString(v, CultureInfo.InvariantCulture) ?? "No consta" };
}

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

public enum QualityPdfKind { NC_LIST, NC_DOSSIER, CAPA_RECORD }
public sealed record QualityPdfRequest(QualityPdfKind Kind, Guid? NCId = null, Guid? CapaId = null,
    string Search = "", string Status = "", string Severity = "");
public sealed record QualityPdfResult(byte[] Bytes, string FileName, string SnapshotHash, ControlledRecordReport Report);
public sealed record QualityCapaPdfOption(Guid Id, string Label);
public interface IQualityPdfRenderer { byte[] Render(ControlledRecordReport report); }
public sealed class QualityPdfRenderer : IQualityPdfRenderer
{
    public byte[] Render(ControlledRecordReport report) => new ControlledRecordPdfService().Create(report);
}

/// <summary>Read-only snapshots, with current authorization checked before capture and delivery.</summary>
public sealed class QualityPdfExportService(IDbContextFactory<QmsDbContext> contexts,
    ControlledRecordAccessService access, IQualityPdfRenderer renderer)
{
    public const string Limits = "Copia de consulta: no aprueba, cierra, verifica ni modifica registros. Los estados y el impacto en pacientes son valores declarados, no una nueva evaluación clínica. Fechas de origen sin conversión ni zona inferida; emisión en UTC. Nombres actuales no son firmas históricas. Referencias en texto no incorporan anexos ni versiones documentales. No se certifica conformidad ISO ni se verifica la cadena criptográfica con este PDF. Custodie según el procedimiento del centro; el texto libre puede contener información sensible.";

    public async Task<QualityPdfResult> ExportAsync(ClaimsPrincipal principal, QualityPdfRequest q)
    {
        q = q with { Search = q.Search ?? "", Status = q.Status ?? "", Severity = q.Severity ?? "" };
        Validate(q);
        var actor = await access.RequireAsync(principal, "Quality", p => p.CanPrint);
        var issued = DateTime.UtcNow; var emission = Guid.NewGuid();
        List<ControlledRecordSection> sections; string laboratory; bool historyIncluded = false;
        await using (var db = await contexts.CreateDbContextAsync())
        {
            await using var tx = await db.Database.BeginTransactionAsync();
            await RequireAsync(db, actor.UserId, "Quality");
            laboratory = await db.SystemSettings.AsNoTracking().Where(x => x.Key == "Laboratory.OrganizationName").Select(x => x.Value).FirstOrDefaultAsync() ?? "QMSFlowDoc";
            var builder = new Builder(db);
            if (q.Kind == QualityPdfKind.NC_LIST) sections = await builder.ListAsync(q);
            else
            {
                var nc = await db.Nonconformities.IgnoreQueryFilters().AsNoTracking().SingleOrDefaultAsync(x => x.Id == q.NCId)
                    ?? throw new DocumentWorkflowException("No existe la no conformidad seleccionada.");
                var actions = await db.CapaActions.IgnoreQueryFilters().AsNoTracking().Where(x => x.NCId == nc.Id && (!q.CapaId.HasValue || x.Id == q.CapaId))
                    .OrderBy(x => x.Id).ToListAsync();
                if (q.Kind == QualityPdfKind.CAPA_RECORD && actions.Count != 1)
                    throw new DocumentWorkflowException("La CAPA no pertenece a la no conformidad seleccionada.");
                sections = new() { new("QMS-NC-FICHA", q.Kind == QualityPdfKind.NC_DOSSIER ? "Expediente de no conformidad" : "Contexto de la CAPA", q.Kind == QualityPdfKind.NC_DOSSIER
                    ? await builder.NCFieldsAsync(nc) : new[] { new ControlledRecordField("No conformidad de origen", $"ID: {nc.Id}\nTítulo actual: {nc.Title}\nEstado registrado: {nc.Status}; en papelera: {V(nc.IsDeleted)}") }) };
                var fields = new List<ControlledRecordField> { new("Alcance", $"CAPA incluidas: {actions.Count}. Incluye canceladas y papelera. Orden por ID, no orden cronológico inferido.") };
                foreach (var c in actions) fields.Add(new("CAPA · " + c.Id, await builder.CapaAsync(c), true));
                if (actions.Count == 0) fields.Add(new("Resultado", "No constan acciones CAPA vinculadas."));
                sections.Add(new("QMS-NC-CAPA", "Acciones CAPA registradas", fields));
                try { await RequireAsync(db, actor.UserId, "Audit"); historyIncluded = true; }
                catch (DocumentWorkflowException) { /* Basic Quality export remains available without Audit permission. */ }
                if (historyIncluded)
                {
                    var ids = actions.Select(x => x.Id).ToList();
                    var events = await db.AuditLogs.AsNoTracking().Where(x =>
                        (q.Kind == QualityPdfKind.NC_DOSSIER && x.EntityType == nameof(Nonconformity) && x.EntityId == nc.Id) ||
                        (x.EntityType == nameof(CapaAction) && x.EntityId.HasValue && ids.Contains(x.EntityId.Value)))
                        .OrderBy(x => x.Timestamp).ThenBy(x => x.Id).ToListAsync();
                    var history = new List<ControlledRecordField> { new("Alcance del extracto", $"Eventos relacionados: {events.Count}; sin recorte de filas. Orden por fecha e ID, no reconstrucción de secuencia criptográfica. No incluye instantáneas antes/después ni auditoría global. Los nombres que siguen son los registrados en cada evento, no firmas verificadas.") };
                    foreach (var e in events) history.Add(new("Evento · " + e.Id, $"Fecha: {V(e.Timestamp)}\nAcción: {e.Action}; resultado: {V(e.Result)}\nEntidad: {e.EntityType} · {e.EntityId}\nActor registrado: {V(e.UserName)}; ID: {V(e.UserId)}\nDetalle: {V(e.Details)}\nMotivo: {V(e.Reason)}", true));
                    sections.Add(new("QMS-NC-AUD", "Extracto de auditoría relacionado", history));
                }
                else sections[0] = sections[0] with { Fields = sections[0].Fields.Append(new ControlledRecordField("Auditoría relacionada", "No incluida: requiere lectura e impresión vigentes en Auditoría. No se han consultado sus eventos.")).ToList() };
            }
            await tx.CommitAsync();
        }
        var hash = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new { Schema = 1, q, CapturedAt = issued.Ticks, sections })));
        sections[0] = sections[0] with { Fields = new[] { new ControlledRecordField("Emisión y alcance", $"Centro: {laboratory}\nConsulta: {issued:dd/MM/yyyy HH:mm:ss} UTC; emisión: {emission}\nEmisor actual: {actor.Name}; cuenta: {actor.UserId}\nHuella de instantánea SHA-256: {hash}\n{Limits}") }.Concat(sections[0].Fields).ToList() };
        var code = "QMS-NC-" + q.Kind;
        var report = new ControlledRecordReport("QMSFlowDoc", code + " / " + emission.ToString("N")[..12],
            q.Kind == QualityPdfKind.NC_LIST ? "Listado de no conformidades" : q.Kind == QualityPdfKind.NC_DOSSIER ? "Expediente de no conformidad y CAPA" : "Registro individual CAPA",
            "Copia de consulta", "1.0", emission.ToString("N"), sections);
        var bytes = renderer.Render(report);
        await using (var db = await contexts.CreateDbContextAsync())
        {
            await using var tx = await db.Database.BeginTransactionAsync();
            var current = await RequireAsync(db, actor.UserId, "Quality");
            if (historyIncluded) await RequireAsync(db, actor.UserId, "Audit");
            DocumentControlSupport.Audit(db, actor.UserId, DocumentControlSupport.Name(current), "EXPORT_QUALITY_PDF",
                q.Kind == QualityPdfKind.CAPA_RECORD ? nameof(CapaAction) : q.Kind == QualityPdfKind.NC_DOSSIER ? nameof(Nonconformity) : "QualityPdf",
                q.CapaId ?? q.NCId ?? Guid.Empty, $"Tipo {q.Kind}; origen NC {q.NCId}; emisión {emission}; filtros {JsonSerializer.Serialize(q)}; instantánea SHA-256 {hash}; PDF SHA-256 {Convert.ToHexString(SHA256.HashData(bytes))}");
            await db.SaveChangesAsync(); await tx.CommitAsync();
        }
        return new(bytes, code + "_" + emission.ToString("N") + ".pdf", hash, report);
    }

    public async Task<List<QualityCapaPdfOption>> ListCapaAsync(ClaimsPrincipal principal, Guid ncId)
    {
        var actor = await access.RequireAsync(principal, "Quality", p => p.CanPrint);
        await using var db = await contexts.CreateDbContextAsync();
        await RequireAsync(db, actor.UserId, "Quality");
        if (!await db.Nonconformities.IgnoreQueryFilters().AsNoTracking().AnyAsync(x => x.Id == ncId)) throw new DocumentWorkflowException("No existe la no conformidad.");
        var rows = await db.CapaActions.IgnoreQueryFilters().AsNoTracking().Where(x => x.NCId == ncId).OrderBy(x => x.Id).ToListAsync();
        await RequireAsync(db, actor.UserId, "Quality");
        return rows.Select(c => new QualityCapaPdfOption(c.Id, $"{c.ActionType} · {c.Status}{(c.IsDeleted ? " · Papelera" : "")} · {c.Id} · {(c.Description.Length > 80 ? c.Description[..80] + "…" : c.Description)}")).ToList();
    }

    private static async Task<QMSFlowDoc.Domain.Identity.ApplicationUser> RequireAsync(QmsDbContext db, Guid id, string section)
    {
        var user = await DocumentControlSupport.PermissionAsync(db, id, section, p => p.CanPrint);
        if (user.LockoutEnabled && user.LockoutEnd > DateTimeOffset.UtcNow) throw new UnauthorizedAccessException("Cuenta bloqueada.");
        return user;
    }
    private static void Validate(QualityPdfRequest q)
    {
        static bool Valid<T>(string s) where T : struct, Enum => s == "" || Enum.TryParse<T>(s, out var e) && Enum.IsDefined(e) && e.ToString() == s;
        if (!Enum.IsDefined(q.Kind) || q.Search.Length > 500 || !Valid<NCStatus>(q.Status) || !Valid<NCSeverity>(q.Severity)) throw new DocumentWorkflowException("Tipo o filtros no válidos; búsqueda máxima de 500 caracteres.");
        if (q.Kind == QualityPdfKind.NC_LIST ? q.NCId.HasValue || q.CapaId.HasValue : !q.NCId.HasValue || q.NCId == Guid.Empty || q.Search != "" || q.Status != "" || q.Severity != "") throw new DocumentWorkflowException("Seleccione el ámbito correcto del informe.");
        if (q.Kind == QualityPdfKind.CAPA_RECORD ? !q.CapaId.HasValue || q.CapaId == Guid.Empty : q.CapaId.HasValue) throw new DocumentWorkflowException("Seleccione una CAPA únicamente para su registro individual.");
    }
    private static string V(object? value) => value switch { null => "No consta", string s when string.IsNullOrWhiteSpace(s) => "No consta", DateTime d => d.ToString("dd/MM/yyyy HH:mm:ss", CultureInfo.InvariantCulture), bool b => b ? "Sí" : "No", _ => Convert.ToString(value, CultureInfo.InvariantCulture) ?? "No consta" };
    private sealed class Builder(QmsDbContext db)
    {
        private async Task<string> Person(Guid? id)
        {
            if (!id.HasValue) return "No consta";
            var u = await db.Users.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id);
            return id + " · " + (u == null ? "Cuenta no localizada" : DocumentControlSupport.Name(u) + " (nombre actual)");
        }
        public async Task<List<ControlledRecordSection>> ListAsync(QualityPdfRequest q)
        {
            var rows = (await db.Nonconformities.AsNoTracking().Where(x => !x.IsDeleted).OrderByDescending(x => x.DetectedAt).ThenBy(x => x.Id).ToListAsync())
                .Where(x => (string.IsNullOrWhiteSpace(q.Search) || x.Title.Contains(q.Search, StringComparison.OrdinalIgnoreCase) || (x.Origin ?? "").Contains(q.Search, StringComparison.OrdinalIgnoreCase)) && (q.Status == "" || x.Status.ToString() == q.Status) && (q.Severity == "" || x.Severity.ToString() == q.Severity)).ToList();
            var fields = new List<ControlledRecordField> { new("Selección", $"Búsqueda título/origen: {V(q.Search)}; estado: {V(q.Status)}; gravedad: {V(q.Severity)}. Registros: {rows.Count}. Excluye papelera. Orden por detección descendente e ID; sin límite de filas. No incluye descripción completa, CAPA ni auditoría; abra el expediente para su detalle.") };
            foreach (var n in rows) fields.Add(new("NC · " + n.Id, $"Título: {n.Title}\nDetectada: {V(n.DetectedAt)}; vence: {V(n.DueDate)}\nOrigen: {V(n.Origin)}\nEstado: {n.Status}; gravedad: {n.Severity}; impacto en pacientes declarado: {V(n.ImpactPatient)}", true));
            if (rows.Count == 0) fields.Add(new("Resultado", "No hay no conformidades con estos filtros."));
            return new() { new("QMS-NC-LISTADO", "No conformidades seleccionadas", fields) };
        }
        public async Task<IReadOnlyList<ControlledRecordField>> NCFieldsAsync(Nonconformity n) => new[] {
            new ControlledRecordField("Identificación y situación", $"ID: {n.Id}\nTítulo: {n.Title}\nDetectada: {V(n.DetectedAt)}\nRegistrada por: {await Person(n.DetectedByUserId)}\nEstado: {n.Status}; gravedad: {n.Severity}\nImpacto en pacientes declarado: {V(n.ImpactPatient)}\nOrigen (texto, no vínculo verificado): {V(n.Origin)}\nVencimiento: {V(n.DueDate)}\nÚltima actualización almacenada: {V(n.UpdatedAt)}"),
            new ControlledRecordField("Descripción, contención y causa", $"Descripción: {V(n.Description)}\nContención: {V(n.Containment)}\nAnálisis de causa: {V(n.RootCauseAnalysis)}"),
            new ControlledRecordField("Cierre y conservación", $"Cierre registrado: {V(n.ClosedAt)}\nActor de cierre: {await Person(n.ClosedByUserId)}\nPapelera: {V(n.IsDeleted)}; fecha: {V(n.DeletedAt)}\nActor de eliminación lógica: {await Person(n.DeletedByUserId)}\nUn estado CLOSED sin fecha/actor no acredita por sí mismo el cierre documentado.") };
        public async Task<string> CapaAsync(CapaAction c) => $"ID: {c.Id}; NC de origen: {V(c.NCId)}\nTipo: {c.ActionType}; estado: {c.Status}\nDescripción: {V(c.Description)}\nResponsable: {await Person(c.OwnerUserId)}\nVencimiento: {V(c.DueDate)}\nFinalización registrada: {V(c.CompletedAt)}\nActor de finalización/cierre registrado: {await Person(c.ClosedByUserId)}\nEficacia y notas almacenadas: {V(c.EffectivenessCheck)}\nPapelera: {V(c.IsDeleted)}; fecha: {V(c.DeletedAt)}\nActor de eliminación lógica: {await Person(c.DeletedByUserId)}\nEl modelo no dispone de campos separados de fecha e identidad del verificador. No se deducen de CompletedAt ni ClosedByUserId; el texto de eficacia y los eventos relacionados, si están autorizados, son evidencias distintas. No se infiere independencia de la verificación.";
    }
}

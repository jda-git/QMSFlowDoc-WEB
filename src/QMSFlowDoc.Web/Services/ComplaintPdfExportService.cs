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

public enum ComplaintPdfKind { LIST, DOSSIER, ACTION }
public sealed record ComplaintPdfRequest(ComplaintPdfKind Kind, Guid? ComplaintId = null, Guid? ActionId = null, string Search = "");
public sealed record ComplaintPdfResult(byte[] Bytes, string FileName, string SnapshotHash, ControlledRecordReport Report);
public interface IComplaintPdfRenderer { byte[] Render(ControlledRecordReport report); }
public sealed class ComplaintPdfRenderer : IComplaintPdfRenderer
{
    public byte[] Render(ControlledRecordReport report) => new ControlledRecordPdfService().Create(report);
}

/// <summary>Explicit, read-only complaint snapshots. No NC, file or identity entity is serialized.</summary>
public sealed class ComplaintPdfExportService(IDbContextFactory<QmsDbContext> contexts,
    ControlledRecordAccessService access, IComplaintPdfRenderer renderer)
{
    public const string Limits = "Copia de consulta: no valida, resuelve, cierra ni verifica la queja o sus acciones. Estados, fundamentación e impacto son valores declarados y pueden proceder de valores por defecto; no constituyen una evaluación nueva. Fechas de origen sin conversión ni zona inferida; emisión en UTC. Nombres actuales y nombres escritos en texto no equivalen a firmas o identidades verificadas. Referencias a NC, archivos o comunicaciones no incorporan ni validan su contenido. No se certifica conformidad ISO ni se verifica la cadena criptográfica con este PDF. El texto puede contener datos personales o clínicos: controle destinatarios, descargas y custodia.";

    public async Task<ComplaintPdfResult> ExportAsync(ClaimsPrincipal principal, ComplaintPdfRequest q)
    {
        q = q with { Search = q.Search ?? "" };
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
            if (q.Kind == ComplaintPdfKind.LIST) sections = await builder.ListAsync(q.Search);
            else
            {
                var complaint = await db.Complaints.IgnoreQueryFilters().AsNoTracking().SingleOrDefaultAsync(x => x.Id == q.ComplaintId)
                    ?? throw new DocumentWorkflowException("No existe la queja o reclamación seleccionada.");
                var actions = await db.ComplaintActions.AsNoTracking().Where(x => x.ComplaintId == complaint.Id && (!q.ActionId.HasValue || x.Id == q.ActionId))
                    .OrderBy(x => x.Id).ToListAsync();
                if (q.Kind == ComplaintPdfKind.ACTION && actions.Count != 1)
                    throw new DocumentWorkflowException("La acción no pertenece a la queja o reclamación seleccionada.");
                sections = new() { new("QMS-QUEJA-FICHA", q.Kind == ComplaintPdfKind.DOSSIER ? "Expediente de queja o reclamación" : "Contexto de la acción",
                    q.Kind == ComplaintPdfKind.DOSSIER ? await builder.ComplaintAsync(complaint) : new[] {
                        new ControlledRecordField("Queja de origen", $"ID: {complaint.Id}\nFecha registrada: {V(complaint.Date)}\nEstado registrado: {complaint.Status}; papelera: {V(complaint.IsDeleted)}\nNo se incluyen reclamante, descripción completa, investigación ni otras acciones de la queja.") }) };
                var fields = new List<ControlledRecordField> { new("Alcance de las acciones", $"Acciones incluidas: {actions.Count}. Todos los estados almacenados; orden por ID, no cronología inferida. El modelo de acciones no contiene fecha de alta, actor/fecha de verificación ni eliminación lógica; no se reconstruyen actuaciones borradas físicamente.") };
                foreach (var action in actions) fields.Add(new("Acción · " + action.Id, await builder.ActionAsync(action), true));
                if (actions.Count == 0) fields.Add(new("Resultado", "No constan acciones estructuradas vinculadas; la medida correctiva en texto libre se muestra aparte en el expediente."));
                sections.Add(new("QMS-QUEJA-ACCIONES", "Acciones estructuradas registradas", fields));
                try { await RequireAsync(db, actor.UserId, "Audit"); historyIncluded = true; }
                catch (DocumentWorkflowException) { /* A basic complaint export does not grant access to Audit. */ }
                if (historyIncluded)
                {
                    var ids = actions.Select(x => x.Id).ToList();
                    var events = await db.AuditLogs.AsNoTracking().Where(x =>
                        (q.Kind == ComplaintPdfKind.DOSSIER && x.EntityType == nameof(Complaint) && x.EntityId == complaint.Id) ||
                        (x.EntityType == nameof(ComplaintAction) && x.EntityId.HasValue && ids.Contains(x.EntityId.Value)))
                        .OrderBy(x => x.Timestamp).ThenBy(x => x.Id).ToListAsync();
                    var history = new List<ControlledRecordField> { new("Alcance del extracto", $"Eventos relacionados: {events.Count}; sin recorte de filas. Orden por fecha e ID, no reconstrucción de secuencia criptográfica. No incluye instantáneas antes/después, eventos de NC vinculadas ni auditoría global. Los nombres son los registrados en cada evento, no firmas verificadas. La exportación actual se registra después de capturar esta instantánea.") };
                    foreach (var e in events) history.Add(new("Evento · " + e.Id, $"Fecha: {V(e.Timestamp)}\nAcción: {e.Action}; resultado: {V(e.Result)}\nEntidad: {e.EntityType} · {e.EntityId}\nActor registrado: {V(e.UserName)}; ID: {V(e.UserId)}\nDetalle: {V(e.Details)}\nMotivo: {V(e.Reason)}", true));
                    sections.Add(new("QMS-QUEJA-AUD", "Extracto de auditoría relacionado", history));
                }
                else sections[0] = sections[0] with { Fields = sections[0].Fields.Append(new ControlledRecordField("Auditoría relacionada", "No incluida: requiere lectura e impresión vigentes en Auditoría. No se han consultado sus eventos ni su recuento.")).ToList() };
            }
            await tx.CommitAsync();
        }
        var hash = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new { Schema = 1, q, CapturedAt = issued.Ticks, sections })));
        sections[0] = sections[0] with { Fields = new[] { new ControlledRecordField("Emisión y alcance", $"Centro: {laboratory}\nConsulta: {issued:dd/MM/yyyy HH:mm:ss} UTC; emisión: {emission}\nEmisor actual: {actor.Name}; cuenta: {actor.UserId}\nHuella de instantánea SHA-256: {hash}\n{Limits}") }.Concat(sections[0].Fields).ToList() };
        var code = "QMS-QUEJA-" + q.Kind;
        var report = new ControlledRecordReport("QMSFlowDoc", code + " / " + emission.ToString("N")[..12],
            q.Kind == ComplaintPdfKind.LIST ? "Listado de quejas y reclamaciones" : q.Kind == ComplaintPdfKind.DOSSIER ? "Expediente de queja o reclamación" : "Acción de queja o reclamación",
            "Copia de consulta", "1.0", emission.ToString("N"), sections);
        var bytes = renderer.Render(report);
        await using (var db = await contexts.CreateDbContextAsync())
        {
            await using var tx = await db.Database.BeginTransactionAsync();
            var current = await RequireAsync(db, actor.UserId, "Quality");
            if (historyIncluded) await RequireAsync(db, actor.UserId, "Audit");
            DocumentControlSupport.Audit(db, actor.UserId, DocumentControlSupport.Name(current), "EXPORT_COMPLAINT_PDF",
                q.Kind == ComplaintPdfKind.ACTION ? nameof(ComplaintAction) : q.Kind == ComplaintPdfKind.DOSSIER ? nameof(Complaint) : "ComplaintPdf",
                q.ActionId ?? q.ComplaintId ?? Guid.Empty, $"Tipo {q.Kind}; origen queja {q.ComplaintId}; emisión {emission}; solicitud {JsonSerializer.Serialize(q)}; instantánea SHA-256 {hash}; PDF SHA-256 {Convert.ToHexString(SHA256.HashData(bytes))}");
            await db.SaveChangesAsync(); await tx.CommitAsync();
        }
        return new(bytes, code + "_" + emission.ToString("N") + ".pdf", hash, report);
    }

    private static async Task<QMSFlowDoc.Domain.Identity.ApplicationUser> RequireAsync(QmsDbContext db, Guid id, string section)
    {
        var user = await DocumentControlSupport.PermissionAsync(db, id, section, p => p.CanPrint);
        if (user.LockoutEnabled && user.LockoutEnd > DateTimeOffset.UtcNow) throw new UnauthorizedAccessException("Cuenta bloqueada.");
        return user;
    }
    private static void Validate(ComplaintPdfRequest q)
    {
        if (!Enum.IsDefined(q.Kind) || q.Search.Length > 500) throw new DocumentWorkflowException("Tipo de informe no válido o búsqueda de más de 500 caracteres.");
        if (q.Kind == ComplaintPdfKind.LIST ? q.ComplaintId.HasValue || q.ActionId.HasValue : !q.ComplaintId.HasValue || q.ComplaintId == Guid.Empty || q.Search != "")
            throw new DocumentWorkflowException("Seleccione el ámbito correcto del informe de quejas.");
        if (q.Kind == ComplaintPdfKind.ACTION ? !q.ActionId.HasValue || q.ActionId == Guid.Empty : q.ActionId.HasValue)
            throw new DocumentWorkflowException("Seleccione una acción únicamente para su ficha individual.");
    }
    private static string V(object? value) => value switch {
        null => "No consta", string s when string.IsNullOrWhiteSpace(s) => "No consta", DateTime d when d == DateTime.MinValue => "No consta (fecha sin informar)",
        DateTime d => d.ToString("dd/MM/yyyy HH:mm:ss", CultureInfo.InvariantCulture), bool b => b ? "Sí" : "No", _ => Convert.ToString(value, CultureInfo.InvariantCulture) ?? "No consta" };
    private sealed class Builder(QmsDbContext db)
    {
        private async Task<string> Person(Guid? id)
        {
            if (!id.HasValue) return "No consta";
            var u = await db.Users.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id);
            return id + " · " + (u == null ? "Cuenta no localizada" : DocumentControlSupport.Name(u) + " (nombre actual)");
        }
        public async Task<List<ControlledRecordSection>> ListAsync(string search)
        {
            var rows = (await db.Complaints.AsNoTracking().Where(x => !x.IsDeleted).OrderByDescending(x => x.Date).ThenBy(x => x.Id).ToListAsync())
                .Where(x => string.IsNullOrWhiteSpace(search) || x.Source.Contains(search, StringComparison.OrdinalIgnoreCase) || x.Description.Contains(search, StringComparison.OrdinalIgnoreCase)).ToList();
            var fields = new List<ControlledRecordField> { new("Selección", $"Búsqueda en fuente/reclamante y descripción: {V(search)}. Registros: {rows.Count}. Excluye papelera; orden por fecha descendente e ID; sin límite de filas. No incluye el detalle completo, acciones ni auditoría de cada expediente.") };
            foreach (var c in rows) fields.Add(new("Queja · " + c.Id, $"Fecha registrada: {V(c.Date)}\nFuente/reclamante: {V(c.Source)}\nCategoría: {c.Category}; estado: {c.Status}\nDescripción registrada: {V(c.Description)}", true));
            if (rows.Count == 0) fields.Add(new("Resultado", "No hay quejas o reclamaciones con esta búsqueda."));
            return new() { new("QMS-QUEJA-LISTADO", "Quejas y reclamaciones seleccionadas", fields) };
        }
        public async Task<IReadOnlyList<ControlledRecordField>> ComplaintAsync(Complaint c) => new[] {
            new ControlledRecordField("Identificación, recepción y situación", $"ID: {c.Id}\nFecha registrada: {V(c.Date)}\nFuente/reclamante: {V(c.Source)}\nTipo de reclamante declarado: {c.ClaimantType}\nCategoría: {c.Category}; estado: {c.Status}\nFundamentada (indicador almacenado): {V(c.IsSubstantiated)}\nRecepción: {V(c.ReceiptDate)}; método: {V(c.ReceiptMethod)}\nImpacto clínico declarado: {c.ClinicalImpact}\nNC referenciada (solo ID): {V(c.RelatedNCId)}. No se consulta ni incorpora la NC."),
            new ControlledRecordField("Descripción, investigación y resolución", $"Descripción: {V(c.Description)}\nResultado de investigación: {V(c.InvestigationResult)}\nMedida correctiva (texto libre, no sustituye las acciones estructuradas): {V(c.CorrectiveAction)}\nEvidencia/comunicación de resolución (texto registrado, sin comprobar entrega ni adjuntos): {V(c.ResolutionEvidence)}"),
            new ControlledRecordField("Eficacia registrada", $"Fecha: {V(c.EffectivenessDate)}\nVerificador declarado (texto libre, no cuenta autenticada): {V(c.EffectivenessVerifiedBy)}\nNotas: {V(c.EffectivenessNotes)}\nNo se infieren identidad, firma, independencia ni resultado favorable a partir de estos campos."),
            new ControlledRecordField("Cierre y conservación", $"Cierre registrado: {V(c.ClosedAt)}\nActor de cierre: {await Person(c.ClosedByUserId)}\nPapelera: {V(c.IsDeleted)}; fecha: {V(c.DeletedAt)}\nActor de eliminación lógica: {await Person(c.DeletedByUserId)}\nEl estado CLOSED no sustituye la evidencia de cierre ni acredita por sí mismo respuesta al reclamante.") };
        public async Task<string> ActionAsync(ComplaintAction a) => $"ID: {a.Id}; queja de origen: {a.ComplaintId}\nTipo: {a.ActionType}; estado: {a.Status}\nDescripción: {V(a.Description)}\nResponsable: {await Person(a.OwnerUserId)}\nVencimiento: {V(a.DueDate)}\nFinalización registrada: {V(a.CompletedDate)}\nEl estado VERIFIED no aporta por sí mismo fecha/identidad de verificación: el modelo de esta acción no las guarda. Responsable asignado no equivale a ejecutor o verificador ni se presume su independencia.";
    }
}

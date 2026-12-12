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

public sealed record ManagementReviewPdfResult(byte[] Bytes, string FileName, string SnapshotHash, ControlledRecordReport Report);
public interface IManagementReviewPdfRenderer { byte[] Render(ControlledRecordReport report); }
public sealed class ManagementReviewPdfRenderer : IManagementReviewPdfRenderer
{
    public byte[] Render(ControlledRecordReport report) => new ControlledRecordPdfService().Create(report);
}

/// <summary>Copies only stored review data, never a live dashboard presented as historical meeting evidence.</summary>
public sealed class ManagementReviewPdfExportService(IDbContextFactory<QmsDbContext> contexts, ControlledRecordAccessService access, IManagementReviewPdfRenderer renderer)
{
    public const string Limits = "Copia de consulta: no celebra, aprueba ni cierra revisiones o acciones. Participantes, responsables, eficacia y aprobación son textos/datos registrados, no firmas, identidades o asistencia verificadas. Una fecha/texto no acredita eficacia favorable o cierre formal; no existe aquí una versión aprobada inmutable ni se comprueban ediciones posteriores. No se incorpora el panel actual, datos primarios, anexos, versiones documentales ni auditoría global, ni se reconstruye información histórica. Fechas de origen sin conversión ni zona inferida; emisión UTC. No certifica conformidad ISO ni es archivo firmado, cifrado o archivado automáticamente. Controle contenido sensible y destinatarios.";
    public async Task<ManagementReviewPdfResult> ExportAsync(ClaimsPrincipal principal, Guid? reviewId = null)
    {
        if (reviewId == Guid.Empty) throw new DocumentWorkflowException("Seleccione una revisión válida.");
        var actor = await access.RequireAsync(principal, "Quality", p => p.CanPrint);
        var captured = DateTime.UtcNow; var emission = Guid.NewGuid();
        List<ControlledRecordSection> sections; string laboratory; bool documentMetadata = false;
        await using (var db = await contexts.CreateDbContextAsync())
        {
            await using var tx = await db.Database.BeginTransactionAsync();
            await Require(db, actor.UserId, "Quality");
            laboratory = await db.SystemSettings.AsNoTracking().Where(s => s.Key == "Laboratory.OrganizationName").Select(s => s.Value).FirstOrDefaultAsync() ?? "QMSFlowDoc";
            var query = db.ManagementReviews.AsNoTracking(); if (reviewId.HasValue) query = query.Where(r => r.Id == reviewId);
            var rows = await query.OrderByDescending(r => r.ReviewDate).ThenBy(r => r.Id).ToListAsync();
            if (reviewId.HasValue && rows.Count != 1) throw new DocumentWorkflowException("No existe la revisión por dirección seleccionada.");
            var ids = rows.Where(r => r.MinutesDocumentId.HasValue).Select(r => r.MinutesDocumentId!.Value).Distinct().ToList();
            var documents = new Dictionary<Guid, DocumentLabel>();
            if (ids.Count > 0)
            {
                try { await Require(db, actor.UserId, "Documents"); documentMetadata = true; }
                catch (DocumentWorkflowException) { /* Basic Quality copies must not disclose document metadata. */ }
                if (documentMetadata) documents = await db.Documents.IgnoreQueryFilters().AsNoTracking().Where(d => ids.Contains(d.Id)).Select(d => new DocumentLabel(d.Id, d.DocCode, d.Title, d.Status, d.IsDeleted)).ToDictionaryAsync(d => d.Id);
            }
            string Reference(ManagementReview r)
            {
                if (!r.MinutesDocumentId.HasValue) return "No consta referencia documental al acta.";
                var id = r.MinutesDocumentId.Value;
                if (!documentMetadata) return $"Documento ID: {id}. Metadatos omitidos: requieren lectura e impresión vigentes de Documents; no se consulta existencia ni contenido.";
                return documents.TryGetValue(id, out var d) ? $"Documento ID: {id}\nCódigo actual: {V(d.Code)}; título actual: {V(d.Title)}\nEstado actual: {d.Status}; papelera: {V(d.Deleted)}\nReferencia al catálogo actual, no versión histórica ni comprobación del archivo/firma." : $"Documento ID: {id}. No localizado en el catálogo consultado; no se sustituye ni se infiere eliminación.";
            }
            var fields = new List<ControlledRecordField>();
            if (reviewId.HasValue)
            {
                var r = rows.Single();
                fields.Add(new("Identificación, participantes y agenda", $"ID: {r.Id}\nFecha registrada de revisión: {V(r.ReviewDate)}\nParticipantes declarados: {V(r.Participants)}\nAgenda guardada: {V(r.Agenda)}"));
                fields.Add(new("Entradas de la revisión registradas", $"Seguimiento de acciones previas: {V(r.PreviousActionsReview)}\nCambios que afectan al SGC: {V(r.ChangesAffectingQms)}\nNecesidades de recursos: {V(r.ResourceNeeds)}\nRevisión de indicadores de calidad: {V(r.QualityIndicatorsReview)}\nDesempeño de proveedores externos: {V(r.ExternalProviderPerformance)}\nSon textos guardados: no se consultan ni actualizan indicadores, riesgos, auditorías, proveedores o el panel actual."));
                fields.Add(new("Resumen, decisiones y oportunidades", $"Resumen: {V(r.Summary)}\nDecisiones y conclusiones: {V(r.Decisions)}\nOportunidades de mejora: {V(r.ImprovementOpportunities)}"));
                fields.Add(new("Acciones y seguimiento guardados", $"Acciones acordadas (texto libre): {V(r.Actions)}\nResponsable declarado: {V(r.ActionOwner)}\nPlazo: {V(r.ActionDueDate)}\nSeguimiento/revisión de eficacia: {V(r.EffectivenessReview)}\nEl modelo no guarda una lista de acciones con estados, fecha de cierre, fecha/actor de verificación de eficacia. El texto de eficacia no acredita cierre formal ni resultado favorable."));
                fields.Add(new("Aprobación registrada y referencia documental", $"Nombre declarado: {V(r.ApprovedByName)}\nFecha registrada: {V(r.ApprovedAt)}\nNotas: {V(r.ApprovalNotes)}\nReferencia: {Reference(r)}\nNo se infiere aprobación nueva o vigente de una versión determinada ni firma digital.", true));
            }
            else
            {
                fields.Add(new("Selección", $"Todas las revisiones guardadas; registros: {rows.Count}. Sin límite de filas, orden por fecha registrada descendente e ID. Sin filtros por aprobación o seguimiento; valores de fecha no informados se conservan explícitos. No se asigna estado de cierre a partir de campos de texto."));
                foreach (var r in rows) fields.Add(new("Revisión · " + r.Id, $"Fecha registrada: {V(r.ReviewDate)}\nParticipantes declarados: {V(r.Participants)}\nResumen: {V(r.Summary)}\nResponsable de acciones: {V(r.ActionOwner)}; plazo: {V(r.ActionDueDate)}\nSeguimiento de eficacia: {(string.IsNullOrWhiteSpace(r.EffectivenessReview) ? "Sin texto registrado" : "Texto registrado, no cierre confirmado")}\nAprobación declarada: {V(r.ApprovedByName)}; fecha: {V(r.ApprovedAt)}\nReferencia: {Reference(r)}\nAgenda, entradas, decisiones, oportunidades, acciones, eficacia y notas completos en el acta individual.", true));
                if (rows.Count == 0) fields.Add(new("Resultado", "No constan revisiones por dirección guardadas; no se infiere que se haya cumplido su periodicidad o cobertura."));
            }
            sections = new() { new(reviewId.HasValue ? "QMS-RD-ACTA" : "QMS-RD-LISTADO", reviewId.HasValue ? "Revisión por dirección registrada" : "Revisiones por dirección seleccionadas", fields) };
            await tx.CommitAsync();
        }
        var hash = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new { Schema = 1, reviewId, captured, sections })));
        sections[0] = sections[0] with { Fields = new[] { new ControlledRecordField("Emisión y límites", $"Centro: {laboratory}\nConsulta: {captured:dd/MM/yyyy HH:mm:ss} UTC; emisión: {emission}\nEmisor actual: {actor.Name}; cuenta: {actor.UserId}\nHuella de instantánea SHA-256: {hash}\n{Limits}") }.Concat(sections[0].Fields).ToList() };
        var report = new ControlledRecordReport("QMSFlowDoc", "QMS-RD / " + emission.ToString("N")[..12], reviewId.HasValue ? "Acta de revisión por dirección · copia de consulta" : "Listado de revisiones por dirección", "Copia de consulta", "1.0", emission.ToString("N"), sections);
        var bytes = renderer.Render(report);
        await using (var db = await contexts.CreateDbContextAsync())
        {
            await using var tx = await db.Database.BeginTransactionAsync(); var user = await Require(db, actor.UserId, "Quality");
            if (documentMetadata) await Require(db, actor.UserId, "Documents");
            DocumentControlSupport.Audit(db, actor.UserId, DocumentControlSupport.Name(user), "EXPORT_MANAGEMENT_REVIEW_PDF", reviewId.HasValue ? nameof(ManagementReview) : "ManagementReviewPdf", reviewId ?? Guid.Empty,
                $"Emisión {emission}; revisión {reviewId}; captura {captured:O}; solo datos guardados, no panel actual; instantánea SHA-256 {hash}; PDF SHA-256 {Convert.ToHexString(SHA256.HashData(bytes))}");
            await db.SaveChangesAsync(); await tx.CommitAsync();
        }
        return new(bytes, "QMS-RD_" + emission.ToString("N") + ".pdf", hash, report);
    }
    private sealed record DocumentLabel(Guid Id, string Code, string Title, DocumentStatus Status, bool Deleted);
    private static async Task<QMSFlowDoc.Domain.Identity.ApplicationUser> Require(QmsDbContext db, Guid id, string section)
    {
        var user = await DocumentControlSupport.PermissionAsync(db, id, section, p => p.CanPrint);
        if (user.LockoutEnabled && user.LockoutEnd > DateTimeOffset.UtcNow) throw new UnauthorizedAccessException("Cuenta bloqueada."); return user;
    }
    private static string V(object? v) => v switch { null => "No consta", string s when string.IsNullOrWhiteSpace(s) => "No consta", DateTime d when d == DateTime.MinValue => "No consta (fecha sin informar)", DateTime d => d.ToString("dd/MM/yyyy HH:mm:ss", CultureInfo.InvariantCulture), bool b => b ? "Sí" : "No", _ => Convert.ToString(v, CultureInfo.InvariantCulture) ?? "No consta" };
}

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

public sealed record DocumentCataloguePdfFilter(Guid? FolderId = null, string Search = "", bool IncludeObsolete = false);
public sealed record DocumentCataloguePdfResult(byte[] Bytes, string FileName, string SnapshotHash, ControlledRecordReport Report);
public interface IDocumentCataloguePdfRenderer { byte[] Render(ControlledRecordReport report); }
public sealed class DocumentCataloguePdfRenderer : IDocumentCataloguePdfRenderer
{
    public byte[] Render(ControlledRecordReport report) => new ControlledRecordPdfService().Create(report);
}

/// <summary>Metadata copies only. Does not open stored files or alter their approval/publication workflow.</summary>
public sealed class DocumentCataloguePdfExportService(IDbContextFactory<QmsDbContext> contexts, ControlledRecordAccessService access, IDocumentCataloguePdfRenderer renderer)
{
    public const string Limits = "Copia de consulta del catálogo actual, no copia del archivo ni índice institucional aprobado. No abre ni verifica archivos, firmas, hashes registrados, permisos de repositorios, versiones históricas del catálogo o anexos. No incorpora revisiones, publicaciones, lecturas, copias controladas, custodia o auditoría global: tienen registros propios. Estado APPROVED es el valor guardado, no una certificación de vigencia operativa. Marcas de versión actual/candidata y aprobación son datos registrados; no se resuelven incoherencias ni se infieren firmas. Fechas de origen sin conversión ni zona inferida; emisión UTC. PDF sin firma digital/cifrado ni custodia automática; no certifica conformidad ISO. Controle destinatarios y contenido sensible.";

    public async Task<DocumentCataloguePdfResult> ExportAsync(ClaimsPrincipal principal, DocumentCataloguePdfFilter? filter = null, Guid? documentId = null)
    {
        filter ??= new();
        if (documentId == Guid.Empty || filter.FolderId == Guid.Empty || documentId.HasValue && filter != new DocumentCataloguePdfFilter())
            throw new DocumentWorkflowException("Seleccione un documento o un filtro de catálogo válido, sin combinar ambos ámbitos.");
        var actor = await access.RequireAsync(principal, "Documents", p => p.CanPrint);
        var capture = DateTime.UtcNow; var emission = Guid.NewGuid();
        List<ControlledRecordField> fields; string laboratory;
        await using (var db = await contexts.CreateDbContextAsync())
        {
            await using var tx = await db.Database.BeginTransactionAsync(); await Require(db, actor.UserId);
            laboratory = await db.SystemSettings.AsNoTracking().Where(s => s.Key == "Laboratory.OrganizationName").Select(s => s.Value).FirstOrDefaultAsync() ?? "QMSFlowDoc";
            string folder = "Todas las carpetas (incluye documentos sin carpeta)";
            if (filter.FolderId.HasValue)
                folder = await db.Folders.AsNoTracking().Where(f => f.Id == filter.FolderId).Select(f => f.Name).SingleOrDefaultAsync() ?? throw new DocumentWorkflowException("La carpeta seleccionada ya no está disponible. Actualice el catálogo.");
            var query = db.Documents.AsNoTracking();
            if (documentId.HasValue) query = query.Where(d => d.Id == documentId);
            else
            {
                if (filter.FolderId.HasValue) query = query.Where(d => d.FolderId == filter.FolderId);
                if (!filter.IncludeObsolete) query = query.Where(d => d.Status != DocumentStatus.OBSOLETE);
            }
            // Explicit allowlist: no paths, cloud IDs/ETags, concurrency tokens or account data.
            var rows = await query.Select(d => new Row(d.Id, d.DocCode, d.Title, d.DocumentTypeId, d.DocumentType == null ? null : d.DocumentType.Name,
                d.FolderId, d.Folder == null ? null : d.Folder.Name, d.Area, d.Process, d.OwnerUserId, d.Status, d.ReviewIntervalMonths, d.NextReviewDue, d.CreatedAt, d.UpdatedAt)).ToListAsync();
            if (documentId.HasValue && rows.Count != 1) throw new DocumentWorkflowException("El documento no está disponible en el catálogo; no se exportan documentos de la papelera.");
            if (!documentId.HasValue && !string.IsNullOrEmpty(filter.Search)) rows = rows.Where(d => d.Code.Contains(filter.Search, StringComparison.OrdinalIgnoreCase) || d.Title.Contains(filter.Search, StringComparison.OrdinalIgnoreCase)).ToList();
            rows = rows.OrderBy(d => d.Code, StringComparer.OrdinalIgnoreCase).ThenBy(d => d.Id).ToList();
            var ids = rows.Select(d => d.Id).ToList();
            var versionsQuery = db.DocumentVersions.AsNoTracking().Where(v => ids.Contains(v.DocumentId));
            if (!documentId.HasValue) versionsQuery = versionsQuery.Where(v => v.IsCurrent);
            var versions = await versionsQuery.Select(v => new VersionRow(v.Id, v.DocumentId, v.VersionMajor, v.VersionMinor, v.VersionLabel, v.ChangeSummary, v.CreatedByUserId,
                v.CreatedAt, v.EffectiveFrom, v.UrgentValidUntil, v.Sha256, v.MimeType, v.IsCurrent, v.IsCandidate, v.ApprovedByUserId, v.ApprovalDate)).ToListAsync();
            fields = new() { new("Ámbito y orden", documentId.HasValue
                ? "Ficha del documento seleccionado, incluidos metadatos de todas sus versiones registradas. No contiene el archivo ni reconstruye su contenido."
                : $"Carpeta: {folder}; ID: {V(filter.FolderId)}. Solo carpeta exacta, no subcarpetas.\nBúsqueda por código/título (sin distinguir mayúsculas): {(string.IsNullOrEmpty(filter.Search) ? "Sin búsqueda" : filter.Search)}\nIncluir obsoletos: {V(filter.IncludeObsolete)}. Papelera siempre excluida; otros estados, incluido RETIRED, se conservan.\nRegistros: {rows.Count}; sin límite de filas. Orden propio del PDF: código e ID, no el orden visual de la tabla. Datos consultados de nuevo, no ediciones sin guardar.") };
            foreach (var d in rows)
            {
                var ownVersions = versions.Where(v => v.DocumentId == d.Id).OrderByDescending(v => v.CreatedAt).ThenBy(v => v.Id).ToList();
                var current = ownVersions.Where(v => v.Current).ToList();
                var currentText = current.Count == 0 ? "Sin versión marcada actual; no se sustituye por la última creada." : string.Join("\n", current.Select(v => $"{V(v.Label)}; ID: {v.Id}; candidata: {V(v.Candidate)}"));
                if (current.Count > 1) currentText += "\nADVERTENCIA: varias versiones marcadas actuales; no se elige una como vigente.";
                if (current.Any(v => v.Candidate)) currentText += "\nADVERTENCIA: una versión aparece actual y candidata; requiere revisión.";
                fields.Add(new("Documento · " + d.Id, $"Código: {V(d.Code)}\nTítulo: {V(d.Title)}\nTipo actual: {V(d.Type)}; ID: {V(d.TypeId)}\nCarpeta actual: {V(d.Folder)}; ID: {V(d.FolderId)}\nÁrea: {V(d.Area)}; proceso: {V(d.Process)}\nEstado guardado: {d.Status}; papelera: No\nIntervalo de revisión guardado (meses): {V(d.Interval)}; próxima revisión: {V(d.Due)}\nVersión/es marcada/s actual/es:\n{currentText}", true));
                if (!documentId.HasValue) continue;
                fields.Add(new("Responsabilidad y fechas del catálogo", $"Responsable, ID registrado: {V(d.OwnerId)}\nNo se consulta el nombre actual ni se acredita designación/competencia.\nCreación: {V(d.Created)}; actualización: {V(d.Updated)}\nNo se calcula vigencia o vencimiento a partir de fechas sin política y zona validadas."));
                foreach (var v in ownVersions)
                    fields.Add(new("Versión registrada · " + v.Id, $"Etiqueta: {V(v.Label)}; mayor/menor: {v.Major}/{v.Minor}\nActual: {V(v.Current)}; candidata: {V(v.Candidate)}\nResumen de cambios: {V(v.Changes)}\nCreación: {V(v.CreatedAt)}; creador ID: {V(v.CreatorId)}\nEntrada en vigor registrada: {V(v.Effective)}; autorización urgente hasta: {V(v.UrgentUntil)}\nAprobador ID: {V(v.ApproverId)}; fecha de aprobación registrada: {V(v.ApprovedAt)}\nSHA-256 registrado, NO verificado: {V(v.Hash)}\nTipo MIME registrado: {V(v.Mime)}\nNo acredita firma, publicación, disponibilidad, identidad actual o correspondencia con el archivo. No incluye rutas locales, identificadores cloud ni el contenido.", true));
                if (ownVersions.Count == 0) fields.Add(new("Versiones registradas", "No constan versiones; no se genera una versión por imprimir."));
            }
            if (rows.Count == 0) fields.Add(new("Resultado", "No constan documentos con el filtro solicitado; no acredita completitud del índice documental del laboratorio."));
            await tx.CommitAsync();
        }
        var hash = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new { Schema = 1, documentId, filter, capture, fields })));
        fields.Insert(0, new("Emisión y límites", $"Centro: {laboratory}\nCaptura: {capture:dd/MM/yyyy HH:mm:ss} UTC; emisión: {emission}\nEmisor actual: {actor.Name}; cuenta: {actor.UserId}\nHuella de instantánea SHA-256: {hash}\n{Limits}"));
        var report = new ControlledRecordReport("QMSFlowDoc", "QMS-DOC / " + emission.ToString("N")[..12], documentId.HasValue ? "Ficha documental · metadatos de consulta" : "Listado del catálogo documental", "Copia de consulta", "1.0", emission.ToString("N"), new[] { new ControlledRecordSection(documentId.HasValue ? "QMS-DOC-FICHA" : "QMS-DOC-LISTADO", "Catálogo documental registrado", fields) });
        var bytes = renderer.Render(report);
        await using (var db = await contexts.CreateDbContextAsync())
        {
            await using var tx = await db.Database.BeginTransactionAsync(); var user = await Require(db, actor.UserId);
            DocumentControlSupport.Audit(db, actor.UserId, DocumentControlSupport.Name(user), "EXPORT_DOCUMENT_CATALOGUE_PDF", documentId.HasValue ? nameof(Document) : "DocumentCataloguePdf", documentId ?? Guid.Empty,
                $"Emisión {emission}; documento {documentId}; filtro {JsonSerializer.Serialize(filter)}; captura {capture:O}; metadatos, sin archivo; instantánea SHA-256 {hash}; PDF SHA-256 {Convert.ToHexString(SHA256.HashData(bytes))}");
            await db.SaveChangesAsync(); await tx.CommitAsync();
        }
        return new(bytes, "QMS-DOC_" + emission.ToString("N") + ".pdf", hash, report);
    }
    private sealed record Row(Guid Id, string Code, string Title, Guid? TypeId, string? Type, Guid? FolderId, string? Folder, string? Area, string? Process, Guid? OwnerId, DocumentStatus Status, int? Interval, DateTime? Due, DateTime Created, DateTime Updated);
    private sealed record VersionRow(Guid Id, Guid DocumentId, int Major, int Minor, string Label, string Changes, Guid? CreatorId, DateTime CreatedAt, DateTime? Effective, DateTime? UrgentUntil, string? Hash, string? Mime, bool Current, bool Candidate, Guid? ApproverId, DateTime? ApprovedAt);
    private static async Task<QMSFlowDoc.Domain.Identity.ApplicationUser> Require(QmsDbContext db, Guid id)
    {
        var user = await DocumentControlSupport.PermissionAsync(db, id, "Documents", p => p.CanPrint);
        if (user.LockoutEnabled && user.LockoutEnd > DateTimeOffset.UtcNow) throw new UnauthorizedAccessException("Cuenta bloqueada."); return user;
    }
    private static string V(object? value) => value switch { null => "No consta", string s when string.IsNullOrWhiteSpace(s) => "No consta", DateTime d when d == DateTime.MinValue => "No consta (fecha sin informar)", DateTime d => d.ToString("dd/MM/yyyy HH:mm:ss", CultureInfo.InvariantCulture), bool b => b ? "Sí" : "No", _ => Convert.ToString(value, CultureInfo.InvariantCulture) ?? "No consta" };
}

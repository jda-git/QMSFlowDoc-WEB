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

public enum MethodPdfKind { LIST, DOSSIER, VERSION, VALIDATION, UNCERTAINTY }
public sealed record MethodPdfRequest(MethodPdfKind Kind, Guid? MethodId = null, Guid? VersionId = null, Guid? RecordId = null);
public sealed record MethodPdfResult(byte[] Bytes, string FileName, string SnapshotHash, ControlledRecordReport Report);
public interface IMethodPdfRenderer { byte[] Render(ControlledRecordReport report); }
public sealed class MethodPdfRenderer : IMethodPdfRenderer
{
    public byte[] Render(ControlledRecordReport report) => new ControlledRecordPdfService().Create(report);
}

/// <summary>Stored method/study copies; no scientific recalculation or workflow decision.</summary>
public sealed class MethodPdfExportService(IDbContextFactory<QmsDbContext> contexts, ControlledRecordAccessService access, IMethodPdfRenderer renderer)
{
    public const string Limits = "Copia de consulta: no valida, verifica, aprueba, activa ni obsoleta métodos o estudios. Clasificación CE-IVD/in-house, resultados, conclusiones y aprobaciones son datos guardados, no conformidad científica/regulatoria comprobada. No recalcula incertidumbre ni evalúa suficiencia del estudio o idoneidad clínica. La ficha actual del método no reconstruye su alcance histórico al aprobar cada versión; CurrentVersion es texto, no un vínculo inequívoco. No verifica identidades, independencia, firmas, contenido de evidencias o versiones documentales. No incorpora FCS, IQC/EQA, autorizaciones nominales, reactivos asociados, cartera ni auditoría global, que tienen registros propios. No imprime los campos técnicos heredados DocumentPath/ReportPath. Fechas de origen sin conversión ni zona inferida; emisión UTC. PDF no firmado/cifrado ni custodiado automáticamente; no certifica conformidad ISO. Controle datos sensibles y destinatarios.";

    public async Task<MethodPdfResult> ExportAsync(ClaimsPrincipal principal, MethodPdfRequest q)
    {
        Validate(q);
        var actor = await access.RequireAsync(principal, "Methods", p => p.CanPrint);
        var captured = DateTime.UtcNow; var emission = Guid.NewGuid();
        List<ControlledRecordField> fields; string laboratory; bool documentMetadata = false;
        await using (var db = await contexts.CreateDbContextAsync())
        {
            await using var tx = await db.Database.BeginTransactionAsync(); await Require(db, actor.UserId, "Methods");
            laboratory = await db.SystemSettings.AsNoTracking().Where(s => s.Key == "Laboratory.OrganizationName").Select(s => s.Value).FirstOrDefaultAsync() ?? "QMSFlowDoc";
            var methodQuery = db.Methods.AsNoTracking(); if (q.MethodId.HasValue) methodQuery = methodQuery.Where(m => m.Id == q.MethodId);
            var methods = (await methodQuery.ToListAsync()).OrderBy(m => m.Code, StringComparer.OrdinalIgnoreCase).ThenBy(m => m.Id).ToList();
            if (q.Kind != MethodPdfKind.LIST && methods.Count != 1) throw new DocumentWorkflowException("No existe el método seleccionado.");
            var versions = new List<MethodVersion>(); var validations = new List<MethodValidation>(); var uncertainties = new List<MeasurementUncertainty>();
            if (q.Kind is MethodPdfKind.DOSSIER or MethodPdfKind.VERSION or MethodPdfKind.VALIDATION)
            {
                var query = db.MethodVersions.AsNoTracking().Where(v => v.MethodId == q.MethodId);
                if (q.VersionId.HasValue) query = query.Where(v => v.Id == q.VersionId);
                versions = await query.OrderByDescending(v => v.CreatedAt).ThenBy(v => v.Id).ToListAsync();
                if (q.Kind != MethodPdfKind.DOSSIER && versions.Count != 1) throw new DocumentWorkflowException("La versión no pertenece al método seleccionado.");
                var ids = versions.Select(v => v.Id).ToList();
                var queryChecks = db.MethodValidations.AsNoTracking().Where(v => ids.Contains(v.MethodVersionId));
                if (q.RecordId.HasValue) queryChecks = queryChecks.Where(v => v.Id == q.RecordId);
                validations = await queryChecks.OrderBy(v => v.Characteristic).ThenBy(v => v.Parameter).ThenBy(v => v.Id).ToListAsync();
                if (q.Kind == MethodPdfKind.VALIDATION && validations.Count != 1) throw new DocumentWorkflowException("El parámetro no pertenece a la versión seleccionada.");
            }
            if (q.Kind is MethodPdfKind.DOSSIER or MethodPdfKind.UNCERTAINTY)
            {
                var query = db.MeasurementUncertainties.AsNoTracking().Where(u => u.MethodId == q.MethodId);
                if (q.RecordId.HasValue) query = query.Where(u => u.Id == q.RecordId);
                uncertainties = await query.OrderBy(u => u.AnalyteName).ThenBy(u => u.EstimatedDate).ThenBy(u => u.Id).ToListAsync();
                if (q.Kind == MethodPdfKind.UNCERTAINTY && uncertainties.Count != 1) throw new DocumentWorkflowException("La incertidumbre no pertenece al método seleccionado.");
            }
            var refs = (q.Kind is MethodPdfKind.LIST or MethodPdfKind.DOSSIER ? methods.Select(m => m.DocumentId) : Enumerable.Empty<Guid?>())
                .Concat(q.Kind is MethodPdfKind.DOSSIER or MethodPdfKind.VERSION ? versions.Select(v => v.ValidationReportDocumentId) : Enumerable.Empty<Guid?>())
                .Concat(validations.Select(v => v.EvidenceDocumentId)).Concat(uncertainties.Select(u => u.EvidenceDocumentId))
                .Where(id => id.HasValue).Select(id => id!.Value).Distinct().ToList();
            var documents = new Dictionary<Guid, DocumentLabel>();
            if (refs.Count > 0)
            {
                try { await Require(db, actor.UserId, "Documents"); documentMetadata = true; }
                catch (DocumentWorkflowException) { /* Methods printing alone must not disclose Documents metadata. */ }
                if (documentMetadata) documents = await db.Documents.IgnoreQueryFilters().AsNoTracking().Where(d => refs.Contains(d.Id)).Select(d => new DocumentLabel(d.Id, d.DocCode, d.Title, d.Status, d.IsDeleted)).ToDictionaryAsync(d => d.Id);
            }
            string Reference(Guid? id)
            {
                if (!id.HasValue) return "No consta referencia documental.";
                if (!documentMetadata) return $"Documento ID: {id}. Metadatos omitidos: requieren lectura e impresión vigentes de Documents; no se consulta existencia ni contenido.";
                return documents.TryGetValue(id.Value, out var d) ? $"Documento ID: {id}\nCódigo actual: {V(d.Code)}; título actual: {V(d.Title)}; estado actual: {d.Status}; papelera: {V(d.Deleted)}\nReferencia al catálogo actual, no versión histórica ni comprobación del archivo/firma." : $"Documento ID: {id}. No localizado en el catálogo consultado; no se sustituye ni se infiere eliminación.";
            }
            fields = new();
            if (q.Kind == MethodPdfKind.LIST)
            {
                fields.Add(new("Ámbito", $"Todos los métodos guardados, incluidos borradores y obsoletos; registros: {methods.Count}. Orden por código e ID, sin límite de filas. No consulta estudios, incertidumbres o expedientes de otros módulos; detalles en la ficha individual."));
                foreach (var m in methods) fields.Add(new("Método · " + m.Id, Identity(m) + $"\nCategoría: {V(m.Category)}\nVersión actual declarada: {V(m.CurrentVersion)}; fecha efectiva: {V(m.EffectiveDate)}\nPróxima revisión: {V(m.ReviewDueDate)}\nPNT/documento asociado: {Reference(m.DocumentId)}", true));
                if (methods.Count == 0) fields.Add(new("Resultado", "No constan métodos guardados; no acredita suficiencia o cobertura de la cartera."));
            }
            else
            {
                var m = methods.Single(); fields.Add(new("Identificación del método (datos actuales)", Identity(m)));
                if (q.Kind == MethodPdfKind.DOSSIER)
                {
                    fields.Add(new("Alcance clínico guardado", $"Categoría: {V(m.Category)}\nUso previsto: {V(m.IntendedUse)}\nMuestras admitidas: {V(m.SpecimenTypes)}\nMagnitudes, poblaciones y denominadores: {V(m.Measurands)}\nRequisitos preanalíticos: {V(m.PreAnalyticalRequirements)}"));
                    fields.Add(new("Configuración, análisis y límites guardados", $"Equipo/software/configuración: {V(m.EquipmentConfiguration)}\nPanel y reactivos críticos (descripción): {V(m.PanelDescription)}\nAdquisición, compensación/unmixing y análisis: {V(m.DataAnalysisProcedure)}\nIntervalo de medida: {V(m.MeasurementRange)}\nLímites de decisión: {V(m.ClinicalDecisionLimits)}\nLimitaciones: {V(m.Limitations)}"));
                    fields.Add(new("Gestión del método", $"Versión actual declarada: {V(m.CurrentVersion)}\nFecha efectiva: {V(m.EffectiveDate)}; próxima revisión: {V(m.ReviewDueDate)}\nCreación: {V(m.CreatedAt)}; actualización: {V(m.UpdatedAt)}\nNotas: {V(m.Notes)}\nPNT/documento asociado: {Reference(m.DocumentId)}\nLa versión actual es una etiqueta de texto; no se atribuye esta ficha actual a una versión histórica ni se resuelven divergencias entre estados/etiquetas.", true));
                    fields.Add(new("Contenido del expediente", $"Versiones: {versions.Count}; parámetros evaluados: {validations.Count}; incertidumbres del método: {uncertainties.Count}. Sin límite de filas. Las incertidumbres se vinculan al método, no a una versión concreta; no se asignan retrospectivamente a una versión."));
                }
                foreach (var v in versions)
                {
                    if (q.Kind == MethodPdfKind.VALIDATION) fields.Add(new("Contexto de versión", $"ID: {v.Id}; método ID: {v.MethodId}; etiqueta: {V(v.Version)}; estado guardado: {V(v.Status)}. Se omiten estudio, aprobación e informe del padre y parámetros hermanos."));
                    else
                    {
                        fields.Add(new("Versión y estudio · " + v.Id, $"Método ID: {v.MethodId}; etiqueta: {V(v.Version)}; estado guardado: {V(v.Status)}\nDescripción del cambio: {V(v.ChangeDescription)}\nFabricante/kit: {V(v.Manufacturer)}\nIFU/documentación técnica, versión declarada: {V(v.InstructionsForUseVersion)}\nAlcance de evaluación: {V(v.EvaluationScope)}\nCriterios de aceptación: {V(v.AcceptanceCriteria)}\nDiseño de estudio: {V(v.StudyDesign)}\nFuentes de datos declaradas: {V(v.DataSources)}", true));
                        fields.Add(new("Autoría, aprobación y referencia de versión · " + v.Id, $"Autor declarado: {V(v.CreatedBy)}; creación: {V(v.CreatedAt)}\nAprobador declarado: {V(v.ApprovedBy)}; fecha: {V(v.ApprovedAt)}\nInforme: {Reference(v.ValidationReportDocumentId)}\nNombres/fechas no acreditan firma, independencia o versión aprobada inmutable; no se comprueban ediciones posteriores.", true));
                    }
                    foreach (var c in validations.Where(c => c.MethodVersionId == v.Id)) fields.Add(new("Parámetro evaluado · " + c.Id,
                        $"Versión ID: {c.MethodVersionId}\nCaracterística: {Characteristic(c.Characteristic)}\nParámetro: {V(c.Parameter)}\nResultado guardado: {V(c.Result)}\nExperimentos registrados: {c.ExperimentCount}\nCriterio de aceptación: {V(c.AcceptanceCriteria)}\nDiseño de estudio: {V(c.StudyDesign)}\nMuestras/niveles: {V(c.SampleDescription)}\nFuentes de datos: {V(c.DataSources)}\nConclusión guardada: {V(c.Conclusion)}\nNotas: {V(c.Notes)}\nEvidencia: {Reference(c.EvidenceDocumentId)}\nNo recalcula el resultado ni convierte la conclusión en aprobación del método. No constan en este modelo fecha/autor del ensayo o revisión individual; no se inventan.", true));
                    if (q.Kind != MethodPdfKind.VALIDATION && !validations.Any(c => c.MethodVersionId == v.Id)) fields.Add(new("Parámetros de versión · " + v.Id, "No constan parámetros estructurados para esta versión; no se infiere cumplimiento o inaplicabilidad."));
                }
                foreach (var u in uncertainties) fields.Add(new("Incertidumbre registrada · " + u.Id,
                    $"Método ID: {u.MethodId}\nMagnitud/analito: {V(u.AnalyteName)}\nValor de incertidumbre (U) guardado: {Number(u.Value)}; unidad: {V(u.Unit)}\nFactor de cobertura k guardado: {Number(u.CoverageFactor)}; nivel de confianza declarado: {V(u.ConfidenceLevel)}\nFecha de estimación: {V(u.EstimatedDate)}\nRango/magnitud aplicable: {V(u.MeasurementRange)}\nPeriodo de datos: {V(u.DataPeriodStart)} - {V(u.DataPeriodEnd)}\nFuentes de datos: {V(u.DataSources)}\nMétodo de cálculo: {V(u.CalculationMethod)}\nUso clínico: {V(u.ClinicalUse)}\nPróxima revisión: {V(u.ReviewDueDate)}\nNotas: {V(u.Notes)}\nEvidencia: {Reference(u.EvidenceDocumentId)}\nValores guardados sin redondeo adicional ni cálculo nuevo de U/k o confianza. No acredita trazabilidad metrológica, aceptación clínica o aplicación a una versión: el registro solo enlaza al método.", true));
                if (q.Kind == MethodPdfKind.DOSSIER && versions.Count == 0) fields.Add(new("Versiones", "No constan versiones registradas; no se genera una al imprimir."));
                if (q.Kind == MethodPdfKind.DOSSIER && uncertainties.Count == 0) fields.Add(new("Incertidumbres", "No constan incertidumbres registradas; no equivale a incertidumbre cero o a inaplicabilidad justificada."));
            }
            await tx.CommitAsync();
        }
        var hash = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new { Schema = 1, q, captured, fields })));
        fields.Insert(0, new("Emisión y límites", $"Centro: {laboratory}\nCaptura: {captured:dd/MM/yyyy HH:mm:ss} UTC; emisión: {emission}\nEmisor actual: {actor.Name}; cuenta: {actor.UserId}\nHuella de instantánea SHA-256: {hash}\n{Limits}"));
        var title = q.Kind switch { MethodPdfKind.LIST => "Listado de métodos", MethodPdfKind.DOSSIER => "Expediente de método", MethodPdfKind.VERSION => "Estudio de verificación/validación de versión", MethodPdfKind.VALIDATION => "Parámetro de verificación/validación", _ => "Registro de incertidumbre de medida" };
        var report = new ControlledRecordReport("QMSFlowDoc", "QMS-MET / " + emission.ToString("N")[..12], title, "Copia de consulta", "1.0", emission.ToString("N"), new[] { new ControlledRecordSection("QMS-MET-" + q.Kind, "Datos guardados de Métodos", fields) });
        var bytes = renderer.Render(report);
        await using (var db = await contexts.CreateDbContextAsync())
        {
            await using var tx = await db.Database.BeginTransactionAsync(); var user = await Require(db, actor.UserId, "Methods"); if (documentMetadata) await Require(db, actor.UserId, "Documents");
            var entityType = q.Kind switch { MethodPdfKind.LIST => "MethodPdf", MethodPdfKind.VERSION => nameof(MethodVersion), MethodPdfKind.VALIDATION => nameof(MethodValidation), MethodPdfKind.UNCERTAINTY => nameof(MeasurementUncertainty), _ => nameof(Method) };
            DocumentControlSupport.Audit(db, actor.UserId, DocumentControlSupport.Name(user), "EXPORT_METHOD_PDF", entityType, q.RecordId ?? q.VersionId ?? q.MethodId ?? Guid.Empty,
                $"Emisión {emission}; ámbito {JsonSerializer.Serialize(q)}; captura {captured:O}; solo datos guardados; instantánea SHA-256 {hash}; PDF SHA-256 {Convert.ToHexString(SHA256.HashData(bytes))}");
            await db.SaveChangesAsync(); await tx.CommitAsync();
        }
        return new(bytes, "QMS-MET_" + q.Kind + "_" + emission.ToString("N") + ".pdf", hash, report);
    }
    private static void Validate(MethodPdfRequest q)
    {
        if (!Enum.IsDefined(q.Kind) || q.MethodId == Guid.Empty || q.VersionId == Guid.Empty || q.RecordId == Guid.Empty ||
            q.Kind == MethodPdfKind.LIST && (q.MethodId.HasValue || q.VersionId.HasValue || q.RecordId.HasValue) ||
            q.Kind != MethodPdfKind.LIST && !q.MethodId.HasValue ||
            q.Kind == MethodPdfKind.DOSSIER && (q.VersionId.HasValue || q.RecordId.HasValue) ||
            q.Kind == MethodPdfKind.VERSION && (!q.VersionId.HasValue || q.RecordId.HasValue) ||
            q.Kind == MethodPdfKind.VALIDATION && (!q.VersionId.HasValue || !q.RecordId.HasValue) ||
            q.Kind == MethodPdfKind.UNCERTAINTY && (q.VersionId.HasValue || !q.RecordId.HasValue))
            throw new DocumentWorkflowException("Seleccione un ámbito PDF válido y sus registros de origen.");
    }
    private sealed record DocumentLabel(Guid Id, string Code, string Title, DocumentStatus Status, bool Deleted);
    private static async Task<QMSFlowDoc.Domain.Identity.ApplicationUser> Require(QmsDbContext db, Guid id, string section)
    {
        var user = await DocumentControlSupport.PermissionAsync(db, id, section, p => p.CanPrint);
        if (user.LockoutEnabled && user.LockoutEnd > DateTimeOffset.UtcNow) throw new UnauthorizedAccessException("Cuenta bloqueada."); return user;
    }
    private static string Identity(Method m) => $"ID: {m.Id}; código: {V(m.Code)}\nNombre: {V(m.Name)}\nEstado guardado: {m.Status}\nClasificación regulatoria guardada: {Regulatory(m.RegulatoryClassification)}\nTipo de resultado guardado: {m.ResultType}";
    private static string Regulatory(MethodRegulatoryClassification value) => value switch { MethodRegulatoryClassification.CE_IVD_VERIFICATION => "CE-IVD: verificación local", MethodRegulatoryClassification.IN_HOUSE_VALIDATION => "In-house: validación", MethodRegulatoryClassification.MODIFIED_CE_IVD_VALIDATION => "CE-IVD modificado: validación", _ => value.ToString() };
    private static string Characteristic(MethodValidationCharacteristic value) => value switch { MethodValidationCharacteristic.PRECISION => "PRECISION / Precisión", MethodValidationCharacteristic.COMPARISON_OR_TRUENESS => "COMPARISON_OR_TRUENESS / Comparación o veracidad", MethodValidationCharacteristic.ANALYTICAL_SENSITIVITY => "ANALYTICAL_SENSITIVITY / Sensibilidad analítica", MethodValidationCharacteristic.ANALYTICAL_SPECIFICITY => "ANALYTICAL_SPECIFICITY / Especificidad analítica", MethodValidationCharacteristic.LINEARITY_OR_REPORTABLE_RANGE => "LINEARITY_OR_REPORTABLE_RANGE / Linealidad o rango reportable", MethodValidationCharacteristic.SAMPLE_STABILITY => "SAMPLE_STABILITY / Estabilidad de muestras", MethodValidationCharacteristic.GATING_REPRODUCIBILITY => "GATING_REPRODUCIBILITY / Reproducibilidad de gating", MethodValidationCharacteristic.INSTRUMENT_QC => "INSTRUMENT_QC / Control del instrumento", _ => value.ToString() };
    private static string Number(double value) => double.IsFinite(value) ? value.ToString("R", CultureInfo.InvariantCulture) : value.ToString(CultureInfo.InvariantCulture) + " (valor no finito guardado; no interpretable como estimación válida)";
    private static string V(object? value) => value switch { null => "No consta", string s when string.IsNullOrWhiteSpace(s) => "No consta", DateTime d when d == DateTime.MinValue => "No consta (fecha sin informar)", DateTime d => d.ToString("dd/MM/yyyy HH:mm:ss", CultureInfo.InvariantCulture), bool b => b ? "Sí" : "No", _ => Convert.ToString(value, CultureInfo.InvariantCulture) ?? "No consta" };
}

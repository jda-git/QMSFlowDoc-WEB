using System.Security.Cryptography;
using System.Text.Json;
using QMSFlowDoc.Domain.Entities;

namespace QMSFlowDoc.Web.Services;

public static class SecondaryUseData
{
    public static T Read<T>(string json) { try { return JsonSerializer.Deserialize<T>(json) ?? throw new JsonException(); } catch (JsonException) { throw new ControlledRecordValidationException("El expediente de uso secundario tiene un formato no válido."); } }
    public static SecondaryUsePlan Plan(SecondaryUseCase c) => Read<SecondaryUsePlan>(c.PlanJson);
    public static SecondaryUseBatchData Batch(SecondaryUseBatch b) => Read<SecondaryUseBatchData>(b.DataJson);
    public static SecondaryUseEventData Event(SecondaryUseEvent e) => Read<SecondaryUseEventData>(e.DataJson);
    public static string DefinitionHash(SecondaryUseCase c) => Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new { c.Id, c.Title, c.CaseNumber, c.Version, c.PlanJson, c.ParticipantsSnapshot, c.AuthorisationEvidenceSnapshot })));
    public static string Purpose(SecondaryUsePurpose p) => p switch { SecondaryUsePurpose.QUALITY => "Calidad / control interno", SecondaryUsePurpose.VALIDATION => "Validación / verificación", SecondaryUsePurpose.INTERNAL_TEACHING => "Docencia interna", SecondaryUsePurpose.PUBLICATION => "Comunicación / publicación", SecondaryUsePurpose.RESEARCH => "Investigación biomédica", _ => "Desarrollo tecnológico / IA" };
    public static string Material(SecondaryUseMaterial m) => m switch { SecondaryUseMaterial.DATA => "Datos", SecondaryUseMaterial.FCS => "FCS", SecondaryUseMaterial.IMAGES_REPORTS => "Imágenes / informes", SecondaryUseMaterial.SAMPLES => "Muestras / remanentes", _ => "Conjunto mixto" };
    public static string Protection(SecondaryUseProtection p) => p switch { SecondaryUseProtection.ANONYMISED => "Anonimizado", SecondaryUseProtection.PSEUDONYMISED => "Seudonimizado (dato personal)", _ => "Identificable (necesidad justificada)" };
    public static string Status(SecondaryUseStatus s) => s switch { SecondaryUseStatus.DRAFT => "Borrador - no autoriza uso", SecondaryUseStatus.AUTHORISED => "Plan autorizado (comprobar vigencia y lote)", SecondaryUseStatus.SUPERSEDED => "Sustituido", SecondaryUseStatus.SUSPENDED => "Suspendido - uso bloqueado", SecondaryUseStatus.CLOSED => "Cerrado - no autoriza uso", SecondaryUseStatus.REJECTED => "Rechazado", _ => "Anulado" };
    public static string Approval(SecondaryApprovalKind k) => k switch { SecondaryApprovalKind.TECHNICAL => "Responsable Técnico", SecondaryApprovalKind.QUALITY => "Calidad", SecondaryApprovalKind.PROCESS_OWNER => "Propietario del proceso", SecondaryApprovalKind.TEACHING_FACULTY => "Facultativo docente", SecondaryApprovalKind.INSTITUTION => "Institución / clasificación de actividad", SecondaryApprovalKind.ETHICS_COMMITTEE => "Comité ético / CEIm", SecondaryApprovalKind.DATA_PROTECTION => "DPD / privacidad", _ => "Cesión / contrato / seguridad de terceros" };
    public static string Outcome(SecondaryApprovalOutcome o) => o switch { SecondaryApprovalOutcome.PENDING => "Pendiente - bloquea autorización", SecondaryApprovalOutcome.OBTAINED => "Obtenida / evidenciada", _ => "No requerida (justificar)" };
    public static string BatchStatus(SecondaryBatchStatus s) => s switch { SecondaryBatchStatus.DRAFT => "Borrador", SecondaryBatchStatus.AWAITING_REVIEW => "Comprobado - pendiente de decisión", SecondaryBatchStatus.RELEASED => "Liberado para uso autorizado", _ => "Bloqueado / retirado" };
    public static string Check(SecondaryCheckKind k) => k switch
    {
        SecondaryCheckKind.DIRECT_IDENTIFIERS => "Identificadores directos eliminados o transformados conforme al uso",
        SecondaryCheckKind.FILENAMES => "Nombres de archivos/carpetas, capturas y etiquetas revisados",
        SecondaryCheckKind.FINAL_METADATA => "Copia final y asociados: cabeceras, comentarios y campos del fabricante inspeccionados",
        SecondaryCheckKind.INDIRECT_IDENTIFIERS => "Rareza, diagnóstico, edad, servicio y combinaciones: reidentificación evaluada",
        SecondaryCheckKind.RESTRICTED_REPOSITORY => "Repositorio autorizado y acceso restringido comprobados",
        SecondaryCheckKind.AUTHORISATIONS => "Autorizaciones y condiciones aplicables comprobadas",
        SecondaryCheckKind.DATES_MINIMISED => "Fechas exactas innecesarias omitidas o generalizadas",
        SecondaryCheckKind.ANALYTICAL_INTEGRITY => "Copia reabierta, interpretable y analíticamente concordante para la finalidad",
        SecondaryCheckKind.VERIFIED_FCS_CONFIGURATION => "Infinicyt: versión/opciones coinciden con la verificación local aprobada",
        SecondaryCheckKind.ORIGINALS_PRESERVED => "Originales asistenciales íntegros y no sobrescritos",
        _ => "Clave de correspondencia separada y protegida; nunca incluida en el formulario"
    };
    public static string CheckOutcome(SecondaryCheckOutcome o) => o switch { SecondaryCheckOutcome.NOT_CHECKED => "Sin comprobar", SecondaryCheckOutcome.PASS => "Sí / conforme", SecondaryCheckOutcome.FAIL => "No / incumplimiento", _ => "No aplica (justificar)" };
    public static string Risk(SecondaryResidualRisk r) => r switch { SecondaryResidualRisk.LOW => "Bajo", SecondaryResidualRisk.MEDIUM => "Medio", _ => "Alto - no liberable" };
    public static string EventKind(SecondaryEventKind k) => k switch { SecondaryEventKind.USE => "Utilización", SecondaryEventKind.DELIVERY => "Entrega / cesión", SecondaryEventKind.INCIDENT => "Incidencia", _ => "Destino final" };
    public static string Disposition(SecondaryDisposition d) => d switch { SecondaryDisposition.ARCHIVE => "Archivo protegido", SecondaryDisposition.RETURN => "Devolución", _ => "Eliminación / destrucción declarada" };
}

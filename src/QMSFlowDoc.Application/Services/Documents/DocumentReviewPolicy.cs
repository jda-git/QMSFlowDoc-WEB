using System.Security.Cryptography;
using System.Text.Json;
using QMSFlowDoc.Domain.Entities;

namespace QMSFlowDoc.Application.Services.Documents;

/// <summary>Only deliberate workflow validation messages may be returned to the UI.</summary>
public sealed class DocumentWorkflowException(string message) : Exception(message);
public static class DocumentReviewPolicy
{
    public static DocumentReviewForm Form(DocumentReviewRecord r)
    {
        try { return JsonSerializer.Deserialize<DocumentReviewForm>(r.FormJson) ?? throw new JsonException(); }
        catch (JsonException) { throw new DocumentWorkflowException("El registro de revisión no tiene un formato válido."); }
    }
    public static string Fingerprint(Document d, DocumentVersion v, DocumentReviewKind kind, bool? currentOverride = null) => Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new {
        d.Id, d.DocCode, d.Title, d.DocumentTypeId, d.Area, d.Process, d.OwnerUserId, d.ReviewIntervalMonths,
        VersionId = v.Id, v.DocumentId, v.VersionLabel, v.VersionMajor, v.VersionMinor, v.FileName, v.LocalFilePath, v.MimeType, v.Sha256, v.ChangeSummary, v.CreatedByUserId, CreatedAtTicks = v.CreatedAt.Ticks, IsCurrent = currentOverride ?? v.IsCurrent,
        ApprovedBy = kind == DocumentReviewKind.PERIODIC_NO_CHANGE ? v.ApprovedByUserId : null,
        ApprovedAtTicks = kind == DocumentReviewKind.PERIODIC_NO_CHANGE ? v.ApprovalDate?.Ticks : null,
        EffectiveTicks = kind == DocumentReviewKind.PERIODIC_NO_CHANGE ? v.EffectiveFrom?.Ticks : null
    })));
    public static string Snapshot(Document d, DocumentVersion v) => $"{d.DocCode} · {d.Title} · v{v.VersionLabel}\nDocumento ID {d.Id}; versión ID {v.Id}; archivo {v.FileName}; SHA-256 {v.Sha256}\nEstado al registrar: {d.Status}; autor de versión ID {v.CreatedByUserId}; creación {v.CreatedAt:O}\nAprobación previa {v.ApprovalDate:O}; aprobador ID {v.ApprovedByUserId}; entrada en vigor {v.EffectiveFrom:O}";
    public static void Source(Document d, DocumentVersion v, DocumentReviewKind kind)
    {
        if (kind == DocumentReviewKind.PERIODIC_NO_CHANGE && v.UrgentValidUntil.HasValue) throw new DocumentWorkflowException("Una revisión sin cambios no regulariza ni amplía una autorización urgente. Resuelva su expediente de Publicación programada.");
        if (!Enum.IsDefined(kind) || d.IsDeleted || v.DocumentId != d.Id || (!v.IsCurrent && !(kind == DocumentReviewKind.VERSION_APPROVAL && v.IsCandidate && v.ApprovalDate == null)) || v.MimeType != "application/pdf" || string.IsNullOrWhiteSpace(v.LocalFilePath) || v.Sha256?.Length != 64 || !v.Sha256.All(Uri.IsHexDigit))
            throw new DocumentWorkflowException("Seleccione la versión actual de un PDF con archivo e integridad identificados en el Gestor.");
        if (kind == DocumentReviewKind.VERSION_APPROVAL && d.Status is not (DocumentStatus.DRAFT or DocumentStatus.REVIEW) && !(d.Status == DocumentStatus.APPROVED && v.IsCandidate && !v.IsCurrent && v.ApprovalDate == null))
            throw new DocumentWorkflowException("Para aprobar contenido modificado debe cargar una nueva versión en borrador o revisión, sin sobrescribir la aprobada.");
        if (kind == DocumentReviewKind.PERIODIC_NO_CHANGE && (d.Status != DocumentStatus.APPROVED || !v.ApprovalDate.HasValue || !v.ApprovedByUserId.HasValue || !v.EffectiveFrom.HasValue || v.ApprovalDate > DateTime.UtcNow || v.EffectiveFrom > DateTime.UtcNow || v.EffectiveFrom < v.ApprovalDate))
            throw new DocumentWorkflowException("La revisión sin cambios solo se aplica a una versión aprobada y en vigor con autoría de aprobación verificable. No completa aprobaciones históricas ausentes.");
    }
    public static void Unchanged(DocumentReviewRecord r, Document d, DocumentVersion v)
    {
        Source(d, v, r.Kind);
        if (Fingerprint(d, v, r.Kind) != r.SourceFingerprint || d.NextReviewDue != r.PreviousReviewDue)
            throw new DocumentWorkflowException("La fuente o su revisión cambió desde el registro. Devuelva el expediente a borrador y actualícelo antes de decidir.");
        var months = d.ReviewIntervalMonths ?? 12;
        if (months < 1 || months > 1200) throw new DocumentWorkflowException("Defina un intervalo de revisión documental válido antes de confirmar.");
        var form = Form(r);
        if (form.NextReviewOn.Date > form.ActivityOn.Date.AddMonths(months)) throw new DocumentWorkflowException("La próxima revisión supera el intervalo configurado para este documento; justifique y apruebe el cambio de periodicidad por su circuito documental.");
    }
    public static void Validate(DocumentReviewRecord r, DocumentVersion v)
    {
        var p = Form(r); Limits(p);
        foreach (var pair in new[] { (p.Reason,"motivo"), (p.PracticeAndScope,"objeto, alcance y práctica real"), (p.Responsibilities,"responsabilidades"), (p.RecordsAndRepositories,"registros y repositorios"),
            (p.ReferencesAndSources,"referencias y fuentes comprobadas"), (p.ImpactAssessment,"evaluación de impacto"), (p.TrainingAssessmentAndAudience,"lectura/formación y personal afectado"),
            (p.PublicationAndWithdrawalReadiness,"comunicación, índice, implantación y retirada"), (p.Conclusion,"conclusión de revisión") }) Required(pair.Item1, pair.Item2, 6000);
        if (p.ActivityOn == default || p.ActivityOn.Date > DateTime.Today || p.ActivityOn.Date < v.CreatedAt.ToLocalTime().Date || p.NextReviewOn.Date <= DateTime.Today)
            throw new DocumentWorkflowException("La revisión debe indicar fecha real no futura ni anterior a la versión, y próxima revisión futura.");
        if (r.Kind == DocumentReviewKind.PERIODIC_NO_CHANGE && p.ActivityOn.Date < v.ApprovalDate!.Value.ToLocalTime().Date)
            throw new DocumentWorkflowException("La revisión periódica no puede preceder a la aprobación de la versión.");
        foreach (var k in p.Checks)
        {
            if (k.Outcome is DocumentReviewOutcome.NOT_CHECKED or DocumentReviewOutcome.FAIL) throw new DocumentWorkflowException("Hay criterios pendientes o no conformes: no se puede confirmar conformidad ni aprobar sin resolverlos.");
            if (k.Outcome == DocumentReviewOutcome.NOT_APPLICABLE)
            {
                Required(k.Notes, "justificación de no aplicación", 2000);
                if (k.Kind is not (DocumentReviewCheck.RESPONSIBILITIES or DocumentReviewCheck.TECHNICAL_IMPACT)) throw new DocumentWorkflowException("Ese control previo debe comprobarse expresamente; no admite 'No aplica'.");
            }
        }
        if (p.NominalReadingPlanned && (!v.IsCandidate || r.Kind != DocumentReviewKind.VERSION_APPROVAL)) throw new DocumentWorkflowException("La lectura nominal pendiente antes de publicar solo se planifica para una versión inicial o sucesora en preparación; no permite aprobación inmediata.");
        if (p.TrainingRequired) Evidence(p.TrainingEvidence, "lectura/formación adicional previa a la implantación");
        if (p.SpecialistReviewRequired) Evidence(p.SpecialistEvidence, "revisión especializada (Sistemas/Suministros/otros)");
    }
    public static void Limits(DocumentReviewForm p)
    {
        if (!Enum.IsDefined(p.ChangeKind) || p.Checks == null || p.Checks.Count != 9 || p.Checks.Select(k => k.Kind).Distinct().Count() != 9 || p.Checks.Any(k => !Enum.IsDefined(k.Kind) || !Enum.IsDefined(k.Outcome) || k.Notes?.Length > 2000))
            throw new DocumentWorkflowException("El checklist debe contener una única respuesta válida a cada uno de los nueve criterios.");
        foreach (var s in new[] { p.Reason, p.PracticeAndScope, p.Responsibilities, p.RecordsAndRepositories, p.ReferencesAndSources, p.ImpactAssessment, p.TrainingAssessmentAndAudience, p.PublicationAndWithdrawalReadiness, p.Conclusion })
            if (s?.Length > 6000) throw new DocumentWorkflowException("Algún texto supera los 6000 caracteres.");
    }
    public static void Required(string? value, string label, int max) { if (string.IsNullOrWhiteSpace(value) || value.Length > max) throw new DocumentWorkflowException($"Indique {label} (máximo {max} caracteres)."); }
    public static void Evidence(RestrictedEvidenceReference p, string label)
    {
        Required(p.Code, "código de evidencia de " + label, 100); Required(p.Version, "edición", 80); Required(p.RepositoryReference, "referencia recuperable de evidencia", 1000); Required(p.ApprovedBy, "responsable de aprobación/custodia", 200);
        if (p.ApprovedOn == null || p.ApprovedOn.Value == default || p.ApprovedOn.Value.Date > DateTime.Today || p.Sha256?.Length != 64 || !p.Sha256.All(Uri.IsHexDigit)) throw new DocumentWorkflowException("La evidencia necesita fecha válida y huella SHA-256 de 64 caracteres hexadecimales, comprobadas por el custodio.");
    }
}

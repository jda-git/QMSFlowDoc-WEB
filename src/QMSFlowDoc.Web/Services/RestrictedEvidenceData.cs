using QMSFlowDoc.Domain.Entities;

namespace QMSFlowDoc.Web.Services;

public static class RestrictedEvidenceData
{
    public static string? Snapshot(RestrictedEvidenceReference? p)
    {
        if (p is null || (string.IsNullOrWhiteSpace(p.Code) && string.IsNullOrWhiteSpace(p.RepositoryReference) && string.IsNullOrWhiteSpace(p.Sha256) && string.IsNullOrWhiteSpace(p.Version) && string.IsNullOrWhiteSpace(p.ApprovedBy) && !p.ApprovedOn.HasValue)) return null;
        Required(p.Code, "código de evidencia", 100); Required(p.Version, "edición de evidencia", 80);
        Required(p.RepositoryReference, "referencia recuperable en custodia restringida, sin clave ni enlace público", 1000); Required(p.ApprovedBy, "responsable de aprobación/custodia", 200);
        if (!p.ApprovedOn.HasValue || p.ApprovedOn.Value == default || p.ApprovedOn.Value.Date > DateTime.Today || p.Sha256 is null || p.Sha256.Length != 64 || !p.Sha256.All(Uri.IsHexDigit))
            throw new ControlledRecordValidationException("La referencia necesita fecha de aprobación válida y huella SHA-256 de 64 caracteres hexadecimales, comprobadas por el custodio.");
        return $"Custodia externa restringida: {p.Code}; edición {p.Version}; referencia {p.RepositoryReference}; aprobada por {p.ApprovedBy}, {p.ApprovedOn:dd/MM/yyyy}; SHA-256 {p.Sha256.ToUpperInvariant()}. Metadatos declarados y comprobados por quien registra; QMS no accede al archivo ni verifica su firma.";
    }
    public static string Require(RestrictedEvidenceReference? p) => Snapshot(p) ?? throw new ControlledRecordValidationException("Complete la evidencia aprobada en custodia restringida: código, edición, referencia recuperable, huella, responsable y fecha.");
    private static void Required(string? value, string label, int maximum) { if (string.IsNullOrWhiteSpace(value) || value.Length > maximum) throw new ControlledRecordValidationException($"Indique {label} (máximo {maximum} caracteres)."); }
}

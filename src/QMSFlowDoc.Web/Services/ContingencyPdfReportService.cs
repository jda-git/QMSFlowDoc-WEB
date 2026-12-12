using QMSFlowDoc.Domain.Entities;

namespace QMSFlowDoc.Web.Services;

public sealed class ContingencyPdfReportService
{
    public byte[] Create(ContingencyIncident incident, string laboratoryName)
    {
        var sections = new List<ControlledRecordSection>
        {
            new("REG-CIT-GEN-008-01", "Activación y comunicaciones", new ControlledRecordField[]
            {
                new("Activación", Date(incident.ActivatedAt)), new("Nivel", incident.Level), new("Causa", incident.Cause),
                new("Sistemas afectados", incident.AffectedSystems), new("Alcance / pruebas afectadas", incident.AffectedScope),
                new("Responsable", incident.ResponsiblePerson), new("Comunicaciones realizadas", incident.Communications),
                new("Próxima revisión", Date(incident.NextReviewAt)), new("Registrado por", incident.CreatedByName),
                new("Fecha de registro", Date(incident.CreatedAt)),
                new("Documento anexo", incident.EvidenceDocument is null ? incident.EvidenceDocumentId?.ToString() ?? "Sin documento vinculado" : $"{incident.EvidenceDocument.DocCode} - {incident.EvidenceDocument.Title} (ID: {incident.EvidenceDocumentId})"),
                new("Confidencialidad", "El detalle clínico identificable se conserva en LIS/HCE. Este expediente utiliza referencias seudonimizadas.")
            })
        };

        var affected = new List<ControlledRecordField>();
        foreach (var item in incident.AffectedStudies.OrderBy(s => s.RecordedAt).ThenBy(s => s.Id))
            affected.Add(new($"Referencia: {item.ReferenceCode}",
                $"Estudio/proceso: {item.StudyOrProcess}\nPrioridad: {item.Priority}\nLímite de estabilidad: {Date(item.StabilityDeadline)}\nDecisión: {item.Decision}\nLimitación/comunicación: {item.LimitationOrCommunication ?? "No consta"}\nRegistrado por: {item.RecordedByName}\nFecha de registro: {Date(item.RecordedAt)}\nCierre individual: {Date(item.ClosedAt)}"));
        if (affected.Count == 0) affected.Add(new("Estudios afectados", "No se han registrado estudios en este expediente."));
        sections.Add(new("REG-CIT-GEN-008-02", "Estudios afectados", affected));

        var manual = new List<ControlledRecordField>();
        foreach (var item in incident.ManualProcessings.OrderBy(p => p.RecordedAt).ThenBy(p => p.Id))
            manual.Add(new($"Referencia: {item.RequestReference}",
                $"Fecha/hora de registro: {Date(item.RecordedAt)}\nActividad: {item.Activity}\nRealizada por: {item.PerformedBy}\nConciliación LIS: {(item.ReconciledWithLis ? "Completada" : "Pendiente")}\nFecha conciliación: {Date(item.ReconciledAt)}\nConciliado por: {item.ReconciledByName ?? "No consta"}\nNotas: {item.ReconciliationNotes ?? "No consta"}"));
        if (manual.Count == 0) manual.Add(new("Procesamiento manual", "No se han registrado actividades manuales en este expediente."));
        sections.Add(new("REG-CIT-GEN-008-03", "Procesamiento manual y conciliación", manual));

        sections.Add(new("REG-CIT-GEN-008-05", "Cierre y revisión postcontingencia", new ControlledRecordField[]
        {
            new("Estado", Label(incident.Status)), new("Fecha/hora de cierre", Date(incident.ClosedAt)),
            new("Cierre confirmado por", incident.ClosedByName), new("Identificador del aprobador", incident.ClosedByUserId?.ToString()),
            new("Resumen de cierre e impacto", incident.ClosureSummary), new("Conciliación y trazabilidad", incident.ReconciliationSummary),
            new("Eficacia y acciones derivadas / CAPA", incident.EffectivenessReview)
        }));

        return new ControlledRecordPdfService().Create(new(laboratoryName, incident.IncidentNumber,
            "Expediente de continuidad y contingencias", Label(incident.Status), incident.TemplateVersion,
            incident.RevisionToken.ToString("N"), sections));
    }

    private static string Date(DateTime? value) => value.HasValue
        ? value.Value.ToString("dd/MM/yyyy HH:mm 'UTC'") : "No consta";
    private static string Label(ContingencyIncidentStatus status) => status switch
    { ContingencyIncidentStatus.ACTIVE => "Activo (copia provisional)", ContingencyIncidentStatus.CLOSED => "Cerrado", _ => "Anulado" };
}

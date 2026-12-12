using QMSFlowDoc.Domain.Entities;

namespace QMSFlowDoc.Web.Services;

public sealed class DocumentPublicationPdfService
{
    public byte[] Record(DocumentPublication p, string laboratory) => new ControlledRecordPdfService().Create(new(laboratory, p.RecordNumber, p.BaseVersionId.HasValue ? "Publicación controlada de sucesora documental" : "Primera publicación documental controlada", DocumentPublicationService.Status(p.Status), "1.2", p.RevisionToken.ToString("N"), new[] {
        new ControlledRecordSection("REG-CIT-GEN-006-02", "Aprobación y entrada en vigor diferenciadas", new ControlledRecordField[] {
            new(p.BaseVersionId.HasValue ? "Versión base conservada" : "Publicación inicial, sin versión operativa anterior", p.BaseSnapshot), new("Versión candidata y fuente fijada", p.CandidateSnapshot), new("Motivo, cambios e instrucciones", p.Instructions),
            new("Preparación", $"{p.CreatedByName}; {Utc(p.CreatedAt)}"), new("Aprobación de contenido", $"{p.ApprovedByName ?? "Pendiente"}; {Utc(p.ApprovedAt)}"),
            new("Fecha prevista / revisión", $"Fecha prevista mínima local: {p.PlannedEffectiveOn?.ToString("dd/MM/yyyy") ?? "No fijada"}\nPróxima revisión: {p.NextReviewOn?.ToString("dd/MM/yyyy") ?? "No fijada"}"),
            new("Alcance nominal fijado al aprobar", string.Join("\n", DocumentPublicationService.Readers(p).Select(r => $"{r.Name}; cuenta {r.UserId}; perfil {r.StaffProfileId}")) is { Length: > 0 } names ? names : "Sin lectores obligatorios: consultar justificación en la decisión de aprobación"),
            new("Publicación real", $"{p.PublishedByName ?? "Pendiente"}; {Utc(p.PublishedAt)}\n{p.PublicationEvidence ?? "Sin constancia final de comunicación/implantación/retirada"}"),
            new(p.BaseVersionId.HasValue ? "Huella de base y candidata" : "Huella de preparación inicial y candidata aprobada", p.BaseFingerprint + "\n" + p.CandidateFingerprint) }),
        new ControlledRecordSection("REG-CIT-GEN-006-02", "Alcance e historial de decisiones", new[] { new ControlledRecordField("Alcance", "La fecha prevista no activa automáticamente el PNT. Solo la publicación final con comprobación de lecturas, fuente y condiciones cambia la versión operativa. No se inventan fechas retrospectivas. El responsable ejecuta y evidencia comunicación, índice y retirada física; QMS no realiza esas actuaciones externas ni acredita competencia por una lectura. Modelo pendiente de validación del laboratorio.") }.Concat(p.Actions.OrderBy(a => a.At).Select(a => new ControlledRecordField(a.Action, $"{a.UserName}; {Utc(a.At)}\n{DocumentPublicationService.ActionNotes(a)}"))).ToArray()) }.Concat(UrgencySections(p)).ToArray()));
    public byte[] List(IReadOnlyList<DocumentPublication> items, string laboratory, string filter) => new ControlledRecordPdfService().Create(new(laboratory, "Índice de publicaciones", "Publicaciones documentales programadas", "Seguimiento", "1.1", DateTime.UtcNow.ToString("yyyyMMddHHmmss"), new[] { new ControlledRecordSection("REG-CIT-GEN-006-02", "Listado filtrado", new[] { new ControlledRecordField("Filtros y alcance", filter + "\nAprobación y publicación son decisiones distintas. La fecha prevista no es la fecha real de efecto.") }.Concat(items.Select(p => new ControlledRecordField(p.RecordNumber, $"{DocumentPublicationService.Status(p.Status)}\n{p.CandidateSnapshot.Split('\n')[0]}\nPrevista: {p.PlannedEffectiveOn:dd/MM/yyyy}; publicada: {Utc(p.PublishedAt)}\nAprobación: {p.ApprovedByName ?? "Pendiente"}; publicación: {p.PublishedByName ?? "Pendiente"}" + UrgencySummary(p), KeepTogether: true))).ToArray()) }));
    private static string UrgencySummary(DocumentPublication p) => DocumentPublicationService.Urgency(p) is { } plan ? $"\n{DocumentPublicationService.UrgencyStatus(p, DateTime.Today)}\nVigencia hasta {plan.ValidUntil:dd/MM/yyyy}; regularización límite {plan.RegularizeBy:dd/MM/yyyy}; responsable {plan.ResponsibleName}; cierre {Utc(p.RegularizedAt)}" : "";
    private static IEnumerable<ControlledRecordSection> UrgencySections(DocumentPublication p)
    {
        var plan = DocumentPublicationService.Urgency(p); if (plan == null) yield break;
        yield return new("REG-CIT-GEN-006-02", "Urgencia temporal y regularización", new ControlledRecordField[] {
            new("Estado al emitir", DocumentPublicationService.UrgencyStatus(p, DateTime.Today)),
            new("Motivo y riesgo de esperar", plan.ReasonAndRisk), new("Alcance", plan.Scope), new("Seguridad, validez y competencia esenciales", plan.SafetyAndCompetence),
            new("Comunicación e instrucciones esenciales", plan.EssentialCommunicationEvidence), new("Trámites pendientes y plan", plan.PendingFormalities),
            new("Responsable fijado", $"{plan.ResponsibleName}; perfil {plan.ResponsibleStaffId}; cuenta {plan.ResponsibleUserId}"),
            new("Vigencia y fecha límite", $"Vigencia temporal hasta {plan.ValidUntil:dd/MM/yyyy}, día incluido. Regularizar antes de finalizar {plan.RegularizeBy:dd/MM/yyyy}. No se amplían por reloj ni por una revisión sin cambios."),
            new("Límites de uso", "La urgencia no omite revisión, aprobación, competencia, autorización ni validez del método. QMS no suspende equipos ni recoge papel: el responsable actúa sobre la actividad y las copias. Ante uso inseguro o vencimiento, retirada/sustitución y, si procede, GEN-008.") });
        if (p.RegularizedAt.HasValue && p.RegularizationJson != null)
        {
            var c = System.Text.Json.JsonSerializer.Deserialize<DocumentUrgencyClosure>(p.RegularizationJson) ?? throw new InvalidOperationException("Invalid urgency closure");
            yield return new("REG-CIT-GEN-006-02", "Cierre urgente conservado", new ControlledRecordField[] {
                new("Decisión", (c.EndedByWithdrawalOrReplacement ? "Cierre por retirada/sustitución, sin rehabilitar fuente" : "Regularización documental dentro de vigencia") + $"\n{p.RegularizedByName}; {Utc(p.RegularizedAt)}"),
                new("Plazo de regularización", p.RegularizedAt.Value.ToLocalTime().Date > plan.RegularizeBy.Date ? "Cierre registrado FUERA DE PLAZO; conserve desviación, impacto y acciones en la conclusión. No se cambia la fecha límite original." : "Cierre registrado dentro del plazo documentado."),
                new("Formación y comunicación", c.TrainingAndCommunication), new("Índice, copias y eficacia", c.IndexCopiesAndEffectiveness), new("Conclusión y acciones", c.Conclusion),
                new("Evidencia de cierre referenciada", $"{c.Evidence.Code}; edición {c.Evidence.Version}\n{c.Evidence.RepositoryReference}\nAprobación/custodia: {c.Evidence.ApprovedBy}; {c.Evidence.ApprovedOn:dd/MM/yyyy}\nSHA-256: {c.Evidence.Sha256}\nReferencia declarada y comprobada por el custodio; QMS no descarga el archivo externo ni valida su firma.") });
        }
    }
    private static string Utc(DateTime? value) => value?.ToString("dd/MM/yyyy HH:mm 'UTC'") ?? "No consta";
}

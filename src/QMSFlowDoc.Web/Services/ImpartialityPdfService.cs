using QMSFlowDoc.Domain.Entities;

namespace QMSFlowDoc.Web.Services;

public sealed class ImpartialityPdfService
{
    public byte[] Case(ImpartialityCase record, string laboratory)
    {
        var p = ImpartialityData.Statement(record);
        var sections = new List<ControlledRecordSection> { new("REG-CIT-GEN-005-01", "Declaración nominal", new ControlledRecordField[]
        {
            new("Profesional, cargo y unidad", $"{record.DeclarantName}\n{record.DeclarantPosition}; {record.DeclarantDepartment}\nID de cuenta: {record.DeclarantUserId}"),
            new("Fecha, motivo y próxima declaración", $"{Day(p.DeclarationDate)}; {ImpartialityData.Reason(p.Reason)}\nPróxima declaración: {Day(p.NextDeclarationDate)}"),
            new("Actividad afectada", p.Scope), new("Situación declarada", (p.HasConflict ? "Declara conflicto real, potencial o aparente" : "Declaración negativa: no declara conflicto") + "\n" + p.Description),
            new("Personas implicadas e independencia", record.InvolvedPeopleSnapshot ?? "Pendiente de confirmación"),
            new("Escalado por afectación a responsables", $"Afecta a responsables según declaración: {(p.AffectsLeadership ? "Sí" : "No")}\nRevisión institucional requerida al confirmar: {(record.RequiresInstitutionalReview ? "Sí" : "No")}"),
            new("Confirmación nominal", $"Veracidad y comunicación de cambios declaradas: {(p.TruthfulnessAcknowledged ? "Sí" : "No")}\nConfirmado por: {record.SubmittedByName ?? "Pendiente"}; {Utc(record.SubmittedAt)}\n{(record.SubmittedAt is null ? "Borrador sin confirmar" : record.SubmittedByDeclarant ? "Confirmación personal mediante contraseña; no es firma digital cualificada" : "Registro por tercero: comprobar PDF nominal firmado vinculado")}"),
            new("Documento firmado vinculado", record.SignedEvidenceSnapshot ?? (p.SignedEvidenceVersionId.HasValue ? $"Versión ID {p.SignedEvidenceVersionId}; pendiente de fijar" : "Sin anexo firmado; constancia nativa si fue confirmada por el declarante")),
            new("Autoría y conservación", $"Registrado por {record.CreatedByName}; {Utc(record.CreatedAt)}\nMotivo: {record.ChangeReason}\nInformación nominal restringida. No incorporar pacientes, historias clínicas ni datos de terceros ajenos al caso.")
        }) };
        foreach (var review in record.Reviews.OrderBy(r => r.Number))
        {
            var a = ImpartialityData.Assessment(review);
            sections.Add(new("REG-CIT-GEN-005-01", $"Evaluación y seguimiento {review.Number}", new ControlledRecordField[]
            {
                new("Decisor y fecha", $"{review.AssessedByName}; {review.AssessedByRoles}\n{Utc(review.AssessedAt)}\nIndependencia: {a.IndependenceStatement}"),
                new("Riesgo inicial y residual previsto", $"Inicial: {ImpartialityData.Risk(a.InitialRisk)}\nResidual previsto: {ImpartialityData.Risk(a.PlannedResidualRisk)}\n{a.ImpactRationale}"),
                new("Medidas y resolución", $"{ImpartialityData.Measure(a.Measure)}\n{a.Measures}\nRetirada de decisión confirmada: {(a.WithdrawalConfirmed ? "Sí" : "No")}"),
                new("Responsable, plazo y revisión", $"{review.OwnerName}; plazo {Day(a.ActionDueDate)}\nPróxima revisión: {Day(a.NextReviewDate)}"),
                new("Resolución institucional y evidencias de evaluación", $"{a.InstitutionalAuthority}\n{review.EvidenceSnapshot}"),
                new("Eficacia y riesgo residual real", $"{review.EffectivenessVerification ?? "Pendiente de comprobar"}\nResidual real: {(review.ActualResidualRisk.HasValue ? ImpartialityData.Risk(review.ActualResidualRisk.Value) : "No comprobado")}"),
                new("Evidencias de cierre", review.ClosureEvidenceSnapshot),
                new("Cierre de la revisión", $"{review.ClosedByName ?? "Pendiente"}; {Utc(review.ClosedAt)}\nEl cierre de una revisión no extingue las medidas que siguen vigentes."),
                new("Medidas tras el cierre y finalización expresa", (review.ClosedAt is null ? "Pendiente de decisión de cierre" : review.MeasuresContinue ? $"Se mantienen según cierre original; revisión {Day(review.MeasureReviewDate)}\n{(review.MeasuresEndedAt.HasValue ? "Finalizadas mediante resolución posterior" : "VIGENTES")}" : "No se mantienen; comprobar justificación y eficacia registradas") +
                    (review.MeasuresEndedAt.HasValue ? $"\nFinalización expresa posterior: {review.MeasuresEndedByName}; {Utc(review.MeasuresEndedAt)}\n{review.MeasuresEndReason}" : ""))
            }));
        }
        if (record.AnnulledAt.HasValue) sections.Add(new("REG-CIT-GEN-005-01", "Anulación sin borrado", new[] { new ControlledRecordField("Motivo, responsable y fecha", $"{record.AnnulmentReason}\n{record.AnnulledByName}; {Utc(record.AnnulledAt)}") }));
        return Render(laboratory, record.CaseNumber, "Declaración y gestión de conflictos de interés", ImpartialityData.Status(record.Status), record.TemplateVersion, record.RevisionToken.ToString("N"), sections);
    }
    public byte[] List(IReadOnlyList<ImpartialityCase> records, string laboratory, string filter) => Render(laboratory, "GEN-005-01 / índice", "Listado restringido de declaraciones", "Resumen de consulta", "1.0", DateTime.UtcNow.ToString("yyyyMMddHHmmss"), new[]
    {
        new ControlledRecordSection("REG-CIT-GEN-005-01", "Listado filtrado", new[] { new ControlledRecordField("Filtro y confidencialidad", filter + "\nInformación nominal restringida; custodiar conforme a la política del centro.") }.Concat(records.Select(c => new ControlledRecordField(c.CaseNumber + " - " + c.DeclarantName,
            $"{Day(ImpartialityData.Statement(c).DeclarationDate)}; {ImpartialityData.Reason(ImpartialityData.Statement(c).Reason)}\n{ImpartialityData.Status(c.Status)}\nPróxima declaración: {Day(ImpartialityData.Statement(c).NextDeclarationDate)}; medidas vigentes: {c.Reviews.Count(ImpartialityData.ActiveMeasure)}"))).ToArray())
    });
    public byte[] Legacy(ImpartialityDeclaration old, string laboratory) => Render(laboratory, old.Id.ToString(), "Registro histórico de imparcialidad", "Histórico anterior - no validado por el nuevo circuito", "Histórico", "Sin token de revisión original", new[]
    {
        new ControlledRecordSection("HIST-IMPARCIALIDAD", "Contenido original conservado", new ControlledRecordField[]
        {
            new("Advertencia", "Esta copia no acredita firma nominal, evaluación independiente ni eficacia. No se han completado campos retrospectivamente ni convertido el histórico en un nuevo registro aprobado."),
            new("Declarante y fecha original", $"{old.DeclarantName}; {Utc(old.DeclaredAt)}"), new("Ámbito / declaración", old.Scope + "\n" + old.Description),
            new("Mitigación y decisión originales", old.Mitigation + "\n" + old.Decision), new("Revisión original", $"{old.ReviewerName}; {Utc(old.ReviewedAt)}\nPróxima revisión: {Day(old.NextReviewDate)}; estado almacenado: {old.Status}"),
            new("Referencia documental original", old.EvidenceDocumentId?.ToString() ?? "No consta")
        })
    });
    private static byte[] Render(string lab, string id, string title, string status, string model, string revision, IReadOnlyList<ControlledRecordSection> sections) => new ControlledRecordPdfService().Create(new(lab, id, title, status, model, revision, sections));
    private static string Day(DateTime? value) => value?.ToString("dd/MM/yyyy") ?? "No consta";
    private static string Utc(DateTime? value) => value?.ToString("dd/MM/yyyy HH:mm 'UTC'") ?? "No consta";
}

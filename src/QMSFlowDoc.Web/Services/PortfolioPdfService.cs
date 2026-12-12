using QMSFlowDoc.Domain.Entities;

namespace QMSFlowDoc.Web.Services;

public sealed class PortfolioPdfService
{
    public byte[] Record(PortfolioRecord record, string laboratory)
    {
        var p = PortfolioData.Read(record); var code = PortfolioData.Code(record.Kind);
        var sections = new List<ControlledRecordSection>
        {
            new(code, "Identificación y evaluación", new ControlledRecordField[]
            {
                new("Título / tipo", record.Title + "\n" + PortfolioData.Kind(record.Kind)),
                new("Evaluación previa vinculada", record.PreviousRecordId?.ToString() ?? "No consta"),
                new("Fecha y periodo revisado", $"Evaluación: {Day(p.ReviewDate)}\nPeriodo: {(record.Kind == PortfolioRecordKind.ANNUAL_REVIEW ? Day(p.PeriodFrom) + " - " + Day(p.PeriodTo) : "Cambio específico")}\nPróxima revisión anual: {(record.Kind == PortfolioRecordKind.ANNUAL_REVIEW ? Day(p.NextReviewDate) : "No modifica el calendario anual")}"),
                new("Participantes y funciones", p.ParticipantsSnapshot ?? $"Borrador, funciones pendientes de confirmar.\nResponsable técnico ID: {p.TechnicalLeadStaffId}\nCalidad ID: {p.QualityLeadStaffId}\nFacultativo ID: {p.ClinicalLeadStaffId}\nOtros: {p.OtherParticipants}"),
                new("Motivo y decisión", $"{p.Reason}\nDecisión: {PortfolioData.Decision(p.Decision)}\n{record.ApprovalNotes}"),
                new("Conciliación por prestación y matriz", p.ScopeReconciliation),
                new("Fuente maestra y evidencias revisadas", p.DocumentsSnapshot ?? $"Referencias aún no fijadas (borrador).\nANX-CIT-008, versión ID: {p.MasterDocumentVersionId}\nEvidencias, versiones ID: {string.Join(", ", p.EvidenceVersionIds)}"),
                new("Límite de uso", "Este expediente conserva la evaluación. ANX-CIT-008 sigue siendo la fuente maestra. La aprobación de un plan no autoriza el uso clínico, no concede acreditación y no sustituye la aptitud técnica, los controles ni la autorización del personal.")
            })
        };
        if (record.Kind == PortfolioRecordKind.ANNUAL_REVIEW)
            sections.Add(new(code, "Datos de entrada para la revisión anual", new ControlledRecordField[]
            {
                new("Actividad, demanda y TAT", p.ActivityAndTat), new("Incidencias, IQC, EQA/PEEC e indicadores existentes", p.QualityAndIncidents),
                new("Validaciones, reactivos y concordancia de paneles EuroFlow", p.ValidationAndPanels), new("Recursos, formación, utilidad clínica y feedback de usuarios", p.ResourcesAndFeedback),
                new("Resumen de decisiones", string.Join("\n", p.Items.Select(i => $"{PortfolioData.Action(i.Action)}: {i.Code} - {i.Name}; matriz {i.Matrix}")))
            }));
        else
            sections.Add(new(code, "Control del cambio", new ControlledRecordField[]
            {
                new("Tipo y descripción", PortfolioData.Change(p.ChangeKind) + "\n" + p.ChangeDescription), new("Evaluación de impacto", p.ImpactAssessment),
                new("Validación / verificación", PortfolioData.Validation(p.ValidationNeed) + "\n" + p.ValidationPlan), new("Condiciones para liberar el cambio", p.ReleaseConditions)
            }));
        sections[^1] = sections[^1] with { Fields = sections[^1].Fields.Concat(new ControlledRecordField[] {
            new("Riesgos identificados y medidas", p.RisksAndActions), new("Documentos, sistemas e informes afectados", p.DocumentsAffected),
            new("Comunicación a usuarios", PortfolioData.Communication(p.Communication) + "\n" + p.CommunicationPlan)
        }).ToArray() };
        foreach (var item in p.Items)
            sections.Add(new(code, item.Code + " - " + item.Name + " / " + item.Matrix, new ControlledRecordField[]
            {
                new("Área y uso previsto", item.DiagnosticArea + "\n" + item.IntendedUse), new("Estado previo", PortfolioData.State(item.Before)), new("Estado posterior evaluado / propuesto", PortfolioData.State(item.After)),
                new("Decisión y justificación", PortfolioData.Action(item.Action) + "\n" + item.Rationale), new("Acciones, responsable y plazo", $"{item.Actions}\nResponsable: {item.OwnerName ?? "Pendiente"}\nPlazo: {Day(item.DueDate)}"),
                new("Método y versiones revisadas (instantánea)", item.MethodSnapshot ?? $"Método QMS ID: {item.MethodId?.ToString() ?? "Sin vínculo"}; instantánea pendiente de aprobación")
            }));
        sections.Add(new(code, "Aprobación, cierre y trazabilidad", new ControlledRecordField[]
        {
            new("Autoría", $"{record.CreatedByName}; {Utc(record.CreatedAt)}\nMotivo de alta/edición: {record.ChangeReason}"),
            new("Evaluación formal", $"{record.ApprovedByName ?? "Pendiente"}; {Utc(record.ApprovedAt)}\n{record.ApprovalNotes}"),
            new("Seguimiento, implantación y eficacia", record.ClosureVerification), new("Conciliación documental al cierre", record.ReconciliationEvidence),
            new("Documentos vigentes conciliados", record.ClosureDocumentsSnapshot), new("Comunicación realizada", record.CommunicationEvidence),
            new("Aptitud técnica, controles y autorizaciones / no liberación", record.ReleaseVerification), new("Cierre", $"{record.ClosedByName ?? "Pendiente"}; {Utc(record.ClosedAt)}"),
            new("Anulación", record.AnnulledAt.HasValue ? $"{record.AnnulledByName}; {Utc(record.AnnulledAt)}\n{record.AnnulmentReason}" : "No anulado"),
            new("Huella de la evaluación", PortfolioData.DefinitionHash(record))
        }));
        return new ControlledRecordPdfService().Create(new(laboratory, record.RecordNumber + " / evaluación " + record.EvaluationVersion, PortfolioData.Kind(record.Kind) + " de cartera", PortfolioData.Status(record.Status), record.TemplateVersion, record.RevisionToken.ToString("N"), sections));
    }
    public byte[] List(IReadOnlyList<PortfolioRecord> records, string laboratory, string filter) => new ControlledRecordPdfService().Create(new(laboratory,
        "GEN-003 / índice", "Listado de revisión y cambios de cartera", "Resumen de consulta", "1.0", DateTime.UtcNow.ToString("yyyyMMddHHmmss"), new[]
        {
            new ControlledRecordSection("REG-CIT-GEN-003-01/02", "Listado filtrado", new[] { new ControlledRecordField("Filtro", filter) }.Concat(records.Select(r => new ControlledRecordField(r.RecordNumber + " / evaluación " + r.EvaluationVersion + " - " + r.Title,
                $"{PortfolioData.Kind(r.Kind)}; {PortfolioData.Status(r.Status)}\nDecisión: {PortfolioData.Decision(PortfolioData.Read(r).Decision)}; fecha {Day(PortfolioData.Read(r).ReviewDate)}\nEvaluado por: {r.ApprovedByName ?? "Pendiente"}; cierre {Utc(r.ClosedAt)}"))).ToArray())
        }));
    private static string Day(DateTime? date) => date?.ToString("dd/MM/yyyy") ?? "No consta";
    private static string Utc(DateTime? date) => date?.ToString("dd/MM/yyyy HH:mm 'UTC'") ?? "No consta";
}

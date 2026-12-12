using QMSFlowDoc.Domain.Entities;

namespace QMSFlowDoc.Web.Services;

public sealed class ProcessMapPdfService
{
    public byte[] Matrix(ProcessMapRecord map, string laboratory)
    {
        var sections = new List<ControlledRecordSection>
        {
            new("ANX-CIT-GEN-002-02", "Control de la matriz", new ControlledRecordField[]
            {
                new("Mapa y alcance", $"{map.Title}\n{map.Scope}"),
                new("Vigencia y revisión", $"Entrada en vigor: {Day(map.EffectiveFrom)}\nPróxima revisión: {Day(ProcessMapData.NextReview(map))}\nEstado: {ProcessMapData.Status(map)}"),
                new("Autoría y control de cambios", $"Registrado por: {map.CreatedByName}\nCreación: {Utc(map.CreatedAt)}\nMotivo: {map.ChangeReason}\nRevisión previa: {map.PreviousMapId?.ToString() ?? "No consta"}"),
                new("Aprobación", $"Profesional: {map.ApprovedByName ?? "Pendiente"}\nFecha: {Utc(map.ApprovedAt)}\nJustificación: {map.ApprovalNotes ?? "No consta"}"),
                new("Mapa gráfico / anexo documental", map.GraphEvidenceSnapshot ?? $"No fijado al aprobar. ID seleccionado en borrador: {map.GraphDocumentVersionId?.ToString() ?? "No consta"}"),
                new("Huella de la definición", ProcessMapData.DefinitionHash(map)),
                new("Uso y confidencialidad", "La matriz identifica procesos, documentos y repositorios. No registra pacientes, peticiones, resultados clínicos ni archivos FCS. Las evidencias primarias permanecen en sus sistemas originales.")
            })
        };
        foreach (var row in ProcessMapData.Rows(map))
            sections.Add(new("ANX-CIT-GEN-002-02", $"{row.Code} - {row.Name}", new ControlledRecordField[]
            {
                new("Categoría y responsable", $"{ProcessMapData.Category(row.Category)}\n{row.OwnerName}"),
                new("Entradas", row.Inputs), new("Salidas", row.Outputs), new("Interfaces e interacciones", row.Interfaces),
                new("Riesgos y controles esenciales", row.RisksAndControls),
                new("Registros / evidencias y repositorios originales", row.EvidenceReferences),
                new("PNT rector y documentos asociados (versiones fijadas)", row.DocumentsSnapshot ?? "Pendientes de aprobación"),
                new("Indicadores vinculados en QMS", string.IsNullOrEmpty(row.IndicatorsSnapshot) ? "Sin indicadores QMS vinculados" : row.IndicatorsSnapshot),
                new("Indicadores externos / justificación de no aplicación", row.ExternalIndicatorReferences)
            }));
        sections.Add(new("ANX-CIT-GEN-002-02", "Historial de revisiones y retirada", new ControlledRecordField[]
        {
            new("Revisiones registradas", string.Join("\n", map.Reviews.OrderBy(r => r.ReviewDate).Select(r => $"{r.ReviewNumber}: {Day(r.ReviewDate)}; {(r.IsAnnulled ? "ANULADA" : Decision(r.Decision))}; próxima revisión {Day(r.NextReviewDate)}; confirmado por {r.ConfirmedByName}"))),
            new("Retirada / sustitución", $"Fecha: {Utc(map.EndedAt)}\nProfesional: {map.EndedByName ?? "No consta"}\nMotivo: {map.EndReason ?? "No consta"}")
        }));
        return Render(map, laboratory, "Matriz de procesos, PNT y evidencias", $"{map.MapNumber} / v{map.Version}", ProcessMapData.Status(map), sections);
    }

    public byte[] Review(ProcessMapRecord map, ProcessMapReview review, string laboratory)
    {
        if (review.ProcessMapRecordId != map.Id) throw new ControlledRecordValidationException("La revisión no pertenece a esta versión del mapa.");
        var sources = string.Join("\n\n", ProcessMapData.Rows(map).Select(r => $"{r.Code} - {r.Name}\n{r.DocumentsSnapshot}\nIndicadores QMS: {r.IndicatorsSnapshot}\nReferencias externas: {r.ExternalIndicatorReferences}"));
        return Render(map, laboratory, "Constancia de revisión del mapa de procesos", review.ReviewNumber,
            review.IsAnnulled ? "ANULADA - consultar historial" : "Revisión confirmada", new ControlledRecordSection[]
            {
                new("REG-CIT-GEN-006-02", "Revisión del mapa y su matriz documental", new ControlledRecordField[]
                {
                    new("Objeto revisado", $"{map.Title}\n{review.ReviewedVersionSnapshot}"), new("Fecha y participantes", $"Fecha: {Day(review.ReviewDate)}\nParticipantes: {review.Participants}"),
                    new("Decisión y conclusiones", $"{Decision(review.Decision)}\n{review.Conclusions}"),
                    new("Acciones derivadas", $"Acciones: {review.ActionPlan ?? "No requeridas"}\nResponsable: {review.ActionOwnerName ?? "No aplica"}\nPlazo: {Day(review.ActionDueDate)}"),
                    new("Próxima revisión", Day(review.NextReviewDate)), new("Acta / evidencia anexa", review.EvidenceSnapshot ?? "Constancia registrada en QMS, sin acta externa vinculada"),
                    new("Confirmación de la revisión", $"Profesional: {review.ConfirmedByName}\nID: {review.ConfirmedByUserId}\nFecha: {Utc(review.ConfirmedAt)}"),
                    new("Eficacia y cierre de acciones", $"Comprobación: {review.EffectivenessReview ?? "No consta"}\nCierre: {Utc(review.ActionsCompletedAt)}\nProfesional: {review.ActionsCompletedByName ?? "No consta"}"),
                    new("Anulación", $"Estado: {(review.IsAnnulled ? "ANULADA" : "No anulada")}\nMotivo: {review.AnnulmentReason ?? "No consta"}\nProfesional: {review.AnnulledByName ?? "No consta"}\nFecha: {Utc(review.AnnulledAt)}")
                }),
                new("ANX-CIT-GEN-002-02", "Versiones documentales e indicadores revisados", new[] { new ControlledRecordField("Referencias fijadas en la versión del mapa", sources) })
            }, review.RevisionToken.ToString("N"));
    }

    public byte[] List(IReadOnlyList<ProcessMapRecord> maps, string laboratory, string filter)
    {
        var fields = new List<ControlledRecordField> { new("Filtro", filter) };
        fields.AddRange(maps.Select(m => new ControlledRecordField($"{m.Title} - {m.MapNumber} / v{m.Version}",
            $"Estado: {ProcessMapData.Status(m)}\nProcesos: {ProcessMapData.Rows(m).Count}\nPróxima revisión: {Day(ProcessMapData.NextReview(m))}\nAcciones pendientes: {m.Reviews.Count(r => !r.IsAnnulled && r.Decision == ProcessReviewDecision.CHANGES_REQUIRED && !r.ActionsCompletedAt.HasValue)}")));
        return new ControlledRecordPdfService().Create(new(laboratory, "ANX-CIT-GEN-002-02 / índice", "Listado de mapas de procesos", "Resumen de consulta", "1.0", DateTime.UtcNow.ToString("yyyyMMddHHmmss"), new[] { new ControlledRecordSection("ANX-CIT-GEN-002-02", "Listado filtrado", fields) }));
    }
    private static byte[] Render(ProcessMapRecord map, string lab, string title, string id, string status, IReadOnlyList<ControlledRecordSection> sections, string? revision = null) =>
        new ControlledRecordPdfService().Create(new(lab, id, title, status, map.TemplateVersion, revision ?? map.RevisionToken.ToString("N"), sections));
    public static string Decision(ProcessReviewDecision decision) => decision == ProcessReviewDecision.NO_CHANGES ? "Revisión sin cambios" : "Requiere cambios / acciones";
    private static string Day(DateTime? value) => value?.ToString("dd/MM/yyyy") ?? "No consta";
    private static string Utc(DateTime? value) => value?.ToString("dd/MM/yyyy HH:mm 'UTC'") ?? "No consta";
}

using QMSFlowDoc.Domain.Entities;

namespace QMSFlowDoc.Web.Services;

public sealed class SecondaryUsePdfService
{
    private const string Code = "REG-CIT-GEN-005-04";
    public byte[] Case(SecondaryUseCase c, string laboratory)
    {
        var p = SecondaryUseData.Plan(c); var sections = new List<ControlledRecordSection>
        {
            new(Code, "Solicitud, alcance y responsables", new ControlledRecordField[]
            {
                new("Proyecto / conjunto definido", $"{c.Title}\nFinalidad: {SecondaryUseData.Purpose(p.Purpose)}; material: {SecondaryUseData.Material(p.Material)}\n{p.PurposeAndScope}"),
                new("Responsable y personal asignado", $"Solicitante: {c.RequesterName}\n{c.ParticipantsSnapshot ?? "Participantes aún no fijados al autorizar"}"),
                new("Fechas", $"Solicitud: {Day(p.RequestedOn)}; inicio: {Day(p.StartsOn)}; fin: {Day(p.EndsOn)}; revisión: {Day(p.ReviewDueOn)}"),
                new("Elementos y custodia de origen", $"{p.MaterialsDescription}\nOriginales: {p.OriginalRepository}\n{Reference(p.SourceInventory)}"),
                new("Dossier equivalente (sin duplicar archivos)", Reference(p.EquivalentDossier)),
                new("Destinatarios y destinos autorizados", $"Destinatarios: {string.Join("; ", p.Recipients)}\nDestinos: {string.Join("; ", p.Destinations)}\nEntrega externa prevista: {Yes(p.ExternalRecipients)}"),
                new("Clasificación de la actividad", $"{p.ActivityClassification}\nHubo duda: {Yes(p.ClassificationWasUncertain)}; indicadores de investigación/producto: {Yes(p.ResearchOrProductTriggers)}"),
                new("Prioridad asistencial", $"Garantía declarada: {Yes(p.ClinicalPriorityProtected)}\n{p.ClinicalPriorityAndResources}")
            }),
            new(Code, "Protección, autorizaciones y conservación", new ControlledRecordField[]
            {
                new("Base jurídica y consentimiento / condiciones institucionales", p.LegalBasisAndConsent),
                new("Protección y minimización", $"{SecondaryUseData.Protection(p.Protection)}\n{p.MinimisationProcedure}\nInformación de correspondencia conservada: {Yes(p.HasLinkageKey)}\nGarantía de separación (no contiene la clave): {p.SeparateKeyCustodyAssurance}"),
                new("Reidentificación y aceptación del riesgo", $"{p.ReidentificationAssessment}\nMáximo residual autorizado: {SecondaryUseData.Risk(p.MaximumResidualRisk)}\n{p.RiskAcceptanceCriteria}"),
                new("Autorizaciones y evidencias fijadas", c.AuthorisationEvidenceSnapshot ?? "Pendientes de comprobar y fijar. Este borrador no autoriza el uso."),
                new("Decisión final del plan", $"{c.AuthorisedByName ?? "Pendiente"}; {Utc(c.AuthorisedAt)}\n{c.AuthorisationNotes}"),
                new("Conservación y destino final previsto", $"Conservar al menos hasta: {Day(p.RetentionUntil)}; obligación adicional/bloqueo: {Yes(p.RetentionHold)}\n{p.RetentionRule}\n{p.FinalDispositionPlan}")
            })
        };
        if (p.IncludesFcs) sections.Add(new(Code, "Configuración FCS verificada para este plan", new ControlledRecordField[]
        {
            new("Infinicyt local", $"Versión/compilación: {p.FcsSoftwareVersion}\nConfiguración: {p.FcsConfiguration}"), new("Instrucción controlada de exportación", p.FcsExportInstructions),
            new("Inspección final autorizada", p.FinalInspectionMethod), new("Verificación local / INF-006", Reference(p.FcsLocalVerification)),
            new("Límite de QMS", "QMS conserva el expediente. No anonimiza archivos, no ejecuta Infinicyt y no demuestra por sí mismo que una copia sea anónima. El lote necesita comprobación final y decisión de uso.")
        }));
        foreach (var b in c.Batches.OrderBy(b => b.CreatedAt)) sections.Add(BatchSection(c, b));
        if (c.Events.Any()) sections.Add(EventsSection(c.Events));
        sections.Add(new(Code, "Trazabilidad y cierre", new ControlledRecordField[]
        {
            new("Autoría y control de cambios", $"{c.CreatedByName}; {Utc(c.CreatedAt)}\nMotivo: {c.ChangeReason}\nVersión previa ID: {c.PreviousCaseId?.ToString() ?? "No consta"}"),
            new("Decisiones de suspensión/sustitución/cierre", c.EndReason ?? "No constan"), new("Huella de definición y evidencias del plan", SecondaryUseData.DefinitionHash(c)),
            new("Confidencialidad y límites", "No contiene un inventario clínico ni claves de correspondencia. Las referencias se recuperan en repositorios restringidos. La autorización técnica no sustituye las decisiones institucionales, éticas ni de privacidad. Cerrar/registrar eliminación no borra archivos ni extingue obligaciones de custodia.")
        }));
        return Render(c, laboratory, "Expediente de uso secundario", c.CaseNumber + " / v" + c.Version, sections);
    }
    public byte[] Batch(SecondaryUseCase c, SecondaryUseBatch b, string laboratory)
    {
        if (b.CaseId != c.Id) throw new ControlledRecordValidationException("El lote no pertenece a esta versión del plan.");
        var sections = new List<ControlledRecordSection>
        {
            new(Code, "Plan que ampara el lote", new[] { new ControlledRecordField("Proyecto y autorización", $"{c.Title}\n{c.CaseNumber} / v{c.Version}; {SecondaryUseData.Status(c.Status)}\nAutorizado por {c.AuthorisedByName}; {Utc(c.AuthorisedAt)}\nHuella de definición: {SecondaryUseData.DefinitionHash(c)}") }), BatchSection(c, b)
        };
        var events = c.Events.Where(e => e.BatchId == b.Id).ToList(); if (events.Count != 0) sections.Add(EventsSection(events));
        return Render(c, laboratory, "Comprobación y decisión de lote", c.CaseNumber + " / v" + c.Version + " / " + b.Code, sections, b.RevisionToken.ToString("N"));
    }
    private static ControlledRecordSection BatchSection(SecondaryUseCase c, SecondaryUseBatch b)
    {
        if (b.CaseId != c.Id) throw new ControlledRecordValidationException("Hay un lote ajeno al expediente."); var p = SecondaryUseData.Batch(b);
        var fields = new List<ControlledRecordField>
        {
            new("Estado, identidad y preparación", $"{b.Code}; {SecondaryUseData.BatchStatus(b.Status)}\nPreparado/registrado inicialmente por: {b.PreparedByName}; {Utc(b.CreatedAt)}\nFecha de preparación declarada: {Day(p.PreparedOn)}; elementos: {p.ElementCount}\nIntento bloqueado previo: {p.PreviousAttemptCode}"),
            new("Inventario final y ubicación autorizada", $"{Reference(p.FinalInventory)}\nDestino: {p.Destination}"),
            new("Versión/configuración y comprobación final", $"Infinicyt: {p.FcsSoftwareVersion}; configuración: {p.FcsConfiguration}\n{p.InspectionAndAnalyticalComparison}"),
            new("Riesgo residual", $"{SecondaryUseData.Risk(p.ResidualRisk)}\n{p.ResidualRiskRationale}")
        };
        fields.AddRange(p.Checks.Select(k => new ControlledRecordField(SecondaryUseData.Check(k.Kind), SecondaryUseData.CheckOutcome(k.Outcome) + "\n" + k.Notes)));
        fields.Add(new("Confirmación y decisión", $"Comprobaciones confirmadas por {b.CheckedByName ?? "Pendiente"}; {Utc(b.CheckedAt)}\nLiberación: {b.ReleasedByName ?? "No consta"}; {Utc(b.ReleasedAt)}\n{b.ReleaseDecision}\nBloqueo/retirada: {b.BlockedByName ?? "No consta"}; {Utc(b.BlockedAt)}\n{b.BlockReason}"));
        return new(Code, "Lote " + b.Code, fields);
    }
    private static ControlledRecordSection EventsSection(IEnumerable<SecondaryUseEvent> events) => new(Code, "Diario de uso, entrega, incidencias y destino final", events.OrderBy(e => e.RecordedAt).Select(e =>
    {
        var p = SecondaryUseData.Event(e); return new ControlledRecordField($"{SecondaryUseData.EventKind(p.Kind)} - {Day(p.OnDate)} - ID {e.Id}",
            $"Lote ID: {e.BatchId}; registrado por {e.RecordedByName}; {Utc(e.RecordedAt)}\nDestinatarios: {string.Join("; ", p.Recipients)}; destino {p.Destination}; entrega externa: {Yes(p.ExternalDelivery)}\n" +
            (p.Kind == SecondaryEventKind.DISPOSITION ? $"Destino final: {SecondaryUseData.Disposition(p.Disposition)}\n" : "") + $"{p.Notes}\nReferencia de incidencia: {p.IncidentReference}\n{Reference(p.Evidence)}\n" +
            (e.VoidedAt.HasValue ? $"ENMENDADO, no computa como actuación vigente: {e.VoidedByName}; {Utc(e.VoidedAt)}\n{e.VoidReason}" : "Actuación vigente"));
    }).ToArray());
    public byte[] List(IReadOnlyList<SecondaryUseCase> cases, string laboratory, string filter) => new ControlledRecordPdfService().Create(new(laboratory, "GEN-005-04 / índice", "Listado restringido de usos secundarios", "Resumen de consulta", "1.0", DateTime.UtcNow.ToString("yyyyMMddHHmmss"), new[]
    {
        new ControlledRecordSection(Code, "Listado filtrado", new[] { new ControlledRecordField("Filtro", filter) }.Concat(cases.Select(c => new ControlledRecordField(c.CaseNumber + " / v" + c.Version + " - " + c.Title,
            $"{SecondaryUseData.Status(c.Status)}\n{SecondaryUseData.Purpose(SecondaryUseData.Plan(c).Purpose)}; responsable {c.RequesterName}\nLotes {c.Batches.Count}; actuaciones {c.Events.Count(e => !e.VoidedAt.HasValue)}; revisión {Day(SecondaryUseData.Plan(c).ReviewDueOn)}"))).ToArray())
    }));
    private static byte[] Render(SecondaryUseCase c, string lab, string title, string id, IReadOnlyList<ControlledRecordSection> sections, string? revision = null) => new ControlledRecordPdfService().Create(new(lab, id, title, SecondaryUseData.Status(c.Status), c.TemplateVersion, revision ?? c.RevisionToken.ToString("N"), sections));
    private static string Reference(RestrictedEvidenceReference? p)
    {
        try { return RestrictedEvidenceData.Snapshot(p) ?? "No consta / pendiente si es obligatorio"; }
        catch (ControlledRecordValidationException) { return $"Referencia no validada (borrador/incompleta): código {p?.Code}; edición {p?.Version}; repositorio {p?.RepositoryReference}; huella {p?.Sha256}; responsable {p?.ApprovedBy}; fecha {Day(p?.ApprovedOn)}"; }
    }
    private static string Yes(bool value) => value ? "Sí" : "No";
    private static string Day(DateTime? value) => value?.ToString("dd/MM/yyyy") ?? "No consta";
    private static string Utc(DateTime? value) => value?.ToString("dd/MM/yyyy HH:mm 'UTC'") ?? "No consta";
}

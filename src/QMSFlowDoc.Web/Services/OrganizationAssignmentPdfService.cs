using QMSFlowDoc.Domain.Entities;

namespace QMSFlowDoc.Web.Services;

public sealed class OrganizationAssignmentPdfService
{
    public byte[] CreateList(IReadOnlyList<OrganizationAssignment> records, string laboratoryName, string filter)
    {
        var fields = records.Select(a => new ControlledRecordField($"{a.FunctionName} - {a.RecordNumber} / v{a.Version}",
            $"Estado: {StatusLabel(a)}\nTitular: {a.HolderName}\nSuplente: {a.SubstituteName ?? "No designado"}\nVigencia nominal: {Day(a.EffectiveFrom)} a {Day(a.EffectiveUntil)}\nRevisión inicial fijada: {Day(a.ReviewDueDate)}; próximo seguimiento: {Day(OrganizationPeriodicReviewService.Due(a))}\nAvisos de coherencia: {(string.IsNullOrWhiteSpace(a.FollowUpWarning)?"Sin incidencias en metadatos; no prueba disponibilidad ni competencia":a.FollowUpWarning)}\nReferencia del acto: {a.AppointmentReference}",true)).ToList();
        if (fields.Count == 0) fields.Add(new("Registros", "Ningún registro para este filtro."));
        fields.Insert(0, new("Criterio de selección y límites", filter+"\nSolo designaciones registradas; no acredita cobertura de todas las funciones del centro ni sustituye el indicador I-09 de IND-CIT-EVAL-001. Las comprobaciones en consulta son de metadatos, no de los bytes de los anexos ni de disponibilidad real."));
        return new ControlledRecordPdfService().Create(new(laboratoryName, "REG-CIT-GEN-001-01 / índice",
            "Listado organizativo de funciones críticas", "Resumen de consulta - no sustituye las fichas individuales", "1.1", DateTime.UtcNow.ToString("yyyyMMddHHmmss"),
            new[] { new ControlledRecordSection("REG-CIT-GEN-001-01", $"Listado ({records.Count} revisiones)", fields) }));
    }

    public byte[] Create(OrganizationAssignment record, string laboratoryName)
    {
        var sections = new List<ControlledRecordSection>
        {
            new("REG-CIT-GEN-001-01", "Organización y designación de funciones críticas", new ControlledRecordField[]
            {
                new("Función / puesto", record.FunctionName),
                new("Designación y profesionales", $"Tipo: {(record.Type == OrganizationAssignmentType.PERMANENT ? "Designación permanente" : "Suplencia temporal")}\nTitular: {record.HolderName}\nSuplente: {record.SubstituteName ?? "No designado"}"),
                new("Ámbito de autoridad", record.AuthorityScope), new("Funciones y responsabilidades", record.Duties),
                new("Limitaciones / condiciones de suplencia", record.Limitations), new("Motivo de suplencia temporal", record.SubstitutionReason),
                new("Referencia del acto de designación", record.AppointmentReference),
                new("Vigencia y revisión", $"Entrada en vigor: {Day(record.EffectiveFrom)}\nFin de vigencia nominal: {Day(record.EffectiveUntil)}\nFecha de revisión fijada originalmente: {Day(record.ReviewDueDate)}\nPróximo seguimiento de coherencia: {Day(OrganizationPeriodicReviewService.Due(record))}\nEl seguimiento no amplía autoridad, vigencia nominal ni autorización técnica."),
                new("Avisos de coherencia al emitir", string.IsNullOrWhiteSpace(record.FollowUpWarning)?"Sin incidencias de metadatos detectadas; no acredita disponibilidad real ni competencia por actividad.":record.FollowUpWarning),
                new("Aceptaciones firmadas (evidencias en los anexos)", $"Titular: {Day(record.HolderAcceptedOn)}\nSuplente: {Day(record.SubstituteAcceptedOn)}"),
                new("Separación de funciones", "La designación organizativa no amplía las autorizaciones técnicas o facultativas por actividad. Consultar el expediente de competencia y autorizaciones de Personal y Formación.")
            }),
            new("REG-CIT-GEN-001-01", "Control, aprobación y evidencias", new ControlledRecordField[]
            {
                new("Estado al emitir", StatusLabel(record)), new("Registro y trazabilidad", $"Creado por: {record.CreatedByName}\nFecha de creación: {Utc(record.CreatedAt)}\nÚltima actualización de designación: {Utc(record.UpdatedAt)}\nModelo original registrado: {record.TemplateVersion}; este PDF incorpora seguimiento en modelo 1.1"),
                new("Motivo del alta / cambio", record.ChangeReason), new("Versión previa (ID)", record.PreviousAssignmentId?.ToString()),
                new("Aprobación confirmada", $"Profesional: {record.ApprovedByName ?? "Pendiente"}\nIdentificador: {record.ApprovedByUserId?.ToString() ?? "No consta"}\nFecha: {Utc(record.ApprovedAt)}\nJustificación: {record.ApprovalNotes ?? "No consta"}"),
                new("Evidencias fijadas al aprobar (documento, versión y huella)", record.EvidenceSnapshot ?? "Pendientes de aprobación. Los enlaces de borrador no acreditan aceptación firmada."),
                new("Versiones PDF vinculadas (ID)", $"Nombramiento: {record.AppointmentEvidenceVersionId?.ToString() ?? "Pendiente"}\nAceptación titular: {record.HolderAcceptanceVersionId?.ToString() ?? "Pendiente"}\nAceptación suplente: {record.SubstituteAcceptanceVersionId?.ToString() ?? "No consta"}"),
                new("Revocación / anulación / sustitución", $"Registrado por: {record.EndedByName ?? "No consta"}\nFecha: {Utc(record.EndedAt)}\nMotivo: {record.EndReason ?? "No consta"}")
            })
        };
        foreach(var review in OrganizationReviewIntegrity.Ordered(record.PeriodicReviews))
            sections.Add(new("REG-CIT-GEN-001-01", "Constancia de coherencia semestral · "+review.Id, ReviewFields(review)));
        return new ControlledRecordPdfService().Create(new(laboratoryName, $"{record.RecordNumber} / v{record.Version}",
            "Registro organizativo y de funciones críticas", StatusLabel(record), "1.1", record.RevisionToken.ToString("N"), sections));
    }

    public byte[] CreateReview(OrganizationPeriodicReview review,string laboratoryName)
    {
        if(!OrganizationReviewIntegrity.Valid(review))throw new QMSFlowDoc.Application.Services.Documents.DocumentWorkflowException("La revisión no coincide con su huella; no se emite constancia.");
        return new ControlledRecordPdfService().Create(new(laboratoryName,"ORG-REV-"+review.Id.ToString("N")[..12],"Constancia de revisión organizativa sin cambios","Comprobación histórica; no nuevo nombramiento","1.0",review.Id.ToString("N"),new[]{new ControlledRecordSection("REG-CIT-GEN-001-01","Coherencia de designación, suplencia y registros",ReviewFields(review))}));
    }
    private static IReadOnlyList<ControlledRecordField> ReviewFields(OrganizationPeriodicReview review)
    {
        if(!OrganizationReviewIntegrity.Valid(review))return new[]{new ControlledRecordField("ALERTA DE INTEGRIDAD","No se presenta esta revisión como conforme. Investigue la discrepancia de huella. ID "+review.Id)};
        var p=OrganizationReviewIntegrity.Form(review);var a=System.Text.Json.JsonSerializer.Deserialize<OrganizationAssignment>(review.AssignmentSnapshot)!;
        return new ControlledRecordField[]{
            new("Designación exacta revisada",$"{a.RecordNumber} / v{a.Version}; ID {a.Id}\n{a.FunctionName}\nTitular {a.HolderName}; perfil {a.HolderStaffId}\nSuplente {a.SubstituteName??"No designado"}; perfil {a.SubstituteStaffId}\nActo: {a.AppointmentReference}"),
            new("Autoridad y responsabilidades históricas",$"{a.AuthorityScope}\n{a.Duties}\nLímites: {a.Limitations}\nSuplencia temporal: {a.SubstitutionReason}"),
            new("Fechas originales conservadas",$"Vigencia nominal {Day(a.EffectiveFrom)} a {Day(a.EffectiveUntil)}; revisión inicial {Day(a.ReviewDueDate)}\nAprobó {a.ApprovedByName}; cuenta {a.ApprovedByUserId}; {Utc(a.ApprovedAt)}\nAceptación titular {Day(a.HolderAcceptedOn)}; suplente {Day(a.SubstituteAcceptedOn)}"),
            new("Actividad real y próximo seguimiento",$"Comprobación {Day(p.ActivityOn)}; próxima {Day(p.NextReviewOn)}\nMáximo semestral desde la actividad. No prorroga el nombramiento ni las autorizaciones por actividad."),
            new("Participantes y autoridad competente",p.ParticipantsAndAuthority),new("Estructura, funciones, autoridad y RACI",p.StructureFunctionsAndRaci),
            new("Dotación, disponibilidad, ausencias y suplencias",p.StaffingAbsencesAndSubstitutions),new("Competencia y matriz maestra de autorizaciones",p.CompetenceAndAuthorizationReferences),
            new("Riesgos, cambios y comunicación",p.RisksChangesAndCommunication),new("Conclusión",p.Conclusion),
            new("Declaración de no cambio",p.NoChangesToDesignationAndAcceptances?"Confirmada: designación, responsables, autoridad, vigencia y aceptaciones sin cambios. No equivale a autorización técnica nueva.":"NO DECLARADA; investigar registro"),
            new("Evidencias e identidades comprobadas",review.CheckedSourcesSnapshot),new("Evidencia de la revisión",ExternalDocumentPdfService.Evidence(p.Evidence)),
            new("Constancia nominal en QMS",$"Revisión {review.Id}; anterior {review.PreviousReviewId?.ToString()??"No consta"}\nRegistró {review.RecordedByName}; cuenta {review.RecordedByUserId}; {Utc(review.RecordedAt)}\nHuella de designación {review.AssignmentHash}\nHuella de revisión {review.ContentHash}"),
            new("Límites","Registra una revisión realizada y referencias de custodia; no valida firmas o bytes de evidencias externas ni sustituye la autoridad institucional. No rehabilita designaciones vencidas/revocadas ni concede competencia. No genera I-09 ni cobertura global de funciones no inventariadas.")
        };
    }

    public static string StatusLabel(OrganizationAssignment record) => record.Status switch
    {
        OrganizationAssignmentStatus.DRAFT => "Borrador (no vigente)",
        OrganizationAssignmentStatus.SUPERSEDED => "Sustituido por nueva revisión",
        OrganizationAssignmentStatus.REVOKED => "Revocado",
        OrganizationAssignmentStatus.ANNULLED => "Anulado (conservado en historial)",
        _ when record.EffectiveFrom.Date > DateTime.Today => "Aprobado - efecto futuro",
        _ when record.EffectiveUntil?.Date < DateTime.Today => "Aprobado - vigencia finalizada",
        _ when !string.IsNullOrWhiteSpace(record.FollowUpWarning) => "Aprobado - avisos de coherencia; valorar",
        _ when OrganizationPeriodicReviewService.Due(record).Date < DateTime.Today => "Aprobado - seguimiento de coherencia vencido",
        _ => "Aprobado - en vigor"
    };
    private static string Day(DateTime? value) => value?.ToString("dd/MM/yyyy") ?? "No consta";
    private static string Utc(DateTime? value) => value?.ToString("dd/MM/yyyy HH:mm 'UTC'") ?? "No consta";
}

using QMSFlowDoc.Domain.Entities;

namespace QMSFlowDoc.Web.Services;

public sealed class SupplierQualificationPdfService
{
    public byte[] Assessment(SupplierQualificationScope s,SupplierQualification r,string lab)
    {
        var p=SupplierQualificationService.Data(r);var fields=new List<ControlledRecordField>{
            new("Identificación y alcance",$"{p.SupplierSnapshot}\nCódigo de alcance {s.Code}; expediente {s.Id}; revisión {r.Version}\n{p.ScopeDescription}\nÁrea: {p.AffectedArea}; familia {SupplierQualificationService.Family(p.Family)}; evaluación {SupplierQualificationService.Kind(p.Kind)}"),
            new("Estado actual e historia",$"Esta revisión: {SupplierQualificationService.Status(r.Status)}; decisión documentada: {SupplierQualificationService.Decision(p.Decision)}\nDecisión actual del alcance: {SupplierQualificationService.State(s)}\nEs revisión actual: {(s.CurrentAssessmentId==r.Id?"Sí":"No; no sustituye la vigente")}\nSuspensión preventiva: {(s.Suspended?s.SuspensionReason:"No activa")}"),
            new("Criticidad, fechas y periodo",$"{p.Criticality}: {p.CriticalityReason}\nEvaluación real {Day(p.EvaluationOn)}; próxima {Day(p.NextReviewOn)}\n{p.PeriodAndHistoricalEvidence}"),
            new("Requisitos específicos y comunicación",p.SpecificTechnicalRequirements+"\n"+p.RequirementsCommunication),
            new("Acuerdos y responsabilidades",p.ContractResponsibilitiesAndConfidentiality),new("Software, cambios, acceso remoto y recuperación",p.ChangesRemoteAccessAndRecovery),
            new("Alternativas, dependencia y contingencia",p.AlternativesDependencyAndContingency),new("Incidencias y acciones de otros módulos",p.IncidentsRisksAndActionReferences),
            new("Imparcialidad y decisión independiente",p.ImpartialityAndIndependentReview)};
        foreach(var d in SupplierQualificationService.Definitions){var c=p.Criteria.Single(x=>x.Key==d.Key);fields.Add(new(d.Label+(d.Essential?" · ESENCIAL":""),$"Requisito: {c.Requirement}\n{SupplierQualificationService.Result(c.Result)}\n{c.EvidenceAndConclusion}"));}
        if(p.Family==SupplierServiceFamily.REFERENCE_LAB_CONSULTANT)fields.Add(new("Derivaciones y alcance acreditado",$"{p.ReferralActivityMatrixAndCompetence}\nDentro del alcance acreditado: {(p.ReferralInAccreditedScope?"Sí":"No; no declarar acreditado")}\nComprobación {Day(p.AccreditationCheckedOn)}: {p.AccreditationOfficialSourceAndExactScope}\n{p.ReferralAgreementTatCriticalResultsReports}\n{p.NonAccreditedCompetenceAndReportDisclosure}"));
        fields.AddRange(new[]{new ControlledRecordField("Dossier corporativo recuperable",Evidence(p.Dossier, p.DossierPdf)),new("Valoración técnica competente",Evidence(p.TechnicalReview, p.TechnicalReviewPdf)),new("Revisión de Calidad",Evidence(p.QualityReview, p.QualityReviewPdf)),new("Conclusión y decisión para el alcance",$"{SupplierQualificationService.Decision(p.Decision)}\n{p.Conclusion}\nRiesgo controlado y aceptación local requerida completada: {(p.RiskControlledAndLocalAcceptanceComplete?"Declarado":"No declarado")}\nRevisiones e imparcialidad comprobadas: {(p.InstitutionalReviewsAndImpartialityChecked?"Declarado":"No declarado")}"),new("Restricciones, acciones y comunicaciones",$"{p.RestrictionsActionsAndCommunication}\n{ActionOwner(p)}"),new("Registro y confirmación en QMS",$"Preparó {r.CreatedByName}; {Utc(r.CreatedAt)}\nConfirmó {r.ConfirmedByName??"Pendiente"}; {Utc(r.ConfirmedAt)}\nHuella de definición {r.DefinitionHash}"),new("Límites",Limits)});
        foreach(var a in s.Actions.Where(a=>a.AssessmentId==r.Id||a.AssessmentId==null).OrderBy(a=>a.At))fields.Add(new(ActionLabel(a.Kind),$"{a.UserName}; cuenta {a.UserId}; {Utc(a.At)}\n{a.Notes}\n{(a.Kind=="PREVENTIVE_SUSPENSION"?Evidence(System.Text.Json.JsonSerializer.Deserialize<RestrictedEvidenceReference>(a.Snapshot!)!):"Instantánea histórica conservada; huella "+SupplierQualificationService.Hash(a.Snapshot??""))}"));
        return Render(lab,"PROV-"+r.Id.ToString("N")[..12]+" / r"+r.Version,"Cualificación y reevaluación de proveedor",SupplierQualificationService.Status(r.Status),r.RevisionToken,"REG-CIT-GEN-007-02",fields);
    }
    public byte[] Master(IReadOnlyList<SupplierMasterOption> suppliers,IReadOnlyList<SupplierQualificationScope> scopes,string lab,string filter)
    {
        var fields=new List<ControlledRecordField>{new("Alcance y límites",filter+"\nListado único vinculado al maestro de Inventario; estado por producto/servicio, no autorización global de la entidad. "+Limits)};
        foreach(var supplier in suppliers){var items=scopes.Where(s=>s.SupplierId==supplier.Id).ToList();if(items.Count==0)fields.Add(new(supplier.Name,$"ID {supplier.Id}; sin expediente cualitativo. PENDIENTE de valoración; datos anteriores no convertidos en aprobación.",true));foreach(var s in items){var r=SupplierQualificationService.Current(s);var p=r==null?null:SupplierQualificationService.Data(r);fields.Add(new(supplier.Name+" · "+s.Code,$"ID proveedor {supplier.Id}; expediente {s.Id}\n{SupplierQualificationService.State(s)}\n{p?.ScopeDescription??"Solo preparación: no habilita uso rutinario"}\nCriticidad {p?.Criticality??"Sin decisión"}; revisión actual {r?.Version.ToString()??"Ninguna"}; próxima {Day(p?.NextReviewOn)}\nRestricciones: {p?.RestrictionsActionsAndCommunication}\nDossier: {(p==null?"Pendiente":Evidence(p.Dossier, p.DossierPdf))}",true));}}
        return Render(lab,"Listado maestro de proveedores","Proveedores y servicios externos por alcance","Consulta a fecha de emisión",Guid.NewGuid(),"REG-CIT-GEN-007-01",fields);
    }
    private static byte[] Render(string lab,string id,string title,string state,Guid revision,string code,List<ControlledRecordField> fields)=>new ControlledRecordPdfService().Create(new(lab,id,title,state,"1.0",revision.ToString("N"),new[]{new ControlledRecordSection(code,"Identificación, criterios, evidencias y decisiones",fields)}));
    public static string ActionLabel(string kind)=>kind switch{"PREPARE"=>"Preparación","EDIT_DRAFT"=>"Corrección de preparación","CONFIRM_ASSESSMENT"=>"Confirmación documentada","PREVENTIVE_SUSPENSION"=>"Suspensión preventiva","CANCEL_PREPARATION"=>"Anulación de preparación",_=>kind};
    private static string Evidence(RestrictedEvidenceReference e)=>ExternalDocumentPdfService.Evidence(e);
    private static string Evidence(RestrictedEvidenceReference e, SupplierDocumentEvidence? pdf) =>
        pdf is { VersionId: var id } && id != Guid.Empty
            ? $"Gestor Documental: {pdf.Code} · {pdf.Title} · v{pdf.Version}\nIdentificador de versión: {id}\n{(string.IsNullOrWhiteSpace(pdf.LocationInPdf) ? "" : pdf.LocationInPdf + "\n")}SHA-256: {pdf.Sha256}"
            : Evidence(e);
    private static string ActionOwner(SupplierQualificationData p)=>p.ActionOwnerStaffId==Guid.Empty?"Sin responsable de acciones asignado; solo admisible para aprobación sin condiciones.":$"Responsable {p.ActionOwnerName}; perfil {p.ActionOwnerStaffId}; cuenta {p.ActionOwnerUserId}; plazo {Day(p.ActionDueOn)}";
    private static string Day(DateTime? d)=>d?.ToString("dd/MM/yyyy")??"No consta";
    private static string Utc(DateTime? d)=>d?.ToString("dd/MM/yyyy HH:mm 'UTC'")??"No consta";
    public const string Limits="No sustituye contratación, aceptación de lotes, liberación de equipos, validación de métodos ni trazabilidad de derivaciones. La confirmación registra la revisión de evidencias por el actor identificado; no crea firmas de otras autoridades ni verifica firmas/bytes de expedientes externos. No bloquea físicamente compras, equipos o productos. No introducir datos clínicos ni contratos confidenciales en texto libre.";
}

using QMSFlowDoc.Domain.Entities;

namespace QMSFlowDoc.Web.Services;

public sealed class ExternalDocumentPdfService
{
    public byte[] Record(ExternalDocumentEdition e,string laboratory)
    {
        var p=ExternalDocumentService.Definition(e);var owner=ExternalDocumentService.EffectiveOwner(e);
        var sections=new List<ControlledRecordSection> {
            new("IND-CIT-001 / externos", "Identificación y edición adoptada", new ControlledRecordField[] {
                new("Estado y código de catálogo",$"{ExternalDocumentService.Status(e)}\n{e.Catalog?.CatalogCode}; emisor: {p.Issuer}"), new("Código, título y revisión externos",$"{p.ExternalCode} · {p.Title}\nEdición: {p.Edition}; fecha: {p.IssuedOn:dd/MM/yyyy}; sin fecha: {p.UndatedJustification}"),
                new("Fuente oficial y consulta",$"{p.OfficialSource}\nConsulta inicial: {p.ConsultedOn:dd/MM/yyyy}; próxima comprobación: {e.NextReviewOn:dd/MM/yyyy}"),
                new("Ubicación, licencia y acceso",p.AuthorizedLocation+"\n"+p.LicenseAndAccess), new("Propietario original y actual",$"Original: {p.OwnerName}; perfil {p.OwnerStaffId}; cuenta {p.OwnerUserId}\nActual: {owner.Name}; perfil {owner.StaffId}; cuenta {owner.UserId}"), new("Aplicabilidad",p.Applicability),
                new("Documentos internos afectados (versiones fijadas)",string.IsNullOrEmpty(p.InternalReferencesSnapshot)?p.NoInternalReferencesReason:p.InternalReferencesSnapshot),
                new("Fuente custodiada referenciada",Evidence(p.SourceEvidence)), new("Preparación y adopción",$"Preparación: {e.CreatedByName}; {Utc(e.CreatedAt)}\nAdopción: {e.AdoptedByName??"Pendiente"}; {Utc(e.AdoptedAt)}\n{e.AdoptionNotes}"),
                new("Retirada / sustitución / anulación",$"{e.EndedByName}; {Utc(e.EndedAt)}\n{e.EndReason}"), new("Huella de definición fijada",e.DefinitionHash),
                new("Límites", "Catálogo de metadatos y decisiones. No reproduce normas/manuales protegidos, no descarga la URL ni comprueba automáticamente su vigencia o la firma/bytes de la fuente externa. El custodio comprueba fuente, licencia, versión y archivo. No sustituye las validaciones, formación, comunicación, índice o retirada física del laboratorio.") }),
            new("REG-CIT-GEN-006-02", "Evaluación de impacto al adoptar", Impact(p.Impact)) };
        foreach(var r in e.Reviews.OrderBy(r=>r.ConfirmedAt))
        {
            var f=ExternalDocumentService.Review(r);
            if(f.Outcome==ExternalReviewOutcome.OWNER_REASSIGNED){sections.Add(new("REG-CIT-GEN-006-02",r.RecordNumber+" · Designación de propietario",new ControlledRecordField[]{new("Decisión y fecha real",$"{r.ConfirmedByName}; cuenta {r.ConfirmedByUserId}; {Utc(r.ConfirmedAt)}"),new("Motivo y propietario anterior",f.Conclusion),new("Nueva responsabilidad",$"{f.ActionOwnerName}; perfil {f.ActionOwnerStaffId}; cuenta {f.ActionOwnerUserId}"),new("Evidencia de designación",Evidence(f.Evidence)),new("Alcance de la decisión","No es consulta de vigencia ni nueva edición externa. No cambia fuente, aplicabilidad, aprobación, próxima comprobación ni alertas pendientes.")}));continue;}
            sections.Add(new("REG-CIT-GEN-006-02",r.RecordNumber,new ControlledRecordField[] {
                new("Consulta y decisión",$"{f.ConsultedOn:dd/MM/yyyy}; {ExternalDocumentService.Outcome(f.Outcome)}\n{f.OfficialSourceChecked}\nEdición observada: {f.ObservedEdition}\n{f.Conclusion}"),new("Confirmación real",$"{r.ConfirmedByName}; cuenta {r.ConfirmedByUserId}; {Utc(r.ConfirmedAt)}"),
                new("Evidencia de consulta",Evidence(f.Evidence)),new("Plan y seguimiento",$"{f.Actions}\nResponsable: {f.ActionOwnerName}; perfil {f.ActionOwnerStaffId}; cuenta {f.ActionOwnerUserId}; plazo {f.ActionDueOn:dd/MM/yyyy}\nPróxima comprobación propuesta: {f.NextReviewOn:dd/MM/yyyy}"),
                new("Fuente fijada al revisar",$"SHA-256 de definición: {ExternalDocumentService.Hash(r.EditionSnapshot)}"),
                new("Cierre de impacto",$"{r.ResolvedByName}; {Utc(r.ResolvedAt)}\n{r.ResolutionNotes}\n{(r.ResolutionEvidenceJson==null?"No consta evidencia de cierre":Evidence(ExternalDocumentService.Read<RestrictedEvidenceReference>(r.ResolutionEvidenceJson)))}") }.Concat(Impact(f.Impact)).ToArray()));
        }
        var fields=sections.SelectMany(s=>s.Fields.Select((f,i)=>i==0?f with{Label=s.Code+" · "+s.Title+" / "+f.Label}:f)).ToArray();
        var header=e.Status switch{ExternalEditionStatus.DRAFT=>"Preparación",ExternalEditionStatus.ADOPTED=>"Adoptada; consultar alertas",ExternalEditionStatus.SUPERSEDED=>"Sustituida; histórico",ExternalEditionStatus.WITHDRAWN=>"Retirada",_=>"Anulada"};
        return new ControlledRecordPdfService().Create(new(laboratory,e.RecordNumber,"Catálogo controlado de documentación externa",header,"1.0",e.RevisionToken.ToString("N"),new[]{new ControlledRecordSection("IND-CIT-001 / REG-CIT-GEN-006-02","Ficha e historial controlados",fields)}));
    }
    public byte[] List(IReadOnlyList<ExternalDocumentEdition> editions,string lab,string filter)=>new ControlledRecordPdfService().Create(new(lab,"IND-CIT-001 / externos","Índice filtrado de documentación externa","Seguimiento","1.0",DateTime.UtcNow.ToString("yyyyMMddHHmmss"),new[]{new ControlledRecordSection("IND-CIT-001 / externos","Alcance del listado",new[]{new ControlledRecordField("Filtros y límites",filter+"\nNo acredita vigencia automática de fuentes ni modifica el índice Word externo.")}.Concat(editions.Select(e=> { var d=ExternalDocumentService.Definition(e);var owner=ExternalDocumentService.EffectiveOwner(e); return new ControlledRecordField(e.Catalog?.CatalogCode+" · "+d.ExternalCode+" · "+d.Edition,$"{d.Title}\n{d.Issuer}; {ExternalDocumentService.Status(e)}\nPropietario actual {owner.Name}; consulta inicial {d.ConsultedOn:dd/MM/yyyy}; próxima comprobación {e.NextReviewOn:dd/MM/yyyy}\nEvaluaciones de cambio pendientes: {e.Reviews.Count(r=>ExternalDocumentService.Review(r).Outcome==ExternalReviewOutcome.UPDATE_REQUIRED&&r.ResolvedAt==null)}",KeepTogether:true); })).ToArray())}));
    public static ControlledRecordField[] Impact(ExternalDocumentImpact p)=>new[]{new ControlledRecordField("PNT y paneles",p.PntAndPanels),new("Validación/verificación e informes",p.ValidationAndReports),new("Formación y cartera",p.TrainingAndPortfolio),new("Riesgos y medidas",p.Risks),new("Implantación y justificación de no cambios",p.Implementation)};
    public static string Evidence(RestrictedEvidenceReference p)=>$"{p.Code}; edición {p.Version}\n{p.RepositoryReference}\nCustodia/aprobación: {p.ApprovedBy}; {p.ApprovedOn:dd/MM/yyyy}\nSHA-256 declarado: {p.Sha256}";
    private static string Utc(DateTime? d)=>d?.ToString("dd/MM/yyyy HH:mm 'UTC'")??"No consta";
}

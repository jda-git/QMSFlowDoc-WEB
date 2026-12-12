using System.Text.Json;
using QMSFlowDoc.Domain.Entities;

namespace QMSFlowDoc.Web.Services;

public sealed class RetentionPdfService
{
    public byte[] Rule(RetentionRule r,string lab)
    {
        var p=RetentionService.RuleData(r);var fields=new List<ControlledRecordField>{new("Regla y revisión",$"{r.Code} · revisión {r.Version}\nEstado {r.Status}; próxima revisión {Day(r.NextReviewOn)}"),new("Categoría, criticidad y alcance",p.Category+"\n"+p.CriticalityAndScope),new("Inicio y plazo aprobados",$"{p.Trigger}\n{(p.Indefinite?"Conservación indefinida":p.Months+" meses")}\n{p.Justification}"),new("Propietario",$"{p.OwnerName}; perfil {p.OwnerStaffId}; cuenta {p.OwnerUserId}"),new("Repositorio y acceso",p.Repository+"\n"+p.AccessProfiles),new("Respaldo y recuperación",$"{p.BackupAndRecoveryReference}\n{p.RecoveryProcedure}\nComprobación prevista cada {p.RecoveryCheckMonths} meses"),new("Disposición final",p.DispositionProcedure),new("Política institucional de referencia",Evidence(p.InstitutionalApproval)),new("Control y confirmación",$"Preparó {r.CreatedByName}; {Utc(r.CreatedAt)}\nConfirmó {r.ApprovedByName??"Pendiente"}; {Utc(r.ApprovedAt)}\nHuella de definición: {r.DefinitionHash}"),new("Límites",Limits)};
        fields.AddRange(r.Actions.OrderBy(a=>a.At).Select(a=>new ControlledRecordField(a.Kind,$"{a.UserName}; cuenta {a.UserId}; {Utc(a.At)}\n{a.Details}\n{RulePayload(a)}")));
        return Render(lab,r.Code+" / r"+r.Version,"Regla de conservación y repositorios",r.Status.ToString(),r.RevisionToken,"ANX-CIT-GEN-006-04",fields);
    }
    public byte[] Case(RetentionCase c,string lab)
    {
        var p=RetentionService.CaseData(c);var rule=RetentionService.Read<RetentionRuleData>(c.RuleSnapshot);var recovery=RetentionService.LastRecovery(c);
        var fields=new List<ControlledRecordField>{new("Estado y alcance del registro",RetentionService.CaseStatus(c)),new("Origen y referencia original",p.OriginModule+"\n"+p.OriginalReference),new("Inventario, intervalo y volumen",$"{p.Inventory}\n{Day(p.PeriodFrom)} - {Day(p.PeriodTo)}; {p.Quantity} {p.QuantityUnit}"),new("Regla aplicada y conservación",$"{c.Rule?.Code} / r{c.Rule?.Version}; ID {c.RuleId}; regla inicial ID {c.InitialRuleId}\nCategoría: {rule.Category}\n{rule.Trigger}\nAcontecimiento real {Day(p.TriggerOn)}: {p.TriggerEvidence}\nConservar hasta {Day(c.RetainThrough)} (día incluido; sin fecha = indefinida)\n{rule.Justification}"),new("Propietario de autorización",$"{rule.OwnerName}; perfil {rule.OwnerStaffId}; cuenta {rule.OwnerUserId}"),new("Ubicación, derivados y acceso",$"Repositorio de política: {rule.Repository}\n{p.RepositoriesAndDerivedCopies}\nAcceso de política: {rule.AccessProfiles}\n{p.CustodyAndAccessEvidence}"),new("Fuente histórica fijada",p.SourceSnapshot+"\nHuella de identidad técnica: "+p.SourceFingerprint),new("Archivo y custodia",$"Registró {c.CreatedByName}; {Utc(c.CreatedAt)}\nConfirmó {c.CustodyConfirmedByName??"Pendiente"}; {Utc(c.CustodyConfirmedAt)}\n{Evidence(p.ArchiveEvidence)}"),new("Respaldo y recuperación",$"{rule.BackupAndRecoveryReference}\n{rule.RecoveryProcedure}\nÚltimo estado: {(recovery==null?"Sin comprobación":recovery.Successful?"Conforme declarado":"FALLO; requiere actuaciones")}\nPróxima comprobación: {(recovery==null?Day(p.NextReviewOn):Day(recovery.NextCheckOn))}"),new("Integridad y límites",$"Huella de alcance/plazo: {c.DefinitionHash}\n{Limits}")};
        foreach(var h in c.Holds.OrderBy(h=>h.CreatedAt))fields.Add(new("Bloqueo "+h.Id,$"{Hold(h.Kind)}; {(h.ReleasedAt==null?"ACTIVO":"Levantado con evidencia")}\n{h.Reason}\nRegistró {h.CreatedByName}; {Utc(h.CreatedAt)}\nLevantó {h.ReleasedByName}; {Utc(h.ReleasedAt)}\n{h.ReleaseReason}\n{(h.ReleaseEvidenceJson==null?"":Evidence(RetentionService.Read<RestrictedEvidenceReference>(h.ReleaseEvidenceJson)))}"));
        fields.Add(new("Última autorización: estado actual",c.AuthorizationJson==null?"No existe autorización":(c.ActiveAuthorizationId.HasValue?"ACTIVA: ":"NO ACTIVA; conservar historial: ")+Authorization(RetentionService.Read<RetentionAuthorization>(c.AuthorizationJson))));
        if(c.ExecutionJson!=null)fields.Add(new("Actuación corporativa documentada, no realizada por QMS",Execution(RetentionService.Read<RetentionExecution>(c.ExecutionJson))));
        fields.AddRange(c.Actions.OrderBy(a=>a.At).Select(a=>new ControlledRecordField(a.Kind,$"{a.UserName}; cuenta {a.UserId}; {Utc(a.At)}\n{a.Details}\n{CasePayload(a)}")));
        return Render(lab,c.RecordNumber,"Conservación, custodia y disposición documentada",c.Status.ToString(),c.RevisionToken,"REG-CIT-GEN-006-02",fields);
    }
    public byte[] List(IReadOnlyList<RetentionRule> rules,IReadOnlyList<RetentionCase> cases,string lab,string filter)
    {
        var fields=new List<ControlledRecordField>{new("Filtros y límites",filter+"\nEl cumplimiento del plazo no autoriza eliminación. "+Limits)};
        fields.AddRange(rules.Select(r=>new ControlledRecordField(r.Code+" / r"+r.Version,$"{RetentionService.RuleData(r).Category}; {r.Status}; próxima revisión {Day(r.NextReviewOn)}",true)));
        fields.AddRange(cases.Select(c=>new ControlledRecordField(c.RecordNumber,$"{RetentionService.CaseData(c).OriginModule} · {RetentionService.CaseData(c).OriginalReference}\n{RetentionService.CaseStatus(c)}\nConservar hasta {Day(c.RetainThrough)}; bloqueos activos {c.Holds.Count(h=>h.ReleasedAt==null)}",true)));
        return Render(lab,"Índice de conservación","Listado filtrado de reglas y custodia","Seguimiento",Guid.NewGuid(),"ANX-CIT-GEN-006-04 / REG-006-02",fields);
    }
    private static byte[] Render(string lab,string id,string title,string status,Guid revision,string code,List<ControlledRecordField> fields)=>new ControlledRecordPdfService().Create(new(lab,id,title,status,"1.0",revision.ToString("N"),new[]{new ControlledRecordSection(code,"Definición, controles e historial",fields)}));
    private static string RulePayload(RetentionAction a)
    {
        if(a.PayloadJson==null)return "";if(a.Kind=="CONFIRM_INSTITUTIONAL_RULE")return Evidence(RetentionService.Read<RestrictedEvidenceReference>(a.PayloadJson));
        if(a.Kind=="REVIEW_RULE_NO_CHANGE"){using var j=JsonDocument.Parse(a.PayloadJson);return "Próxima revisión: "+Day(j.RootElement.GetProperty("NextReview").GetDateTime())+"\n"+Evidence(j.RootElement.GetProperty("Evidence").Deserialize<RestrictedEvidenceReference>()!);}
        return "Definición histórica registrada; huella: "+RetentionService.Hash(a.PayloadJson);
    }
    private static string CasePayload(RetentionAction a)
    {
        if(a.PayloadJson==null)return "";
        if(a.Kind is "RECOVERY_VERIFIED" or "RECOVERY_FAILED"){var p=RetentionService.Read<RetentionRecoveryData>(a.PayloadJson);return $"Actividad real {Day(p.OnDate)}; próxima {Day(p.NextCheckOn)}; conforme: {p.Successful}\n{p.ScopeAndApplicability}\n{p.ConclusionAndActions}\n{Evidence(p.Evidence)}";}
        if(a.Kind=="AUTHORIZE_EXTERNAL_DISPOSITION")return Authorization(RetentionService.Read<RetentionAuthorization>(a.PayloadJson));
        if(a.Kind=="CONFIRM_CUSTODY")return Evidence(RetentionService.Read<RestrictedEvidenceReference>(a.PayloadJson));
        using var j=JsonDocument.Parse(a.PayloadJson);var pRoot=j.RootElement;
        if(a.Kind=="APPLY_EXTENDED_RULE")return "Regla anterior: "+pRoot.GetProperty("Before").GetProperty("RuleId").GetString()+"; nueva: "+pRoot.GetProperty("After").GetProperty("RuleId").GetString()+"\nInstantáneas de reglas conservadas; no se acorta conservación.\n"+Evidence(pRoot.GetProperty("Evidence").Deserialize<RestrictedEvidenceReference>()!);
        if(a.Kind=="RECORD_CORPORATE_DISPOSITION")return Execution(pRoot.GetProperty("Execution").Deserialize<RetentionExecution>()!);
        if(a.Kind is "CREATE_CUSTODY" or "EDIT_CUSTODY_DRAFT"){var d=pRoot.GetProperty("Data").Deserialize<RetentionCaseData>()!;return $"Alcance registrado: {d.OriginModule} / {d.OriginalReference}\n{d.Inventory}\nIntervalo {Day(d.PeriodFrom)} - {Day(d.PeriodTo)}; {d.Quantity} {d.QuantityUnit}; inicio {Day(d.TriggerOn)}\n{d.TriggerEvidence}\n{d.RepositoriesAndDerivedCopies}\n{d.CustodyAndAccessEvidence}\nHuella del formulario histórico completo: {RetentionService.Hash(a.PayloadJson)}";}
        if(a.Kind=="RELEASE_RETENTION_HOLD")return Evidence(pRoot.GetProperty("Evidence").Deserialize<RestrictedEvidenceReference>()!);
        return "Huella de datos de actuación: "+RetentionService.Hash(a.PayloadJson);
    }
    public static string Authorization(RetentionAuthorization p)=>$"{p.Id}; {Disposition(p.Kind)}\nPropietario {p.OwnerName}; cuenta {p.OwnerUserId}; {Utc(p.AuthorizedAt)}; válida hasta {Day(p.ValidThrough)}\n{p.PlanMethodDestinationAndCopies}\nComprobación de obligaciones: {p.NoOutstandingObligationsEvidence}\nAusencia de obligaciones declarada: {p.NoLegalAuditInvestigationIncidentOrClinicalNeed}";
    public static string Execution(RetentionExecution p)=>$"Actividad real {Day(p.ActivityOn)}; ejecutor/organización declarados: {p.ExecutorAndOrganization}\n{p.MethodDestinationAndCopies}\n{p.ResultAndVerification}\nRegistró {p.RecordedByName}; {Utc(p.RecordedAt)}\n{Evidence(p.Evidence)}\nGuardar la constancia no elimina archivos ni ejecuta destrucción.";
    public static string Evidence(RestrictedEvidenceReference p)=>ExternalDocumentPdfService.Evidence(p);
    public static string Hold(RetentionHoldKind k)=>k switch{RetentionHoldKind.LEGAL=>"Legal",RetentionHoldKind.AUDIT=>"Auditoría",RetentionHoldKind.INVESTIGATION=>"Investigación",RetentionHoldKind.INCIDENT=>"Incidencia",RetentionHoldKind.CLINICAL_NEED=>"Necesidad asistencial",_=>"Otra obligación"};
    public static string Disposition(RetentionDispositionKind k)=>k==RetentionDispositionKind.CUSTODY_TRANSFER?"Transferencia de custodia; original QMS conservado":"Destrucción segura corporativa de material EXTERNO a QMS";
    private const string Limits="No establece plazos legales genéricos. La regla debe corresponder a la política institucional aprobada. QMS no borra archivos, no elimina registros de otros módulos ni actúa sobre LIS/FCS, copias, backups o soportes externos. La evidencia y ejecución corporativas deben verificarse por el centro.";
    private static string Day(DateTime? d)=>d?.ToString("dd/MM/yyyy")??"Sin fecha / indefinida";
    private static string Utc(DateTime? d)=>d?.ToString("dd/MM/yyyy HH:mm 'UTC'")??"No consta";
}

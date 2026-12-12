using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using QMSFlowDoc.Application.Services.Documents;
using QMSFlowDoc.DocumentStorage;
using QMSFlowDoc.Domain.Entities;
using QMSFlowDoc.Domain.Identity;
using QMSFlowDoc.Infrastructure.Persistence;
using QMSFlowDoc.Infrastructure.Services.Documents;

namespace QMSFlowDoc.Web.Services;

public sealed record SupplierCriterionDefinition(string Key,string Label,bool Essential,bool AllowsNotApplicable=true);
public sealed record SupplierMasterOption(Guid Id,string Name);
public sealed partial class SupplierQualificationService(IDbContextFactory<QmsDbContext> contexts,ControlledRecordAccessService access,UserManager<ApplicationUser> users,IDocumentStorageService storage)
{
    public const string Section="SupplierQualifications";
    public static readonly IReadOnlyList<SupplierCriterionDefinition> Definitions=new SupplierCriterionDefinition[] {
        new("TECHNICAL","Adecuación técnica y compatibilidad",true,false),new("REGULATORY","Estado regulatorio aplicable",true),
        new("DOCUMENTATION","Documentación y trazabilidad requeridas",true),new("CONFIDENTIALITY","Confidencialidad y protección de datos",true),
        new("SECURITY","Seguridad del producto, servicio y acceso",true),new("LOCAL_ACCEPTANCE","Validación/verificación y aceptación local requeridas",true),
        new("COMPETENCE","Competencia y alcance de acreditación aplicables",true),new("RESPONSIBILITIES","Acuerdos y responsabilidades esenciales",true),
        new("CONTINUITY","Continuidad y contingencia para el alcance",true),
        new("QUALITY","Desempeño del producto o servicio",false),new("DELIVERY","Plazos, disponibilidad y cambios notificados",false),
        new("SUPPORT","Soporte y resolución de incidencias",false),new("COMMUNICATION","Comunicación operativa",false),new("COST","Coste, eficiencia y sostenibilidad",false)
    };
    public static SupplierQualificationData NewForm()=>new(){Criteria=Definitions.Select(d=>new SupplierCriterion{Key=d.Key}).ToList()};
    public static SupplierQualificationData Data(SupplierQualification r)=>JsonSerializer.Deserialize<SupplierQualificationData>(r.DataJson)??throw new DocumentWorkflowException("No se pudo leer la evaluación.");
    public static string Hash(string json)=>Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(json)));
    public Task<ControlledRecordActor?> AccessAsync(ClaimsPrincipal u)=>access.GetAsync(u,Section);
    public async Task<List<SupplierMasterOption>> SuppliersAsync(ClaimsPrincipal u){await RequireAsync(u);await using var db=await contexts.CreateDbContextAsync();return await db.Suppliers.AsNoTracking().OrderBy(s=>s.Name).Select(s=>new SupplierMasterOption(s.Id,s.Name)).ToListAsync();}
    public async Task<List<DocumentReaderOption>> OwnersAsync(ClaimsPrincipal u){await RequireAsync(u);await using var db=await contexts.CreateDbContextAsync();return await(from s in db.StaffProfiles join a in db.Users on s.UserId equals a.Id where s.IsActive&&a.IsActive orderby a.FullName select new DocumentReaderOption(s.Id,a.FullName)).ToListAsync();}
    public async Task<List<SupplierQualificationScope>> ListAsync(ClaimsPrincipal u)
    {await RequireAsync(u);await using var db=await contexts.CreateDbContextAsync();return await db.SupplierQualificationScopes.AsNoTracking().Include(s=>s.Assessments).Include(s=>s.Actions).AsSplitQuery().OrderBy(s=>s.Code).ToListAsync();}
    public async Task<SupplierQualificationScope> GetAsync(ClaimsPrincipal u,Guid id,bool export=false)
    {var a=await RequireAsync(u);if(export&&!a.Permissions.CanPrint)throw new UnauthorizedAccessException();return(await ListAsync(u)).SingleOrDefault(s=>s.Id==id)??throw new DocumentWorkflowException("No existe el alcance de proveedor.");}
    public async Task<Guid> SaveDraftAsync(ClaimsPrincipal u,Guid id,Guid token,Guid supplierId,string scopeCode,SupplierQualificationData input,string reason)
    {
        var a=await RequireAsync(u,id==Guid.Empty?"create":"edit");Required(reason,"motivo");Required(scopeCode,"código estable de alcance",100);
        var p=JsonSerializer.Deserialize<SupplierQualificationData>(JsonSerializer.Serialize(input))!;ValidateDraft(p);
        await using var db=await contexts.CreateDbContextAsync();await using var tx=await db.Database.BeginTransactionAsync();await PermissionAsync(db,a,id==Guid.Empty?"create":"edit");
        var supplier=await db.Suppliers.SingleOrDefaultAsync(s=>s.Id==supplierId)??throw new DocumentWorkflowException("Seleccione un proveedor activo del maestro de Inventario.");
        if(supplier.Type==SupplierType.LABORATORIO_DERIVACION&&p.Family!=SupplierServiceFamily.REFERENCE_LAB_CONSULTANT)throw new DocumentWorkflowException("El maestro identifica un laboratorio de derivación: utilice la familia de laboratorio de referencia y sus requisitos específicos.");
        var code=scopeCode.Trim().ToUpperInvariant();SupplierQualification r;SupplierQualificationScope scope;
        if(id==Guid.Empty){scope=await db.SupplierQualificationScopes.SingleOrDefaultAsync(s=>s.SupplierId==supplierId&&s.Code==code)??new(){Id=Guid.NewGuid(),SupplierId=supplierId,Code=code};if(db.Entry(scope).State==EntityState.Detached)db.SupplierQualificationScopes.Add(scope);
            if(await db.SupplierQualifications.AnyAsync(q=>q.ScopeId==scope.Id&&q.Status==SupplierQualificationStatus.DRAFT))throw new DocumentWorkflowException("Ya existe una preparación para este alcance.");
            var version=(await db.SupplierQualifications.Where(q=>q.ScopeId==scope.Id).Select(q=>(int?)q.Version).MaxAsync()??0)+1;
            r=new(){Id=Guid.NewGuid(),ScopeId=scope.Id,Scope=scope,Version=version,CreatedByName=a.Name};db.SupplierQualifications.Add(r);
        }else{r=await RecordAsync(db,id,token);scope=r.Scope!;if(r.Status!=SupplierQualificationStatus.DRAFT)throw new DocumentWorkflowException("La evaluación confirmada no se sobrescribe: prepare otra revisión.");if(scope.SupplierId!=supplierId||scope.Code!=code)throw new DocumentWorkflowException("No se cambia el proveedor ni el código de un expediente existente.");}
        p.SupplierSnapshot=$"{supplier.Name}; ID {supplier.Id}; tipo maestro {supplier.Type}";
        await PinDocumentEvidenceAsync(db,a,p);
        if(p.ActionOwnerStaffId!=Guid.Empty){var owner=await OwnerAsync(db,p.ActionOwnerStaffId);p.ActionOwnerUserId=owner.UserId;p.ActionOwnerName=owner.Name;}else{p.ActionOwnerUserId=Guid.Empty;p.ActionOwnerName="";}
        r.DataJson=JsonSerializer.Serialize(p);r.DefinitionHash=Hash(r.DataJson);r.RevisionToken=Guid.NewGuid();Action(db,scope,r,a,id==Guid.Empty?"PREPARE":"EDIT_DRAFT",reason,r.DataJson);
        await db.SaveChangesAsync();await tx.CommitAsync();return r.Id;
    }
    public async Task ConfirmAsync(ClaimsPrincipal u,Guid id,Guid token,Guid scopeToken,string password,string notes,bool reassessSuspension)
    {
        var a=await RequireAsync(u,"approve");Required(notes,"conclusión de la revisión y correspondencia con evidencias institucionales");
        await using var db=await contexts.CreateDbContextAsync();await ConfirmIdentityAsync(db,a,password);await using var tx=await db.Database.BeginTransactionAsync();await PermissionAsync(db,a,"approve");
        var r=await RecordAsync(db,id,token);var s=r.Scope!;if(s.RevisionToken!=scopeToken)throw new DbUpdateConcurrencyException();if(r.Status!=SupplierQualificationStatus.DRAFT)throw new DocumentWorkflowException("Solo se confirma una preparación.");
        var supplier=await db.Suppliers.SingleOrDefaultAsync(x=>x.Id==s.SupplierId)??throw new DocumentWorkflowException("El proveedor ya no está activo en el maestro.");
        Integrity(r);var p=Data(r);if(supplier.Type==SupplierType.LABORATORIO_DERIVACION&&p.Family!=SupplierServiceFamily.REFERENCE_LAB_CONSULTANT)throw new DocumentWorkflowException("El tipo actual del maestro exige revisar los requisitos de derivación.");ValidateDecision(p);
        await VerifyDocumentEvidenceAsync(db,a,p);
        if(p.ActionOwnerStaffId!=Guid.Empty){var owner=await OwnerAsync(db,p.ActionOwnerStaffId);if(owner.UserId!=p.ActionOwnerUserId)throw new DocumentWorkflowException("Ha cambiado la identidad del responsable. Corrija la preparación.");}
        if(s.Suspended&&!reassessSuspension)throw new DocumentWorkflowException("Existe suspensión preventiva. Debe declarar su reevaluación expresa con evidencia y condiciones actuales; no se levanta por guardar un borrador.");
        var before=new{s.CurrentAssessmentId,s.Suspended,s.SuspensionReason,s.SuspendedAt,s.SuspendedByName};
        r.Status=SupplierQualificationStatus.DECIDED;r.Slot=null;r.ConfirmedAt=DateTime.UtcNow;r.ConfirmedByUserId=a.UserId;r.ConfirmedByName=a.Name;r.RevisionToken=Guid.NewGuid();s.CurrentAssessmentId=r.Id;s.Suspended=false;s.RevisionToken=Guid.NewGuid();
        Action(db,s,r,a,"CONFIRM_ASSESSMENT",notes,JsonSerializer.Serialize(new{Before=before,Assessment=p,ReassessedSuspension=reassessSuspension}));
        await db.SaveChangesAsync();await tx.CommitAsync();
    }
    public async Task SuspendAsync(ClaimsPrincipal u,Guid scopeId,Guid token,string reason,RestrictedEvidenceReference evidence,string password)
    {
        var a=await RequireAsync(u,"approve");Required(reason,"riesgo, contención, comunicación y alternativa/contingencia");DocumentReviewPolicy.Evidence(evidence,"suspensión preventiva");
        await using var db=await contexts.CreateDbContextAsync();await ConfirmIdentityAsync(db,a,password);await using var tx=await db.Database.BeginTransactionAsync();await PermissionAsync(db,a,"approve");
        var s=await db.SupplierQualificationScopes.SingleOrDefaultAsync(s=>s.Id==scopeId)??throw new DocumentWorkflowException("No existe el alcance.");if(s.RevisionToken!=token)throw new DbUpdateConcurrencyException();
        s.Suspended=true;s.SuspensionReason=reason.Trim();s.SuspendedAt=DateTime.UtcNow;s.SuspendedByName=a.Name;s.RevisionToken=Guid.NewGuid();Action(db,s,null,a,"PREVENTIVE_SUSPENSION",reason,JsonSerializer.Serialize(evidence));await db.SaveChangesAsync();await tx.CommitAsync();
    }
    public async Task CancelAsync(ClaimsPrincipal u,Guid id,Guid token,string reason,string password)
    {
        var a=await RequireAsync(u,"approve");Required(reason,"motivo de anulación de preparación");await using var db=await contexts.CreateDbContextAsync();await ConfirmIdentityAsync(db,a,password);await using var tx=await db.Database.BeginTransactionAsync();await PermissionAsync(db,a,"approve");var r=await RecordAsync(db,id,token);
        if(r.Status!=SupplierQualificationStatus.DRAFT)throw new DocumentWorkflowException("No se anulan decisiones confirmadas. Prepare reevaluación o suspenda su alcance.");r.Status=SupplierQualificationStatus.CANCELLED;r.Slot=null;r.RevisionToken=Guid.NewGuid();Action(db,r.Scope!,r,a,"CANCEL_PREPARATION",reason);await db.SaveChangesAsync();await tx.CommitAsync();
    }
    public async Task LogExportAsync(ClaimsPrincipal u,Guid id,byte[] bytes,string filter)
    {var a=await RequireAsync(u,"print");await using var db=await contexts.CreateDbContextAsync();DocumentControlSupport.Audit(db,a.UserId,a.Name,"EXPORT_SUPPLIER_QUALIFICATION",nameof(SupplierQualificationScope),id,$"{filter}; SHA-256 {Convert.ToHexString(SHA256.HashData(bytes))}");await db.SaveChangesAsync();}
    public static SupplierQualification? Current(SupplierQualificationScope s)=>s.Assessments.SingleOrDefault(r=>r.Id==s.CurrentAssessmentId&&r.Status==SupplierQualificationStatus.DECIDED);
    public static string State(SupplierQualificationScope s)
    {if(s.Suspended)return "SUSPENDIDO preventivamente";var r=Current(s);if(r==null)return "PENDIENTE: sin evaluación cualitativa confirmada";if(r.DefinitionHash!=Hash(r.DataJson))return "INTEGRIDAD NO CONFORME: investigar antes de uso";var p=Data(r);if(p.Decision is SupplierQualificationDecision.NOT_APPROVED or SupplierQualificationDecision.SUSPENDED or SupplierQualificationDecision.WITHDRAWN)return Decision(p.Decision);if(p.NextReviewOn.Date<DateTime.Today||p.Decision==SupplierQualificationDecision.CONDITIONAL&&p.ActionDueOn?.Date<DateTime.Today)return "REEVALUACIÓN VENCIDA: no presumir uso habilitado";return Decision(p.Decision);}
    public static string Decision(SupplierQualificationDecision d)=>d switch{SupplierQualificationDecision.APPROVED=>"Aprobado para el alcance",SupplierQualificationDecision.CONDITIONAL=>"Aprobado condicionado",SupplierQualificationDecision.SUSPENDED=>"Suspendido para el alcance",SupplierQualificationDecision.NOT_APPROVED=>"No aprobado",SupplierQualificationDecision.WITHDRAWN=>"Retirado / no renovar",_=>"Pendiente: no habilita uso rutinario"};
    public static string Result(SupplierCriterionResult r)=>r switch{SupplierCriterionResult.CONFORMING=>"Conforme",SupplierCriterionResult.NONCONFORMING=>"No conforme",SupplierCriterionResult.NOT_APPLICABLE=>"No aplica justificado",_=>"Pendiente de evidencia"};
    public static string Status(SupplierQualificationStatus s)=>s switch{SupplierQualificationStatus.DECIDED=>"Confirmada",SupplierQualificationStatus.CANCELLED=>"Preparación anulada",_=>"Preparación, no efectiva"};
    public static string Kind(SupplierQualificationKind k)=>k switch{SupplierQualificationKind.RETROSPECTIVE=>"Retrospectiva con evidencia histórica",SupplierQualificationKind.PERIODIC=>"Periódica/anual",SupplierQualificationKind.EXTRAORDINARY=>"Extraordinaria por incidencia/cambio",_=>"Cualificación inicial"};
    public static string Family(SupplierServiceFamily f)=>f switch{SupplierServiceFamily.REAGENTS=>"Reactivos, anticuerpos y consumibles",SupplierServiceFamily.EQUIPMENT=>"Equipos",SupplierServiceFamily.MAINTENANCE_CALIBRATION=>"Mantenimiento/calibración",SupplierServiceFamily.SOFTWARE_DATA=>"Software, FCS y datos",SupplierServiceFamily.EQA=>"EQA/PEEC",SupplierServiceFamily.REFERENCE_LAB_CONSULTANT=>"Laboratorio de referencia/consultor",SupplierServiceFamily.TRANSPORT=>"Transporte",_=>"Otro"};
    public static void ValidateDecision(SupplierQualificationData p)
    {
        ValidateDraft(p);Required(p.Conclusion,"conclusión para el alcance");Required(p.PeriodAndHistoricalEvidence,"periodo y evidencia revisada");Required(p.SpecificTechnicalRequirements,"requisitos específicos del producto/servicio");Required(p.RequirementsCommunication,"comunicación de requisitos");Required(p.ContractResponsibilitiesAndConfidentiality,"acuerdos, responsabilidades y confidencialidad");Required(p.AlternativesDependencyAndContingency,"alternativas, dependencia y contingencia");Required(p.IncidentsRisksAndActionReferences,"referencias de incidencias, riesgos y acciones, o ausencia comprobada");Required(p.ImpartialityAndIndependentReview,"comprobación de imparcialidad e independencia");
        if(!p.InstitutionalReviewsAndImpartialityChecked)throw new DocumentWorkflowException("Compruebe la valoración técnica, de Calidad y la independencia real en las evidencias.");
        if (EvidenceIssues(p).FirstOrDefault() is { } evidenceIssue) throw new DocumentWorkflowException(evidenceIssue);
        if(p.NextReviewOn.Date<=DateTime.Today||p.NextReviewOn.Date>DateTime.Today.AddYears(1))throw new DocumentWorkflowException("Fije próxima evaluación futura, como máximo anual en este circuito.");
        foreach(var c in p.Criteria){Required(c.Requirement,"requisito definido: "+c.Key);Required(c.EvidenceAndConclusion,"evidencia/conclusión o justificación: "+c.Key);var d=Definitions.Single(d=>d.Key==c.Key);if(c.Result==SupplierCriterionResult.NOT_APPLICABLE&&!d.AllowsNotApplicable)throw new DocumentWorkflowException("La adecuación técnica no puede declararse no aplicable.");}
        var permits=p.Decision is SupplierQualificationDecision.APPROVED or SupplierQualificationDecision.CONDITIONAL;
        if(permits){if(p.Criteria.Any(c=>c.Result==SupplierCriterionResult.PENDING)||Definitions.Where(d=>d.Essential).Any(d=>p.Criteria.Single(c=>c.Key==d.Key).Result==SupplierCriterionResult.NONCONFORMING))throw new DocumentWorkflowException("No puede aprobar un alcance con evidencia pendiente o requisito esencial incumplido; la puntuación, exclusividad o ausencia de alternativa no lo compensan.");if(!p.RiskControlledAndLocalAcceptanceComplete)throw new DocumentWorkflowException("Confirme riesgo controlado y aceptación/validación local requerida completada.");}
        if(p.Decision==SupplierQualificationDecision.APPROVED&&p.Criteria.Any(c=>c.Result==SupplierCriterionResult.NONCONFORMING))throw new DocumentWorkflowException("Hay deficiencias no esenciales: valore condiciones, acciones y reevaluación, no aprobación sin restricciones.");
        if(permits&&p.Family is SupplierServiceFamily.SOFTWARE_DATA or SupplierServiceFamily.REFERENCE_LAB_CONSULTANT)
        {
            var mandatory=p.Family==SupplierServiceFamily.SOFTWARE_DATA?new[]{"CONFIDENTIALITY","SECURITY","RESPONSIBILITIES","DOCUMENTATION","CONTINUITY","LOCAL_ACCEPTANCE"}:new[]{"COMPETENCE","RESPONSIBILITIES","CONFIDENTIALITY","SECURITY","CONTINUITY"};
            if(mandatory.Any(key=>p.Criteria.Single(c=>c.Key==key).Result!=SupplierCriterionResult.CONFORMING))throw new DocumentWorkflowException("Esta familia exige conformidad expresa de competencia, acuerdos, seguridad/datos o aceptación local aplicables; no puede dispensarlos mediante no aplicación.");
        }
        if(p.Decision!=SupplierQualificationDecision.APPROVED){Required(p.RestrictionsActionsAndCommunication,"restricciones, contención, acciones y comunicación");if(p.ActionOwnerStaffId==Guid.Empty||p.ActionOwnerUserId==Guid.Empty)throw new DocumentWorkflowException("Seleccione responsable activo de acciones.");if(!p.ActionDueOn.HasValue||p.ActionDueOn.Value.Date<DateTime.Today||p.ActionDueOn.Value.Date>p.NextReviewOn.Date)throw new DocumentWorkflowException("Indique plazo de acción no vencido y no posterior a reevaluación.");}
        if(permits&&p.Family==SupplierServiceFamily.REFERENCE_LAB_CONSULTANT&&p.ReferralInAccreditedScope&&p.AccreditationCheckedOn.HasValue&&p.NextReviewOn.Date>p.AccreditationCheckedOn.Value.Date.AddYears(1))throw new DocumentWorkflowException("La próxima evaluación no puede exceder la vigencia anual de la comprobación de alcance acreditado aportada.");
        if(p.Family==SupplierServiceFamily.SOFTWARE_DATA)Required(p.ChangesRemoteAccessAndRecovery,"versiones, cambios, acceso remoto, seguridad y recuperación");
        if(p.Family==SupplierServiceFamily.REFERENCE_LAB_CONSULTANT){if(p.Criticality!="A")throw new DocumentWorkflowException("Laboratorios de referencia y consultores son nivel A en este PNT.");Required(p.ReferralActivityMatrixAndCompetence,"actividad, matriz y competencia");Required(p.ReferralAgreementTatCriticalResultsReports,"responsabilidades, muestras/transporte, TAT, críticos, informes y rectificaciones");if(p.ReferralInAccreditedScope){Required(p.AccreditationOfficialSourceAndExactScope,"fuente oficial, organismo y alcance específico con matriz");if(!p.AccreditationCheckedOn.HasValue||p.AccreditationCheckedOn.Value.Date>DateTime.Today||p.AccreditationCheckedOn.Value.Date<DateTime.Today.AddYears(-1))throw new DocumentWorkflowException("Registre comprobación vigente de acreditación del alcance específico.");if(permits&&p.Criteria.Single(c=>c.Key=="COMPETENCE").Result!=SupplierCriterionResult.CONFORMING)throw new DocumentWorkflowException("El alcance acreditado requiere competencia/acreditación conforme, no no-aplicación.");}else Required(p.NonAccreditedCompetenceAndReportDisclosure,"evidencia alternativa de competencia y declaración de no acreditación en informe");}
    }
    private static void ValidateDraft(SupplierQualificationData p)
    {Required(p.ScopeDescription,"alcance concreto");Required(p.AffectedArea,"área afectada");Required(p.CriticalityReason,"justificación de criticidad");if(p.Criticality is not("A" or "B" or "C"))throw new DocumentWorkflowException("Seleccione criticidad A, B o C.");if(!Enum.IsDefined(p.Family)||!Enum.IsDefined(p.Kind)||!Enum.IsDefined(p.Decision))throw new DocumentWorkflowException("Clasificación no válida.");if(p.EvaluationOn==default||p.EvaluationOn.Date>DateTime.Today)throw new DocumentWorkflowException("La fecha de evaluación debe ser real y no futura; la confirmación se registra ahora.");if(p.Criteria==null||p.Criteria.Count!=Definitions.Count||p.Criteria.Select(c=>c.Key).Distinct().Count()!=Definitions.Count||Definitions.Any(d=>!p.Criteria.Any(c=>c.Key==d.Key))||p.Criteria.Any(c=>!Enum.IsDefined(c.Result)))throw new DocumentWorkflowException("Los criterios obligatorios no pueden omitirse, duplicarse ni cambiarse.");foreach(var c in p.Criteria)if(c.Requirement.Length>4000||c.EvidenceAndConclusion.Length>4000)throw new DocumentWorkflowException("Requisitos y conclusiones admiten 4000 caracteres.");}
    private async Task<ControlledRecordActor> RequireAsync(ClaimsPrincipal u,string op="read")=>await access.RequireAsync(u,Section,p=>op switch{"create"=>p.CanCreate,"edit"=>p.CanEdit,"approve"=>p.CanApprove,"print"=>p.CanPrint,_=>p.CanRead});
    private static async Task PermissionAsync(QmsDbContext db,ControlledRecordActor a,string op)=>_ = await DocumentControlSupport.PermissionAsync(db,a.UserId,Section,p=>op switch{"create"=>p.CanCreate,"edit"=>p.CanEdit,_=>p.CanApprove});
    private async Task ConfirmIdentityAsync(QmsDbContext db,ControlledRecordActor a,string password){await DocumentControlSupport.ConfirmAsync(db,users,a.UserId,password);if(!await db.StaffProfiles.AnyAsync(s=>s.UserId==a.UserId&&s.IsActive))throw new DocumentWorkflowException("Se requiere perfil activo de Personal para confirmar decisiones.");}
    private static async Task<(Guid UserId,string Name)> OwnerAsync(QmsDbContext db,Guid id){var o=await(from s in db.StaffProfiles join u in db.Users on s.UserId equals u.Id where s.Id==id&&s.IsActive&&u.IsActive select new{u.Id,u.FullName}).SingleOrDefaultAsync()??throw new DocumentWorkflowException("El responsable de acciones debe tener perfil y cuenta activos.");return(o.Id,o.FullName);}
    private static async Task<SupplierQualification> RecordAsync(QmsDbContext db,Guid id,Guid token){var r=await db.SupplierQualifications.Include(r=>r.Scope).SingleOrDefaultAsync(r=>r.Id==id)??throw new DocumentWorkflowException("No existe la evaluación.");if(r.RevisionToken!=token)throw new DbUpdateConcurrencyException();return r;}
    private static void Integrity(SupplierQualification r){if(r.DefinitionHash!=Hash(r.DataJson))throw new DocumentWorkflowException("La evaluación no coincide con su huella. Investigue antes de confirmar.");}
    private static void Required(string? v,string label,int max=4000)=>DocumentReviewPolicy.Required(v,label,max);
    private static void Action(QmsDbContext db,SupplierQualificationScope s,SupplierQualification? r,ControlledRecordActor a,string kind,string notes,string? snapshot=null){db.SupplierQualificationActions.Add(new(){Id=Guid.NewGuid(),ScopeId=s.Id,AssessmentId=r?.Id,Kind=kind,Notes=notes.Trim(),Snapshot=snapshot,UserId=a.UserId,UserName=a.Name});DocumentControlSupport.Audit(db,a.UserId,a.Name,"SUPPLIER_"+kind,nameof(SupplierQualificationScope),s.Id,notes);}
}

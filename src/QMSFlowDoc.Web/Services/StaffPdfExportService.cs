using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using QMSFlowDoc.Application.Services.Documents;
using QMSFlowDoc.Domain.Entities;
using QMSFlowDoc.Domain.Identity;
using QMSFlowDoc.Infrastructure.Persistence;
using QMSFlowDoc.Infrastructure.Services.Documents;

namespace QMSFlowDoc.Web.Services;

public enum StaffPdfKind { PERSONNEL_LIST, DOSSIER, TRAINING, COMPETENCY, AUTHORIZATION, ACTIVITY, COMPETENCY_CATALOG, AUTHORIZATION_CATALOG, TRAINING_TYPE_CATALOG }
public sealed record StaffPdfRequest(StaffPdfKind Kind,Guid Id,Guid? StaffId=null,string Search="",bool IncludeInactive=false);
public sealed record StaffPdfResult(byte[] Bytes,string FileName,string SnapshotHash,ControlledRecordReport Report);
public interface IStaffPdfRenderer { byte[] Render(ControlledRecordReport report); }
public sealed class StaffPdfRenderer:IStaffPdfRenderer { public byte[] Render(ControlledRecordReport report)=>new ControlledRecordPdfService().Create(report); }

/// <summary>Read-only personnel snapshots. Source rows never become tracked or rewritten by export.</summary>
public sealed class StaffPdfExportService(IDbContextFactory<QmsDbContext> contexts,ControlledRecordAccessService access,IStaffPdfRenderer renderer)
{
    public async Task<StaffPdfResult> ExportAsync(ClaimsPrincipal user,StaffPdfRequest request)
    {
        request=request with{Search=request.Search??""};
        if(!Enum.IsDefined(request.Kind)||request.Search.Length>500)throw new DocumentWorkflowException("Seleccione un informe válido; la búsqueda admite 500 caracteres.");
        var actor=await access.RequireAsync(user,"Staff",p=>p.CanPrint);
        var isCatalog=request.Kind is StaffPdfKind.COMPETENCY_CATALOG or StaffPdfKind.AUTHORIZATION_CATALOG or StaffPdfKind.TRAINING_TYPE_CATALOG;
        if(isCatalog&&(request.Id!=Guid.Empty||request.StaffId.HasValue||request.Search!=""))
            throw new DocumentWorkflowException("El catálogo se exporta completo según la opción de inactivos; no admite persona, registro individual ni búsqueda de Personal.");
        var documentAccess=isCatalog?null:await access.GetAsync(user,"Documents");
        var includeDocumentMetadata=documentAccess?.Permissions is {CanRead:true,CanPrint:true};
        var reportId=Guid.NewGuid();var capturedAt=DateTime.UtcNow;
        List<ControlledRecordSection> sections;string title,code,entityType;Guid entityId;string lab;
        await using(var db=await contexts.CreateDbContextAsync())
        {
            // Keep the read snapshot consistent, then release SQLite before rendering the PDF.
            await using var tx=await db.Database.BeginTransactionAsync();
            await CheckPermissionAsync(db,actor.UserId,"Staff");
            if(includeDocumentMetadata)await CheckPermissionAsync(db,actor.UserId,"Documents");
            lab=await db.SystemSettings.AsNoTracking().Where(s=>s.Key=="Laboratory.OrganizationName").Select(s=>s.Value).FirstOrDefaultAsync()??"QMSFlowDoc";
            var builder=new Builder(db,includeDocumentMetadata);
            if(isCatalog)
            {
                (sections,title,code,entityType)=await builder.CatalogAsync(request.Kind,request.IncludeInactive);
                entityId=Guid.Empty;
            }
            else if(request.Kind==StaffPdfKind.PERSONNEL_LIST)
            {
                if(request.Id!=Guid.Empty||request.StaffId.HasValue)throw new DocumentWorkflowException("El listado se selecciona por filtros, no por un expediente individual.");
                sections=await builder.ListAsync(request.Search,request.IncludeInactive);title="Listado de personal registrado";code="QMS-PER-INDICE";entityType="StaffPdfList";entityId=Guid.Empty;
            }
            else if(request.Kind==StaffPdfKind.ACTIVITY)
            {
                if(request.StaffId.HasValue)throw new DocumentWorkflowException("La actividad formativa es colectiva; no se sustituye por el expediente individual.");
                sections=await builder.ActivityAsync(request.Id);title="Actividad formativa y participaciones";code="QMS-PER-ACTIVIDAD";entityType=nameof(TrainingActivity);entityId=request.Id;
            }
            else
            {
                if(!request.StaffId.HasValue||request.StaffId==Guid.Empty)throw new DocumentWorkflowException("Indique el expediente de Personal al que pertenece el registro.");
                var staff=await db.StaffProfiles.AsNoTracking().Include(s=>s.User).SingleOrDefaultAsync(s=>s.Id==request.StaffId.Value)??throw new DocumentWorkflowException("No existe el expediente de Personal.");
                if(request.Kind==StaffPdfKind.DOSSIER&&request.Id!=staff.Id)throw new DocumentWorkflowException("El identificador no corresponde al expediente seleccionado.");
                (sections,title,code,entityType,entityId)=await builder.PersonAsync(staff,request);
            }
            await tx.CommitAsync();
        }
        var sourceHash=Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new{Schema=1,request.Kind,entityType,entityId,request.StaffId,request.Search,request.IncludeInactive,includeDocumentMetadata,CapturedAtTicks=capturedAt.Ticks,sections})));
        var referenceScope=isCatalog?"Catálogo de definiciones actuales, sin expedientes nominales ni documentos anexos.":includeDocumentMetadata?"Referencias documentales enriquecidas con permiso actual de lectura e impresión de Documentos.":"Sin metadatos del Gestor por permisos: se mantienen únicamente los ID ya registrados en Personal.";
        var metadata=new ControlledRecordField("Consulta y trazabilidad de emisión",$"Datos consultados {capturedAt:dd/MM/yyyy HH:mm:ss} UTC; solicitud {reportId}\nEmisor de consulta: {actor.Name}; cuenta {actor.UserId}\nLaboratorio configurado: {lab}\nHuella de la instantánea de consulta: {sourceHash}\n{referenceScope}\n{Limits}");
        sections[0]=sections[0] with{Fields=new[]{metadata}.Concat(sections[0].Fields).ToList()};
        var report=new ControlledRecordReport(lab,code+" / "+(entityId==Guid.Empty?reportId:entityId).ToString("N")[..12],title,"Consulta, no aprobación","1.0",reportId.ToString("N"),sections);
        var bytes=renderer.Render(report);
        // Check again after rendering: cached UI permissions or a role revoked mid-export cannot deliver the file.
        await using(var db=await contexts.CreateDbContextAsync())
        {
            await using var tx=await db.Database.BeginTransactionAsync();var current=await CheckPermissionAsync(db,actor.UserId,"Staff");
            if(includeDocumentMetadata)await CheckPermissionAsync(db,actor.UserId,"Documents");
            var fileHash=Convert.ToHexString(SHA256.HashData(bytes));
            DocumentControlSupport.Audit(db,actor.UserId,DocumentControlSupport.Name(current),"EXPORT_STAFF_PDF",entityType,entityId,$"Tipo {request.Kind}; consulta {reportId}; perfil {request.StaffId}; {(isCatalog?"incluir entradas inactivas":"incluir bajas")} {request.IncludeInactive}; búsqueda {request.Search}; instantánea SHA-256 {sourceHash}; PDF SHA-256 {fileHash}");
            await db.SaveChangesAsync();await tx.CommitAsync();
        }
        return new(bytes,code+"_"+(entityId==Guid.Empty?reportId:entityId).ToString("N")+".pdf",sourceHash,report);
    }
    private static async Task<ApplicationUser> CheckPermissionAsync(QmsDbContext db,Guid userId,string section)
    {
        var user=await DocumentControlSupport.PermissionAsync(db,userId,section,p=>p.CanPrint);
        if(user.LockoutEnabled&&user.LockoutEnd>DateTimeOffset.UtcNow)throw new UnauthorizedAccessException("La cuenta está bloqueada.");return user;
    }
    public const string Limits="Copia de consulta de los datos existentes, incluidos históricos cuando corresponda. No firma ni aprueba competencias/autorizaciones, no modifica fechas ni concede actividad clínica. No sustituye la matriz maestra REG-CIT-PER-001-09 ni certifica cobertura I-09. Los nombres y catálogos son los actuales al consultar, no instantáneas firmadas históricas. Valide modelos y permisos de custodia en el centro.";

    private sealed class Builder(QmsDbContext db,bool documentMetadata)
    {
        private readonly Dictionary<Guid,string> documentCache=new();
        private readonly Dictionary<Guid,string> personCache=new();
        public async Task<(List<ControlledRecordSection> Sections,string Title,string Code,string EntityType)> CatalogAsync(StaffPdfKind kind,bool includeInactive)
        {
            var sections=new List<ControlledRecordSection>();
            var scope=$"Selección: {(includeInactive?"definiciones activas e inactivas":"solo definiciones activas")}. Datos actuales al emitir, no copia aprobada del catálogo histórico.\nNo incluye asignaciones, evaluaciones ni autorizaciones nominales; no acredita cobertura ni habilita a ninguna persona.";
            if(kind==StaffPdfKind.COMPETENCY_CATALOG)
            {
                var rows=await db.CompetencyCatalogs.AsNoTracking().Where(c=>includeInactive||c.IsActive).OrderBy(c=>c.Code).ThenBy(c=>c.Id).ToListAsync();
                var ids=rows.Select(c=>c.Id).ToList();
                var templates=await db.CompetencyEvalTemplates.AsNoTracking().Where(t=>ids.Contains(t.CompetencyId)).OrderBy(t=>t.CompetencyId).ThenBy(t=>t.Version).ThenBy(t=>t.Id).ToListAsync();
                var methods=await db.CompetencyAssessmentMethods.AsNoTracking().Where(m=>includeInactive||m.IsActive).OrderBy(m=>m.Code).ThenBy(m=>m.Id).ToListAsync();
                var fields=new List<ControlledRecordField>{new("Alcance y selección",$"{scope}\nCompetencias seleccionadas: {rows.Count}; plantillas vinculadas: {templates.Count}. Se conservan TODAS las versiones de plantilla de las competencias seleccionadas, incluidas inactivas/obsoletas; no se consideran vigentes por exportarlas.")};
                foreach(var c in rows)
                {
                    fields.Add(new("Competencia · "+c.Code,$"ID {c.Id}; nombre {Text(c.Name)}; activa {Yes(c.IsActive)}\nÁrea {Text(c.Area)}; subárea {Text(c.SubArea)}; rol configurado {Text(c.RoleScope)}\nPeriodicidad de reevaluación configurada: {c.DefaultReassessmentMonths} meses\nDescripción: {Text(c.Description)}\nCreación {Utc(c.CreatedAt)}; autor registrado {await PersonAsync(c.CreatedByUserId)}",true));
                    var linked=templates.Where(t=>t.CompetencyId==c.Id).ToList();
                    if(linked.Count==0)fields.Add(new("Plantillas · "+c.Code,"No hay plantillas registradas para esta competencia; no se infiere aprobación ni rúbrica."));
                    foreach(var t in linked)
                    {
                        var warning=!t.IsActive||t.ObsoleteFrom<=DateTime.UtcNow?"HISTÓRICA/NO VIGENTE según los datos registrados.":t.EffectiveFrom>DateTime.UtcNow?"ADVERTENCIA: fecha de efecto futura; no implica vigencia actual.":"Activa según indicador almacenado; comprobar aprobación y aplicación local.";
                        fields.Add(new("Plantilla · "+c.Code+" · v"+t.Version,$"ID {t.Id}; competencia ID {t.CompetencyId}; título {Text(t.Title)}\nActiva {Yes(t.IsActive)}; efecto {Utc(t.EffectiveFrom)}; obsolescencia {Utc(t.ObsoleteFrom)}\n{warning}\nAprobador registrado: {await PersonAsync(t.ApprovedByUserId)}\nNo consta un campo de fecha de aprobación en este modelo; no se infiere desde la fecha de efecto ni se verifica firma.\nRúbrica almacenada (JSON, sin interpretar como nueva decisión):\n{Text(t.RubricJson)}",true));
                    }
                }
                if(rows.Count==0)fields.Add(new("Resultado","No hay competencias que cumplan esta selección."));
                sections.Add(new("QMS-PER-CAT-COMP","Competencias y versiones de sus plantillas",fields));
                fields=new(){new("Alcance del catálogo de métodos",$"Métodos de evaluación seleccionados: {methods.Count}. {(includeInactive?"Activos e inactivos":"Solo activos")}. Catálogo general independiente: no son requisitos asignados a todas las competencias ni evidencia de haberlos aplicado.")};
                foreach(var m in methods)fields.Add(new("Método de evaluación · "+m.Code,$"ID {m.Id}; nombre {Text(m.Name)}; activo {Yes(m.IsActive)}",true));
                if(methods.Count==0)fields.Add(new("Resultado","No hay métodos de evaluación que cumplan esta selección."));
                sections.Add(new("QMS-PER-CAT-METODOS","Métodos de evaluación disponibles, no métodos analíticos",fields));
                return(sections,"Catálogo de competencias y plantillas","QMS-PER-CAT-COMP",nameof(CompetencyCatalog));
            }
            if(kind==StaffPdfKind.AUTHORIZATION_CATALOG)
            {
                var rows=await db.AuthorizationCatalogs.AsNoTracking().Include(a=>a.RequiredCompetencies).ThenInclude(r=>r.Competency).Where(a=>includeInactive||a.IsActive).OrderBy(a=>a.Code).ThenBy(a=>a.Id).AsSplitQuery().ToListAsync();
                var fields=new List<ControlledRecordField>{new("Alcance y selección",$"{scope}\nDefiniciones seleccionadas: {rows.Count}. Las competencias requeridas se incluyen aunque estén inactivas, porque siguen vinculadas en el registro; no se eliminan requisitos al imprimir.")};
                foreach(var a in rows)
                {
                    var required=a.RequiredCompetencies.OrderBy(r=>r.Competency?.Code).ThenBy(r=>r.CompetencyId).Select(r=>$"{r.Competency?.Code} · {r.Competency?.Name}; ID {r.CompetencyId}; {(r.Competency==null?"NO LOCALIZADA":r.Competency.IsActive?"activa":"INACTIVA, revisar requisito")}");
                    fields.Add(new("Definición de autorización · "+a.Code,$"ID {a.Id}; nombre {Text(a.Name)}; activa {Yes(a.IsActive)}\nRol configurado {Text(a.RoleScope)}; requiere competencia {Yes(a.RequiresCompetency)}\nValidez configurada {a.ValidityMonths?.ToString()??"No consta"} meses; no se infiere vigencia indefinida si falta.\nAlcance/descripción: {Text(a.Description)}\nCompetencias requeridas registradas:\n{(a.RequiredCompetencies.Count==0?"No constan vínculos de requisitos.":string.Join("\n",required))}\n{(a.RequiresCompetency&&a.RequiredCompetencies.Count==0?"ADVERTENCIA: se exige competencia pero no hay requisitos vinculados.\n":"")}{(!a.RequiresCompetency&&a.RequiredCompetencies.Count>0?"ADVERTENCIA: hay requisitos vinculados aunque el indicador de exigencia es No; revisar coherencia.\n":"")}Creación {Utc(a.CreatedAt)}; autor registrado {await PersonAsync(a.CreatedByUserId)}\nEs una definición del catálogo, no una concesión individual ni aprobación clínica.",true));
                }
                if(rows.Count==0)fields.Add(new("Resultado","No hay definiciones de autorización que cumplan esta selección."));
                sections.Add(new("QMS-PER-CAT-AUT","Definiciones y competencias requeridas",fields));
                return(sections,"Catálogo de autorizaciones","QMS-PER-CAT-AUT",nameof(AuthorizationCatalog));
            }
            if(kind==StaffPdfKind.TRAINING_TYPE_CATALOG)
            {
                var rows=await db.TrainingTypeCatalogs.AsNoTracking().Where(t=>includeInactive||t.IsActive).OrderBy(t=>t.Code).ThenBy(t=>t.Id).ToListAsync();
                var fields=new List<ControlledRecordField>{new("Alcance y selección",$"{scope}\nTipos de formación seleccionados: {rows.Count}. No es el plan anual, un listado de actividades realizadas ni una relación de asistentes.")};
                foreach(var t in rows)fields.Add(new("Tipo de formación · "+t.Code,$"ID {t.Id}; nombre {Text(t.Name)}; activo {Yes(t.IsActive)}\nEl modelo no almacena autor, fecha de aprobación ni versión propia de este tipo; no se reconstruyen desde otras actuaciones.",true));
                if(rows.Count==0)fields.Add(new("Resultado","No hay tipos de formación que cumplan esta selección."));
                sections.Add(new("QMS-PER-CAT-TIPOS","Tipos de formación registrados",fields));
                return(sections,"Catálogo de tipos de formación","QMS-PER-CAT-TIPOS",nameof(TrainingTypeCatalog));
            }
            throw new DocumentWorkflowException("Tipo de catálogo no válido.");
        }
        private static string Yes(bool value)=>value?"Sí":"No";
        public async Task<List<ControlledRecordSection>> ListAsync(string search,bool includeInactive)
        {
            var people=await db.StaffProfiles.AsNoTracking().Include(s=>s.User).Where(s=>includeInactive||s.IsActive).ToListAsync();
            people=people.Where(s=>string.IsNullOrEmpty(search)||$"{s.User?.FullName??"Empleado"} {s.PositionTitle} {s.Department}".Contains(search,StringComparison.OrdinalIgnoreCase)).OrderBy(Name,StringComparer.CurrentCultureIgnoreCase).ThenBy(s=>s.Id).ToList();
            var fields=new List<ControlledRecordField>{new("Filtros y alcance",$"Búsqueda: {(search==""?"sin filtro":search)}; incluir fichas de baja: {(includeInactive?"Sí":"No")}; fichas: {people.Count}\nNo es una matriz de autorizaciones ni una lista de personas habilitadas para todas las tareas.")};
            foreach(var p in people)fields.Add(new(Name(p),Identity(p),true));if(people.Count==0)fields.Add(new("Resultado","No hay fichas que cumplan estos filtros."));
            return new(){new("QMS-PER-INDICE","Fichas de Personal del filtro seleccionado",fields)};
        }
        public async Task<(List<ControlledRecordSection>,string,string,string,Guid)> PersonAsync(StaffProfile person,StaffPdfRequest request)
        {
            var sections=new List<ControlledRecordSection>();var identity=new ControlledRecordField("Persona y expediente de origen",Identity(person));
            if(request.Kind==StaffPdfKind.DOSSIER)
            {
                var trainings=await Trainings().Where(t=>t.StaffId==person.Id).OrderBy(t=>t.CreatedAt).ThenBy(t=>t.Id).ToListAsync();
                var evaluations=await Evaluations().Where(e=>e.StaffId==person.Id).OrderBy(e=>e.EvaluationDate).ThenBy(e=>e.Id).ToListAsync();
                var authorizations=await Authorizations().Where(a=>a.StaffId==person.Id).OrderBy(a=>a.GrantedAt).ThenBy(a=>a.Id).ToListAsync();
                var statuses=await db.StaffCompetencyStatuses.AsNoTracking().Include(s=>s.Competency).Where(s=>s.StaffId==person.Id).OrderBy(s=>s.Competency!.Code).ToListAsync();
                sections.Add(new("REG-CIT-PER-001-01","Expediente individual de consulta",new[]{identity,new ControlledRecordField("Alcance de la copia",$"Formaciones: {trainings.Count}; evaluaciones: {evaluations.Count}; estados resumen: {statuses.Count}; autorizaciones: {authorizations.Count}.\nIncluye registros activos y anulados/revocados; no se excluyen históricos ni se rehabilitan por imprimir.\nEsta copia no valida la equivalencia exacta con el modelo institucional aprobado.")}));
                var fields=new List<ControlledRecordField>();foreach(var t in trainings)fields.Add(new("Formación · "+t.Id,await TrainingAsync(t)));Empty(fields,"No hay participaciones formativas registradas.");sections.Add(new("QMS-PER-FORMACION","Formación y evidencias existentes",fields));
                fields=new();foreach(var s in statuses)fields.Add(new("Estado resumen · "+(s.Competency?.Code??s.CompetencyId.ToString()),$"Competencia: {s.Competency?.Name}; ID {s.CompetencyId}\nEstado registrado {s.CurrentStatus}; última evaluación ID {s.LastEvaluationId}; fecha {Day(s.LastEvaluationDate)}; próxima {Day(s.NextDueDate)}; actualización {Utc(s.UpdatedAt)}\nResumen almacenado, no recalculado ni certificado por esta copia. {(s.NextDueDate?.Date<DateTime.Today?"ADVERTENCIA: plazo de reevaluación vencido.":"")}"));
                foreach(var e in evaluations)fields.Add(new("Evaluación · "+e.Id,await EvaluationAsync(e),true));Empty(fields,"No hay estados o evaluaciones de competencia registrados.");sections.Add(new("QMS-PER-COMPETENCIA","Estados resumen y evaluaciones, incluidos históricos",fields));
                fields=new();foreach(var a in authorizations)fields.Add(new("Autorización · "+a.Id,await AuthorizationAsync(a,person)));Empty(fields,"No hay autorizaciones registradas.");sections.Add(new("QMS-PER-AUTORIZACION","Autorizaciones, fechas y restricciones registradas",fields));
                return(sections,"Expediente individual de Personal","QMS-PER-EXPEDIENTE",nameof(StaffProfile),person.Id);
            }
            if(request.Kind==StaffPdfKind.TRAINING){var row=await Trainings().SingleOrDefaultAsync(t=>t.Id==request.Id&&t.StaffId==person.Id)??throw new DocumentWorkflowException("La formación no pertenece al expediente seleccionado o no existe.");sections.Add(new("QMS-PER-FORMACION","Participación formativa individual",new[]{identity,new ControlledRecordField("Registro de participación",await TrainingAsync(row))}));return(sections,"Registro individual de formación","QMS-PER-FORMACION",nameof(StaffTraining),row.Id);}
            if(request.Kind==StaffPdfKind.COMPETENCY){var row=await Evaluations().SingleOrDefaultAsync(t=>t.Id==request.Id&&t.StaffId==person.Id)??throw new DocumentWorkflowException("La evaluación no pertenece al expediente seleccionado o no existe.");sections.Add(new("QMS-PER-COMPETENCIA","Evaluación de competencia individual",new[]{identity,new ControlledRecordField("Evaluación registrada",await EvaluationAsync(row))}));return(sections,"Evaluación individual de competencia","QMS-PER-COMPETENCIA",nameof(CompetencyEvaluation),row.Id);}
            if(request.Kind==StaffPdfKind.AUTHORIZATION){var row=await Authorizations().SingleOrDefaultAsync(t=>t.Id==request.Id&&t.StaffId==person.Id)??throw new DocumentWorkflowException("La autorización no pertenece al expediente seleccionado o no existe.");sections.Add(new("QMS-PER-AUTORIZACION","Autorización individual de consulta",new[]{identity,new ControlledRecordField("Autorización registrada",await AuthorizationAsync(row,person))}));return(sections,"Autorización individual registrada","QMS-PER-AUTORIZACION",nameof(StaffAuthorization),row.Id);}
            throw new DocumentWorkflowException("Tipo de informe individual no válido.");
        }
        public async Task<List<ControlledRecordSection>> ActivityAsync(Guid id)
        {
            var activity=await db.TrainingActivities.AsNoTracking().Include(a=>a.TrainingType).SingleOrDefaultAsync(a=>a.Id==id)??throw new DocumentWorkflowException("No existe la actividad formativa.");
            var rows=await Trainings().Include(t=>t.Staff).ThenInclude(s=>s!.User).Where(t=>t.TrainingActivityId==id).OrderBy(t=>t.CreatedAt).ThenBy(t=>t.Id).ToListAsync();
            var fields=new List<ControlledRecordField>{new("Actividad, no validación por asistencia",await ActivityDetailsAsync(activity)),new("Alcance de participantes",$"Participaciones registradas: {rows.Count}. Incluye anuladas y personas de baja; no acredita competencia ni autorización por asistencia.")};
            foreach(var row in rows)fields.Add(new("Participación · "+row.Id,$"{(row.Staff==null?"Ficha de origen no localizada":Identity(row.Staff))}\n{await ParticipationAsync(row)}"));if(rows.Count==0)fields.Add(new("Participaciones","No hay asignaciones registradas."));
            return new(){new("QMS-PER-ACTIVIDAD","Actividad formativa y registros de participación",fields)};
        }
        private IQueryable<StaffTraining> Trainings()=>db.StaffTrainings.AsNoTracking().Include(t=>t.TrainingActivity).ThenInclude(a=>a!.TrainingType);
        private IQueryable<CompetencyEvaluation> Evaluations()=>db.CompetencyEvaluations.AsNoTracking().Include(e=>e.Competency).Include(e=>e.Template).Include(e=>e.MethodsUsed).AsSplitQuery();
        private IQueryable<StaffAuthorization> Authorizations()=>db.StaffAuthorizations.AsNoTracking().Include(a=>a.Authorization).ThenInclude(a=>a!.RequiredCompetencies).ThenInclude(r=>r.Competency).AsSplitQuery();
        private async Task<string> TrainingAsync(StaffTraining t)=>$"{await ParticipationAsync(t)}\n{(t.TrainingActivity==null?"Actividad de origen no localizada":await ActivityDetailsAsync(t.TrainingActivity))}";
        private async Task<string> ParticipationAsync(StaffTraining t)=>$"Asignación ID {t.Id}; actividad ID {t.TrainingActivityId}\nEstado registrado {Text(t.Status)}; motivo de anulación {Text(t.AnnulReason)}\nRol de participación {Text(t.ParticipationRole)}; resultado registrado {Text(t.Result)}; puntuación {Text(t.Score)}\nFinalización real registrada: {Day(t.CompletionDate)}{(!t.CompletionDate.HasValue?". ADVERTENCIA: no se completa con la fecha de hoy.":"")}\nNotas {Text(t.Notes)}\nCertificado: {await DocumentAsync(t.CertificateDocId)}\nAlta de asignación {Utc(t.CreatedAt)}";
        private async Task<string> ActivityDetailsAsync(TrainingActivity a)=>$"Actividad ID {a.Id}; título {Text(a.Title)}; proveedor {Text(a.Provider)}\nTipo {a.TrainingType?.Code} · {a.TrainingType?.Name}; ID tipo {a.TrainingTypeId}; modalidad {Text(a.Modality)}\nFechas de actividad {Day(a.StartDate)} a {Day(a.EndDate)}; horas {a.Hours}; créditos {Text(a.Credits)}\nInterna {(a.IsInternal?"Sí":"No")}; departamento interno {Text(a.InternalDepartment)}\nDescripción {Text(a.Description)}\nEstado actividad {Text(a.Status)}; motivo anulación {Text(a.AnnulReason)}\nAutor registrado: {await PersonAsync(a.CreatedByUserId)}; creación {Utc(a.CreatedAt)}; actualización {Utc(a.UpdatedAt)}";
        private async Task<string> EvaluationAsync(CompetencyEvaluation e)
        {
            var c=e.Competency;var template=e.Template;
            return $"Evaluación ID {e.Id}; competencia ID {e.CompetencyId}\nCatálogo actual: {c?.Code} · {c?.Name}; activo {c?.IsActive}; área {c?.Area}; subárea {c?.SubArea}; rol {c?.RoleScope}; periodicidad configurada {c?.DefaultReassessmentMonths} meses\nDescripción actual del catálogo: {Text(c?.Description)}\nEvaluación real {Day(e.EvaluationDate)}; validez hasta {Day(e.ValidUntil)}; próxima reevaluación {Day(e.NextDueDate)}\nResultado registrado {Text(e.Outcome)}; estado del registro {Text(e.Status)}; motivo anulación {Text(e.AnnulReason)}\n{(e.Status!="ACTIVO"?"HISTÓRICO: no presentar como evaluación activa.\n":"")}{(e.ValidUntil?.Date<DateTime.Today||e.NextDueDate?.Date<DateTime.Today?"ADVERTENCIA: fecha de validez/reevaluación vencida.\n":"")}Evaluador registrado: {await PersonAsync(e.EvaluatorStaffId)}\nMétodos utilizados: {(e.MethodsUsed.Count==0?"No constan":string.Join("; ",e.MethodsUsed.OrderBy(m=>m.Code).Select(m=>$"{m.Code} · {m.Name}; ID {m.Id}; activo {m.IsActive}")))}\nHallazgos: {Text(e.Findings)}\nAcciones correctivas: {Text(e.CorrectiveActions)}\nEvidencia: {await DocumentAsync(e.EvidenceDocId)}\nPlantilla referenciada ID {e.TemplateId}; datos actuales: {(template==null?"No consta":$"v{template.Version} · {template.Title}; activa {template.IsActive}; efecto {Utc(template.EffectiveFrom)}; obsolescencia {Utc(template.ObsoleteFrom)}; aprobador {await PersonAsync(template.ApprovedByUserId)}; rúbrica {template.RubricJson}")}\nAlta de evaluación {Utc(e.CreatedAt)}\nLa copia no firma ni renueva competencia y no sustituye una evaluación independiente ni la autorización por actividad.";
        }
        private async Task<string> AuthorizationAsync(StaffAuthorization a,StaffProfile person)
        {
            var c=a.Authorization;var warnings=new List<string>();
            if(a.Status!="VIGENTE")warnings.Add("HISTÓRICO/ESTADO NO VIGENTE: no habilita actividad por imprimirse.");
            if(a.ValidUntil?.Date<DateTime.Today)warnings.Add("ADVERTENCIA: fin de validez registrado ya transcurrido.");
            if(a.ValidFrom.Date>DateTime.Today)warnings.Add("ADVERTENCIA: inicio de validez futuro.");
            if(!a.ValidUntil.HasValue)warnings.Add("No consta fin de validez; no se infiere autorización indefinida.");
            if(!person.IsActive||person.User?.IsActive!=true)warnings.Add("ADVERTENCIA: ficha o cuenta no activa/vinculada; comprobar situación antes de actividad.");
            if(c?.IsActive!=true)warnings.Add("ADVERTENCIA: catálogo no activo/localizado; comprobar el alcance actual.");
            if(!a.GrantedByUserId.HasValue)warnings.Add("ADVERTENCIA: no consta identidad de otorgante.");
            return $"Autorización individual ID {a.Id}; catálogo ID {a.AuthorizationId}\nCatálogo actual {c?.Code} · {c?.Name}; activo {c?.IsActive}; rol configurado {c?.RoleScope}\nAlcance/descripción actual: {Text(c?.Description)}\nRequiere competencia {c?.RequiresCompetency}; vigencia configurada en catálogo {c?.ValidityMonths?.ToString()??"No consta"} meses\nCompetencias requeridas del catálogo actual: {(c?.RequiredCompetencies.Count>0?string.Join("; ",c.RequiredCompetencies.OrderBy(r=>r.Competency?.Code).Select(r=>$"{r.Competency?.Code} · {r.Competency?.Name}; ID {r.CompetencyId}")):"No constan en el catálogo")}\nEstado registrado {Text(a.Status)}; inicio {Day(a.ValidFrom)}; fin {Day(a.ValidUntil)}\n{string.Join("\n",warnings)}\nOtorgante registrado: {await PersonAsync(a.GrantedByUserId)}; fecha de concesión {Utc(a.GrantedAt)}\nMétodo/valoración registrada {Text(a.AssessmentMethod)}\nEvidencia: {await DocumentAsync(a.EvidenceDocId)}\nMotivo de revocación {Text(a.RevocationReason)}\nAlta {Utc(a.CreatedAt)}; última actualización {Utc(a.UpdatedAt)}\nNo se recalcula ni modifica el estado. Un código VIGENTE o una fecha en intervalo no bastan para certificar competencia, alcance clínico, independencia o habilitación actual; consultar matriz maestra y restricciones.";
        }
        private async Task<string> DocumentAsync(Guid? id)
        {
            if(!id.HasValue||id==Guid.Empty)return "No consta documento vinculado.";
            if(!documentMetadata)return $"ID {id}; metadatos no incluidos por permisos. No se ha consultado ni entregado el archivo.";
            if(documentCache.TryGetValue(id.Value,out var cached))return cached;
            var d=await db.Documents.IgnoreQueryFilters().AsNoTracking().Include(d=>d.Versions).SingleOrDefaultAsync(d=>d.Id==id);
            var value=d==null?$"ID {id}; referencia no localizada, investigar.":$"{d.DocCode} · {d.Title}; ID {d.Id}; estado actual {d.Status}; papelera {(d.IsDeleted?"Sí":"No")}\nReferencia por documento, NO por versión histórica fijada al registrar. Metadatos actuales al emitir: "+(d.Versions.Count(v=>v.IsCurrent)==0?"Sin versión actual.":string.Join("; ",d.Versions.Where(v=>v.IsCurrent).OrderBy(v=>v.Id).Select(v=>$"v{v.VersionLabel}; versión ID {v.Id}; SHA-256 declarado {v.Sha256}; aprobación {Utc(v.ApprovalDate)}; efecto {Utc(v.EffectiveFrom)}")))+". No se comprueban bytes ni firmas del anexo ni se fusiona su contenido con esta copia.";
            documentCache[id.Value]=value;return value;
        }
        private async Task<string> PersonAsync(Guid? id)
        {
            if(!id.HasValue||id==Guid.Empty)return "No consta identidad.";if(personCache.TryGetValue(id.Value,out var cached))return cached;
            var profile=await db.StaffProfiles.AsNoTracking().Include(s=>s.User).SingleOrDefaultAsync(s=>s.Id==id);
            var account=await db.Users.AsNoTracking().Where(u=>u.Id==id).Select(u=>new{u.FullName,u.IsActive}).SingleOrDefaultAsync();
            var name=profile!=null&&account!=null?"Identificador ambiguo entre perfil y cuenta; verificar.":profile!=null?$"perfil {profile.Id}; nombre actual {Name(profile)}; cuenta vinculada {profile.UserId}; ficha activa {profile.IsActive}":account!=null?$"cuenta {id}; nombre actual {account.FullName}; activa {account.IsActive}":$"ID {id}; identidad no localizada";
            personCache[id.Value]=name+" (consulta actual, no firma histórica reconstruida)";return personCache[id.Value];
        }
        private static string Identity(StaffProfile s)=>$"Nombre actual {Name(s)}; perfil ID {s.Id}; cuenta vinculada {s.UserId?.ToString()??"No consta"}\nPuesto {Text(s.PositionTitle)}; departamento {Text(s.Department)}; alta/contrato {Day(s.HiredAt)}\nFicha {(s.IsActive?"Activa":"De baja")}; cuenta {(s.User==null?"No vinculada/localizada":s.User.IsActive?"Activa":"Inactiva")}\nNo se infieren cargo, fecha de alta, competencias ni autorizaciones a partir del rol informático.";
        private static string Name(StaffProfile s)=>s.User==null?"Perfil sin cuenta vinculada":string.IsNullOrWhiteSpace(s.User.FullName)?"Cuenta sin nombre completo registrado":s.User.FullName;
        private static void Empty(List<ControlledRecordField> fields,string value){if(fields.Count==0)fields.Add(new("Registros",value));}
        private static string Text(string? s)=>string.IsNullOrWhiteSpace(s)?"No consta":s;
        private static string Day(DateTime? d)=>d==null||d==default(DateTime)?"No consta":d.Value.ToString("dd/MM/yyyy");
        private static string Utc(DateTime? d)=>d==null||d==default(DateTime)?"No consta":d.Value.ToString("dd/MM/yyyy HH:mm 'UTC'");
    }
}

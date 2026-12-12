using System.Globalization;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using QMSFlowDoc.Application.Services.Documents;
using QMSFlowDoc.Domain.Entities;
using QMSFlowDoc.Infrastructure.Persistence;
using QMSFlowDoc.Infrastructure.Services.Documents;

namespace QMSFlowDoc.Web.Services;

public enum EquipmentRecordKind { ACCEPTANCE, MAINTENANCE_PLAN, MAINTENANCE, CALIBRATION_PLAN, CALIBRATION, QC, REPAIR, INCIDENT, IMPACT, DECOMMISSION, STATUS_HISTORY, HISTORY, ALERT }
public sealed record EquipmentRecordOption(Guid Id,Guid EquipmentId,EquipmentRecordKind Kind,string Label);
public sealed record EquipmentPdfRequest(Guid? EquipmentId=null, string Search="", string Criticality="",
    string Category="", string Status="", string Aptitude="", bool OnlyAlerts=false,
    EquipmentRecordKind? RecordKind=null,Guid? RecordId=null);
public sealed record EquipmentPdfResult(byte[] Bytes,string FileName,string SnapshotHash,ControlledRecordReport Report);
public interface IEquipmentPdfRenderer { byte[] Render(ControlledRecordReport report); }
public sealed class EquipmentPdfRenderer:IEquipmentPdfRenderer
{
    public byte[] Render(ControlledRecordReport report)=>new ControlledRecordPdfService().Create(report);
}

/// <summary>Explicit allowlisted snapshots of equipment records, never lifecycle decisions or global audit exports.</summary>
public sealed class EquipmentPdfExportService(IDbContextFactory<QmsDbContext> contexts,
    ControlledRecordAccessService access,IEquipmentPdfRenderer renderer)
{
    public async Task<EquipmentPdfResult> ExportAsync(ClaimsPrincipal principal,EquipmentPdfRequest request)
    {
        Validate(request);
        var actor=await access.RequireAsync(principal,"Equipment",p=>p.CanPrint);
        var emission=Guid.NewGuid();var captured=DateTime.UtcNow;
        List<ControlledRecordSection> sections;string laboratory;
        await using(var db=await contexts.CreateDbContextAsync())
        {
            await using var tx=await db.Database.BeginTransactionAsync();await RequireAsync(db,actor.UserId);
            laboratory=await db.SystemSettings.AsNoTracking().Where(s=>s.Key=="Laboratory.OrganizationName").Select(s=>s.Value).FirstOrDefaultAsync()??"QMSFlowDoc";
            sections=request.RecordKind.HasValue?await IndividualAsync(db,request):request.EquipmentId.HasValue?await DossierAsync(db,request.EquipmentId.Value):await ListAsync(db,request);
            await tx.CommitAsync();
        }
        var snapshot=Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new{Schema=1,request,CapturedAt=captured.Ticks,sections})));
        var meta=new ControlledRecordField("Consulta y trazabilidad de emisión",$"Laboratorio configurado: {laboratory}\nConsulta {captured:dd/MM/yyyy HH:mm:ss} UTC; emisión {emission}\nEmisor {actor.Name}; cuenta {actor.UserId}\nHuella de la instantánea: {snapshot}\n{Limits}");
        sections[0]=sections[0] with{Fields=new[]{meta}.Concat(sections[0].Fields).ToList()};
        var code=request.RecordKind.HasValue?"QMS-EQ-REG-"+(int)request.RecordKind.Value:request.EquipmentId.HasValue?"QMS-EQ-EXPEDIENTE":"QMS-EQ-LISTADO";
        // Fixed short header: long institutional names remain complete in the wrapped metadata above.
        var report=new ControlledRecordReport("QMSFlowDoc · Equipamiento",code+" / "+emission.ToString("N")[..12],
            request.RecordKind.HasValue?"Registro individual: "+RecordLabel(request.RecordKind.Value):request.EquipmentId.HasValue?"Expediente completo de equipamiento":"Listado de equipamiento filtrado","Consulta, no habilitación","1.0",emission.ToString("N"),sections);
        var bytes=renderer.Render(report);
        await using(var db=await contexts.CreateDbContextAsync())
        {
            await using var tx=await db.Database.BeginTransactionAsync();var user=await RequireAsync(db,actor.UserId);
            DocumentControlSupport.Audit(db,actor.UserId,DocumentControlSupport.Name(user),"EXPORT_EQUIPMENT_PDF",request.RecordKind.HasValue?RecordEntity(request.RecordKind.Value):nameof(Equipment),request.RecordId??request.EquipmentId??Guid.Empty,
                $"Tipo {(request.RecordKind.HasValue?"REGISTRO "+request.RecordKind:request.EquipmentId.HasValue?"EXPEDIENTE":"LISTADO")}; equipo {request.EquipmentId}; emisión {emission}; filtros {JsonSerializer.Serialize(request)}; instantánea SHA-256 {snapshot}; PDF SHA-256 {Convert.ToHexString(SHA256.HashData(bytes))}");
            await db.SaveChangesAsync();await tx.CommitAsync();
        }
        return new(bytes,code+"_"+emission.ToString("N")+".pdf",snapshot,report);
    }
    private static async Task<QMSFlowDoc.Domain.Identity.ApplicationUser> RequireAsync(QmsDbContext db,Guid id)
    {
        var u=await DocumentControlSupport.PermissionAsync(db,id,"Equipment",p=>p.CanPrint);
        if(u.LockoutEnabled&&u.LockoutEnd>DateTimeOffset.UtcNow)throw new UnauthorizedAccessException("Cuenta bloqueada.");return u;
    }
    private static void Validate(EquipmentPdfRequest r)
    {
        if(r.RecordKind.HasValue!=r.RecordId.HasValue||r.RecordId==Guid.Empty||r.RecordKind.HasValue&&(!Enum.IsDefined(r.RecordKind.Value)||!r.EquipmentId.HasValue))
            throw new DocumentWorkflowException("Seleccione equipo, tipo y registro individual válidos.");
        if(r.Search==null||r.Criticality==null||r.Category==null||r.Status==null||r.Aptitude==null||r.Search.Length>500||
            r.Criticality!=""&&(!Enum.TryParse<EquipmentCriticidad>(r.Criticality,out var c)||!Enum.IsDefined(c))||
            r.Status!=""&&(!Enum.TryParse<EquipmentStatus>(r.Status,out var s)||!Enum.IsDefined(s))||
            r.Aptitude!=""&&(!Enum.TryParse<EquipmentAptitude>(r.Aptitude,out var a)||!Enum.IsDefined(a))||
            r.Category is not ("" or "Citómetro" or "Pipeta" or "Nevera" or "Centrífuga" or "Software" or "Auxiliar"))
            throw new DocumentWorkflowException("Filtros de equipamiento no válidos; búsqueda máxima de 500 caracteres.");
        if(r.EquipmentId.HasValue&&(r.EquipmentId==Guid.Empty||r.Search!=""||r.Criticality!=""||r.Category!=""||r.Status!=""||r.Aptitude!=""||r.OnlyAlerts))
            throw new DocumentWorkflowException("El expediente individual se selecciona por equipo, sin filtros de listado.");
    }
    public async Task<IReadOnlyList<EquipmentRecordOption>> ListRecordsAsync(ClaimsPrincipal principal,Guid equipmentId,EquipmentRecordKind kind)
    {
        if(equipmentId==Guid.Empty||!Enum.IsDefined(kind))throw new DocumentWorkflowException("Seleccione equipo y tipo de actuación válidos.");
        var actor=await access.RequireAsync(principal,"Equipment",p=>p.CanPrint);
        List<EquipmentRecordOption> result;
        await using(var db=await contexts.CreateDbContextAsync())
        {
            await using var tx=await db.Database.BeginTransactionAsync();await RequireAsync(db,actor.UserId);
            if(!await db.Equipments.IgnoreQueryFilters().AsNoTracking().AnyAsync(e=>e.Id==equipmentId))throw new DocumentWorkflowException("No existe el equipo seleccionado.");
            var rows=await LoadRecordsAsync(db,equipmentId,kind,null);
            result=rows.OrderByDescending(RecordDate).ThenBy(row=>(Guid)row.GetType().GetProperty("Id")!.GetValue(row)!)
                .Select(row=>new EquipmentRecordOption((Guid)row.GetType().GetProperty("Id")!.GetValue(row)!,equipmentId,kind,OptionLabel(row))).ToList();
            await tx.CommitAsync();
        }
        await using(var db=await contexts.CreateDbContextAsync())await RequireAsync(db,actor.UserId);
        return result;
    }
    public static string RecordLabel(EquipmentRecordKind kind)=>kind switch
    {
        EquipmentRecordKind.ACCEPTANCE=>"Recepción, instalación y aceptación",
        EquipmentRecordKind.MAINTENANCE_PLAN=>"Plan de mantenimiento",EquipmentRecordKind.MAINTENANCE=>"Mantenimiento",
        EquipmentRecordKind.CALIBRATION_PLAN=>"Plan de calibración",EquipmentRecordKind.CALIBRATION=>"Calibración o verificación",
        EquipmentRecordKind.QC=>"Control funcional (incluidos anulados)",EquipmentRecordKind.REPAIR=>"Reparación",
        EquipmentRecordKind.INCIDENT=>"Incidencia",EquipmentRecordKind.IMPACT=>"Evaluación de impacto",
        EquipmentRecordKind.DECOMMISSION=>"Retirada, cuarentena o baja",EquipmentRecordKind.STATUS_HISTORY=>"Cambio de estado",
        EquipmentRecordKind.HISTORY=>"Actuación de historia operativa",EquipmentRecordKind.ALERT=>"Alerta almacenada",
        _=>throw new DocumentWorkflowException("Tipo de actuación no válido.")
    };
    private static string OptionLabel(object row)
    {
        var type=row.GetType();
        var date=RecordDate(row);
        var text=new[]{"PlanName","ControlledMagnitude","Magnitude","IncidentType","ActionType","Type","Description","Message"}
            .Select(p=>type.GetProperty(p)?.GetValue(row)?.ToString()).FirstOrDefault(s=>!string.IsNullOrWhiteSpace(s))??"Registro";
        var elements=new StringInfo(text);
        if(elements.LengthInTextElements>120)text=elements.SubstringByTextElements(0,120)+"…";
        var flags=type.GetProperty("IsDeleted")?.GetValue(row) is true?" · ANULADO":type.GetProperty("IsActive")?.GetValue(row) is false?" · INACTIVO":"";
        return $"{(date==default?"Fecha no consta":date.ToString("dd/MM/yyyy HH:mm"))} · {text}{flags} · ID {type.GetProperty("Id")!.GetValue(row)}";
    }
    private static DateTime RecordDate(object row)=>new[]{"PerformedAt","DetectionDate","IncidentDate","Date","AcceptanceDate","ReceptionDate","CreatedAt","NextDueDate","NextCalibrationDate","StartDate","LastCalibrationDate"}
        .Select(p=>row.GetType().GetProperty(p)?.GetValue(row)).OfType<DateTime>().FirstOrDefault(d=>d!=default);
    private static async Task<List<ControlledRecordSection>> IndividualAsync(QmsDbContext db,EquipmentPdfRequest request)
    {
        var eq=await db.Equipments.IgnoreQueryFilters().AsNoTracking().SingleOrDefaultAsync(e=>e.Id==request.EquipmentId)??throw new DocumentWorkflowException("No existe el equipo seleccionado.");
        var rows=await LoadRecordsAsync(db,eq.Id,request.RecordKind!.Value,request.RecordId);
        if(rows.Count!=1)throw new DocumentWorkflowException("El registro no existe o no pertenece al equipo y tipo seleccionados; vuelva a consultar el selector.");
        return new(){new("QMS-EQ-REGISTRO",RecordLabel(request.RecordKind.Value),new[]
        {
            new ControlledRecordField("Equipo de origen: identificación actual",Data(eq,"Id=Equipo ID|InternalId=Código interno|Name=Nombre actual|Manufacturer=Fabricante actual|Model=Modelo actual|SerialNumber=Serie actual|IsDeleted=Equipo en papelera")),
            new ControlledRecordField("Alcance de esta copia",$"Un único registro de tipo {request.RecordKind.Value}, ID {request.RecordId}, vinculado al equipo {eq.Id}. No incorpora otras actuaciones, planes relacionados, estado del expediente completo ni auditoría global. Un registro anulado o plan inactivo no se rehabilita al exportarlo. Las referencias conservan su ID/texto, no incorporan el contenido ni acreditan su correspondencia histórica."),
            new ControlledRecordField("Registro de origen · "+request.RecordId,Data(rows[0],RecordMap(request.RecordKind.Value)),true)
        })};
    }
    private static string RecordMap(EquipmentRecordKind kind)=>kind switch
    {
        EquipmentRecordKind.ACCEPTANCE=>Acceptance,EquipmentRecordKind.MAINTENANCE_PLAN=>MaintenancePlanMap,EquipmentRecordKind.MAINTENANCE=>Maintenance,
        EquipmentRecordKind.CALIBRATION_PLAN=>CalibrationPlan,EquipmentRecordKind.CALIBRATION=>Calibration,EquipmentRecordKind.QC=>QC,
        EquipmentRecordKind.REPAIR=>Repair,EquipmentRecordKind.INCIDENT=>Incident,EquipmentRecordKind.IMPACT=>Impact,EquipmentRecordKind.DECOMMISSION=>Decommission,
        EquipmentRecordKind.STATUS_HISTORY=>StatusHistory,EquipmentRecordKind.HISTORY=>History,EquipmentRecordKind.ALERT=>Alert,
        _=>throw new DocumentWorkflowException("Tipo de actuación no válido.")
    };
    private static string RecordEntity(EquipmentRecordKind kind)=>kind switch
    {
        EquipmentRecordKind.ACCEPTANCE=>nameof(EquipmentAcceptance),EquipmentRecordKind.MAINTENANCE_PLAN=>nameof(MaintenancePlan),EquipmentRecordKind.MAINTENANCE=>nameof(MaintenanceEvent),
        EquipmentRecordKind.CALIBRATION_PLAN=>nameof(EquipmentCalibrationPlan),EquipmentRecordKind.CALIBRATION=>nameof(EquipmentCalibrationRecord),EquipmentRecordKind.QC=>nameof(EquipmentFunctionalQC),
        EquipmentRecordKind.REPAIR=>nameof(EquipmentRepairRecord),EquipmentRecordKind.INCIDENT=>nameof(EquipmentIncident),EquipmentRecordKind.IMPACT=>nameof(EquipmentImpactAssessment),EquipmentRecordKind.DECOMMISSION=>nameof(EquipmentDecommission),
        EquipmentRecordKind.STATUS_HISTORY=>nameof(EquipmentStatusHistory),EquipmentRecordKind.HISTORY=>nameof(EquipmentHistory),EquipmentRecordKind.ALERT=>nameof(EquipmentAlert),
        _=>throw new DocumentWorkflowException("Tipo de actuación no válido.")
    };
    private static Task<List<object>> LoadRecordsAsync(QmsDbContext db,Guid equipmentId,EquipmentRecordKind kind,Guid? recordId)=>kind switch
    {
        EquipmentRecordKind.ACCEPTANCE=>LoadAsync<EquipmentAcceptance>(db,equipmentId,recordId),EquipmentRecordKind.MAINTENANCE_PLAN=>LoadAsync<MaintenancePlan>(db,equipmentId,recordId),EquipmentRecordKind.MAINTENANCE=>LoadAsync<MaintenanceEvent>(db,equipmentId,recordId),
        EquipmentRecordKind.CALIBRATION_PLAN=>LoadAsync<EquipmentCalibrationPlan>(db,equipmentId,recordId),EquipmentRecordKind.CALIBRATION=>LoadAsync<EquipmentCalibrationRecord>(db,equipmentId,recordId),EquipmentRecordKind.QC=>LoadAsync<EquipmentFunctionalQC>(db,equipmentId,recordId),
        EquipmentRecordKind.REPAIR=>LoadAsync<EquipmentRepairRecord>(db,equipmentId,recordId),EquipmentRecordKind.INCIDENT=>LoadAsync<EquipmentIncident>(db,equipmentId,recordId),EquipmentRecordKind.IMPACT=>LoadAsync<EquipmentImpactAssessment>(db,equipmentId,recordId),EquipmentRecordKind.DECOMMISSION=>LoadAsync<EquipmentDecommission>(db,equipmentId,recordId),
        EquipmentRecordKind.STATUS_HISTORY=>LoadAsync<EquipmentStatusHistory>(db,equipmentId,recordId),EquipmentRecordKind.HISTORY=>LoadAsync<EquipmentHistory>(db,equipmentId,recordId),EquipmentRecordKind.ALERT=>LoadAsync<EquipmentAlert>(db,equipmentId,recordId),
        _=>throw new DocumentWorkflowException("Tipo de actuación no válido.")
    };
    private static async Task<List<object>> LoadAsync<T>(QmsDbContext db,Guid equipmentId,Guid? recordId) where T:class
    {
        var query=db.Set<T>().IgnoreQueryFilters().AsNoTracking().Where(r=>EF.Property<Guid>(r,"EquipmentId")==equipmentId);
        if(recordId.HasValue)query=query.Where(r=>EF.Property<Guid>(r,"Id")==recordId.Value);
        return (await query.OrderBy(r=>EF.Property<Guid>(r,"Id")).ToListAsync()).Cast<object>().ToList();
    }
    public const string Limits="Copia de consulta; no acepta, verifica, calibra, libera ni habilita el equipo, ni modifica aptitud, fechas o estados. Datos/indicadores booleanos son valores almacenados, no confirmaciones nuevas; pueden proceder de valores por defecto. Fechas de origen sin conversión ni zona inferida; emisión en UTC. Identidades y nombres registrados no equivalen a firma digital. Referencias documentales/rutas son texto: no se abren, verifican ni fusionan anexos; no fijan por sí mismas una versión histórica. No se exportan claves/licencias de software ni auditoría global. Valide modelos y custodia en el centro.";

    private static async Task<List<ControlledRecordSection>> ListAsync(QmsDbContext db,EquipmentPdfRequest q)
    {
        var rows=await db.Equipments.AsNoTracking().OrderBy(e=>e.InternalId??e.Name).ThenBy(e=>e.Id).ToListAsync();
        var alerts=await db.EquipmentAlerts.AsNoTracking().Where(a=>a.IsActive).ToListAsync();
        rows=rows.Where(e=>(string.IsNullOrWhiteSpace(q.Search)||new[]{e.Name,e.InternalId,e.SerialNumber}.Any(v=>v?.Contains(q.Search,StringComparison.OrdinalIgnoreCase)==true))&&
            (q.Criticality==""||e.Criticidad==Enum.Parse<EquipmentCriticidad>(q.Criticality))&&
            (q.Status==""||e.Status==Enum.Parse<EquipmentStatus>(q.Status))&&
            (q.Aptitude==""||e.Aptitude==Enum.Parse<EquipmentAptitude>(q.Aptitude))&&Category(e,q.Category)&&
            (!q.OnlyAlerts||alerts.Any(a=>a.EquipmentId==e.Id))).ToList();
        var fields=new List<ControlledRecordField>{new("Selección y alcance",$"Equipos fuera de papelera: {rows.Count}; búsqueda {Value(q.Search)}; criticidad {Value(q.Criticality)}; categoría {Value(q.Category)}; estado {Value(q.Status)}; aptitud {Value(q.Aptitude)}; solo con alertas activas {Value(q.OnlyAlerts)}.\nOrden propio por código/nombre e ID. Alertas almacenadas, sin recalcular ni certificar cobertura/vigencia; no es inventario físico ni lista de equipos autorizados para toda actividad.")};
        foreach(var e in rows)fields.Add(new("Equipo · "+(e.InternalId??e.Name),Data(e,"Id=Equipo ID|InternalId=Código interno|Name=Nombre|Manufacturer=Fabricante|Model=Modelo|SerialNumber=Número de serie|Location=Ubicación|AreaLaboratorio=Área|Status=Estado registrado|Criticidad=Criticidad|Aptitude=Aptitud registrada|Restrictions=Restricciones|NextCalibration=Próxima calibración registrada")+$"\nAlertas activas almacenadas: {alerts.Count(a=>a.EquipmentId==e.Id)}",true));
        if(rows.Count==0)fields.Add(new("Resultado","No hay equipos que cumplan estos filtros."));
        return new(){new("QMS-EQ-LISTADO","Equipos seleccionados",fields)};
    }
    private static bool Category(Equipment e,string c)=>c switch
    {
        "Citómetro"=>!string.IsNullOrEmpty(e.CytoType)||Has(e.Name,"Citómetro")||Has(e.Restrictions,"Citómetro"),
        "Pipeta"=>!string.IsNullOrEmpty(e.PipetteType)||Has(e.Name,"Pipeta")||Has(e.Name,"Micropipeta"),
        "Nevera"=>e.ColdTempMin.HasValue||Has(e.Name,"Nevera")||Has(e.Name,"Congelador"),
        "Centrífuga"=>!string.IsNullOrEmpty(e.CentrifugeType)||Has(e.Name,"Centrífuga"),
        "Software"=>!string.IsNullOrEmpty(e.SoftName)||Has(e.Name,"Software")||Has(e.Name,"Infinicyt")||Has(e.Name,"Kaluza"),
        "Auxiliar"=>e.Criticidad==EquipmentCriticidad.AUXILIARY,_=>true
    };
    private static bool Has(string? s,string value)=>s?.Contains(value,StringComparison.OrdinalIgnoreCase)==true;

    private static async Task<List<ControlledRecordSection>> DossierAsync(QmsDbContext db,Guid id)
    {
        var e=await db.Equipments.IgnoreQueryFilters().AsNoTracking().SingleOrDefaultAsync(e=>e.Id==id)??throw new DocumentWorkflowException("No existe el equipo seleccionado.");
        var result=new List<ControlledRecordSection>{new("QMS-EQ-FICHA","Identificación, situación y definición actuales",new[]{new ControlledRecordField("Equipo de origen",Data(e,Core)),new ControlledRecordField("Ciclo de vida y contexto",Data(e,Lifecycle)),new ControlledRecordField("Metrología y posibles impactos",Data(e,Metrology))})};
        var specs=new List<ControlledRecordField>();
        foreach(var (title,map) in Specifications)
            if(AnyData(e,map))specs.Add(new(title,Data(e,map),true));
        specs.Add(new("Licencias y alcance técnico","El contenido de SoftLicense se omite deliberadamente porque puede contener claves de licencia. No se accede al ordenador, archivos FCS, aplicaciones ni rutas indicadas; las especificaciones son las declaradas, no una comprobación física/funcional."));
        result.Add(new("QMS-EQ-ESPEC","Especificaciones declaradas",specs));
        Add(result,"ACEPTACION","Recepción, instalación y aceptación registradas",await db.EquipmentAcceptances.IgnoreQueryFilters().AsNoTracking().Where(x=>x.EquipmentId==id).OrderBy(x=>x.Id).ToListAsync(),Acceptance);
        Add(result,"PLAN-MANT","Planes de mantenimiento, incluidos inactivos",await db.MaintenancePlans.AsNoTracking().Where(x=>x.EquipmentId==id).OrderBy(x=>x.PlanName).ThenBy(x=>x.Id).ToListAsync(),MaintenancePlanMap);
        Add(result,"MANT","Todos los mantenimientos registrados",await db.MaintenanceEvents.AsNoTracking().Where(x=>x.EquipmentId==id).OrderBy(x=>x.PerformedAt).ThenBy(x=>x.Id).ToListAsync(),Maintenance);
        Add(result,"PLAN-CAL","Planes metrológicos, incluidos inactivos",await db.EquipmentCalibrationPlans.IgnoreQueryFilters().AsNoTracking().Where(x=>x.EquipmentId==id).OrderBy(x=>x.ControlledMagnitude).ThenBy(x=>x.Id).ToListAsync(),CalibrationPlan);
        Add(result,"CAL","Todas las calibraciones y verificaciones registradas",await db.EquipmentCalibrationRecords.IgnoreQueryFilters().AsNoTracking().Where(x=>x.EquipmentId==id).OrderBy(x=>x.PerformedAt).ThenBy(x=>x.Id).ToListAsync(),Calibration);
        Add(result,"QC","Controles funcionales, incluidos anulados",await db.EquipmentFunctionalQC.IgnoreQueryFilters().AsNoTracking().Where(x=>x.EquipmentId==id).OrderBy(x=>x.PerformedAt).ThenBy(x=>x.Id).ToListAsync(),QC);
        Add(result,"REPARACION","Reparaciones registradas",await db.EquipmentRepairRecords.IgnoreQueryFilters().AsNoTracking().Where(x=>x.EquipmentId==id).OrderBy(x=>x.DetectionDate).ThenBy(x=>x.Id).ToListAsync(),Repair);
        Add(result,"INCIDENCIA","Incidencias, abiertas y cerradas",await db.EquipmentIncidents.IgnoreQueryFilters().AsNoTracking().Where(x=>x.EquipmentId==id).OrderBy(x=>x.IncidentDate).ThenBy(x=>x.Id).ToListAsync(),Incident);
        Add(result,"IMPACTO","Valoraciones de impacto registradas",await db.EquipmentImpactAssessments.IgnoreQueryFilters().AsNoTracking().Where(x=>x.EquipmentId==id).OrderBy(x=>x.Id).ToListAsync(),Impact);
        Add(result,"RETIRADA","Retiradas, cuarentenas y bajas registradas",await db.EquipmentDecommissions.IgnoreQueryFilters().AsNoTracking().Where(x=>x.EquipmentId==id).OrderBy(x=>x.Date).ThenBy(x=>x.Id).ToListAsync(),Decommission);
        Add(result,"ESTADOS","Historia de estados registrados",await db.EquipmentStatusHistories.IgnoreQueryFilters().AsNoTracking().Where(x=>x.EquipmentId==id).OrderBy(x=>x.Date).ThenBy(x=>x.Id).ToListAsync(),StatusHistory);
        Add(result,"HISTORIA","Historia operativa, no auditoría global ni nueva firma",await db.EquipmentHistory.AsNoTracking().Where(x=>x.EquipmentId==id).OrderBy(x=>x.Date).ThenBy(x=>x.Id).ToListAsync(),History);
        Add(result,"ALERTAS","Alertas almacenadas, activas e inactivas",await db.EquipmentAlerts.IgnoreQueryFilters().AsNoTracking().Where(x=>x.EquipmentId==id).OrderBy(x=>x.CreatedAt).ThenBy(x=>x.Id).ToListAsync(),Alert);
        return result;
    }
    private static void Add<T>(List<ControlledRecordSection> sections,string code,string title,List<T> rows,string map) where T:class
    {
        if(rows.Count==0)
        {
            var existing=sections[0].Fields.FirstOrDefault(f=>f.Label=="Secciones sin registros almacenados");
            var summary=new ControlledRecordField("Secciones sin registros almacenados",(existing==null?"":existing.Value+"\n")+title+": 0. No se infiere realización, aprobación ni aplicabilidad.");
            sections[0]=sections[0] with{Fields=sections[0].Fields.Where(f=>f!=existing).Append(summary).ToList()};
            return;
        }
        var fields=new List<ControlledRecordField>{new("Alcance de la sección",$"Registros: {rows.Count}. Datos tal como constan; no se rehabilitan históricos, no se recalculan alertas ni se validan vínculos, certificados o firmas. Un enlace a plan/NC/documento identifica la referencia, no incorpora su versión ni contenido. Ningún campo booleano o estado sustituye evidencia de realización/autorización.")};
        foreach(var row in rows)fields.Add(new("Registro · "+Value(row.GetType().GetProperty("Id")!.GetValue(row)),Data(row,map),true));
        if(rows.Count==0)fields.Add(new("Resultado","No hay registros almacenados de este tipo."));
        sections.Add(new("QMS-EQ-"+code,title,fields));
    }
    // Explicit maps avoid accidentally exporting future columns, navigation properties, secrets or row-version internals.
    private static IEnumerable<(string Property,string Label)> Fields(string map)=>map.Split('|').Select(p=>{var x=p.Split('=',2);return(x[0],x[1]);});
    private static string Data(object row,string map)=>string.Join("\n",Fields(map).Select(f=>f.Label+": "+Value(row.GetType().GetProperty(f.Property)!.GetValue(row))));
    private static bool AnyData(object row,string map)=>Fields(map).Any(f=>row.GetType().GetProperty(f.Property)!.GetValue(row) is {} v&&(v is bool b?b:v is string s?!string.IsNullOrWhiteSpace(s):true));
    private static string Value(object? v)=>v switch
    {
        null=>"No consta",string s=>string.IsNullOrWhiteSpace(s)?"No consta":s,bool b=>b?"Sí":"No",
        Guid g=>g==Guid.Empty?"No consta":g.ToString(),DateTime d=>d==default?"No consta":d.ToString("dd/MM/yyyy HH:mm:ss",CultureInfo.GetCultureInfo("es-ES")),
        decimal n=>n.ToString("0.############################",CultureInfo.GetCultureInfo("es-ES")),_=>Convert.ToString(v,CultureInfo.GetCultureInfo("es-ES"))??"No consta"
    };
    private const string Core="Id=Equipo ID|InternalId=Código interno|AssetTag=Etiqueta de activo|Name=Nombre|Manufacturer=Fabricante|Model=Modelo|SerialNumber=Serie|SoftwareVersion=Versión de software|FirmwareVersion=Firmware|Location=Ubicación|Status=Estado registrado|Criticidad=Criticidad|Aptitude=Aptitud registrada|Restrictions=Restricciones|HospitalInventoryNumber=Inventario hospitalario|AreaLaboratorio=Área|Description=Descripción|IntendedUse=Uso previsto|IsDeleted=En papelera";
    private const string Lifecycle="PurchaseDate=Compra|InstalledAt=Instalación|ReceptionDate=Recepción|ReceptionCondition=Condición recibida|AcceptanceDate=Aceptación|ServiceEntryDate=Entrada en servicio|DecommissionDate=Baja|WarrantyUntil=Garantía hasta|HasMaintenanceContract=Contrato de mantenimiento registrado|TechnicalServiceInfo=Servicio técnico declarado|Notes=Notas";
    private const string Metrology="VerificationDate=Verificación registrada|IsVerified=Indicador de verificación almacenado|CalibrationFrequencyMonths=Frecuencia de calibración (meses)|LastCalibration=Última calibración registrada|NextCalibration=Próxima calibración registrada|ManualPath=Referencia/ruta de manual (no se abre)|ImpactResult=Impacto en resultados|ImpactPreservation=Impacto en conservación|ImpactTraceability=Impacto en trazabilidad|ImpactBiosecurity=Impacto en bioseguridad|ImpactContinuity=Impacto en continuidad|ImpactPreparation=Impacto en preparación|ImpactAnalysis=Impacto en análisis";
    private static readonly (string,string)[] Specifications=
    {
        ("Citometría declarada","CytoType=Tipo|CytoLasersCount=Número de láseres|CytoWavelengths=Longitudes de onda declaradas|CytoDetectorsCount=Detectores|CytoOpticalConfig=Configuración óptica|CytoFilters=Filtros|CytoParameters=Parámetros|CytoAcquisitionSoftware=Software de adquisición|CytoAcquisitionSoftwareVersion=Versión|CytoAssociatedComputer=Ordenador asociado|CytoOS=Sistema operativo|CytoAcquisitionConfig=Configuración de adquisición|CytoQcConfig=Configuración de QC|CytoFcsExport=Exportación FCS declarada|CytoFcsExportPath=Ruta FCS declarada (no se abre)|CytoNotes=Notas de citometría"),
        ("Pipetas declaradas","PipetteType=Tipo|PipetteNominalVolume=Volumen nominal declarado|PipetteVolumeRange=Intervalo de volumen declarado|PipetteResolution=Resolución declarada|PipetteCriticalUse=Uso crítico declarado|PipetteIntendedUse=Uso previsto|PipetteEmpLimit=EMP declarado (unidad según origen)"),
        ("Conservación declarada","ColdTempMin=Temperatura mínima declarada (°C)|ColdTempMax=Temperatura máxima declarada (°C)|ColdTempRecordType=Tipo de registro|ColdSensorAssociated=Sonda asociada|ColdHasAlarm=Alarma declarada|ColdHasBackup=Respaldo declarado"),
        ("Centrifugación declarada","CentrifugeType=Tipo|CentrifugeRotor=Rotor|CentrifugeRpmRange=Intervalo RPM declarado|CentrifugeRcfRange=Intervalo RCF declarado|CentrifugeHasTimer=Temporizador declarado|CentrifugeSpecificMaintenance=Mantenimiento específico"),
        ("Software declarado","SoftName=Nombre|SoftManufacturer=Fabricante|SoftVersion=Versión|SoftComputerInstalled=Ordenador de instalación|SoftFunction=Función|SoftInstallationDate=Instalación|SoftValidationState=Estado de validación declarado")
    };
    private const string Acceptance="Id=Registro ID|EquipmentId=Equipo ID|ReceptionDate=Recepción|ReceptionCondition=Condición|PackagingCorrect=Embalaje correcto (valor almacenado)|VisualDamage=Daño visual (valor almacenado)|AccessoriesReceived=Accesorios recibidos (valor almacenado)|ReceptionNotes=Notas de recepción|ReceptionEvidencePath=Referencia de recepción|InstallationDate=Instalación|InstalledBy=Instalador registrado|AmbientConditionsCorrect=Ambiente correcto (valor almacenado)|ConnectionsCorrect=Conexiones correctas (valor almacenado)|InitialPowerOnCorrect=Encendido correcto (valor almacenado)|SoftwareCommunicationCorrect=Comunicación correcta (valor almacenado)|InstallationNotes=Notas de instalación|InstallationEvidencePath=Referencia de instalación|AcceptanceDate=Aceptación|CriteriaDefined=Criterios definidos (valor almacenado)|CriteriaMet=Cumplimiento registrado|AcceptanceOutcome=Resultado registrado|AcceptanceRestrictions=Restricciones|ServiceEntryDate=Entrada en servicio|AcceptanceEvidencePath=Referencia de aceptación|AcceptanceNotes=Notas de aceptación";
    private const string MaintenancePlanMap="Id=Registro ID|EquipmentId=Equipo ID|PlanName=Plan|FrequencyDays=Frecuencia (días)|ChecklistJson=Checklist almacenado (JSON no interpretado)|IsActive=Activo registrado|StartDate=Inicio|NextDueDate=Próximo vencimiento|ToleranceDays=Tolerancia (días)|Responsible=Responsable declarado|RequiresStop=Requiere parada|RequiresVerification=Requiere verificación posterior";
    private const string Maintenance="Id=Registro ID|EquipmentId=Equipo ID|PlanId=Plan referenciado ID|PlanName=Nombre registrado del plan|ScheduledDate=Fecha prevista|PerformedAt=Realización|PerformedByUserId=Autor registrado ID|PerformedByUserName=Nombre registrado|EventType=Tipo|IsInternal=Interno|ActivitiesPerformed=Actividades realizadas registradas|Outcome=Resultado registrado|HasDeviation=Desviación registrada|DeviationReason=Motivo de desviación|RequiresAdditionalAction=Requiere acción adicional|RequiresVerification=Requiere verificación|VerificationPerformed=Verificación registrada|EndStatus=Estado final registrado|Notes=Notas|EvidenceDocId=Documento referenciado ID (no versión fijada)|CertificatePath=Referencia de certificado|Cost=Coste (moneda no almacenada)|IsEfficiencyCheck=Comprobación de eficacia registrada|HasIssues=Incidencias declaradas|NextMaintenanceMonth=Mes próximo registrado|NextMaintenanceYear=Año próximo registrado";
    private const string CalibrationPlan="Id=Registro ID|EquipmentId=Equipo ID|ControlledMagnitude=Magnitud|FrequencyMonths=Frecuencia (meses)|LastCalibrationDate=Última calibración|NextCalibrationDate=Próxima calibración|Tolerance=Tolerancia declarada|ProviderOrMethod=Proveedor o método declarado|RequiresCertificate=Requiere certificado|IsActive=Activo registrado|Notes=Notas";
    private const string Calibration="Id=Registro ID|EquipmentId=Equipo ID|PlanId=Plan referenciado ID|PerformedAt=Realización|PerformedByUserId=Autor registrado ID|PerformedByUserName=Nombre registrado|Type=Tipo|Magnitude=Magnitud|Outcome=Resultado registrado|ObservedError=Error observado declarado|MaxPermissibleError=EMP declarado|Uncertainty=Incertidumbre declarada|CertificatePath=Referencia de certificado|NextDueDate=Próximo vencimiento|Restrictions=Restricciones|ImpactAssessmentRequired=Requiere evaluación de impacto|Notes=Notas|VolumeNominal=Volumen nominal declarado|VolumeTested=Volumen ensayado declarado|SystematicError=Error sistemático declarado|RandomError=Error aleatorio declarado|AcceptableLimit=Límite declarado|PointsResultsJson=Resultados por punto (JSON no interpretado)";
    private const string QC="Id=Registro ID|EquipmentId=Equipo ID|PerformedAt=Realización|PerformedByUserId=Autor registrado ID|PerformedByUserName=Nombre registrado|Type=Tipo|LotNumber=Lote de material/control|ParametersEvaluated=Parámetros evaluados|AcceptanceCriteria=Criterios declarados|ObtainedValues=Valores obtenidos declarados|Outcome=Resultado registrado|IsPass=Indicador pass almacenado|EvidencePath=Referencia de evidencia|Notes=Notas|ActionTaken=Acción registrada|EquipmentEndStatus=Estado final registrado|IsDeleted=Registro anulado (histórico)|DeletedAt=Fecha de anulación|DeletedByUserId=Autor de anulación ID|VoidReason=Motivo de anulación";
    private const string Repair="Id=Registro ID|EquipmentId=Equipo ID|DetectionDate=Detección|ProblemDescription=Problema|DetectedDuring=Contexto de detección|Severity=Gravedad|EquipmentRemovedFromService=Retirada registrada|RemovedFromServiceDate=Fecha de retirada|TechnicalServiceNotified=Aviso al servicio registrado|NotificationDate=Fecha de aviso|InterventionDate=Intervención|InterventionDescription=Descripción de intervención|PartsReplaced=Piezas sustituidas|ConfigurationModified=Configuración modificada|SoftwareUpdated=Software actualizado|Outcome=Resultado registrado|VerificationRequired=Verificación requerida|VerificationPerformed=Verificación registrada|ReactivationDate=Reactivación registrada|EndStatus=Estado final registrado|EvidencePath=Referencia de evidencia|Notes=Notas|PerformedBy=Ejecutor registrado";
    private const string Incident="Id=Registro ID|EquipmentId=Equipo ID|IncidentDate=Fecha|IncidentType=Tipo|Description=Descripción|Severity=Gravedad|ImmediateStatus=Estado inmediato registrado|ImmediateAction=Acción inmediata|RequiresRemoval=Requiere retirada|RequiresRepair=Requiere reparación|RequiresImpactAssessment=Requiere valoración de impacto|RequiresNotification=Requiere notificación|EvidencePath=Referencia de evidencia|IncidentStatus=Estado de incidencia|ClosedAt=Cierre registrado|Conclusion=Conclusión";
    private const string Impact="Id=Registro ID|EquipmentId=Equipo ID|IncidentId=Incidencia referenciada ID|RepairId=Reparación referenciada ID|LastConformingVerificationDate=Última verificación conforme declarada|ProbableStartDateOfProblem=Inicio probable declarado|PotentiallyAffectedPeriod=Periodo potencialmente afectado|ImpactType=Tipo de impacto|RequiresExternalReview=Requiere revisión externa|ExternalNCId=NC referenciada ID (no se consulta)|Decision=Decisión registrada|Justification=Justificación|EndStatus=Estado final registrado|EvidencePath=Referencia de evidencia|ClosedAt=Cierre registrado";
    private const string Decommission="Id=Registro ID|EquipmentId=Equipo ID|Type=Tipo|Reason=Motivo|Date=Fecha|PreviousStatus=Estado previo registrado|NewStatus=Estado nuevo registrado|RequiresDecontamination=Requiere descontaminación|DecontaminationPerformed=Descontaminación registrada|DecontaminationEvidencePath=Referencia de descontaminación|Destination=Destino declarado|Notes=Notas|ValidatedByUserId=Validador registrado ID|ValidatedByUserName=Nombre registrado";
    private const string StatusHistory="Id=Registro ID|EquipmentId=Equipo ID|Date=Fecha|OldStatus=Estado anterior registrado|NewStatus=Estado nuevo registrado|Reason=Motivo|UserId=Autor registrado ID|UserName=Nombre registrado|EvidencePath=Referencia de evidencia|Notes=Notas";
    private const string History="Id=Registro ID|EquipmentId=Equipo ID|Date=Fecha|UserId=Autor registrado ID|UserName=Nombre registrado|ActionType=Acción|Description=Descripción|OldValue=Valor previo registrado|NewValue=Valor nuevo registrado|Notes=Notas|EvidencePath=Referencia de evidencia";
    private const string Alert="Id=Registro ID|EquipmentId=Equipo ID|EquipmentName=Nombre registrado|Type=Tipo|Message=Mensaje almacenado|Severity=Gravedad|CreatedAt=Creación registrada|IsActive=Activa almacenada";
}

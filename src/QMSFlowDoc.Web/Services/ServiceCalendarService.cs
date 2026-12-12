using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using QMSFlowDoc.Application.Services.Documents;
using QMSFlowDoc.DocumentStorage;
using QMSFlowDoc.Domain.Entities;
using QMSFlowDoc.Domain.Identity;
using QMSFlowDoc.Infrastructure.Auditing;
using QMSFlowDoc.Infrastructure.Persistence;
using QMSFlowDoc.Infrastructure.Services.Documents;

namespace QMSFlowDoc.Web.Services;

public sealed record ServiceCalendarCard(Guid Id,string Code,Guid Token,ServiceCalendarForm Calendar,bool Retired,bool SourceCurrent,ServiceCalendarProjection? Projection,IReadOnlyList<string> Notices,IReadOnlyList<ServiceCalendarEntry> History);
public sealed record ServiceCalendarView(DateTime CaptureUtc,DateTime LocalDay,DateTime From,DateTime To,string Laboratory,IReadOnlyList<ServiceCalendarCard> Services,IReadOnlyList<CoverageChoice> Documents,bool CanRecord,bool CanRetire,bool CanPrint,string EvidenceFingerprint);
public sealed record ServiceCalendarPdf(byte[] Bytes,string FileName,ControlledRecordReport Report);

/// <summary>Declared planned service time only; never infers clinical availability from equipment status.</summary>
public sealed class ServiceCalendarService(IDbContextFactory<QmsDbContext> contexts,UserManager<ApplicationUser> users,IDocumentStorageService storage,TimeProvider clock,IAuditIntegrityKeyProvider keys,IQualityPdfRenderer renderer)
{
    public const string Version="1.0-calendario-prestaciones";
    public const string Scope="Catálogo LOCAL declarado de prestaciones críticas y horario planificado en Europe/Madrid. No sustituye la Cartera/ANX-CIT-008 ni certifica el inventario completo. No es disponibilidad real ni porcentaje I-10: una avería, alarma o cierre de contingencia no implica por sí solo interrupción de la prestación. Aún deben contrastarse interrupciones, solapamientos y alternativas autorizadas y efectivas. Los minutos son tiempo planificado según la última declaración local vigente, no un denominador institucional validado ni reconstrucción histórica. No se modifican equipos, métodos, cartera, contingencias, metas ni indicadores. Festivos/excepciones solo si se declaran expresamente; no se consultan calendarios externos.";
    private DateTime Now=>clock.GetUtcNow().UtcDateTime;
    private DateTime Day=>TimeZoneInfo.ConvertTimeFromUtc(Now,TimeZoneInfo.FindSystemTimeZoneById(ServiceCalendarMath.TimeZoneId)).Date;
    private static string Json<T>(T value)=>JsonSerializer.Serialize(value);
    private static string Hash<T>(T value)=>Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(value)));
    public static ServiceCalendarForm Form(ServiceCalendarEntry e)=>JsonSerializer.Deserialize<ServiceCalendarForm>(e.FormJson)??throw new DocumentWorkflowException("Calendario no interpretable.");
    public static string Kind(ServiceCalendarKind kind)=>kind==ServiceCalendarKind.CALENDAR_RECORDED?"Calendario registrado":"Prestación retirada";
    private static string Stamp(ServiceCalendarEntry e)=>Json(new{e.Id,e.RecordId,e.Sequence,e.PreviousEntryId,e.TargetEntryId,e.Kind,e.FormJson,e.EvidenceJson,e.Reason,Ticks=e.RecordedUtc.Ticks,e.RecordedByUserId,e.RecordedByName});
    private static string RootStamp(ServiceCalendarRecord r)=>Json(new{r.Id,r.Code});
    private static Task<bool> Admin(QmsDbContext db,Guid id)=>(from m in db.UserRoles join r in db.Roles on m.RoleId equals r.Id where m.UserId==id&&r.Name=="Administrador" select r.Id).AnyAsync();
    private static async Task<ApplicationUser> Require(QmsDbContext db,ClaimsPrincipal p,Func<RolePermission,bool> allow,bool print=false)
    {
        if(p.Identity?.IsAuthenticated!=true||!Guid.TryParse(p.FindFirstValue(ClaimTypes.NameIdentifier),out var id))throw new UnauthorizedAccessException("Identifíquese.");
        var u=await DocumentControlSupport.PermissionAsync(db,id,"Quality",allow);await DocumentControlSupport.PermissionAsync(db,id,"Documents",x=>print?x.CanPrint:x.CanRead);if(u.LockoutEnabled&&u.LockoutEnd>DateTimeOffset.UtcNow)throw new UnauthorizedAccessException("Cuenta bloqueada.");return u;
    }
    private static async Task<bool> Has(QmsDbContext db,ClaimsPrincipal p,Func<RolePermission,bool> allow,bool print=false){try{await Require(db,p,allow,print);return true;}catch(DocumentWorkflowException){return false;}catch(UnauthorizedAccessException){return false;}}
    private static ServiceCalendarEntry? Active(IReadOnlyCollection<ServiceCalendarEntry> entries)
    {
        ServiceCalendarEntry? active=null;Guid? previous=null;var sequence=0;
        foreach(var e in entries.OrderBy(e=>e.Sequence))
        {
            if(e.Sequence!=++sequence||e.PreviousEntryId!=previous||!Enum.IsDefined(e.Kind))throw new DocumentWorkflowException("Secuencia de calendario incoherente.");
            if(e.Kind==ServiceCalendarKind.CALENDAR_RECORDED){if(e.TargetEntryId.HasValue)throw new DocumentWorkflowException("Destino de calendario inesperado.");active=e;}
            else{if(active==null||e.TargetEntryId!=active.Id)throw new DocumentWorkflowException("Retirada sin calendario activo.");active=null;}previous=e.Id;
        }return active;
    }
    private async Task<List<ServiceCalendarRecord>> History(QmsDbContext db)
    {
        var roots=await db.ServiceCalendarRecords.Include(r=>r.Entries).AsSplitQuery().ToListAsync();var logs=await db.AuditLogs.AsNoTracking().Where(a=>a.Action=="CREATE_SERVICE_CALENDAR"&&a.EntityType==nameof(ServiceCalendarRecord)||a.Action=="APPEND_SERVICE_CALENDAR"&&a.EntityType==nameof(ServiceCalendarEntry)).ToListAsync();
        if(roots.Count==0&&logs.Count==0&&!await db.AuditLogs.AnyAsync())return roots;
        var integrity=await AuditChainIntegrityService.VerifyAsync(db,keys);if(!integrity.IsValid||!integrity.UsesAuthenticatedSequence)throw new DocumentWorkflowException("Historia de calendario no autenticable.");var creates=logs.Where(a=>a.Action=="CREATE_SERVICE_CALENDAR").ToArray();var entries=logs.Where(a=>a.Action=="APPEND_SERVICE_CALENDAR").ToArray();
        if(creates.Length!=roots.Count||entries.Length!=roots.Sum(r=>r.Entries.Count))throw new DocumentWorkflowException("Faltan prestaciones/entradas autenticadas.");
        foreach(var r in roots)
        {
            if(creates.Count(a=>a.EntityId==r.Id&&a.Reason==RootStamp(r))!=1)throw new DocumentWorkflowException("Identidad de prestación alterada.");foreach(var e in r.Entries)if(e.RecordId!=r.Id||entries.Count(a=>a.EntityId==e.Id&&a.UserId==e.RecordedByUserId&&a.Reason==Stamp(e))!=1)throw new DocumentWorkflowException("Calendario distinto de su auditoría.");Active(r.Entries);if(r.Entries.Count==0||r.RevisionToken!=r.Entries.MaxBy(e=>e.Sequence)!.Id)throw new DocumentWorkflowException("Cabecera distinta de la última entrada autenticada.");
        }return roots;
    }
    private async Task<string> Evidence(QmsDbContext db,Guid? id,bool verifyBytes)
    {
        var v=await db.DocumentVersions.AsNoTracking().SingleOrDefaultAsync(v=>v.Id==id)??throw new DocumentWorkflowException("Seleccione evidencia documental.");var d=await db.Documents.AsNoTracking().SingleOrDefaultAsync(d=>d.Id==v.DocumentId)??throw new DocumentWorkflowException("Documento no disponible.");
        if(d.IsDeleted||d.Status!=DocumentStatus.APPROVED||!v.IsCurrent||v.IsCandidate||!v.ApprovedByUserId.HasValue||!v.ApprovalDate.HasValue||v.ApprovalDate>Now||!v.EffectiveFrom.HasValue||v.EffectiveFrom>Now||v.UrgentValidUntil.HasValue||d.NextReviewDue?.Date<Day||v.Sha256?.Length!=64||!v.Sha256.All(Uri.IsHexDigit))throw new DocumentWorkflowException("Evidencia no actual/aprobada/en vigor, candidata/urgente o revisión vencida.");
        if(verifyBytes)await DocumentControlSupport.VerifyFileAsync(storage,v);return Json(new CapaCoverageEvidence(d.DocCode,d.Title,v.Id,v.VersionLabel,v.Sha256));
    }
    public static string EvidenceText(ServiceCalendarEntry e)
    {
        var v=JsonSerializer.Deserialize<CapaCoverageEvidence>(e.EvidenceJson)??throw new DocumentWorkflowException("Evidencia fijada no interpretable.");return $"{v.DocCode} · {v.Title}; versión {v.VersionLabel}\nID {v.Id}; SHA-256 {v.Sha256}";
    }
    internal async Task<ServiceCalendarView> ReadInTransactionAsync(QmsDbContext db,ClaimsPrincipal p,DateTime from,DateTime to)
    {
        var actor=await Require(db,p,x=>x.CanRead);from=ServiceCalendarMath.Civil(from);to=ServiceCalendarMath.Civil(to);ServiceCalendarMath.Period(from,to);var roots=await History(db);var now=Now;var day=Day;var cards=new List<ServiceCalendarCard>();
        foreach(var r in roots.OrderBy(r=>r.Code))
        {
            var active=Active(r.Entries);var last=active??r.Entries.Where(e=>e.Kind==ServiceCalendarKind.CALENDAR_RECORDED).MaxBy(e=>e.Sequence)??throw new DocumentWorkflowException("Prestación sin calendario original.");var f=Form(last);ServiceCalendarMath.Validate(f);var notices=new List<string>();if(active==null)notices.Add("Prestación retirada; no se reactiva otra versión ni se estima su horario como vigente.");
            if(f.ReviewDue==null||f.ReviewDue.Value.Date<day)notices.Add("Revisión del calendario vencida/sin fecha.");bool evidence=false;try{evidence=await Evidence(db,f.EvidenceVersionId,false)==last.EvidenceJson;}catch(DocumentWorkflowException){}
            if(!evidence)notices.Add("Evidencia no actual/vigente o metadata cambiada: cotejar y registrar revisión.");var current=active!=null&&evidence&&f.ReviewDue.HasValue&&f.ReviewDue.Value.Date>=day;
            var projection=current?ServiceCalendarMath.Project(f,from,to):null;if(projection!=null)notices.AddRange(projection.Issues);if(projection?.PlannedMinutes==0)notices.Add("Cero tiempo planificado según esta declaración/rango; no acredita ausencia de actividad ni disponibilidad completa.");
            if(f.ValidFrom?.Date>day)notices.Add("Calendario con efecto declarado futuro: planificación, no disponibilidad actual.");
            if(to>=day)notices.Add("Periodo aún no terminado al corte local actual; puede contener planificación futura.");
            notices.Add("Validar maestro, excepciones y población completa. No hay interrupciones/alternativas contrastadas ni porcentaje I-10 en esta consulta.");
            cards.Add(new(r.Id,r.Code,r.RevisionToken,f,active==null,current,projection,notices,r.Entries.OrderBy(e=>e.Sequence).ToArray()));
        }
        var versions=await(from v in db.DocumentVersions.AsNoTracking() join d in db.Documents.AsNoTracking() on v.DocumentId equals d.Id where !d.IsDeleted&&d.Status==DocumentStatus.APPROVED&&v.IsCurrent&&!v.IsCandidate orderby v.Id select new{v.Id,v.Sha256,v.ApprovedByUserId,v.ApprovalDate,v.EffectiveFrom,v.UrgentValidUntil,d.DocCode,d.Title,d.NextReviewDue}).ToListAsync();
        return new(now,day,from,to,await db.SystemSettings.Where(s=>s.Key=="Laboratory.OrganizationName").Select(s=>s.Value).FirstOrDefaultAsync()??"QMSFlowDoc",cards,versions.Select(v=>new CoverageChoice(v.Id,v.DocCode+" · "+v.Title,null)).ToArray(),await Has(db,p,x=>x.CanEdit&&x.CanApprove),await Admin(db,actor.Id)&&await Has(db,p,x=>x.CanEdit&&x.CanApprove),await Has(db,p,x=>x.CanPrint,true),Hash(versions));
    }
    public static string Fingerprint(ServiceCalendarView v)=>Hash(new{Version,v.LocalDay,v.From,v.To,v.Laboratory,v.Services,v.Documents,v.EvidenceFingerprint});
    public async Task<ServiceCalendarView> ReadAsync(ClaimsPrincipal p,DateTime? from=null,DateTime? to=null)
    {
        var day=Day;var start=new DateTime(day.Year,day.Month,1);await using var db=await contexts.CreateDbContextAsync();await using var tx=await db.Database.BeginTransactionAsync();var view=await ReadInTransactionAsync(db,p,from??start,to??start.AddMonths(1).AddDays(-1));await tx.CommitAsync();await using(var fresh=await contexts.CreateDbContextAsync())await Require(fresh,p,x=>x.CanRead);return view;
    }
    public async Task RecordAsync(ClaimsPrincipal p,DateTime from,DateTime to,Guid? recordId,Guid token,string expectedFingerprint,ServiceCalendarKind kind,ServiceCalendarForm input,string password,string reason)
    {
        if(!Enum.IsDefined(kind))throw new DocumentWorkflowException("Operación no reconocida.");var f=JsonSerializer.Deserialize<ServiceCalendarForm>(Json(input))!;DocumentReviewPolicy.Required(reason,"motivo",2000);DocumentReviewPolicy.Required(f.ResponsibleAndFollowUp,"responsable y seguimiento",4000);
        await using var db=await contexts.CreateDbContextAsync();var actor=await Require(db,p,x=>x.CanEdit&&x.CanApprove);await DocumentControlSupport.ConfirmAsync(db,users,actor.Id,password);await using var tx=await db.Database.BeginTransactionAsync();actor=await Require(db,p,x=>x.CanEdit&&x.CanApprove);var view=await ReadInTransactionAsync(db,p,from,to);if(Fingerprint(view)!=expectedFingerprint)throw new DbUpdateConcurrencyException("Cambió la consulta; actualice antes de firmar.");var roots=await History(db);var r=recordId.HasValue?roots.SingleOrDefault(r=>r.Id==recordId):null;if(recordId.HasValue&&r==null)throw new DocumentWorkflowException("Prestación no localizada.");if(r?.RevisionToken!=token&&!(r==null&&token==Guid.Empty))throw new DbUpdateConcurrencyException();var active=r==null?null:Active(r.Entries);var admin=await Admin(db,actor.Id);Guid? target=null;
        if(kind==ServiceCalendarKind.CALENDAR_RECORDED)
        {
            f.Code=(f.Code??"").Trim().ToUpperInvariant();if(!Regex.IsMatch(f.Code,"^[A-Z0-9][A-Z0-9._-]{1,79}$"))throw new DocumentWorkflowException("Código de 2 a 80 letras/números, punto, guion o subrayado.");DocumentReviewPolicy.Required(f.Name,"prestación",300);DocumentReviewPolicy.Required(f.ScopeAndCriticality,"ámbito/criticidad",5000);DocumentReviewPolicy.Required(f.MasterReference,"referencia al maestro de cartera/horario y su código",2000);
            ServiceCalendarMath.Validate(f);if(f.ReviewDue==null||f.ReviewDue.Value.Date<Day||f.ReviewDue.Value.Date<f.ValidFrom!.Value.Date)throw new DocumentWorkflowException("Declare revisión prevista no vencida y no anterior al efecto.");f.ValidFrom=ServiceCalendarMath.Civil(f.ValidFrom.Value);f.ValidTo=ServiceCalendarMath.Civil(f.ValidTo!.Value);f.ReviewDue=ServiceCalendarMath.Civil(f.ReviewDue.Value);f.ExcludedDates=f.ExcludedDates.Select(ServiceCalendarMath.Civil).OrderBy(d=>d).ToList();f.Windows=f.Windows.OrderBy(w=>w.Day).ThenBy(w=>w.StartMinute).ToList();
            if(r!=null&&r.Code!=f.Code||r==null&&roots.Any(r=>r.Code==f.Code))throw new DocumentWorkflowException("Código único e inmutable; revise el registro existente.");if(r!=null&&active==null&&!admin)throw new UnauthorizedAccessException("Reactivación solo para administrador.");
        }
        else{if(!admin)throw new UnauthorizedAccessException("Retirada solo para administrador.");if(active==null)throw new DocumentWorkflowException("Sin calendario activo que retirar.");target=active.Id;f=new(){EvidenceVersionId=f.EvidenceVersionId,ResponsibleAndFollowUp=f.ResponsibleAndFollowUp};}
        var evidence=await Evidence(db,f.EvidenceVersionId,true);await Require(db,p,x=>x.CanEdit&&x.CanApprove);if((kind==ServiceCalendarKind.RETIRED||r!=null&&active==null)&&!await Admin(db,actor.Id))throw new UnauthorizedAccessException();
        if(r==null){r=new(){Id=Guid.NewGuid(),Code=f.Code};db.ServiceCalendarRecords.Add(r);DocumentControlSupport.Audit(db,actor.Id,DocumentControlSupport.Name(actor),"CREATE_SERVICE_CALENDAR",nameof(ServiceCalendarRecord),r.Id,RootStamp(r));}var previous=r.Entries.MaxBy(e=>e.Sequence);var e=new ServiceCalendarEntry{Id=Guid.NewGuid(),RecordId=r.Id,Sequence=(previous?.Sequence??0)+1,PreviousEntryId=previous?.Id,TargetEntryId=target,Kind=kind,FormJson=Json(f),EvidenceJson=evidence,Reason=reason,RecordedUtc=Now,RecordedByUserId=actor.Id,RecordedByName=DocumentControlSupport.Name(actor)};r.Entries.Add(e);db.ServiceCalendarEntries.Add(e);r.RevisionToken=e.Id;DocumentControlSupport.Audit(db,actor.Id,DocumentControlSupport.Name(actor),"APPEND_SERVICE_CALENDAR",nameof(ServiceCalendarEntry),e.Id,Stamp(e));await db.SaveChangesAsync();await tx.CommitAsync();
    }
    public static string Describe(ServiceCalendarForm f)=>$"{f.Code} · {f.Name}\nÁmbito/criticidad: {f.ScopeAndCriticality}\nMaestro de cartera/horario: {f.MasterReference}\nVigencia declarada {f.ValidFrom:dd/MM/yyyy} a {f.ValidTo:dd/MM/yyyy}; revisión prevista {f.ReviewDue:dd/MM/yyyy}; zona {ServiceCalendarMath.TimeZoneId}\n{string.Join("\n",f.Windows.Select(w=>ServiceCalendarMath.Day(w.Day)+" "+ServiceCalendarMath.Hour(w.StartMinute)+" - "+ServiceCalendarMath.Hour(w.EndMinute)+(w.EndsNextDay?" (día siguiente)":"")))}\nExcepciones sin servicio: {(f.ExcludedDates.Count==0?"Ninguna declarada; no se deducen festivos automáticamente":string.Join(", ",f.ExcludedDates.Select(d=>d.ToString("dd/MM/yyyy"))))}\nJustificación excepciones: {f.ExceptionsRationale}\nResponsable/seguimiento: {f.ResponsibleAndFollowUp}";
    public static string DescribeEntry(ServiceCalendarEntry e)=>e.Kind==ServiceCalendarKind.RETIRED?$"Retirada sin calendario nuevo ni reactivación anterior. {Form(e).ResponsibleAndFollowUp}":Describe(Form(e));
    public async Task<ServiceCalendarPdf> ExportAsync(ClaimsPrincipal p,DateTime from,DateTime to,Guid? recordId=null,string? expectedFingerprint=null)
    {
        ApplicationUser actor;await using(var db=await contexts.CreateDbContextAsync())actor=await Require(db,p,x=>x.CanPrint,true);var view=await ReadAsync(p,from,to);var fingerprint=Fingerprint(view);if(expectedFingerprint!=null&&expectedFingerprint!=fingerprint)throw new DbUpdateConcurrencyException("La consulta mostrada cambió.");var cards=recordId.HasValue?view.Services.Where(r=>r.Id==recordId).ToArray():view.Services.ToArray();if(recordId.HasValue&&cards.Length==0)throw new DocumentWorkflowException("Prestación no localizada.");var emission=Guid.NewGuid();
        var sections=new List<ControlledRecordSection>{new("ALCANCE","Calendario declarado, no disponibilidad real",new ControlledRecordField[]{new("Emisión",$"Centro {view.Laboratory}; emisor {DocumentControlSupport.Name(actor)} ({actor.Id})\nCaptura {view.CaptureUtc:O}; día local {view.LocalDay:dd/MM/yyyy}\nPeriodo civil {view.From:dd/MM/yyyy} a {view.To:dd/MM/yyyy}; zona {ServiceCalendarMath.TimeZoneId}\nConsulta SHA-256 {fingerprint}"),new("Límites",Scope),new("Reglas temporales","Intervalos semiabiertos [inicio,fin), recortados por vigencia/rango/excepciones civiles declaradas. Los cambios de hora se calculan por tiempo UTC real; extremos inexistentes o ambiguos requieren contraste y bloquean el total completo. Los minutos resueltos no son disponibilidad ni un denominador validado de I-10.")})};
        foreach(var r in cards)
        {
            var fields=new List<ControlledRecordField>{new("Calendario conservado",Describe(r.Calendar),true),new("Situación actual",$"{(r.Retired?"Retirada":"Declarada; validar institucionalmente")}; metadata/fuente actual {(r.SourceCurrent?"Sí según controles; no se revalidan bytes en consulta":"No / pendiente")}\nMinutos planificados locales {(r.Projection?.PlannedMinutes?.ToString("0.##")??"No calculables como total completo")}\n{string.Join("\n",r.Notices)}")};
            foreach(var w in r.Projection?.Windows??[])fields.Add(new("Tramo planificado (no servicio observado)",$"Madrid {w.StartLocal:dd/MM/yyyy HH:mm} a {w.EndLocal:dd/MM/yyyy HH:mm}\nUTC {w.StartUtc:yyyy-MM-dd HH:mm} a {w.EndUtc:yyyy-MM-dd HH:mm}; minutos {w.Minutes:0.##}",true));
            foreach(var e in r.History)fields.Add(new($"Historia {e.Sequence} · {Kind(e.Kind)}",$"ID {e.Id}; destino {e.TargetEntryId}; {e.RecordedUtc:O}; {e.RecordedByName} ({e.RecordedByUserId})\nMotivo {e.Reason}\n{DescribeEntry(e)}\nEvidencia fijada: {EvidenceText(e)}",true));sections.Add(new(r.Code,r.Calendar.Name,fields));
        }
        if(cards.Length==0)sections.Add(new("VACÍO","Sin prestaciones declaradas",new ControlledRecordField[]{new("Advertencia","Cero registros no demuestra ausencia de prestaciones críticas ni disponibilidad completa.")}));
        var report=new ControlledRecordReport(view.Laboratory,"SERV-CAL / "+emission.ToString("N")[..12],"Prestaciones críticas y horario planificado","Consulta, no indicador I-10",Version,emission.ToString("N"),sections);var bytes=renderer.Render(report);
        await using(var db=await contexts.CreateDbContextAsync()){await using var tx=await db.Database.BeginTransactionAsync();var current=await Require(db,p,x=>x.CanPrint,true);if(Fingerprint(await ReadInTransactionAsync(db,p,from,to))!=fingerprint)throw new DbUpdateConcurrencyException("Cambió el calendario/fuente durante la exportación.");DocumentControlSupport.Audit(db,current.Id,DocumentControlSupport.Name(current),"EXPORT_SERVICE_CALENDAR_PDF","ServiceCalendarExport",emission,$"Prestación {recordId}; consulta {fingerprint}; SHA-256 PDF {Convert.ToHexString(SHA256.HashData(bytes))}");await db.SaveChangesAsync();await tx.CommitAsync();}return new(bytes,$"Prestaciones_calendario_{view.From:yyyyMMdd}_{view.To:yyyyMMdd}_{emission:N}.pdf",report);
    }
}

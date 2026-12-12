using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using QMSFlowDoc.Application.Services.Documents;
using QMSFlowDoc.Domain.Entities;
using QMSFlowDoc.Domain.Identity;
using QMSFlowDoc.Infrastructure.Auditing;
using QMSFlowDoc.Infrastructure.Persistence;
using QMSFlowDoc.Infrastructure.Services.Documents;
namespace QMSFlowDoc.Web.Services;

public sealed record I10Saved(ServiceAvailabilityCalculation Entry,bool SourceMatches,bool RulesMatch);
public sealed record I10View(ServiceDisruptionView Operational,I10Source Source,string SourceFingerprint,I10Result Preview,IReadOnlyList<I10Saved> History);
public sealed record I10Pdf(byte[] Bytes,string FileName,ControlledRecordReport Report);

public sealed class ServiceAvailabilityService(ServiceDisruptionService disruptions,ContinuityDrillService documents,IDbContextFactory<QmsDbContext> contexts,UserManager<ApplicationUser> users,TimeProvider clock,IAuditIntegrityKeyProvider keys,IQualityPdfRenderer renderer)
{
    public const string Scope="I-10 TÉCNICO PROVISIONAL: tasa de INDISPONIBILIDAD por prestación, no porcentaje de disponibilidad ni agregado institucional. Cuenta episodios no planificados aparte del tiempo. Conserva retirados, anteriores, solapamientos y pendientes; solo una alternativa autorizada/eficaz/completa reduce SU episodio. Cero registros no acredita ausencia. La consulta previa muestra minutos, no tasas favorables automáticas: conservar un cálculo exige una declaración explícita de alcance/limitaciones y contraste por prestación, con firma real y evidencia. Las tasas solo se habilitan si pasan todos los controles, siempre provisionales. Fuente ACTUAL, corte solo de intervalos; no reconstruye un cierre histórico. No aprueba metas, ISO, custodia, autoridad o población completa ni modifica fuentes. Comprobación real y aceptación institucional reservadas al laboratorio.";
    private DateTime Now=>clock.GetUtcNow().UtcDateTime;
    private static string Json<T>(T v)=>JsonSerializer.Serialize(v);
    private static string Hash<T>(T v)=>Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(v)));
    public static I10Result Result(ServiceAvailabilityCalculation e)=>JsonSerializer.Deserialize<I10Result>(e.ResultJson)??throw new DocumentWorkflowException("Cálculo I-10 no interpretable.");
    public static I10ReviewForm Review(ServiceAvailabilityCalculation e)=>JsonSerializer.Deserialize<I10ReviewForm>(e.ReviewJson)??throw new DocumentWorkflowException("Declaración I-10 no interpretable.");
    private static string Stamp(ServiceAvailabilityCalculation e)=>Json(new{e.Id,FromTicks=e.From.Ticks,ToTicks=e.To.Ticks,CutoffTicks=e.CutoffUtc.Ticks,e.RuleVersion,e.RulesJson,e.SourceFingerprint,e.SourceJson,e.ReviewJson,e.ResultJson,e.EvidenceJson,e.Reason,Ticks=e.RecordedUtc.Ticks,e.RecordedByUserId,e.RecordedByName});
    private async Task<List<ServiceAvailabilityCalculation>> History(QmsDbContext db)
    {
        var rows=await db.ServiceAvailabilityCalculations.AsNoTracking().ToListAsync();var logs=await db.AuditLogs.AsNoTracking().Where(a=>a.Action=="CREATE_I10_DRAFT_CALCULATION"&&a.EntityType==nameof(ServiceAvailabilityCalculation)).ToListAsync();
        if(rows.Count==0&&logs.Count==0&&!await db.AuditLogs.AnyAsync())return rows;
        var check=await AuditChainIntegrityService.VerifyAsync(db,keys);if(!check.IsValid||!check.UsesAuthenticatedSequence||rows.Count!=logs.Count)throw new DocumentWorkflowException("Historia I-10 no autenticable.");
        foreach(var e in rows){if(logs.Count(a=>a.EntityId==e.Id&&a.UserId==e.RecordedByUserId&&a.Reason==Stamp(e))!=1)throw new DocumentWorkflowException("Entrada/reglas/revisión/resultado I-10 distintos de auditoría.");var r=Result(e);if(r.From!=e.From||r.To!=e.To||r.CutoffUtc!=e.CutoffUtc||r.Rules.Version!=e.RuleVersion||Json(r.Rules)!=e.RulesJson)throw new DocumentWorkflowException("Identidad/reglas del cálculo incoherentes.");}return rows;
    }
    private static IEnumerable<CapaCoverageEvidence> EpisodeEvidence(ServiceDisruptionCard e)
    {
        var s=ServiceDisruptionService.Sources(e.History.Last(x=>x.Kind==ServiceDisruptionKind.RECORDED));yield return s.Evidence;
        foreach(var a in s.Alternatives){if(a.Authorization!=null)yield return a.Authorization;if(a.Effectiveness!=null)yield return a.Effectiveness;}
    }
    private async Task<bool> EvidenceMatches(QmsDbContext db,CapaCoverageEvidence expected,bool bytes)
    {
        try{return JsonSerializer.Deserialize<CapaCoverageEvidence>(await documents.Evidence(db,expected.Id,bytes))==expected;}catch(DocumentWorkflowException){if(bytes)throw;return false;}
    }
    private async Task<I10View> Read(QmsDbContext db,ClaimsPrincipal p,DateTime from,DateTime to,DateTime cutoff)
    {
        var v=await disruptions.ReadInTransactionAsync(db,p,from,to,cutoff);var source=ServiceAvailabilityRules.Snapshot(v);var safe=new List<I10SourceService>();
        foreach(var s in source.Services)
        {
            var issues=s.CalendarIssues.ToList();foreach(var e in v.Groups.Single(g=>g.Service.Id==s.Id).Episodes.Where(e=>!e.Withdrawn))foreach(var proof in EpisodeEvidence(e))if(!await EvidenceMatches(db,proof,false))issues.Add($"Evidencia de episodio {e.Reference} no actual/vigente o metadata distinta de fuente fijada");safe.Add(s with{CalendarIssues=issues.Distinct().ToArray()});
        }
        source=source with{Services=safe};
        // Hash full operational histories for change detection, but never copy their clinical/free-text narratives.
        var fp=Hash(new{Rules=ServiceAvailabilityRules.Active.Version,source.From,source.To,source.Services,v.Calendar.Laboratory,History=v.Groups.Select(g=>new{Calendar=Hash(g.Service.History),Episodes=g.Episodes.Select(e=>new{e.Id,History=Hash(e.History)})})});
        var history=await History(db);return new(v,source,fp,ServiceAvailabilityRules.Evaluate(source,ServiceAvailabilityRules.Draft(source)),history.Where(e=>e.From==source.From&&e.To==source.To).OrderByDescending(e=>e.RecordedUtc).ThenBy(e=>e.Id).Select(e=>new I10Saved(e,e.SourceFingerprint==fp,e.RulesJson==Json(ServiceAvailabilityRules.Active))).ToArray());
    }
    public static string Fingerprint(I10View v)=>Hash(new{v.SourceFingerprint,v.Source.CutoffUtc,v.Preview,v.History,Choices=v.Operational.Calendar.EvidenceFingerprint});
    public async Task<I10View> ReadAsync(ClaimsPrincipal p,DateTime? from=null,DateTime? to=null,DateTime? cutoffUtc=null)
    {
        var now=Now;var day=TimeZoneInfo.ConvertTimeFromUtc(now,TimeZoneInfo.FindSystemTimeZoneById(ServiceCalendarMath.TimeZoneId)).Date;var start=new DateTime(day.Year,day.Month,1);var cut=DateTime.SpecifyKind(cutoffUtc??new DateTime(now.Ticks-now.Ticks%TimeSpan.TicksPerMinute),DateTimeKind.Utc);
        await using var db=await contexts.CreateDbContextAsync();await using var tx=await db.Database.BeginTransactionAsync();var v=await Read(db,p,from??start,to??start.AddMonths(1).AddDays(-1),cut);await tx.CommitAsync();await using(var fresh=await contexts.CreateDbContextAsync())await ContinuityDrillService.Require(fresh,p,x=>x.CanRead);return v;
    }
    private static void Validate(I10ReviewForm f,I10Source s)
    {
        DocumentReviewPolicy.Required(f.MasterScopeAndLimits,"maestro, alcance y límites de esta captura",5000);DocumentReviewPolicy.Required(f.OmissionsAndChanges,"omisiones/retiradas/cambios y acciones",5000);
        if(f.Services==null||f.Services.Count!=s.Services.Count||f.Services.Select(r=>r.ServiceId).Distinct().Count()!=f.Services.Count||f.Services.Any(r=>s.Services.All(s=>s.Id!=r.ServiceId)))throw new DocumentWorkflowException("Contraste exactamente todas las prestaciones conocidas, sin omitir/duplicar/inventar.");
        foreach(var r in f.Services)DocumentReviewPolicy.Required(r.AssessmentAndActions,"valoración/limitaciones/acciones de cada prestación",4000);
    }
    public async Task SaveAsync(ClaimsPrincipal p,DateTime from,DateTime to,DateTime cutoff,string expectedFingerprint,I10ReviewForm input,string password,string reason)
    {
        var f=JsonSerializer.Deserialize<I10ReviewForm>(Json(input))!;DocumentReviewPolicy.Required(reason,"motivo de cálculo provisional",2000);await using var db=await contexts.CreateDbContextAsync();var actor=await ContinuityDrillService.Require(db,p,x=>x.CanEdit&&x.CanApprove);await DocumentControlSupport.ConfirmAsync(db,users,actor.Id,password);await using var tx=await db.Database.BeginTransactionAsync();actor=await ContinuityDrillService.Require(db,p,x=>x.CanEdit&&x.CanApprove);var v=await Read(db,p,from,to,cutoff);if(Fingerprint(v)!=expectedFingerprint)throw new DbUpdateConcurrencyException("Consulta/corte/fuente/historia cambió.");Validate(f,v.Source);var evidence=await documents.Evidence(db,f.EvidenceVersionId,true);
        foreach(var g in v.Operational.Groups.Where(g=>g.Service.SourceCurrent&&!g.Service.Retired&&v.Source.Services.Single(s=>s.Id==g.Service.Id).CalendarIssues.Count==0))
        {
            await documents.Evidence(db,g.Service.Calendar.EvidenceVersionId,true);foreach(var e in g.Episodes.Where(e=>!e.Withdrawn))foreach(var proof in EpisodeEvidence(e))if(!await EvidenceMatches(db,proof,true))throw new DocumentWorkflowException("Evidencia fuente cambió antes de guardar.");
        }
        var result=ServiceAvailabilityRules.Evaluate(v.Source,f);await ContinuityDrillService.Require(db,p,x=>x.CanEdit&&x.CanApprove);
        var row=new ServiceAvailabilityCalculation{Id=Guid.NewGuid(),From=result.From,To=result.To,CutoffUtc=result.CutoffUtc,RuleVersion=result.Rules.Version,RulesJson=Json(result.Rules),SourceFingerprint=v.SourceFingerprint,SourceJson=Json(v.Source),ReviewJson=Json(f),ResultJson=Json(result),EvidenceJson=evidence,Reason=reason,RecordedUtc=Now,RecordedByUserId=actor.Id,RecordedByName=DocumentControlSupport.Name(actor)};
        db.ServiceAvailabilityCalculations.Add(row);DocumentControlSupport.Audit(db,actor.Id,DocumentControlSupport.Name(actor),"CREATE_I10_DRAFT_CALCULATION",nameof(ServiceAvailabilityCalculation),row.Id,Stamp(row));await db.SaveChangesAsync();await tx.CommitAsync();
    }
    private static string Number(decimal? n)=>n?.ToString("0.####")??"PENDIENTE";
    private static string Percent(decimal? n)=>n.HasValue?Number(n)+" % PROVISIONAL":"BLOQUEADO / no calculable";
    public static string Describe(I10ServiceResult r)=>$"{r.Source.Code} · {r.Source.Name}; ID {r.Source.Id}; calendario {r.Source.CalendarEntryId}\nMinutos PLANIFICADOS transcurridos D: {Number(r.PlannedMinutes)}\nUnión BRUTA: {Number(r.GrossMinutes)} min; unión NETA: {Number(r.NetMinutes)} min\nNeto no planificado {Number(r.UnplannedNetMinutes)} min; neto planificado {Number(r.PlannedNetMinutes)} min (pueden solaparse, NO sumar)\nINDISPONIBILIDAD bruta: {Percent(r.GrossUnavailablePercent)}; neta: {Percent(r.NetUnavailablePercent)}; neta no planificada: {Percent(r.UnplannedNetUnavailablePercent)}\nEpisodios no planificados INICIADOS en periodo: {r.UnplannedStarts}; de ellos afectan horario: {r.UnplannedStartsAffectingSchedule}; anteriores que afectan horario: {r.PriorUnplannedAffecting}\nClasificación pendiente relevante: {r.UnclassifiedRelevant}; retirados conservados: {r.WithdrawnCount}\nBloqueos: {(r.Blocks.Count==0?"Ninguno técnico para tasa provisional; no aprobación/completitud institucional":string.Join("; ",r.Blocks))}\nAvisos: {string.Join("; ",r.Notices)}";
    public static string Episode(I10Episode e)=>$"{e.Reference} ({e.Id}); entrada {e.EntryId}, firma REAL {e.SignedUtc:O}; {(e.Withdrawn?"RETIRADO, no borrar de seguimiento":"Activo declarado")}\n{ServiceDisruptionService.Class(e.Classification)}; inicio UTC {e.StartUtc:O}; fin UTC {e.EndUtc:O}; sin fin se recorta al corte, no se inventa recuperación\nCalendario coincide {e.CalendarMatches}; cotejado {e.CalendarReviewed}; alternativas valoradas {e.AlternativesReviewed}\n{string.Join("\n",e.Alternatives.Select(a=>$"{a.Code}: {ServiceDisruptionService.AlternativeStatus(a.Status)}; {a.StartUtc:O} a {a.EndUtc:O}; autorización {a.AuthorizationUtc:O}; alcance completo {a.FullScope}; evidencias {a.AuthorizationEvidenceId} / {a.EffectivenessEvidenceId}"))}";
    public async Task<I10Pdf> ExportAsync(ClaimsPrincipal p,DateTime from,DateTime to,DateTime cutoff,string expectedFingerprint,Guid? savedId=null)
    {
        ApplicationUser actor;await using(var db=await contexts.CreateDbContextAsync())actor=await ContinuityDrillService.Require(db,p,x=>x.CanPrint,true);var v=await ReadAsync(p,from,to,cutoff);var fp=Fingerprint(v);if(fp!=expectedFingerprint)throw new DbUpdateConcurrencyException("Consulta mostrada cambió.");var saved=savedId.HasValue?v.History.SingleOrDefault(h=>h.Entry.Id==savedId):null;if(savedId.HasValue&&saved==null)throw new DocumentWorkflowException("Cálculo guardado no localizado en este periodo.");var r=saved==null?v.Preview:Result(saved.Entry);var emission=Guid.NewGuid();
        var sections=new List<ControlledRecordSection>{new("I-10 PROVISIONAL","Indisponibilidad por prestación, no disponibilidad",new ControlledRecordField[]{new("Identificación",$"Centro {v.Operational.Calendar.Laboratory}; emisión {Now:O}; {DocumentControlSupport.Name(actor)} ({actor.Id}); captura de fuente ACTUAL {v.Operational.Calendar.CaptureUtc:O}\nPeriodo civil Madrid {r.From:dd/MM/yyyy} a {r.To:dd/MM/yyyy}; corte UTC FIJADO {r.CutoffUtc:O}; periodo {(r.PeriodCompleteAtCutoff?"transcurrido al corte (fuente actual, no cierre histórico)":"INCOMPLETO al corte")}\nFuente actual {v.SourceFingerprint}; huella consulta {fp}"),new("Límites",Scope),new("Tipo de copia",saved==null?"Consulta técnica previa SIN declaración guardada: tasas bloqueadas; minutos conocidos no prueban población completa.":$"Cálculo CONSERVADO {saved.Entry.Id}; firma REAL {saved.Entry.RecordedUtc:O}, {saved.Entry.RecordedByName} ({saved.Entry.RecordedByUserId}); motivo {saved.Entry.Reason}\nFuente fijada {saved.Entry.SourceFingerprint}; fuente actual coincide {saved.SourceMatches}; reglas coinciden {saved.RulesMatch}. Resultado FIJADO, no recalculado ni revalidado históricamente.",true)})};
        var rules=r.Rules;sections.Add(new("REGLAS FIJADAS",rules.Version,new ControlledRecordField[]{new("Versión y especificación",$"{rules.Version}; {rules.Specification}; SHA-256 {rules.SourceSha256}"),new("Fórmula",rules.Formula,true),new("Episodios",rules.Counts,true),new("Tiempo",rules.Timing,true),new("Alternativas",rules.Alternatives,true),new("Publicación",rules.Limits,true)}));
        if(saved!=null){var f=Review(saved.Entry);var proof=JsonSerializer.Deserialize<CapaCoverageEvidence>(saved.Entry.EvidenceJson)!;sections.Add(new("DECLARACIÓN FIJADA","No aprobación institucional",new ControlledRecordField[]{new("Maestro y límites",$"Contraste declarado {f.MasterCompared}; {f.MasterScopeAndLimits}",true),new("Omisiones/retiradas/cambios",f.OmissionsAndChanges,true),new("Evidencia FIJADA",$"{proof.DocCode} · {proof.Title}; versión {proof.VersionLabel}; ID {proof.Id}; SHA-256 {proof.Sha256}. No recertifica archivo/vigencia actual.")}));}
        foreach(var row in r.Services){var fields=new List<ControlledRecordField>{new("Resultado y bloqueos",Describe(row),true)};if(saved!=null){var review=Review(saved.Entry).Services.Single(x=>x.ServiceId==row.Source.Id);fields.Add(new("Contraste FIJADO",$"Declarado {review.SourceCompared}; {review.AssessmentAndActions}",true));}fields.Add(new("Uniones UTC [inicio,fin)",$"Bruta: {string.Join("; ",row.GrossIntervals.Select(i=>$"{i.Start:O} / {i.End:O}"))}\nNeta: {string.Join("; ",row.NetIntervals.Select(i=>$"{i.Start:O} / {i.End:O}"))}"));foreach(var e in row.Source.Episodes)fields.Add(new("Episodio conservado",Episode(e),true));sections.Add(new(row.Source.Code,row.Source.Name,fields));}
        var report=new ControlledRecordReport(v.Operational.Calendar.Laboratory,"I10-TEC / "+emission.ToString("N")[..12],"I-10: indisponibilidad técnica provisional","No aprobado; sin agregado institucional",r.Rules.Version,emission.ToString("N"),sections);var bytes=renderer.Render(report);
        await using(var db=await contexts.CreateDbContextAsync()){await using var tx=await db.Database.BeginTransactionAsync();var current=await ContinuityDrillService.Require(db,p,x=>x.CanPrint,true);if(Fingerprint(await Read(db,p,from,to,cutoff))!=fp)throw new DbUpdateConcurrencyException("Fuente/historia/permisos cambiaron durante PDF.");DocumentControlSupport.Audit(db,current.Id,DocumentControlSupport.Name(current),"EXPORT_I10_DRAFT_CALCULATION_PDF","I10DraftExport",emission,$"Cálculo {savedId}; corte {r.CutoffUtc:O}; consulta {fp}; SHA-256 PDF {Convert.ToHexString(SHA256.HashData(bytes))}");await db.SaveChangesAsync();await tx.CommitAsync();}
        return new(bytes,$"I10_provisional_{r.From:yyyyMMdd}_{r.To:yyyyMMdd}_{emission:N}.pdf",report);
    }
}

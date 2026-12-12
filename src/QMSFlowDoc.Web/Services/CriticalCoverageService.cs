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

public sealed record I09Saved(CriticalCoverageCalculation Entry,bool SourceMatches,bool RulesMatch);
public sealed record I09View(CriticalActivityView Operational,I09Source Source,string SourceFingerprint,I09Result Preview,IReadOnlyList<I09Saved> History);
public sealed record I09Pdf(byte[] Bytes,string FileName,ControlledRecordReport Report);

public sealed class CriticalCoverageService(CriticalActivityService inventory,IDbContextFactory<QmsDbContext> contexts,UserManager<ApplicationUser> users,TimeProvider clock,IAuditIntegrityKeyProvider keys,IQualityPdfRenderer renderer)
{
    public const string Scope="I-09 TÉCNICO PROVISIONAL: actividades requeridas con cobertura documentada y real DECLARADA al corte / actividades requeridas conocidas. Cada actividad una vez, nunca personas / actividades. Requisito vigente, mínimo de cuentas distintas, titular y suplencia según requisito; evidencia nominal no prueba disponibilidad real ni concede autoridad. Sin contraste explícito de maestro/actividades, pertenencia resuelta y cobertura real valorada no se muestra tasa. Retiradas/futuras/pendientes visibles, sin exclusión favorable automática. Corte ACTUAL, no reconstrucción histórica. Capturas inmutables con reglas/entradas/contraste/resultado/autor/evidencia y PDF. No aprueba metas, ISO, custodia, población completa o tareas clínicas ni modifica Personal. Comprobaciones reales y aceptación reservadas al laboratorio.";
    private DateTime Now=>clock.GetUtcNow().UtcDateTime;
    private static string Json<T>(T v)=>JsonSerializer.Serialize(v);
    private static string Hash<T>(T v)=>Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(v)));
    public static I09Result Result(CriticalCoverageCalculation e)=>JsonSerializer.Deserialize<I09Result>(e.ResultJson)??throw new DocumentWorkflowException("Resultado I-09 no interpretable.");
    public static I09ReviewForm Review(CriticalCoverageCalculation e)=>JsonSerializer.Deserialize<I09ReviewForm>(e.ReviewJson)??throw new DocumentWorkflowException("Contraste I-09 no interpretable.");
    private static string Stamp(CriticalCoverageCalculation e)=>Json(new{e.Id,CapturedTicks=e.CapturedUtc.Ticks,e.RuleVersion,e.RulesJson,e.SourceFingerprint,e.SourceJson,e.ReviewJson,e.ResultJson,e.EvidenceJson,e.Reason,Ticks=e.RecordedUtc.Ticks,e.RecordedByUserId,e.RecordedByName});
    private async Task<List<CriticalCoverageCalculation>> History(QmsDbContext db)
    {
        var rows=await db.CriticalCoverageCalculations.AsNoTracking().ToListAsync();var logs=await db.AuditLogs.AsNoTracking().Where(a=>a.Action=="CREATE_I09_DRAFT_CALCULATION"&&a.EntityType==nameof(CriticalCoverageCalculation)).ToListAsync();if(rows.Count==0&&logs.Count==0&&!await db.AuditLogs.AnyAsync())return rows;
        var chain=await AuditChainIntegrityService.VerifyAsync(db,keys);if(!chain.IsValid||!chain.UsesAuthenticatedSequence||rows.Count!=logs.Count)throw new DocumentWorkflowException("Historia I-09 no autenticable.");
        foreach(var e in rows){if(logs.Count(a=>a.EntityId==e.Id&&a.UserId==e.RecordedByUserId&&a.Reason==Stamp(e))!=1)throw new DocumentWorkflowException("Fuente/reglas/contraste/resultado I-09 distintos de auditoría.");var r=Result(e);if(r.CapturedUtc!=e.CapturedUtc||r.Rules.Version!=e.RuleVersion||Json(r.Rules)!=e.RulesJson)throw new DocumentWorkflowException("Identidad/reglas I-09 incoherentes.");}return rows;
    }
    private async Task<I09View> Read(QmsDbContext db,ClaimsPrincipal p)
    {
        var v=await inventory.ReadInTransactionAsync(db,p);var source=CriticalCoverageRules.Snapshot(v);
        // Clock excluded, but exact current eligibility, source identities and history are bound.
        // Free-text clinical/HR narratives are hashed for changes, not copied into technical input snapshots.
        var fp=Hash(new{source.LocalDay,source.Laboratory,source.NativeFingerprint,source.Activities,History=v.Activities.Select(c=>new{c.Id,Hash=Hash(c.History)}),v.CatalogSources});
        var history=await History(db);return new(v,source,fp,CriticalCoverageRules.Evaluate(source,CriticalCoverageRules.Draft(source)),history.OrderByDescending(e=>e.RecordedUtc).ThenBy(e=>e.Id).Select(e=>new I09Saved(e,e.SourceFingerprint==fp,e.RulesJson==Json(CriticalCoverageRules.Active))).ToArray());
    }
    public static string Fingerprint(I09View v)=>Hash(new{Rules=CriticalCoverageRules.Active,v.SourceFingerprint,v.Preview.Activities,v.Preview.Numerator,v.Preview.Denominator,v.Preview.Blocks,v.History,Choices=v.Operational.Documents});
    public async Task<I09View> ReadAsync(ClaimsPrincipal p)
    {
        await using var db=await contexts.CreateDbContextAsync();await using var tx=await db.Database.BeginTransactionAsync();var v=await Read(db,p);await tx.CommitAsync();await using(var fresh=await contexts.CreateDbContextAsync())await CriticalActivityService.Require(fresh,p,x=>x.CanRead);return v;
    }
    private static void Validate(I09ReviewForm f,I09Source s)
    {
        DocumentReviewPolicy.Required(f.MasterScopeAndLimits,"maestro, corte, alcance y limitaciones",5000);DocumentReviewPolicy.Required(f.OmissionsAndChanges,"omisiones, cambios, retiradas y acciones",5000);
        if(f.Activities==null||f.Activities.Count!=s.Activities.Count||f.Activities.Select(c=>c.ActivityId).Distinct().Count()!=f.Activities.Count||f.Activities.Any(r=>s.Activities.All(c=>c.Id!=r.ActivityId)))throw new DocumentWorkflowException("Contraste exactamente todas las actividades conocidas.");
        foreach(var r in f.Activities)DocumentReviewPolicy.Required(r.AssessmentAndActions,"valoración, motivo de pertenencia/cobertura y acciones de cada actividad",4000);
    }
    public async Task SaveAsync(ClaimsPrincipal p,string expectedFingerprint,I09ReviewForm input,string password,string reason)
    {
        var f=JsonSerializer.Deserialize<I09ReviewForm>(Json(input))!;DocumentReviewPolicy.Required(reason,"motivo del cálculo provisional",2000);await using var db=await contexts.CreateDbContextAsync();var actor=await CriticalActivityService.Require(db,p,x=>x.CanEdit&&x.CanApprove);await DocumentControlSupport.ConfirmAsync(db,users,actor.Id,password);await using var tx=await db.Database.BeginTransactionAsync();actor=await CriticalActivityService.Require(db,p,x=>x.CanEdit&&x.CanApprove);var v=await Read(db,p);if(Fingerprint(v)!=expectedFingerprint)throw new DbUpdateConcurrencyException("Fuente/elegibilidad/historia cambió o caducó.");Validate(f,v.Source);var proof=await inventory.Evidence(db,f.EvidenceVersionId,true);
        foreach(var c in v.Operational.Activities.Where(c=>c.DefinitionCurrent&&!c.Retired)){var e=c.History.Last(e=>e.Kind==CriticalActivityKind.REQUIREMENT_RECORDED);if(await inventory.Evidence(db,c.Requirement.EvidenceVersionId,true)!=e.EvidenceJson)throw new DocumentWorkflowException("Evidencia fuente cambió antes de guardar.");}
        var fresh=await Read(db,p);if(Fingerprint(fresh)!=expectedFingerprint||await inventory.Evidence(db,f.EvidenceVersionId,false)!=proof)throw new DbUpdateConcurrencyException("Fuente/vigencias cambiaron durante verificación de archivos.");v=fresh;
        var result=CriticalCoverageRules.Evaluate(v.Source,f);await CriticalActivityService.Require(db,p,x=>x.CanEdit&&x.CanApprove);
        var row=new CriticalCoverageCalculation{Id=Guid.NewGuid(),CapturedUtc=v.Source.CapturedUtc,RuleVersion=result.Rules.Version,RulesJson=Json(result.Rules),SourceFingerprint=v.SourceFingerprint,SourceJson=Json(v.Source),ReviewJson=Json(f),ResultJson=Json(result),EvidenceJson=proof,Reason=reason,RecordedUtc=Now,RecordedByUserId=actor.Id,RecordedByName=DocumentControlSupport.Name(actor)};db.CriticalCoverageCalculations.Add(row);DocumentControlSupport.Audit(db,actor.Id,DocumentControlSupport.Name(actor),"CREATE_I09_DRAFT_CALCULATION",nameof(CriticalCoverageCalculation),row.Id,Stamp(row));await db.SaveChangesAsync();await tx.CommitAsync();
    }
    private static string Yes(bool value)=>value?"Sí":"No";
    public static string Summary(I09Result r)=>$"SIEMPRE PROVISIONAL · {r.Rules.Version}; corte de lectura UTC {r.CapturedUtc:O}\nN actividades con cobertura documentada y real declarada: {r.Numerator}; D requeridas conocidas: {r.Denominator}; solo nominalmente cubiertas: {r.NominallyCovered}\nProporción: {(r.ProvisionalPercent.HasValue?r.ProvisionalPercent.Value.ToString("0.##")+" % PROVISIONAL":"BLOQUEADA / no calculable")}\nPertenencia pendiente: {r.PendingMembership}; no requeridas declaradas: {r.ExplicitlyNotRequired}\nBloqueos: {(r.Blocks.Count==0?"Ninguno técnico para proporción provisional; no completitud/aprobación institucional":string.Join("; ",r.Blocks))}";
    public static string Describe(I09ActivityResult r)=>$"{r.Source.Code} · {r.Source.Name}; ID {r.Source.Id}\nRequisito {r.Source.RequirementEntryId}; firma REAL {r.Source.RequirementSignedUtc:O}; retirado {Yes(r.Source.Retired)}; definición actual {Yes(r.Source.DefinitionCurrent)}\nEfecto {r.Source.EffectiveFrom:dd/MM/yyyy}; revisión {r.Source.ReviewDue:dd/MM/yyyy}\n{CriticalCoverageRules.Decision(r.Requirement)}; D {Yes(r.InDenominator)}; N {Yes(r.InNumerator)}\nPersonas elegibles DISTINTAS {r.EligiblePeople} / mínimo {r.Source.MinimumPeople}; evidencia nominal suficiente {Yes(r.NominalCovered)}\nTitular {r.Source.PrimaryStaffId}, elegible {Yes(r.PrimaryEligible)}; suplente {r.Source.BackupStaffId}, distinto/elegible {Yes(r.BackupEligible)}; suplencia exigida {Yes(r.Source.DistinctBackupRequired)}\nCobertura real: {CriticalCoverageRules.Coverage(r.ActualCoverage)}\nMotivos: {(r.Reasons.Count==0?"Sin bloqueos técnicos de fila; no implica conformidad global":string.Join("; ",r.Reasons))}\nBrechas/avisos fuente: {string.Join("; ",r.Source.Gaps)}";
    public async Task<I09Pdf> ExportAsync(ClaimsPrincipal p,string expectedFingerprint,Guid? savedId=null)
    {
        ApplicationUser actor;await using(var db=await contexts.CreateDbContextAsync())actor=await CriticalActivityService.Require(db,p,x=>x.CanPrint,true);var v=await ReadAsync(p);var fp=Fingerprint(v);if(fp!=expectedFingerprint)throw new DbUpdateConcurrencyException("Consulta mostrada cambió/caducó.");var saved=savedId.HasValue?v.History.SingleOrDefault(e=>e.Entry.Id==savedId):null;if(savedId.HasValue&&saved==null)throw new DocumentWorkflowException("Cálculo conservado no localizado.");var r=saved==null?v.Preview:Result(saved.Entry);var emission=Guid.NewGuid();
        var sections=new List<ControlledRecordSection>{new("I-09 PROVISIONAL","Cobertura por actividad, no personas / actividades",new ControlledRecordField[]{new("Identificación",$"Centro {v.Source.Laboratory}; emisor {DocumentControlSupport.Name(actor)} ({actor.Id}); emisión UTC {Now:O}; corte de lectura FIJADO {r.CapturedUtc:O}\nFuente actual {v.SourceFingerprint}; huella consulta {fp}"),new("Resultado",Summary(r),true),new("Límites",Scope),new("Tipo de copia",saved==null?"Consulta previa sin contraste guardado: no aprueba cobertura ni muestra tasa favorable automática.":$"Cálculo FIJADO {saved.Entry.Id}; firma REAL {saved.Entry.RecordedUtc:O}, {saved.Entry.RecordedByName} ({saved.Entry.RecordedByUserId}); motivo {saved.Entry.Reason}\nFuente fijada {saved.Entry.SourceFingerprint}; fuente coincide {Yes(saved.SourceMatches)}; reglas coinciden {Yes(saved.RulesMatch)}. Sin recalcular ni recertificar disponibilidad/evidencia actual.",true)})};
        var rules=r.Rules;sections.Add(new("REGLAS FIJADAS",rules.Version,new ControlledRecordField[]{new("Versión y especificación",$"{rules.Version}; {rules.Specification}; SHA-256 {rules.SourceSha256}"),new("Numerador y denominador",rules.Formula,true),new("Pertenencia",rules.Membership,true),new("Personas y requisitos",rules.People,true),new("Tiempo",rules.Timing,true),new("Publicación",rules.Publication,true)}));
        if(saved!=null){var f=Review(saved.Entry);var e=JsonSerializer.Deserialize<CapaCoverageEvidence>(saved.Entry.EvidenceJson)!;sections.Add(new("CONTRASTE FIJADO","Declaración, no aprobación institucional",new ControlledRecordField[]{new("Maestro",$"Contraste declarado {Yes(f.MasterCompared)}; {f.MasterScopeAndLimits}",true),new("Omisiones/retiradas/cambios",f.OmissionsAndChanges,true),new("Evidencia FIJADA",$"{e.DocCode} · {e.Title}; versión {e.VersionLabel}; ID {e.Id}; SHA-256 {e.Sha256}. No recertifica vigencia/archivo actual.")}));}
        foreach(var row in r.Activities){var fields=new List<ControlledRecordField>{new("Cobertura y brechas",Describe(row),true)};if(saved!=null){var f=Review(saved.Entry).Activities.Single(c=>c.ActivityId==row.Source.Id);fields.Add(new("Contraste FIJADO",$"Declarado {Yes(f.SourceCompared)}; {f.AssessmentAndActions}",true));}foreach(var person in row.Source.People)fields.Add(new("Evidencia nominal · "+person.Name,$"Perfil {person.StaffId}; cuenta {person.UserId}; candidato nominal {Yes(person.NominalEvidence)}, no disponibilidad real\n{string.Join("\n",person.Details)}",true));sections.Add(new(row.Source.Code,row.Source.Name,fields));}
        var report=new ControlledRecordReport(v.Source.Laboratory,"I09-TEC / "+emission.ToString("N")[..12],"I-09: cobertura crítica provisional","No aprobado; no autorización clínica",r.Rules.Version,emission.ToString("N"),sections);var bytes=renderer.Render(report);
        await using(var db=await contexts.CreateDbContextAsync()){await using var tx=await db.Database.BeginTransactionAsync();var current=await CriticalActivityService.Require(db,p,x=>x.CanPrint,true);if(Fingerprint(await Read(db,p))!=fp)throw new DbUpdateConcurrencyException("Fuente/elegibilidad/historia cambió durante PDF.");DocumentControlSupport.Audit(db,current.Id,DocumentControlSupport.Name(current),"EXPORT_I09_DRAFT_CALCULATION_PDF","I09DraftExport",emission,$"Cálculo {savedId}; consulta {fp}; SHA-256 PDF {Convert.ToHexString(SHA256.HashData(bytes))}");await db.SaveChangesAsync();await tx.CommitAsync();}
        return new(bytes,$"I09_provisional_{r.CapturedUtc:yyyyMMddHHmmss}_{emission:N}.pdf",report);
    }
}

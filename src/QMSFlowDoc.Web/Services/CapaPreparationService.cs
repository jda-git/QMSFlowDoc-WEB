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

public sealed record CapaPreparationRow(CapaFollowupRow Followup,DateTime? ImplementationDate,DateTime? VerificationDate,DateTime? ImplementationRecordedUtc,DateTime? VerificationRecordedUtc,CapaEffectivenessResult? Result,bool? ImplementationDateWithinOriginal,bool? VerificationDateWithinOriginal,bool FavourableCurrent,IReadOnlyList<string> Warnings);
public sealed record CapaPreparationView(CapaFollowupView Followup,CapaCoverageView Coverage,IReadOnlyList<CapaPreparationRow> Rows,IReadOnlyList<string> Limitations)
{
    public int InPeriod=>Rows.Count(r=>r.Followup.Group=="Objetivo original en el periodo");
    public int EarlierPending=>Rows.Count(r=>r.Followup.Group=="Anteriores al periodo"&&r.Followup.NeedsAttention);
    public int WithoutOriginal=>Rows.Count(r=>!r.Followup.Card.State.OriginalFinal.HasValue);
    public int PendingRecurrenceReview=>Rows.Count(r=>r.Followup.Card.NeedsRecurrenceReview);
    public bool LocalInventoryDeclarationMatches=>Coverage.Current.IncludeArchived&&Coverage.Active!=null&&Coverage.ActiveMatchesSource&&CapaCoverageService.Form(Coverage.Active).Conclusion==CapaCoverageConclusion.LOCAL_INVENTORY_RECONCILED;
}
public sealed record CapaPreparationPdf(byte[] Bytes,string FileName,ControlledRecordReport Report);

/// <summary>Evidence components only. No numerator, validated denominator, percentage or closure inference.</summary>
public sealed class CapaPreparationService(CapaPlanService plans,CapaCoverageService coverage,IDbContextFactory<QmsDbContext> contexts,IQualityPdfRenderer renderer)
{
    public const string Version="1.0-preparacion-I08";
    public const string Scope="Preparación documental de I-08, no resultado calculado ni aprobación institucional. Consulta de la situación ACTUAL, no reconstrucción a fin del periodo. Los recuentos describen filas locales y no constituyen numerador ni denominador validados. CompletedAt es implantación, no fecha de cierre; tampoco se imputa el cierre de la NC a cada CAPA. Fechas declaradas, fecha de registro y estado actual se muestran por separado. Una fecha declarada dentro del plazo no prueba por sí sola que se hubiera cerrado con eficacia en ese momento. El inventario conciliado es una declaración local, no exhaustividad institucional. No se generan porcentajes, metas, decisiones ni cambios en CAPA/NC.";
    private static DateTime LocalDate(DateTime utc)=>TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc,DateTimeKind.Utc),TimeZoneInfo.FindSystemTimeZoneById("Europe/Madrid")).Date;
    private static bool? Within(DateTime? date,DateTime? original)=>date.HasValue&&original.HasValue?date.Value.Date<=original.Value.Date:null;
    public static CapaPreparationView Build(CapaPlanView source,CapaCoverageView inventory,DateTime from,DateTime to)
    {
        var expected=CapaCoverageService.Capture(source,from,to);
        if(expected.Fingerprint!=inventory.Current.Fingerprint||expected.LocalDay!=inventory.Current.LocalDay)throw new DbUpdateConcurrencyException("La consulta CAPA y la revisión del inventario no comparten fuente/fecha de corte.");
        var followup=CapaFollowupService.Build(source,expected.From,expected.To);
        var rows=followup.Rows.Select(r=>
        {
            var c=r.Card;var i=c.State.Implementation;var v=c.State.Verification;var implementation=i==null?null:CapaPlanService.Form(i);var verification=v==null?null:CapaPlanService.Form(v);var original=c.State.OriginalFinal;
            var warnings=new List<string>();
            if(!original.HasValue)warnings.Add("Sin objetivo original contrastado: no puede asignarse al periodo por DueDate.");
            if(!c.SourceMatches)warnings.Add("El ámbito del plan no coincide con la ficha actual.");
            if(implementation?.ImplementationDate==null)warnings.Add("Sin implantación estructurada; CompletedAt heredado no la sustituye.");
            if(verification?.VerificationDate==null)warnings.Add("Sin fecha de verificación estructurada.");
            if(verification?.EffectivenessResult!=CapaEffectivenessResult.EFFECTIVE)warnings.Add("Sin resultado actual de eficacia favorable acreditado en el control.");
            if(c.NeedsRecurrenceReview)warnings.Add("Recurrencias vinculadas pendientes de nueva valoración específica.");
            if(!c.PrimaryCurrent)warnings.Add("Ficha principal sin conciliación actual con el control.");
            if(c.SourceStatus!=CAPAStatus.VERIFIED)warnings.Add("La ficha principal no está VERIFIED; no se homologa por texto o fecha.");
            if(c.Archived)warnings.Add("Caso archivado: visible, no excluido automáticamente; valorar procedencia y custodia.");
            if(c.SourceStatus==CAPAStatus.CANCELLED)warnings.Add("Cancelada: no se excluye automáticamente de una futura población institucional.");
            if(original.HasValue&&c.State.Plan is{}plan&&LocalDate(plan.RecordedUtc)>original.Value.Date)warnings.Add("Plan/original registrado después del objetivo: contrastar su fuente contemporánea antes de asignar una población histórica.");
            if(Within(implementation?.ImplementationDate,original)==false)warnings.Add("Fecha declarada de implantación posterior al objetivo original.");
            if(Within(verification?.VerificationDate,original)==false)warnings.Add("Fecha declarada de verificación posterior al objetivo original; la prórroga no altera esta comparación.");
            if(original.HasValue&&i!=null&&LocalDate(i.RecordedUtc)>original.Value.Date)warnings.Add("Implantación registrada después del objetivo original: contrastar evidencia contemporánea.");
            if(original.HasValue&&v!=null&&LocalDate(v.RecordedUtc)>original.Value.Date)warnings.Add("Verificación registrada después del objetivo original: no acredita por sí sola situación histórica en plazo.");
            return new CapaPreparationRow(r,implementation?.ImplementationDate?.Date,verification?.VerificationDate?.Date,i?.RecordedUtc,v?.RecordedUtc,verification?.EffectivenessResult,Within(implementation?.ImplementationDate,original),Within(verification?.VerificationDate,original),!r.NeedsAttention,warnings.AsReadOnly());
        }).ToArray();
        var limits=new List<string>{"Pendiente validación institucional de la fuente/definición de cierre CAPA y de la población completa; no se infiere cierre desde implantación, VERIFIED o cierre de NC.","No se reconstruye el estado a fin del periodo: pueden existir altas, verificaciones, conciliaciones y recurrencias registradas posteriormente."};
        if(expected.To>=source.LocalDay.Date)limits.Add("El periodo consultado no ha terminado al corte local actual; no es un resultado de periodo cerrado.");
        if(!source.IncludeArchived)limits.Add("Archivo oculto: la consulta es parcial y no acredita ausencia de casos archivados.");
        if(inventory.Active==null)limits.Add("Sin revisión activa del inventario para este periodo y ámbito; una retirada no reactiva otra anterior.");
        else{if(CapaCoverageService.Form(inventory.Active).Conclusion!=CapaCoverageConclusion.LOCAL_INVENTORY_RECONCILED)limits.Add("La última revisión declara brechas, no conciliación local del inventario.");if(!inventory.ActiveMatchesSource)limits.Add("El inventario cambió después de la revisión: requiere nuevo cotejo, no reutilizar la declaración anterior.");}
        if(rows.Any(r=>!r.Followup.Card.State.OriginalFinal.HasValue))limits.Add("Existen casos sin original contrastado: el reparto por periodos es incompleto y no puede resolverse usando DueDate.");
        if(rows.Length==0)limits.Add("Cero filas visibles no demuestra ausencia de actividad del laboratorio.");
        return new(followup,inventory,rows,limits.AsReadOnly());
    }
    public static string Comparison(bool? value)=>value.HasValue?(value.Value?"Sí, fecha declarada":"No, posterior al original"):"No evaluable: falta fecha u original";
    public static string Describe(CapaPreparationRow row)=>CapaFollowupService.Describe(row.Followup)+$"\nAlta del plan/original en registro UTC {row.Followup.Card.State.Plan?.RecordedUtc.ToString("O")??"No consta"}\nImplantación declarada {CapaPlanService.Date(row.ImplementationDate)}; registro UTC {row.ImplementationRecordedUtc?.ToString("O")??"No consta"}\nVerificación declarada {CapaPlanService.Date(row.VerificationDate)}; registro UTC {row.VerificationRecordedUtc?.ToString("O")??"No consta"}\nImplantación declarada dentro del objetivo original: {Comparison(row.ImplementationDateWithinOriginal)}\nVerificación declarada dentro del objetivo original: {Comparison(row.VerificationDateWithinOriginal)}\nResultado del control: {CapaPlanService.Result(row.Result)}; documentación favorable ACTUAL: {(row.FavourableCurrent?"Sí según controles locales; no equivale a cierre en plazo":"No / pendiente")}\nRevisar: {(row.Warnings.Count==0?"Sin aviso específico en estos controles; siguen vigentes los límites institucionales":string.Join("\n",row.Warnings))}";
    public static string Fingerprint(CapaPreparationView v)=>Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new{Version,v.Coverage.Current.Fingerprint,v.Followup.Source.LocalDay,v.Coverage.RecordId,v.Coverage.Token,Active=v.Coverage.Active?.Id,v.Coverage.ActiveMatchesSource,Rows=v.Rows.Select(Describe).ToArray(),v.Limitations})));
    private static async Task<ApplicationUser> Require(QmsDbContext db,ClaimsPrincipal p,bool print,bool archived)
    {
        if(p.Identity?.IsAuthenticated!=true||!Guid.TryParse(p.FindFirstValue(ClaimTypes.NameIdentifier),out var id))throw new UnauthorizedAccessException("Identifíquese.");
        var u=await DocumentControlSupport.PermissionAsync(db,id,"Quality",x=>print?x.CanPrint:x.CanRead);await DocumentControlSupport.PermissionAsync(db,id,"Documents",x=>print?x.CanPrint:x.CanRead);
        if(u.LockoutEnabled&&u.LockoutEnd>DateTimeOffset.UtcNow)throw new UnauthorizedAccessException("Cuenta bloqueada.");
        if(archived&&!await(from m in db.UserRoles join r in db.Roles on m.RoleId equals r.Id where m.UserId==id&&r.Name=="Administrador" select r.Id).AnyAsync())throw new UnauthorizedAccessException("Archivo solo para administrador.");return u;
    }
    private Task<CapaPreparationView> Read(QmsDbContext db,ClaimsPrincipal p,DateTime from,DateTime to,bool archived)=>ReadInTransactionAsync(db,p,from,to,archived);
    internal async Task<CapaPreparationView> ReadInTransactionAsync(QmsDbContext db,ClaimsPrincipal p,DateTime from,DateTime to,bool archived)
    {
        var source=await plans.ReadInTransactionAsync(db,p,archived);var inventory=await coverage.ReadInTransactionAsync(db,p,from,to,archived,source);return Build(source,inventory,from,to);
    }
    public async Task<CapaPreparationView> ReadAsync(ClaimsPrincipal p,DateTime from,DateTime to,bool archived=false)
    {
        await using var db=await contexts.CreateDbContextAsync();await using var tx=await db.Database.BeginTransactionAsync();var view=await Read(db,p,from,to,archived);await tx.CommitAsync();await using(var fresh=await contexts.CreateDbContextAsync())await Require(fresh,p,false,archived);return view;
    }
    public async Task<CapaPreparationPdf> ExportAsync(ClaimsPrincipal p,DateTime from,DateTime to,bool archived=false,string? expectedFingerprint=null)
    {
        ApplicationUser actor;CapaPreparationView view;
        await using(var db=await contexts.CreateDbContextAsync()){await using var tx=await db.Database.BeginTransactionAsync();actor=await Require(db,p,true,archived);view=await Read(db,p,from,to,archived);await tx.CommitAsync();}
        var fingerprint=Fingerprint(view);if(expectedFingerprint!=null&&expectedFingerprint!=fingerprint)throw new DbUpdateConcurrencyException("Cambió la consulta mostrada; vuelva a consultar.");var emission=Guid.NewGuid();var s=view.Followup.Source;var cov=view.Coverage;
        var fields=new List<ControlledRecordField>{new("Identificación",$"Centro {s.Laboratory}; emisor {DocumentControlSupport.Name(actor)} ({actor.Id})\nCaptura {s.CaptureUtc:O}; corte local actual {s.LocalDay:dd/MM/yyyy}\nPeriodo de objetivos {view.Followup.From:dd/MM/yyyy} a {view.Followup.To:dd/MM/yyyy}; archivo {(archived?"incluido":"oculto")}\nConsulta SHA-256 {fingerprint}"),new("Reglas y límites",Scope),new("Recuentos de filas, no indicador",$"Original en periodo {view.InPeriod}; anteriores con atención {view.EarlierPending}; sin original {view.WithoutOriginal}; recurrencias pendientes de valorar {view.PendingRecurrenceReview}. Sin numerador, denominador validado ni porcentaje."),new("Revisión del inventario",cov.Active==null?"No hay revisión activa de este periodo y ámbito.":$"Entrada {cov.Active.Id}; registro {cov.Active.RecordedUtc:O}; {cov.Active.RecordedByName}\n{CapaCoverageService.Conclusion(CapaCoverageService.Form(cov.Active).Conclusion)}\nFuente {(cov.ActiveMatchesSource?"coincidente":"modificada")}; declaración local con archivo incluido y coincidente {(view.LocalInventoryDeclarationMatches?"Sí, no equivale a aprobación institucional":"No")}\n{CapaCoverageService.DescribeEvidence(cov.Active)}"),new("Pendiente de resolución",string.Join("\n",view.Limitations))};
        var sections=new List<ControlledRecordSection>{new("PREPARACIÓN","Componentes documentales, no resultado I-08",fields)};
        foreach(var group in new[]{"Anteriores al periodo","Objetivo original en el periodo","Sin original contrastado","Posteriores al periodo"})sections.Add(new("GRUPO",group,view.Rows.Where(r=>r.Followup.Group==group).Select(r=>new ControlledRecordField($"CAPA {r.Followup.Card.CapaId} · {r.Followup.Card.NCTitle}",Describe(r),true)).DefaultIfEmpty(new("Sin filas visibles","No acredita ausencia de casos institucionales.")).ToArray()));
        var report=new ControlledRecordReport(s.Laboratory,"CAPA-PREP / "+emission.ToString("N")[..12],"Preparación documental de I-08","No calculado / pendiente de validación",Version,emission.ToString("N"),sections);var bytes=renderer.Render(report);
        await using(var db=await contexts.CreateDbContextAsync()){await using var tx=await db.Database.BeginTransactionAsync();var current=await Require(db,p,true,archived);var check=await Read(db,p,from,to,archived);if(Fingerprint(check)!=fingerprint)throw new DbUpdateConcurrencyException("Cambió la fuente o revisión durante la exportación.");DocumentControlSupport.Audit(db,current.Id,DocumentControlSupport.Name(current),"EXPORT_CAPA_PREPARATION_PDF","CapaPreparation",emission,$"Consulta {fingerprint}; captura {s.CaptureUtc:O}; SHA-256 PDF {Convert.ToHexString(SHA256.HashData(bytes))}");await db.SaveChangesAsync();await tx.CommitAsync();}
        return new(bytes,$"CAPA_preparacion_I08_{view.Followup.From:yyyyMMdd}_{view.Followup.To:yyyyMMdd}.pdf",report);
    }
}

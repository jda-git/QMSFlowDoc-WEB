using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using QMSFlowDoc.Application.Services.Documents;
using QMSFlowDoc.Domain.Entities;
using QMSFlowDoc.Domain.Identity;
using QMSFlowDoc.Infrastructure.Auditing;
using QMSFlowDoc.Infrastructure.Persistence;
using QMSFlowDoc.Infrastructure.Services.Documents;

namespace QMSFlowDoc.Web.Services;

public sealed record MiniLisReceiptView(string Laboratory,IReadOnlyList<MiniLisPackageReceipt> Receipts,bool CanInspect,bool CanPrint,string Fingerprint);
public sealed record MiniLisPreview(Guid TicketId,DateTime ExpiresUtc,MiniLisPackage Package,bool DuplicateKnown,IReadOnlyList<Guid> OverlappingReceipts,string ViewFingerprint);
public sealed record MiniLisPdf(byte[] Bytes,string FileName,ControlledRecordReport Report);

public sealed class MiniLisPackageService(IDbContextFactory<QmsDbContext> contexts,UserManager<ApplicationUser> users,MiniLisPackageParser parser,TimeProvider clock,IAuditIntegrityKeyProvider keys,IQualityPdfRenderer renderer)
{
    private sealed record Ticket(Guid Id,Guid Actor,DateTime ExpiresUtc,string PackageJson);
    private Ticket? ticket;
    private static readonly SemaphoreSlim ParserSlots=new(1,1);
    private DateTime Now=>clock.GetUtcNow().UtcDateTime;
    private static string Json<T>(T value)=>JsonSerializer.Serialize(value);
    private static string Hash<T>(T value)=>Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(value)));
    public static MiniLisPackage Package(MiniLisPackageReceipt e)=>JsonSerializer.Deserialize<MiniLisPackage>(e.PackageJson)??throw new DocumentWorkflowException("Recibo no interpretable.");
    private static string Stamp(MiniLisPackageReceipt e)=>Json(new {e.Id,FromTicks=e.From.Ticks,ToTicks=e.To.Ticks,SourceTicks=e.SourceGeneratedUtc.Ticks,e.ParserVersion,e.PackageFingerprint,e.PackageJson,e.Reason,RecordedTicks=e.RecordedUtc.Ticks,e.RecordedByUserId,e.RecordedByName});
    private static async Task<bool> Has(QmsDbContext db,ClaimsPrincipal p,Func<RolePermission,bool> allow,bool print=false)
    {
        try{await CapaPlanService.Require(db,p,allow,print);return true;}catch(DocumentWorkflowException){return false;}catch(UnauthorizedAccessException){return false;}
    }
    private async Task<List<MiniLisPackageReceipt>> History(QmsDbContext db)
    {
        var rows=await db.MiniLisPackageReceipts.AsNoTracking().OrderByDescending(e=>e.RecordedUtc).ThenBy(e=>e.Id).ToListAsync();
        var logs=await db.AuditLogs.AsNoTracking().Where(a=>a.Action=="CREATE_MINILIS_TECHNICAL_RECEIPT"&&a.EntityType==nameof(MiniLisPackageReceipt)).ToListAsync();
        if(rows.Count==0&&logs.Count==0&&!await db.AuditLogs.AnyAsync())return rows;
        var chain=await AuditChainIntegrityService.VerifyAsync(db,keys);
        if(!chain.IsValid||!chain.UsesAuthenticatedSequence||rows.Count!=logs.Count)throw new DocumentWorkflowException("Historia de recibos MiniLIS no autenticable.");
        foreach(var e in rows)
        {
            if(logs.Count(a=>a.EntityId==e.Id&&a.UserId==e.RecordedByUserId&&a.Reason==Stamp(e))!=1)throw new DocumentWorkflowException("Recibo MiniLIS distinto de su auditoría.");
            var data=Package(e);if(data.From!=e.From||data.To!=e.To||data.GeneratedUtc!=e.SourceGeneratedUtc||data.ParserVersion!=e.ParserVersion||data.PackageFingerprint!=e.PackageFingerprint)throw new DocumentWorkflowException("Identidad de recibo incoherente.");
        }
        return rows;
    }
    internal async Task<MiniLisReceiptView> Read(QmsDbContext db,ClaimsPrincipal p)
    {
        await CapaPlanService.Require(db,p,x=>x.CanRead);var rows=await History(db);
        var lab=await db.SystemSettings.AsNoTracking().Where(s=>s.Key=="Laboratory.OrganizationName").Select(s=>s.Value).FirstOrDefaultAsync()??"QMSFlowDoc";
        return new(lab,rows,await Has(db,p,x=>x.CanEdit),await Has(db,p,x=>x.CanPrint,true),Hash(new{MiniLisPackageParser.Version,MiniLisPackageParser.Scope,lab,rows}));
    }
    public async Task<MiniLisReceiptView> ReadAsync(ClaimsPrincipal p)
    {
        await using var db=await contexts.CreateDbContextAsync();await using var tx=await db.Database.BeginTransactionAsync();var view=await Read(db,p);await tx.CommitAsync();
        await using var current=await contexts.CreateDbContextAsync();await CapaPlanService.Require(current,p,x=>x.CanRead);return view;
    }
    public async Task RequireInspectionAsync(ClaimsPrincipal p)
    {
        await using var db=await contexts.CreateDbContextAsync();await CapaPlanService.Require(db,p,x=>x.CanEdit);
    }
    public void ClearPreview()=>ticket=null;
    public async Task<MiniLisPreview> InspectAsync(ClaimsPrincipal p,IReadOnlyList<MiniLisUpload> uploads,CancellationToken ct=default)
    {
        ticket=null;Guid actor;
        await using(var db=await contexts.CreateDbContextAsync())actor=(await CapaPlanService.Require(db,p,x=>x.CanEdit)).Id;
        if(!await ParserSlots.WaitAsync(0,ct))throw new DocumentWorkflowException("El lector está ocupado. Reintente cuando termine la otra lectura.");
        MiniLisPackage data;try{data=await Task.Run(()=>parser.Inspect(uploads),ct);}finally{ParserSlots.Release();}
        await using(var db=await contexts.CreateDbContextAsync())if((await CapaPlanService.Require(db,p,x=>x.CanEdit)).Id!=actor)throw new UnauthorizedAccessException("La cuenta cambió durante la lectura.");var view=await ReadAsync(p);
        if(data.GeneratedUtc>Now.AddMinutes(5))data=data with{Issues=data.Issues.Append(new MiniLisIssue("FUTURE_GENERATION","La generación declarada es posterior al reloj actual. Revisar origen/reloj; no se corrige automáticamente.")).ToArray()};
        var cache=new Ticket(Guid.NewGuid(),actor,Now.AddMinutes(15),Json(data));ticket=cache;
        return new(cache.Id,cache.ExpiresUtc,JsonSerializer.Deserialize<MiniLisPackage>(cache.PackageJson)!,view.Receipts.Any(e=>e.PackageFingerprint==data.PackageFingerprint&&e.ParserVersion==data.ParserVersion),view.Receipts.Where(e=>e.From<=data.To&&e.To>=data.From).Select(e=>e.Id).ToArray(),view.Fingerprint);
    }
    private Ticket GetTicket(Guid id,Guid actor)
    {
        var cache=ticket;
        if(cache==null||cache.Id!=id||cache.Actor!=actor||Now>=cache.ExpiresUtc)throw new DocumentWorkflowException("Vista previa inexistente, sustituida, de otra cuenta o caducada. Vuelva a seleccionar el paquete.");
        return cache;
    }
    public async Task SaveAsync(ClaimsPrincipal p,Guid ticketId,string expectedViewFingerprint,string password,string reason)
    {
        DocumentReviewPolicy.Required(reason,"motivo del recibo (sin identificadores ni datos clínicos)",2000);
        await using var db=await contexts.CreateDbContextAsync();var actor=await CapaPlanService.Require(db,p,x=>x.CanEdit);
        var cache=GetTicket(ticketId,actor.Id);await DocumentControlSupport.ConfirmAsync(db,users,actor.Id,password);
        await using var tx=await db.Database.BeginTransactionAsync();actor=await CapaPlanService.Require(db,p,x=>x.CanEdit);GetTicket(ticketId,actor.Id);
        var view=await Read(db,p);if(view.Fingerprint!=expectedViewFingerprint)throw new DbUpdateConcurrencyException("Historial del recibo cambió; revise de nuevo antes de guardar.");
        GetTicket(ticketId,actor.Id);var data=JsonSerializer.Deserialize<MiniLisPackage>(cache.PackageJson)!;
        if(view.Receipts.Any(e=>e.PackageFingerprint==data.PackageFingerprint&&e.ParserVersion==data.ParserVersion))throw new DocumentWorkflowException("Este mismo paquete ya tiene recibo para esta versión del lector. No se duplica ni se reemplaza.");
        var e=new MiniLisPackageReceipt {Id=Guid.NewGuid(),From=data.From,To=data.To,SourceGeneratedUtc=data.GeneratedUtc,ParserVersion=data.ParserVersion,PackageFingerprint=data.PackageFingerprint,PackageJson=cache.PackageJson,Reason=reason,RecordedUtc=Now,RecordedByUserId=actor.Id,RecordedByName=DocumentControlSupport.Name(actor)};
        db.MiniLisPackageReceipts.Add(e);DocumentControlSupport.Audit(db,actor.Id,e.RecordedByName,"CREATE_MINILIS_TECHNICAL_RECEIPT",nameof(MiniLisPackageReceipt),e.Id,Stamp(e));
        try{await db.SaveChangesAsync();await tx.CommitAsync();}
        catch(DbUpdateException ex)when(ex.InnerException is SqliteException{SqliteErrorCode:19}){throw new DbUpdateConcurrencyException("El paquete ya fue registrado o el historial cambió. Actualice antes de continuar.");}
        ticket=null;
    }
    private static ControlledRecordReport Report(MiniLisPackage data,MiniLisReceiptView view,ApplicationUser actor,Guid emission,DateTime issued,MiniLisPackageReceipt? saved,IReadOnlyList<Guid> overlaps)
    {
        return new(view.Laboratory,"MLIS / "+emission.ToString("N")[..12],"MiniLIS - Recibo técnico de paquete","NO importa ni aprueba indicadores",data.ParserVersion,emission.ToString("N"),new[]
        {
            new ControlledRecordSection("RECIBO","Intervalo de origen, no mes obligatorio",new ControlledRecordField[]{
                new("Identificación",$"Centro {view.Laboratory}; emisor {DocumentControlSupport.Name(actor)} ({actor.Id}); emisión UTC {issued:O}\nPeriodo declarado {data.From:dd/MM/yyyy} a {data.To:dd/MM/yyyy}; generación UTC {data.GeneratedUtc:O}; MiniLIS {data.SourceVersion}; lector fijado {data.ParserVersion}\nPaquete {data.PackageFingerprint}; consulta {view.Fingerprint}"),
                new("Tipo de copia",saved==null?"Vista previa sin recibo firmado. Ticket efímero; originales/filas NO conservados.":$"Recibo FIJADO {saved.Id}; firma REAL {saved.RecordedUtc:O}, {saved.RecordedByName} ({saved.RecordedByUserId}); motivo {saved.Reason}. No recertifica originales ni cambia indicadores."),
                new("Alcance y privacidad FIJADOS",data.SourceScope,true),new("Solapamientos observados",overlaps.Count==0?"No hay otros recibos con fechas solapadas. No demuestra población completa.":$"Otros recibos solapados: {string.Join(", ",overlaps)}. No sumar resultados ni excluir otro automáticamente.")}),
            new ControlledRecordSection("CIFRAS DECLARADAS","Datos presentes, ausentes y unidades separados",new ControlledRecordField[]{
                new("Duraciones declaradas (horas)",MetricGroup(data,"h"),true),
                new("Proporciones declaradas (porcentaje y recuentos)",MetricGroup(data,"%"),true),
                new("Actividad declarada (unidades diferentes)",MetricGroup(data,"recuento"),true),
                new("Trazabilidad y accesos observados (solo agregados)",$"Trazabilidad: filas {data.Trace.Rows}; claves distintas observadas {data.Trace.UniqueSamples}; con adquisición {data.Trace.Acquired}; con validación {data.Trace.Validated}; relaciones muestra-panel {data.Trace.PanelLinks}; diferidos {data.Trace.Deferred}.\nFechas sin sufijo de zona {data.Trace.UnzonedTimestamps}; filas con hitos ausentes/invertidos {data.Trace.TemporalOrderIssues}. Sin recalcular TAT o denominadores institucionales.\nAccesos: eventos {data.Access.Rows}; contextos no vacíos {data.Access.NonemptyContexts}; con marcas identificativas {data.Access.ClinicalMarkerContexts}. Contenido, entidades, actores y claves descartados, NO reproducidos.",true)}),
            new ControlledRecordSection("HUELLAS FIJADAS","Coherencia con índice; no firma ni anclaje externo",data.Files.Select(f=>new ControlledRecordField(f.Name+(f.ListedHashMatches?" (coincide con manifiesto)":" (índice; huella propia)"),$"{f.Bytes} bytes; SHA-256 {f.Sha256}",true)).ToArray()),
            new ControlledRecordSection("BRECHAS FIJADAS","Sin habilitación de custodia bruta/importación",data.Issues.Select(i=>new ControlledRecordField(i.Code,i.Message,true)).ToArray())
        });
    }
    private static string MetricGroup(MiniLisPackage data,string unit)=>string.Join("\n\n",data.Metrics.Where(m=>m.Unit==unit).Select(m=>m.Code+" - "+m.Name+"\n"+MiniLisPackageParser.MetricText(m)));
    public async Task<MiniLisPdf> ExportAsync(ClaimsPrincipal p,string expectedViewFingerprint,Guid? savedId=null,Guid? ticketId=null)
    {
        if(savedId.HasValue==ticketId.HasValue)throw new DocumentWorkflowException("Seleccione un recibo o una vista previa, no ambos.");
        ApplicationUser actor;await using(var db=await contexts.CreateDbContextAsync())actor=await CapaPlanService.Require(db,p,x=>x.CanPrint,true);
        var view=await ReadAsync(p);if(view.Fingerprint!=expectedViewFingerprint)throw new DbUpdateConcurrencyException("La consulta mostrada cambió.");
        var saved=savedId.HasValue?view.Receipts.SingleOrDefault(e=>e.Id==savedId):null;
        if(savedId.HasValue&&saved==null)throw new DocumentWorkflowException("Recibo no localizado.");
        var data=saved!=null?Package(saved):JsonSerializer.Deserialize<MiniLisPackage>(GetTicket(ticketId!.Value,actor.Id).PackageJson)!;
        var emission=Guid.NewGuid();var overlaps=view.Receipts.Where(e=>e.Id!=savedId&&e.From<=data.To&&e.To>=data.From).Select(e=>e.Id).ToArray();
        var report=Report(data,view,actor,emission,Now,saved,overlaps);var bytes=renderer.Render(report);
        await using(var db=await contexts.CreateDbContextAsync())
        {
            await using var tx=await db.Database.BeginTransactionAsync();var current=await CapaPlanService.Require(db,p,x=>x.CanPrint,true);
            if((await Read(db,p)).Fingerprint!=view.Fingerprint)throw new DbUpdateConcurrencyException("Historia cambió durante PDF.");
            if(ticketId.HasValue)GetTicket(ticketId.Value,current.Id);
            DocumentControlSupport.Audit(db,current.Id,DocumentControlSupport.Name(current),"EXPORT_MINILIS_TECHNICAL_RECEIPT_PDF","MiniLisReceiptExport",emission,$"Recibo {savedId}; paquete {data.PackageFingerprint}; consulta {view.Fingerprint}; SHA-256 PDF {Convert.ToHexString(SHA256.HashData(bytes))}");await db.SaveChangesAsync();await tx.CommitAsync();
        }
        return new(bytes,$"MiniLIS_recibo_{data.From:yyyyMMdd}_{data.To:yyyyMMdd}_{emission:N}.pdf",report);
    }
}

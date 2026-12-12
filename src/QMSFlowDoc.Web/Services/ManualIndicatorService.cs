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

public sealed record ManualIndicatorCard(Guid RecordId,string ScopeKey,Guid Token,ManualIndicatorEntry? Active,IReadOnlyList<string> Gaps,IReadOnlyList<Guid> OverlappingRecords,IReadOnlyList<ManualIndicatorEntry> History);
public sealed record ManualIndicatorView(string Laboratory,DateTime CaptureUtc,IReadOnlyList<ManualIndicatorCard> Cards,SourceContractView Sources,bool CanRecord,bool CanWithdraw,bool CanPrint,string Fingerprint);
public sealed record ManualIndicatorPdf(byte[] Bytes,string FileName,ControlledRecordReport Report);

public sealed class ManualIndicatorService(IDbContextFactory<QmsDbContext> contexts,UserManager<ApplicationUser> users,IndicatorSourceContractService sources,TimeProvider clock,IAuditIntegrityKeyProvider keys,IQualityPdfRenderer renderer)
{
    private DateTime Now=>clock.GetUtcNow().UtcDateTime;
    private static string Json<T>(T v)=>JsonSerializer.Serialize(v);
    private static string Hash<T>(T v)=>Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(v)));
    public static ManualIndicatorForm Form(ManualIndicatorEntry e)=>JsonSerializer.Deserialize<ManualIndicatorForm>(e.FormJson)??throw new DocumentWorkflowException("Registro manual no interpretable.");
    public static ManualIndicatorResult Result(ManualIndicatorEntry e)=>JsonSerializer.Deserialize<ManualIndicatorResult>(e.ResultJson)??throw new DocumentWorkflowException("Resultado manual no interpretable.");
    private static string Stamp(ManualIndicatorEntry e)=>Json(new{e.Id,e.RecordId,e.ScopeKey,e.Code,e.Sequence,e.PreviousEntryId,e.Kind,e.RulesVersion,e.RulesJson,e.FormJson,e.ResultJson,e.ContractJson,e.EvidenceJson,e.Reason,Ticks=e.RecordedUtc.Ticks,e.RecordedByUserId,e.RecordedByName});
    private async Task<List<ManualIndicatorEntry>> History(QmsDbContext db)
    {
        var rows=await db.ManualIndicatorEntries.AsNoTracking().ToListAsync();
        var logs=await db.AuditLogs.AsNoTracking().Where(a=>a.Action=="APPEND_MANUAL_INDICATOR"&&a.EntityType==nameof(ManualIndicatorEntry)).ToListAsync();
        if(rows.Count==0&&logs.Count==0&&!await db.AuditLogs.AnyAsync())return rows;
        var integrity=await AuditChainIntegrityService.VerifyAsync(db,keys);
        if(!integrity.IsValid||!integrity.UsesAuthenticatedSequence||rows.Count!=logs.Count)throw new DocumentWorkflowException("Historia manual no autenticable.");
        foreach(var e in rows)if(logs.Count(a=>a.EntityId==e.Id&&a.UserId==e.RecordedByUserId&&a.Reason==Stamp(e))!=1)throw new DocumentWorkflowException("Registro manual distinto de su auditoría.");
        foreach(var group in rows.GroupBy(e=>e.RecordId))
        {
            var entries=group.OrderBy(e=>e.Sequence).ToArray();var first=entries[0];Guid? previous=null;var seq=0;bool active=false;
            if(first.Id!=group.Key||rows.Any(e=>e.RecordId!=group.Key&&e.ScopeKey==first.ScopeKey))throw new DocumentWorkflowException("Identidad del expediente manual incoherente.");
            foreach(var e in entries)
            {
                var f=Form(e);ManualIndicatorRules.Require(e.Code);
                if(e.Id==Guid.Empty||e.Sequence!=++seq||e.PreviousEntryId!=previous||e.Code!=first.Code||e.Code!=f.Code||e.ScopeKey!=first.ScopeKey||ManualIndicatorRules.ScopeKey(f)!=e.ScopeKey||!Enum.IsDefined(e.Kind))throw new DocumentWorkflowException("Secuencia/ámbito del registro manual incoherente.");
                if(e.Kind==ManualIndicatorKind.WITHDRAWAL&&!active)throw new DocumentWorkflowException("Retirada manual sin datos activos.");
                active=e.Kind==ManualIndicatorKind.CAPTURE;previous=e.Id;
            }
        }
        return rows;
    }
    private async Task<ManualIndicatorView> Read(QmsDbContext db,ClaimsPrincipal p)
    {
        var actor=await CapaPlanService.Require(db,p,x=>x.CanRead);var source=await sources.Read(db,p);var history=await History(db);var cards=new List<ManualIndicatorCard>();
        foreach(var group in history.GroupBy(e=>e.RecordId).OrderBy(g=>g.Key))
        {
            var entries=group.OrderBy(e=>e.Sequence).ToArray();var last=entries[^1];var active=last.Kind==ManualIndicatorKind.CAPTURE?last:null;var gaps=new List<string>();
            if(active==null)gaps.Add("Expediente retirado; no se reactiva una revisión anterior.");
            else
            {
                var f=Form(active);var card=source.Cards.Single(c=>c.Requirement.Code==active.Code);
                if(f.State!=ManualIndicatorDataState.CONTRASTED)gaps.Add("Sin datos contrastados para cálculo local.");
                if(!card.DocumentaryCurrent||card.ActiveEntryId!=f.ContractEntryId||Json(card.History.SingleOrDefault(e=>e.Id==f.ContractEntryId))!=active.ContractJson)gaps.Add("Contrato no vigente/cambiado/sin seleccionar; revisar antes de reutilizar cifras.");
                if(active.RulesVersion!=ManualIndicatorRules.Version||active.RulesJson!=Json(ManualIndicatorRules.Require(active.Code)))gaps.Add("Reglas técnicas cambiadas; nueva revisión explícita, sin recalcular la historia.");
                try{if(Json(await sources.Evidence(db,f.EvidenceVersionId,false))!=active.EvidenceJson)gaps.Add("Metadatos de evidencia cambiados.");}catch(DocumentWorkflowException){gaps.Add("Evidencia no actual/aprobada/en vigor. La consulta no recertifica sus bytes.");}
            }
            var firstForm=Form(entries[0]);
            var overlaps=history.Where(e=>e.Sequence==1&&e.RecordId!=group.Key&&e.Code==last.Code).Where(e=>{var f=Form(e);return f.From<=firstForm.To&&f.To>=firstForm.From;}).Select(e=>e.RecordId).OrderBy(id=>id).ToArray();
            cards.Add(new(group.Key,last.ScopeKey,last.Id,active,gaps,overlaps,entries));
        }
        var fingerprint=Hash(new{ManualIndicatorRules.Version,ManualIndicatorRules.Scope,ManualIndicatorRules.Definitions,Day=CapaIndicatorRules.Day(Now),source.Fingerprint,cards});
        return new(source.Laboratory,Now,cards,source,source.CanRecord,await CapaPlanService.Admin(db,actor.Id),source.CanPrint,fingerprint);
    }
    public async Task<ManualIndicatorView> ReadAsync(ClaimsPrincipal p)
    {
        await using var db=await contexts.CreateDbContextAsync();await using var tx=await db.Database.BeginTransactionAsync();var v=await Read(db,p);await tx.CommitAsync();
        await using var fresh=await contexts.CreateDbContextAsync();await CapaPlanService.Require(fresh,p,x=>x.CanRead);return v;
    }
    public async Task<Guid> RecordAsync(ClaimsPrincipal p,Guid? recordId,Guid? expectedToken,string expectedFingerprint,ManualIndicatorKind kind,ManualIndicatorForm input,string password,string reason)
    {
        if(!Enum.IsDefined(kind))throw new DocumentWorkflowException("Acción manual no admitida.");
        var f=JsonSerializer.Deserialize<ManualIndicatorForm>(Json(input))??throw new DocumentWorkflowException("Formulario manual no interpretable.");
        DocumentReviewPolicy.Required(reason,"motivo de registro/revisión/retirada sin datos identificativos",2000);
        await using var db=await contexts.CreateDbContextAsync();var actor=await CapaPlanService.Require(db,p,x=>x.CanEdit&&x.CanApprove);
        if(kind==ManualIndicatorKind.WITHDRAWAL&&!await CapaPlanService.Admin(db,actor.Id))throw new UnauthorizedAccessException("Solo admin puede retirar un registro manual.");
        await DocumentControlSupport.ConfirmAsync(db,users,actor.Id,password);await using var tx=await db.Database.BeginTransactionAsync();
        var v=await Read(db,p);if(v.Fingerprint!=expectedFingerprint)throw new DbUpdateConcurrencyException("Datos, fuente o evidencia cambiaron. Actualice antes de firmar.");
        var existing=recordId.HasValue?v.Cards.SingleOrDefault(c=>c.RecordId==recordId):null;
        if(recordId.HasValue&&existing==null)throw new DocumentWorkflowException("Expediente manual no localizado.");
        if(existing?.Token!=expectedToken)throw new DbUpdateConcurrencyException("Revisión manual sustituida.");
        string evidence="null",contract="null";ManualIndicatorResult result;
        if(kind==ManualIndicatorKind.CAPTURE)
        {
            if(existing!=null&&existing.Active==null&&!await CapaPlanService.Admin(db,actor.Id))throw new UnauthorizedAccessException("Un expediente retirado requiere nueva aportación explícita por admin; no se reactiva una revisión anterior.");
            ManualIndicatorRules.Validate(f,Now);var identity=ManualIndicatorRules.ScopeKey(f);
            if(existing!=null&&existing.ScopeKey!=identity)throw new DocumentWorkflowException("No se cambia periodo/indicador/ámbito de un expediente; registre otro sin sobrescribir el anterior.");
            if(existing==null&&v.Cards.Any(c=>c.ScopeKey==identity))throw new DocumentWorkflowException("Este periodo y ámbito ya tienen expediente; selecciónelo para registrar una revisión.");
            var card=v.Sources.Cards.Single(c=>c.Requirement.Code==f.Code);
            if(f.ContractEntryId.HasValue&&(card.ActiveEntryId!=f.ContractEntryId))throw new DocumentWorkflowException("Seleccione la definición activa del contrato de este indicador.");
            if(f.State==ManualIndicatorDataState.CONTRASTED&&!card.DocumentaryCurrent)throw new DocumentWorkflowException("El cálculo local requiere contrato documental vigente, además del contraste real de las cifras.");
            var selectedContract=card.History.SingleOrDefault(e=>e.Id==f.ContractEntryId);
            contract=Json(selectedContract);evidence=Json(await sources.Evidence(db,f.EvidenceVersionId,true));
            if(f.State==ManualIndicatorDataState.CONTRASTED)await sources.Evidence(db,IndicatorSourceContractService.Form(selectedContract!).EvidenceVersionId,true);
            result=ManualIndicatorRules.Calculate(f);
        }
        else
        {
            if(existing?.Active==null)throw new DocumentWorkflowException("Sin datos activos que retirar.");
            f=Form(existing.Active);result=new("RETIRADO; sin resultado activo",null,null,null,Array.Empty<string>());
        }
        if((await Read(db,p)).Fingerprint!=expectedFingerprint)throw new DbUpdateConcurrencyException("Fuente/evidencia/historia cambió durante la comprobación.");
        actor=await CapaPlanService.Require(db,p,x=>x.CanEdit&&x.CanApprove);
        if(kind==ManualIndicatorKind.WITHDRAWAL&&!await CapaPlanService.Admin(db,actor.Id))throw new UnauthorizedAccessException("Retirada ya no autorizada.");
        var id=Guid.NewGuid();var root=existing?.RecordId??id;
        var e=new ManualIndicatorEntry{Id=id,RecordId=root,ScopeKey=ManualIndicatorRules.ScopeKey(f),Code=f.Code,Sequence=(existing?.History.Count??0)+1,PreviousEntryId=existing?.Token,Kind=kind,RulesVersion=ManualIndicatorRules.Version,RulesJson=Json(ManualIndicatorRules.Require(f.Code)),FormJson=Json(f),ResultJson=Json(result),ContractJson=contract,EvidenceJson=evidence,Reason=reason,RecordedUtc=Now,RecordedByUserId=actor.Id,RecordedByName=DocumentControlSupport.Name(actor)};
        db.ManualIndicatorEntries.Add(e);DocumentControlSupport.Audit(db,actor.Id,e.RecordedByName,"APPEND_MANUAL_INDICATOR",nameof(ManualIndicatorEntry),id,Stamp(e));
        try{await db.SaveChangesAsync();await tx.CommitAsync();}catch(DbUpdateException ex)when(ex.InnerException is SqliteException{SqliteErrorCode:19}){throw new DbUpdateConcurrencyException("Otra firma creó o cambió este expediente. Actualice.");}
        return root;
    }
    public static string EvidenceText(ManualIndicatorEntry e)
    {
        var d=JsonSerializer.Deserialize<CapaCoverageEvidence>(e.EvidenceJson);return d==null?"Retirada motivada; no aporta nueva evidencia ni reactiva datos anteriores.":$"{d.DocCode} · {d.Title}; v{d.VersionLabel}; ID {d.Id}; SHA-256 {d.Sha256}. Referencia FIJADA, sin recertificar vigencia/bytes históricos.";
    }
    public async Task<ManualIndicatorPdf> ExportAsync(ClaimsPrincipal p,Guid recordId,string expectedFingerprint)
    {
        ApplicationUser actor;await using(var db=await contexts.CreateDbContextAsync())actor=await CapaPlanService.Require(db,p,x=>x.CanPrint,true);
        var v=await ReadAsync(p);if(v.Fingerprint!=expectedFingerprint)throw new DbUpdateConcurrencyException("La consulta manual cambió.");
        var card=v.Cards.SingleOrDefault(c=>c.RecordId==recordId)??throw new DocumentWorkflowException("Expediente manual no localizado.");var emission=Guid.NewGuid();
        var sections=new List<ControlledRecordSection>{new("CONSULTA","Registro manual y situación actual",new ControlledRecordField[]{new("Emisión",$"Centro {v.Laboratory}; emisor {DocumentControlSupport.Name(actor)} ({actor.Id}); UTC {Now:O}\nExpediente {recordId}; consulta {v.Fingerprint}"),new("Alcance",ManualIndicatorRules.Scope,true),new("Actualidad",card.Gaps.Count==0?"Referencia documental actual; resultado siempre PROVISIONAL. No aprueba configuración institucional.":string.Join("\n",card.Gaps),true),new("Otros periodos solapados del indicador",card.OverlappingRecords.Count==0?"Sin otros expedientes solapados observados; no prueba cobertura completa.":string.Join(", ",card.OverlappingRecords)+". Incluye históricos/retirados y otros estratos. No combinar sin cotejar población, ni sumar tasas.",true)})};
        foreach(var e in card.History)
        {
            var f=Form(e);var definition=JsonSerializer.Deserialize<ManualIndicatorDefinition>(e.RulesJson)!;
            var identity=$"Entrada {e.Id}; secuencia {e.Sequence}; anterior {e.PreviousEntryId?.ToString()??"ninguna"}\nFirma REAL {DateTime.SpecifyKind(e.RecordedUtc,DateTimeKind.Utc):O}; {e.RecordedByName} ({e.RecordedByUserId}); motivo {e.Reason}";
            var fields=new List<ControlledRecordField>();
            if(e.Kind==ManualIndicatorKind.CAPTURE)
            {
                var dimensions=f.Code=="I-02"?$"Prestación {f.Service}; urgencia {f.Urgency}":f.Code=="I-12"?$"Canal {f.Channel}; tipo {f.ContactType}":"Sin dimensiones adicionales de prestación/canal.";
                fields.Add(new("Identidad, periodo y firma REAL",identity+$"\nPeriodo {f.From:dd/MM/yyyy} a {f.To:dd/MM/yyyy}; corte UTC {DateTime.SpecifyKind(f.CutoffUtc!.Value,DateTimeKind.Utc):O}\nÁmbito {f.Scope}; {dimensions}\nEstado {ManualIndicatorRules.State(f.State)}",true));
                var counts=string.Join("\n",definition.Fields.Select(x=>x.Label+": "+(f.Counts.GetValueOrDefault(x.Key)?.ToString()??"sin dato, no cero")))+(e.Code=="I-02"?$"\nMediana {f.MedianHours?.ToString()??"sin dato"} h; P90 {f.P90Hours?.ToString()??"sin dato"} h":"");
                fields.Add(new("Reglas, cifras y resultado FIJADOS",e.RulesVersion+"; "+definition.Unit+"\n"+definition.Semantics+"\nRecuentos:\n"+counts+"\nResultado (no recalculado):\n"+ManualIndicatorRules.ResultText(Result(e)),true));
                fields.Add(new("Fuente, interpretación y acciones FIJADAS","Fuente, método y referencia: "+f.SourceAndMethod+"\nInterpretación, límites, responsables y acciones: "+f.InterpretationAndActions,true));
                var contract=JsonSerializer.Deserialize<IndicatorSourceContractEntry>(e.ContractJson);
                var reference=contract==null?"Sin contrato seleccionado; no habilita cálculo.":$"{contract.IndicatorCode}; entrada {contract.Id}; secuencia {contract.Sequence}; modelo {contract.TemplateVersion}; fecha real UTC {DateTime.SpecifyKind(contract.RecordedUtc,DateTimeKind.Utc):O}. No es aprobación institucional ni prueba de completitud.";
                fields.Add(new("Contrastes, contrato y evidencia FIJADOS",string.Join("\n",ManualIndicatorRules.Checks(f).Select(c=>c.Label+": "+(c.Checked?"declarado realizado":"pendiente / no declarado")))+"\nContrato: "+reference+"\nEvidencia: "+EvidenceText(e),true));
            }
            else{fields.Add(new("Identidad y firma REAL",identity,true));fields.Add(new("Evidencia FIJADA",EvidenceText(e),true));}
            sections.Add(new("REVISIÓN "+e.Sequence,e.Code+" · "+(e.Kind==ManualIndicatorKind.CAPTURE?"Datos manuales firmados":"Retirada administrativa"),fields));
        }
        var report=new ControlledRecordReport(v.Laboratory,"IND-M / "+emission.ToString("N")[..12],"Indicadores - Registro manual","PROVISIONAL; no aprobación institucional",ManualIndicatorRules.Version,emission.ToString("N"),sections);var bytes=renderer.Render(report);
        await using(var db=await contexts.CreateDbContextAsync())
        {
            await using var tx=await db.Database.BeginTransactionAsync();var current=await CapaPlanService.Require(db,p,x=>x.CanPrint,true);
            if((await Read(db,p)).Fingerprint!=v.Fingerprint)throw new DbUpdateConcurrencyException("Historia, contrato o evidencia cambió durante PDF.");
            DocumentControlSupport.Audit(db,current.Id,DocumentControlSupport.Name(current),"EXPORT_MANUAL_INDICATOR_PDF","ManualIndicatorExport",emission,$"Expediente {recordId}; consulta {v.Fingerprint}; SHA-256 PDF {Convert.ToHexString(SHA256.HashData(bytes))}");await db.SaveChangesAsync();await tx.CommitAsync();
        }
        return new(bytes,$"Indicador_manual_{card.History[0].Code}_{emission:N}.pdf",report);
    }
}

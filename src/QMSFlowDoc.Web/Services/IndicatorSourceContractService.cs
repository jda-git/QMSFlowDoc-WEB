using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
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

public sealed record SourceContractRequirement(string Code, string Name, string Origin, string UnitsAndComponents, string RequiredMapping, string Limits);
public sealed record SourceContractField(string Name, string Label, Func<SourceContractForm, string> Read, Action<SourceContractForm, string> Write);
public sealed record SourceContractDocument(Guid Id, string Label);
public sealed record SourceContractCard(SourceContractRequirement Requirement, Guid? Token, Guid? ActiveEntryId, bool DocumentaryCurrent, IReadOnlyList<string> Gaps, IReadOnlyList<IndicatorSourceContractEntry> History);
public sealed record SourceContractView(DateTime CaptureUtc, string Laboratory, IReadOnlyList<SourceContractCard> Cards, IReadOnlyList<SourceContractDocument> Documents, bool CanRecord, bool CanWithdraw, bool CanPrint, string Fingerprint);
public sealed record SourceContractPdf(byte[] Bytes, string FileName, ControlledRecordReport Report);

public static class SourceContractCatalog
{
    public const string Version = "FUE-TEC-1.0";
    public const string Scope = "Contrato DOCUMENTAL LOCAL de fuentes externas para I-01/I-02/I-03/I-06/I-07/I-12. No importa ni conecta SIL/HCE/FCS, no almacena observaciones clínicas ni calcula porcentajes, no sustituye el cuadro IND-CIT-EVAL-001 ni aprueba metas o población institucional. No pegar identificadores, listados de pacientes, credenciales ni rutas de acceso sensibles. Solo describir el esquema y referenciar evidencia minimizada en el Gestor Documental. Una conciliación documental declarada no certifica integridad/completitud del archivo real ni autoriza por sí sola la importación. Formatos/extracciones y aceptación institucional siguen pendientes. Cada revisión conserva originales, evidencia, autor y firma real con auditoría HMAC; retiradas no reactivan versiones anteriores.";
    public static IReadOnlyList<SourceContractRequirement> Requirements { get; } = Array.AsReadOnly(new[]
    {
        new SourceContractRequirement("I-01", "Calidad y adecuación preanalítica", "PRE / SIL", "Muestra única; incidencias/causas/impacto separados. Una muestra con varias incidencias no debe multiplicar la población.", "Clave técnica seudonimizada estable dentro del ámbito, recepción/periodo, elegibilidad e incidencia/causa/impacto; correspondencia de cada campo y ausencia de actividad.", "NC no equivale a todas las muestras recibidas; no obtener el denominador del número de NC."),
        new SourceContractRequirement("I-02", "Cumplimiento de TAT", "SIL / POST / ANX-CIT-010", "Informe elegible por prestación/urgencia, reloj y objetivo aplicable; pendientes vencidos separados de emitidos.", "Clave de informe y versión, prestación/urgencia, inicio/final/reloj/hitos, objetivo vigente, corte y pendientes; zona horaria, ausencias y rectificaciones.", "No usar fecha de alta QMS ni reclamaciones como reloj clínico; no atribuir todos los pendientes a informes emitidos."),
        new SourceContractRequirement("I-03", "Repetición y no evaluabilidad", "ANA / TEC / SIL", "Estudio único; repetición planificada/no planificada, causa y no evaluabilidad como componentes distintos.", "Clave de estudio, estudio original/relación de repetición, periodo y elegibilidad, planificación, causa analítica/preanalítica y evaluabilidad.", "No contar una fila IQC rechazada o un EQA como estudio asistencial repetido ni sumar causas como estudios distintos."),
        new SourceContractRequirement("I-06", "Integridad y trazabilidad", "Auditoría clínica / trazadores institucionales", "Trazador seleccionado una vez, selección justificada por riesgo y etapas de cadena asistencial explícitas.", "Clave seudonimizada del trazador, justificación/población de selección, muestra-FCS-análisis-informe, lotes/versiones/recuperación aplicables, resultado por etapa y global.", "Verificar HMAC o contar eventos de auditoría técnica no demuestra trazabilidad clínica ni población de trazadores."),
        new SourceContractRequirement("I-07", "Seguridad de informe y comunicación", "POST / RIES / SIL / HCE", "Comunicaciones requeridas y rectificaciones prevenibles con impacto: dos componentes, universos y tiempos separados.", "Claves técnicas, obligación/tipo/canal/tiempos/evidencia de comunicación y clave/versiones/causa/impacto de rectificación; relación sin doble cómputo.", "No sumar ambos componentes en una tasa ni usar correo/Telegram de la centralita ambiental como comunicación clínica."),
        new SourceContractRequirement("I-12", "Usuarios y reclamaciones", "GEN-004 / EVAL / RIES y canales institucionales", "Consultas, feedback y reclamaciones por canal/tipo; respuesta, cierre, abiertos y anteriores separados.", "Clave de expediente, canal/tipo, recepción, objetivos y fechas de respuesta/cierre, pendientes anteriores/vencidos, temas, acciones y comprobación de efecto.", "Un conteo de quejas no mide satisfacción; plazo de acción CAPA no equivale automáticamente a plazo de respuesta al usuario.")
    });
    public static SourceContractRequirement Require(string code) => Requirements.SingleOrDefault(r => r.Code == code) ?? throw new DocumentWorkflowException("Indicador externo no admitido en este circuito.");
    public static IReadOnlyList<SourceContractField> Fields { get; } = Array.AsReadOnly(new[]
    {
        new SourceContractField(nameof(SourceContractForm.SourceSystem), "Sistema/informe de origen y versión del formato (sin credenciales)", f=>f.SourceSystem, (f,v)=>f.SourceSystem=v),
        new SourceContractField(nameof(SourceContractForm.ResponsibleAndFrequency), "Responsable, frecuencia, extracción y conciliación", f=>f.ResponsibleAndFrequency, (f,v)=>f.ResponsibleAndFrequency=v),
        new SourceContractField(nameof(SourceContractForm.PopulationAndScope), "Población, ámbito, prestaciones/canales y ausencias de actividad", f=>f.PopulationAndScope, (f,v)=>f.PopulationAndScope=v),
        new SourceContractField(nameof(SourceContractForm.UnitAndDeduplication), "Unidad, claves técnicas, deduplicación y versiones", f=>f.UnitAndDeduplication, (f,v)=>f.UnitAndDeduplication=v),
        new SourceContractField(nameof(SourceContractForm.PeriodAndClock), "Periodo, corte, hitos/reloj y zona horaria", f=>f.PeriodAndClock, (f,v)=>f.PeriodAndClock=v),
        new SourceContractField(nameof(SourceContractForm.InclusionExclusion), "Inclusiones, exclusiones y pendientes anteriores", f=>f.InclusionExclusion, (f,v)=>f.InclusionExclusion=v),
        new SourceContractField(nameof(SourceContractForm.FieldMapping), "Diccionario de campos, tipos, unidades, nulos y correspondencias", f=>f.FieldMapping, (f,v)=>f.FieldMapping=v),
        new SourceContractField(nameof(SourceContractForm.QualityControls), "Controles de completitud, errores, duplicados y reconciliación", f=>f.QualityControls, (f,v)=>f.QualityControls=v),
        new SourceContractField(nameof(SourceContractForm.ComponentsAndRules), "Componentes separados, reglas y referencia al cuadro/procedimiento", f=>f.ComponentsAndRules, (f,v)=>f.ComponentsAndRules=v),
        new SourceContractField(nameof(SourceContractForm.PrivacyAndAccess), "Minimización, seudonimización y accesos", f=>f.PrivacyAndAccess, (f,v)=>f.PrivacyAndAccess=v),
        new SourceContractField(nameof(SourceContractForm.EvidenceAndCustody), "Evidencia, huellas de extracción, conservación y custodia", f=>f.EvidenceAndCustody, (f,v)=>f.EvidenceAndCustody=v),
        new SourceContractField(nameof(SourceContractForm.GapsAndActions), "Brechas, límites, acciones y responsable de resolución", f=>f.GapsAndActions, (f,v)=>f.GapsAndActions=v)
    });
    public static IReadOnlyList<(string Label, bool Checked)> Checks(SourceContractForm f) => new[]
    {
        ("Población y canales/prestaciones contrastados", f.PopulationChecked), ("Correspondencias/tipos/unidades contrastados", f.MappingChecked),
        ("Unidad, duplicados y versiones contrastados", f.DeduplicationChecked), ("Fechas/reloj/pendientes contrastados", f.TimingChecked),
        ("Componentes y reglas contrastados", f.ComponentsChecked), ("Minimización, acceso y custodia contrastados", f.PrivacyChecked),
        ("Ejemplo minimizado cotejado con fuente y evidencia", f.SampleChecked)
    };
    public static string Conclusion(SourceContractConclusion? c) => c switch { SourceContractConclusion.GAPS_PENDING => "Brechas pendientes", SourceContractConclusion.DOCUMENTARY_RECONCILED => "Conciliación documental LOCAL declarada; no habilita importación", _ => "Sin valorar" };
    public static void Validate(SourceContractForm f, DateTime day)
    {
        if (!f.Conclusion.HasValue || !Enum.IsDefined(f.Conclusion.Value)) throw new DocumentWorkflowException("Seleccione conclusión documental.");
        foreach (var field in Fields) DocumentReviewPolicy.Required(field.Read(f), field.Label, 4000);
        if (f.ReviewDue.HasValue && (f.ReviewDue.Value != f.ReviewDue.Value.Date || f.ReviewDue.Value.Date < day)) throw new DocumentWorkflowException("La revisión debe ser un día civil no vencido.");
        if (f.Conclusion == SourceContractConclusion.DOCUMENTARY_RECONCILED && (!f.ReviewDue.HasValue || Checks(f).Any(c => !c.Checked)))
            throw new DocumentWorkflowException("La conciliación documental requiere todos los contrastes explícitos y próxima revisión. No marcar tareas no realizadas.");
    }
}

public sealed class IndicatorSourceContractService(IDbContextFactory<QmsDbContext> contexts, UserManager<ApplicationUser> users, IDocumentStorageService storage, TimeProvider clock, IAuditIntegrityKeyProvider keys, IQualityPdfRenderer renderer)
{
    private DateTime Now => clock.GetUtcNow().UtcDateTime;
    private DateTime Day => CapaIndicatorRules.Day(Now);
    private static string Json<T>(T value) => JsonSerializer.Serialize(value);
    private static string Hash<T>(T value) => Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(value)));
    public static SourceContractForm Form(IndicatorSourceContractEntry e) => JsonSerializer.Deserialize<SourceContractForm>(e.FormJson) ?? throw new DocumentWorkflowException("Contrato no interpretable.");
    public static string Kind(SourceContractKind k) => k == SourceContractKind.DEFINITION_RECORDED ? "Definición/revisión registrada" : "Definición retirada";
    private static string Stamp(IndicatorSourceContractEntry e) => Json(new { e.Id, e.IndicatorCode, e.Sequence, e.PreviousEntryId, e.TargetEntryId, e.Kind, e.TemplateVersion, e.FormJson, e.RequirementsJson, e.EvidenceJson, e.Reason, Ticks=e.RecordedUtc.Ticks, e.RecordedByUserId, e.RecordedByName });
    private async Task<bool> Has(QmsDbContext db, ClaimsPrincipal p, Func<RolePermission,bool> allow, bool print=false)
    {
        try { await CapaPlanService.Require(db,p,allow,print); return true; }
        catch (DocumentWorkflowException) { return false; } catch (UnauthorizedAccessException) { return false; }
    }
    private static IndicatorSourceContractEntry? Active(IEnumerable<IndicatorSourceContractEntry> history)
    {
        IndicatorSourceContractEntry? active=null; Guid? previous=null; var sequence=0;
        foreach (var e in history.OrderBy(e=>e.Sequence))
        {
            SourceContractCatalog.Require(e.IndicatorCode);
            if (e.Id==Guid.Empty || e.Sequence!=++sequence || e.PreviousEntryId!=previous || !Enum.IsDefined(e.Kind)) throw new DocumentWorkflowException("Secuencia de contrato incoherente.");
            if (e.Kind==SourceContractKind.DEFINITION_RECORDED) { if(e.TargetEntryId.HasValue) throw new DocumentWorkflowException("Destino de definición inesperado."); active=e; }
            else { if(active==null || e.TargetEntryId!=active.Id) throw new DocumentWorkflowException("Retirada sin definición activa."); active=null; }
            previous=e.Id;
        }
        return active;
    }
    private async Task<List<IndicatorSourceContractEntry>> History(QmsDbContext db)
    {
        var rows=await db.IndicatorSourceContractEntries.AsNoTracking().ToListAsync();
        var logs=await db.AuditLogs.AsNoTracking().Where(a=>a.Action=="APPEND_INDICATOR_SOURCE_CONTRACT" && a.EntityType==nameof(IndicatorSourceContractEntry)).ToListAsync();
        if(rows.Count==0 && logs.Count==0 && !await db.AuditLogs.AnyAsync()) return rows;
        var chain=await AuditChainIntegrityService.VerifyAsync(db,keys);
        if(!chain.IsValid || !chain.UsesAuthenticatedSequence || rows.Count!=logs.Count) throw new DocumentWorkflowException("Historia de fuentes externas no autenticable.");
        foreach(var e in rows) if(logs.Count(a=>a.EntityId==e.Id && a.UserId==e.RecordedByUserId && a.Reason==Stamp(e))!=1) throw new DocumentWorkflowException("Contrato distinto de su auditoría.");
        foreach(var group in rows.GroupBy(e=>e.IndicatorCode)) Active(group);
        return rows;
    }
    internal async Task<CapaCoverageEvidence> Evidence(QmsDbContext db, Guid? id, bool bytes)
    {
        var v=await db.DocumentVersions.AsNoTracking().SingleOrDefaultAsync(v=>v.Id==id) ?? throw new DocumentWorkflowException("Seleccione evidencia documental.");
        var d=await db.Documents.AsNoTracking().SingleOrDefaultAsync(d=>d.Id==v.DocumentId) ?? throw new DocumentWorkflowException("Documento no localizado.");
        if(d.IsDeleted || d.Status!=DocumentStatus.APPROVED || !v.IsCurrent || v.IsCandidate || !v.ApprovedByUserId.HasValue || v.ApprovedByUserId==Guid.Empty || !v.ApprovalDate.HasValue || v.ApprovalDate>Now || !v.EffectiveFrom.HasValue || v.EffectiveFrom>Now || v.UrgentValidUntil.HasValue || d.NextReviewDue?.Date<Day || v.Sha256?.Length!=64 || !v.Sha256.All(Uri.IsHexDigit))
            throw new DocumentWorkflowException("Evidencia no actual/aprobada/en vigor o revisión vencida.");
        if(bytes) await DocumentControlSupport.VerifyFileAsync(storage,v);
        return new(d.DocCode,d.Title,v.Id,v.VersionLabel,v.Sha256);
    }
    internal async Task<SourceContractView> Read(QmsDbContext db, ClaimsPrincipal p)
    {
        var actor=await CapaPlanService.Require(db,p,x=>x.CanRead); var history=await History(db); var cards=new List<SourceContractCard>();
        foreach(var requirement in SourceContractCatalog.Requirements)
        {
            var entries=history.Where(e=>e.IndicatorCode==requirement.Code).OrderBy(e=>e.Sequence).ToArray(); var active=Active(entries); var gaps=new List<string>();
            if(active==null) gaps.Add(entries.Length==0 ? "Sin contrato registrado; no prueba ausencia de actividad." : "Definición retirada; versiones anteriores no reactivadas.");
            else
            {
                var f=Form(active);
                if(f.Conclusion!=SourceContractConclusion.DOCUMENTARY_RECONCILED) gaps.Add("Brechas documentales pendientes; no se presume conciliación.");
                if(!f.ReviewDue.HasValue || f.ReviewDue.Value.Date<Day) gaps.Add("Revisión documental vencida o sin fecha.");
                if(active.TemplateVersion!=SourceContractCatalog.Version || active.RequirementsJson!=Json(requirement)) gaps.Add("Modelo técnico cambiado; cotejar y registrar revisión.");
                try { if(Json(await Evidence(db,f.EvidenceVersionId,false))!=active.EvidenceJson) gaps.Add("Metadatos de evidencia cambiados."); }
                catch(DocumentWorkflowException) { gaps.Add("Evidencia no actual/vigente; consulta sin comprobación de bytes."); }
            }
            cards.Add(new(requirement,entries.LastOrDefault()?.Id,active?.Id,active!=null && gaps.Count==0,gaps,entries));
        }
        var documents=new List<SourceContractDocument>();
        foreach(var id in await db.DocumentVersions.AsNoTracking().OrderBy(v=>v.Id).Select(v=>v.Id).ToArrayAsync())
            try { var d=await Evidence(db,id,false); documents.Add(new(id,$"{d.DocCode} · {d.Title} · v{d.VersionLabel}")); } catch(DocumentWorkflowException) { }
        var metadata=await (from v in db.DocumentVersions.AsNoTracking() join d in db.Documents.AsNoTracking() on v.DocumentId equals d.Id orderby v.Id select new {v.Id,v.IsCurrent,v.IsCandidate,v.ApprovalDate,v.ApprovedByUserId,v.EffectiveFrom,v.UrgentValidUntil,v.Sha256,v.VersionLabel,d.DocCode,d.Title,d.Status,d.IsDeleted,d.NextReviewDue}).ToArrayAsync();
        var lab=await db.SystemSettings.AsNoTracking().Where(s=>s.Key=="Laboratory.OrganizationName").Select(s=>s.Value).FirstOrDefaultAsync() ?? "QMSFlowDoc";
        var fingerprint=Hash(new { SourceContractCatalog.Version, SourceContractCatalog.Scope, Day, lab, cards, documents, Metadata=Hash(metadata) });
        return new(Now,lab,cards,documents,await Has(db,p,x=>x.CanEdit && x.CanApprove),await CapaPlanService.Admin(db,actor.Id),await Has(db,p,x=>x.CanPrint,true),fingerprint);
    }
    public async Task<SourceContractView> ReadAsync(ClaimsPrincipal p)
    {
        await using var db=await contexts.CreateDbContextAsync(); await using var tx=await db.Database.BeginTransactionAsync(); var v=await Read(db,p); await tx.CommitAsync();
        await using var fresh=await contexts.CreateDbContextAsync(); await CapaPlanService.Require(fresh,p,x=>x.CanRead); return v;
    }
    public async Task RecordAsync(ClaimsPrincipal p, string code, Guid? expectedToken, string expectedFingerprint, SourceContractKind kind, SourceContractForm input, string password, string reason)
    {
        var requirement=SourceContractCatalog.Require(code); if(!Enum.IsDefined(kind)) throw new DocumentWorkflowException("Acción de fuente no admitida.");
        var f=JsonSerializer.Deserialize<SourceContractForm>(Json(input))!; DocumentReviewPolicy.Required(reason,"motivo",2000);
        await using var db=await contexts.CreateDbContextAsync(); var actor=await CapaPlanService.Require(db,p,x=>x.CanEdit && x.CanApprove);
        if(kind==SourceContractKind.DEFINITION_WITHDRAWN && !await CapaPlanService.Admin(db,actor.Id)) throw new UnauthorizedAccessException("Solo admin puede retirar una definición.");
        await DocumentControlSupport.ConfirmAsync(db,users,actor.Id,password); await using var tx=await db.Database.BeginTransactionAsync();
        var v=await Read(db,p); var card=v.Cards.Single(c=>c.Requirement.Code==code);
        if(card.Token!=expectedToken || v.Fingerprint!=expectedFingerprint) throw new DbUpdateConcurrencyException("Fuente, evidencia o historia cambió; reconsulte.");
        string evidence="null";
        if(kind==SourceContractKind.DEFINITION_RECORDED) { SourceContractCatalog.Validate(f,Day); evidence=Json(await Evidence(db,f.EvidenceVersionId,true)); }
        else { if(!card.ActiveEntryId.HasValue) throw new DocumentWorkflowException("Sin definición activa que retirar."); f=new() {GapsAndActions=reason}; }
        if((await Read(db,p)).Fingerprint!=expectedFingerprint) throw new DbUpdateConcurrencyException("Fuente/evidencia cambió durante verificación.");
        actor=await CapaPlanService.Require(db,p,x=>x.CanEdit && x.CanApprove);
        if(kind==SourceContractKind.DEFINITION_WITHDRAWN && !await CapaPlanService.Admin(db,actor.Id)) throw new UnauthorizedAccessException("Retirada no autorizada.");
        var e=new IndicatorSourceContractEntry { Id=Guid.NewGuid(), IndicatorCode=code, Sequence=card.History.Count+1, PreviousEntryId=card.Token, TargetEntryId=kind==SourceContractKind.DEFINITION_WITHDRAWN?card.ActiveEntryId:null, Kind=kind, TemplateVersion=SourceContractCatalog.Version, FormJson=Json(f), RequirementsJson=Json(requirement), EvidenceJson=evidence, Reason=reason, RecordedUtc=Now, RecordedByUserId=actor.Id, RecordedByName=DocumentControlSupport.Name(actor) };
        db.IndicatorSourceContractEntries.Add(e); DocumentControlSupport.Audit(db,actor.Id,e.RecordedByName,"APPEND_INDICATOR_SOURCE_CONTRACT",nameof(IndicatorSourceContractEntry),e.Id,Stamp(e)); await db.SaveChangesAsync(); await tx.CommitAsync();
    }
    public static string EvidenceText(IndicatorSourceContractEntry e)
    {
        if(e.Kind==SourceContractKind.DEFINITION_WITHDRAWN) return "Retirada motivada, sin nueva evidencia ni aprobación de una definición anterior.";
        var d=JsonSerializer.Deserialize<CapaCoverageEvidence>(e.EvidenceJson) ?? throw new DocumentWorkflowException("Evidencia no interpretable.");
        return $"{d.DocCode} · {d.Title}; v{d.VersionLabel}; ID {d.Id}; SHA-256 {d.Sha256}\nReferencia FIJADA; no recertifica bytes/vigencia histórica o contenido clínico.";
    }
    public static string RequirementText(SourceContractRequirement r) => $"Origen propuesto: {r.Origin}\nUnidad/componentes: {r.UnitsAndComponents}\nCorrespondencia que debe concretarse: {r.RequiredMapping}\nLímites: {r.Limits}";
    public async Task<SourceContractPdf> ExportAsync(ClaimsPrincipal p, string code, string expectedFingerprint)
    {
        SourceContractCatalog.Require(code); ApplicationUser actor;
        await using(var db=await contexts.CreateDbContextAsync()) actor=await CapaPlanService.Require(db,p,x=>x.CanPrint,true);
        var v=await ReadAsync(p); if(v.Fingerprint!=expectedFingerprint) throw new DbUpdateConcurrencyException("Consulta cambió antes del PDF."); var card=v.Cards.Single(c=>c.Requirement.Code==code); var emission=Guid.NewGuid();
        var sections=new List<ControlledRecordSection> { new("ALCANCE",code+" · "+card.Requirement.Name,new ControlledRecordField[] {
            new("Identificación",$"Centro {v.Laboratory}; emisión UTC {Now:O}; emisor {DocumentControlSupport.Name(actor)} ({actor.Id})\nConsulta {v.CaptureUtc:O}; huella {v.Fingerprint}"),
            new("Límites",SourceContractCatalog.Scope,true),new("Situación actual",$"Conciliación documental local actual: {(card.DocumentaryCurrent?"Sí, declarada; NO habilita importación":"No / pendiente")}\n{string.Join("; ",card.Gaps)}\nSin porcentaje ni aprobación institucional."),
            new("Guía técnica actual",RequirementText(card.Requirement),true) }) };
        foreach(var e in card.History)
        {
            var f=Form(e); var fields=new List<ControlledRecordField> {
                new("Identidad y firma REAL",$"Entrada {e.Id}; secuencia {e.Sequence}; anterior {e.PreviousEntryId}; destino {e.TargetEntryId}\n{e.RecordedUtc:O}; {e.RecordedByName} ({e.RecordedByUserId}); motivo {e.Reason}"),
                new("Modelo y guía FIJADOS",e.TemplateVersion+"\n"+RequirementText(JsonSerializer.Deserialize<SourceContractRequirement>(e.RequirementsJson)!)) };
            if(e.Kind==SourceContractKind.DEFINITION_RECORDED)
            {
                fields.Add(new("Conclusión FIJADA",SourceContractCatalog.Conclusion(f.Conclusion)+$"\nRevisión declarada {f.ReviewDue:dd/MM/yyyy}; no prueba fuentes actuales ni reconstruye un corte histórico."));
                fields.AddRange(SourceContractCatalog.Fields.Select(x=>new ControlledRecordField(x.Label,x.Read(f),true)));
                fields.Add(new("Contrastes FIJADOS",string.Join("\n",SourceContractCatalog.Checks(f).Select(c=>$"{c.Label}: {(c.Checked?"Declarado realizado":"NO / pendiente")}")),true));
            }
            fields.Add(new("Evidencia FIJADA",EvidenceText(e),true)); sections.Add(new("REVISIÓN "+e.Sequence,Kind(e.Kind),fields));
        }
        var report=new ControlledRecordReport(v.Laboratory,"FUE / "+emission.ToString("N")[..12],"Contrato documental de fuente externa - "+code,"LOCAL; no indicador aprobado",SourceContractCatalog.Version,emission.ToString("N"),sections); var bytes=renderer.Render(report);
        await using(var db=await contexts.CreateDbContextAsync())
        {
            await using var tx=await db.Database.BeginTransactionAsync(); var current=await CapaPlanService.Require(db,p,x=>x.CanPrint,true);
            if((await Read(db,p)).Fingerprint!=v.Fingerprint) throw new DbUpdateConcurrencyException("Contrato o vigencias cambió durante PDF.");
            DocumentControlSupport.Audit(db,current.Id,DocumentControlSupport.Name(current),"EXPORT_INDICATOR_SOURCE_CONTRACT_PDF","SourceContractExport",emission,$"Indicador {code}; consulta {v.Fingerprint}; SHA-256 PDF {Convert.ToHexString(SHA256.HashData(bytes))}"); await db.SaveChangesAsync(); await tx.CommitAsync();
        }
        return new(bytes,$"Fuente_{code}_{emission:N}.pdf",report);
    }
}

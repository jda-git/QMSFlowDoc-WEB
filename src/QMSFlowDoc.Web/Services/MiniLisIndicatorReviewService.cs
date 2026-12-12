using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using QMSFlowDoc.Application.Services.Documents;
using QMSFlowDoc.Infrastructure.Persistence;
using QMSFlowDoc.Infrastructure.Services.Documents;

namespace QMSFlowDoc.Web.Services;

public sealed record MiniLisComponentRule(string Code,string Name,IReadOnlyList<string> Metrics,string Contribution,string Missing);
public sealed record MiniLisComponentReview(MiniLisComponentRule Rule,IReadOnlyList<MiniLisMetric> Declared,string Observed);
public sealed record MiniLisContractReference(Guid? LastEntryId,Guid? ActiveEntryId,int? Sequence,string State,string Evidence,IReadOnlyList<string> Gaps);
public sealed record MiniLisIndicatorReview(string Code,string Name,string RequiredMapping,MiniLisContractReference Contract,IReadOnlyList<MiniLisComponentReview> Components);
public sealed record MiniLisIndicatorReviewView(Guid ReceiptId,string Laboratory,DateTime CaptureUtc,DateTime From,DateTime To,DateTime SourceGeneratedUtc,string SourceVersion,string ParserVersion,string PackageFingerprint,string ReceiptSigner,DateTime ReceiptSignedUtc,IReadOnlyList<MiniLisIndicatorReview> Indicators,IReadOnlyList<MiniLisIssue> Issues,IReadOnlyList<Guid> Overlaps,bool CanPrint,string Fingerprint);

/// <summary>Versioned technical map, not indicator formulae, source acceptance or an import licence.</summary>
public static class MiniLisIndicatorReviewCatalog
{
    public const string Version="MLIS-COMP-1.0";
    public const string Scope="Revisión TÉCNICA de aportación por componente sobre un recibo agregado ya fijado. Consulta actual, no acta firmada de conciliación ni importación. El contrato se muestra por código de indicador: no se afirma que describa MiniLIS ni que sus campos estén conciliados con este paquete. Una declaración documental vigente NO demuestra población, equivalencia semántica, metodología ni elegibilidad del archivo. No se calculan resultados institucionales, no se suman periodos/componentes y no se habilita custodia bruta. Las cifras conservan la unidad y el estado declarados por MiniLIS. Los originales no se releen ni recertifican. Evidencia: solo metadatos actuales, sin nueva comprobación de bytes.";
    public static IReadOnlyList<MiniLisComponentRule> Components { get; }=Array.AsReadOnly(new[]
    {
        new MiniLisComponentRule("I-01","Rechazos",new[]{"PCT-RECHAZO"},"Proporción y recuentos declarados de rechazo, no indicador I-01 validado.","Conciliar muestra única elegible, periodo de recepción, exclusiones, causa/impacto y diccionario PRE; el denominador declarado no acredita población completa."),
        new MiniLisComponentRule("I-01","Salvedades",new[]{"PCT-SALVEDAD"},"Componente separado de salvedades.","Cotejar definición y relación con incidencias/rechazos. Sin claves minimizadas de pertenencia no se puede obtener la unión de muestras afectadas."),
        new MiniLisComponentRule("I-01","Incidencias",new[]{"PCT-INCIDENCIA"},"Componente separado de incidencias.","Cotejar causa e impacto preanalítico. No sumar salvedades e incidencias: pueden afectar a la misma muestra."),
        new MiniLisComponentRule("I-02","TAT total y fases",new[]{"TAT-TOTAL","TAT-ADQ","TAT-ANA"},"Mediana/P90 de duración y completados/abiertos declarados por fase; no media ni cumplimiento.","F-1 y nota metodológica, informe/versión elegible, prestación/urgencia, objetivo ANX-CIT-010 vigente, hitos/reloj/zona y pendientes vencidos al corte. Las fases no se suman ni comparten necesariamente cohorte."),
        new MiniLisComponentRule("I-02","Fuera de plazo",new[]{"PCT-FUERA-PLAZO"},"Estado declarado del resumen, sin convertir ausencia en cero.","Numerador/denominador y objetivos históricos por prestación, reloj y cohorte de informes; emitidos y pendientes vencidos separados. No inferir cumplimiento desde una mediana."),
        new MiniLisComponentRule("I-03","Actividad; no repetición ni evaluabilidad",new[]{"ACT-MUESTRA","ACT-PANEL"},"Muestras y relaciones muestra-panel son unidades distintas, solo contexto de actividad.","Estudio único elegible, vínculo original-repetición, planificación, causa y evaluabilidad. Número de paneles no equivale a estudios ni a repeticiones."),
        new MiniLisComponentRule("I-06","Agregados de trazabilidad técnica",Array.Empty<string>(),"Recuentos observados en CSV y auditoría, sin claves ni contenido clínico.","Selección de trazadores por riesgo y población, cadena muestra-FCS-análisis-informe, lotes/versiones y recuperación, evaluación por etapa y global una sola vez. Contar filas/eventos o verificar HMAC no demuestra trazabilidad clínica."),
        new MiniLisComponentRule("I-07","Reaperturas; no rectificaciones con impacto",new[]{"PCT-REAPERTURA"},"Reapertura declarada no demuestra rectificación prevenible con impacto.","Universo de informes, versiones y causa/impacto de rectificación; separado de comunicaciones requeridas. Cero validaciones o ausencia de denominador no es tasa cero de rectificaciones."),
        new MiniLisComponentRule("I-07","Comunicación clínica requerida",Array.Empty<string>(),"El paquete no aporta un universo tipado de comunicaciones clínicas requeridas.","Obligación/tipo/canal, tiempos, objetivo y evidencia de comunicación. No usar accesos ni avisos de la centralita ambiental como sustituto."),
        new MiniLisComponentRule("I-12","Actividad por peticionario; no satisfacción",new[]{"ACT-PETICIONARIO"},"Actividad de servicios peticionarios; no expedientes de feedback ni encuesta de satisfacción.","Canales, consultas/feedback/reclamaciones, población de respuestas, recepción, plazos y respuesta/cierre, abiertos/anteriores y acciones/efecto. No excluir servicios desconocidos ni asumir satisfacción por ausencia de quejas.")
    }.Select(r=>r with{Metrics=Array.AsReadOnly(r.Metrics.ToArray())}).ToArray());
}

public sealed class MiniLisIndicatorReviewService(IDbContextFactory<QmsDbContext> contexts,MiniLisPackageService packages,IndicatorSourceContractService sources,TimeProvider clock,IQualityPdfRenderer renderer)
{
    private DateTime Now=>clock.GetUtcNow().UtcDateTime;
    private static string Hash<T>(T value)=>Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(value)));
    public static string ContractText(MiniLisContractReference c)=>$"{c.State}\nÚltima entrada: {c.LastEntryId?.ToString()??"sin registrar"}; definición activa: {c.ActiveEntryId?.ToString()??"ninguna"}; secuencia: {c.Sequence?.ToString()??"no aplicable"}. Correspondencia semántica con MiniLIS NO comprobada.";
    private async Task<MiniLisIndicatorReviewView> Read(QmsDbContext db,ClaimsPrincipal p,Guid receiptId)
    {
        var receipts=await packages.Read(db,p);
        var receipt=receipts.Receipts.SingleOrDefault(e=>e.Id==receiptId)??throw new DocumentWorkflowException("Recibo MiniLIS no localizado. Registre primero el recibo agregado.");
        var contracts=await sources.Read(db,p);var data=MiniLisPackageService.Package(receipt);
        var indicators=new List<MiniLisIndicatorReview>();
        foreach(var card in contracts.Cards)
        {
            var active=card.History.SingleOrDefault(e=>e.Id==card.ActiveEntryId);
            var evidence="Sin evidencia de definición activa.";
            if(active!=null)
            {
                var e=JsonSerializer.Deserialize<CapaCoverageEvidence>(active.EvidenceJson);
                if(e!=null)evidence=$"{e.DocCode} · {e.Title} · versión {e.VersionLabel} · ID {e.Id} · SHA-256 {e.Sha256}. Referencia fijada al registrar el contrato; estado actual indicado aparte.";
            }
            var reference=new MiniLisContractReference(card.Token,active?.Id,active?.Sequence,
                card.DocumentaryCurrent?"Conciliación documental LOCAL declarada vigente; NO acepta este paquete.":active==null?"Sin definición activa.":"Definición activa con brechas o no vigente.",evidence,card.Gaps);
            var components=MiniLisIndicatorReviewCatalog.Components.Where(r=>r.Code==card.Requirement.Code).Select(r=>new MiniLisComponentReview(r,data.Metrics.Where(m=>r.Metrics.Contains(m.Code)).ToArray(),r.Code=="I-06"?
                $"Observados: {data.Trace.Rows} filas de trazabilidad; {data.Trace.UniqueSamples} claves distintas; {data.Trace.Acquired} con adquisición; {data.Trace.Validated} con validación; {data.Trace.PanelLinks} relaciones muestra-panel; {data.Access.Rows} eventos de acceso. Fechas sin sufijo de zona {data.Trace.UnzonedTimestamps}; hitos ausentes/invertidos {data.Trace.TemporalOrderIssues}. No son trazadores evaluados.":"" )).ToArray();
            indicators.Add(new(card.Requirement.Code,card.Requirement.Name,card.Requirement.RequiredMapping,reference,components));
        }
        var overlaps=receipts.Receipts.Where(e=>e.Id!=receiptId&&e.From<=data.To&&e.To>=data.From).Select(e=>e.Id).OrderBy(id=>id).ToArray();
        // Capture time is deliberately excluded; changing a contract, evidence, day, rules or receipt invalidates the displayed snapshot.
        var fingerprint=Hash(new{MiniLisIndicatorReviewCatalog.Version,MiniLisIndicatorReviewCatalog.Scope,MiniLisIndicatorReviewCatalog.Components,receipts.Fingerprint,Contracts=contracts.Fingerprint,receiptId,indicators,overlaps});
        return new(receiptId,receipts.Laboratory,Now,data.From,data.To,data.GeneratedUtc,data.SourceVersion,data.ParserVersion,data.PackageFingerprint,receipt.RecordedByName,receipt.RecordedUtc,indicators,data.Issues,overlaps,receipts.CanPrint&&contracts.CanPrint,fingerprint);
    }
    public async Task<MiniLisIndicatorReviewView> ReadAsync(ClaimsPrincipal p,Guid receiptId)
    {
        await using var db=await contexts.CreateDbContextAsync();await using var tx=await db.Database.BeginTransactionAsync();var v=await Read(db,p,receiptId);await tx.CommitAsync();
        await using var fresh=await contexts.CreateDbContextAsync();await CapaPlanService.Require(fresh,p,x=>x.CanRead);return v;
    }
    internal static ControlledRecordReport Report(MiniLisIndicatorReviewView v,Guid emission,string actor,DateTime issued)
    {
        var sections=new List<ControlledRecordSection>{new("ALCANCE","Revisión actual de componentes; no resultado institucional",new ControlledRecordField[]{
            new("Identificación",$"Emisor {actor}; emisión UTC {issued:O}\nRecibo {v.ReceiptId}; firma del recibo {v.ReceiptSigner}, UTC {DateTime.SpecifyKind(v.ReceiptSignedUtc,DateTimeKind.Utc):O}\nPeriodo declarado {v.From:dd/MM/yyyy} a {v.To:dd/MM/yyyy}; generación UTC {DateTime.SpecifyKind(v.SourceGeneratedUtc,DateTimeKind.Utc):O}; MiniLIS {v.SourceVersion}; lector fijado {v.ParserVersion}\nPaquete {v.PackageFingerprint}; consulta actual {v.Fingerprint}"),
            new("Límites de esta copia",MiniLisIndicatorReviewCatalog.Scope,true),
            new("Privacidad y controles fijados al recibir",string.Join("\n",v.Issues.Select(i=>i.Code+": "+i.Message)),true),
            new("Otros recibos solapados",v.Overlaps.Count==0?"Sin otros recibos solapados observados; no demuestra completitud.":string.Join(", ",v.Overlaps)+". No sumar ni sustituir automáticamente.")})};
        foreach(var i in v.Indicators)
        {
            var fields=new List<ControlledRecordField>{
                new("Estado del contrato de referencia",ContractText(i.Contract)+"\n"+string.Join("\n",i.Contract.Gaps),true),
                new("Evidencia referenciada (no recertificada)",i.Contract.Evidence,true)};
            foreach(var c in i.Components)fields.Add(new(c.Rule.Name,
                c.Rule.Contribution+"\n"+(c.Declared.Count==0?"Sin métrica equivalente declarada.":string.Join("\n",c.Declared.Select(m=>m.Code+": "+MiniLisPackageParser.MetricText(m))))+(c.Observed.Length==0?"":"\n"+c.Observed)+"\nPENDIENTE: "+c.Rule.Missing,true));
            fields.Add(new("Dictamen técnico","No calculable como indicador institucional desde este recibo. Completar y contrastar la fuente/evidencia y su contrato; no hay aceptación ni aprobación automática.",true));
            sections.Add(new(i.Code,i.Name,fields));
        }
        return new(v.Laboratory,"MLIS-C / "+emission.ToString("N")[..12],"MiniLIS - Revisión por indicador","TÉCNICO; no importa ni aprueba",MiniLisIndicatorReviewCatalog.Version,emission.ToString("N"),sections);
    }
    public async Task<MiniLisPdf> ExportAsync(ClaimsPrincipal p,Guid receiptId,string expectedFingerprint)
    {
        string actor;Guid actorId;
        await using(var db=await contexts.CreateDbContextAsync()){var a=await CapaPlanService.Require(db,p,x=>x.CanPrint,true);actor=DocumentControlSupport.Name(a);actorId=a.Id;}
        var v=await ReadAsync(p,receiptId);if(v.Fingerprint!=expectedFingerprint)throw new DbUpdateConcurrencyException("Recibo, contrato o evidencia cambió. Actualice la revisión.");
        var emission=Guid.NewGuid();var report=Report(v,emission,$"{actor} ({actorId})",Now);var bytes=renderer.Render(report);
        await using(var db=await contexts.CreateDbContextAsync())
        {
            await using var tx=await db.Database.BeginTransactionAsync();var current=await CapaPlanService.Require(db,p,x=>x.CanPrint,true);
            if(current.Id!=actorId)throw new UnauthorizedAccessException("La cuenta cambió durante el PDF.");
            if((await Read(db,p,receiptId)).Fingerprint!=v.Fingerprint)throw new DbUpdateConcurrencyException("La revisión cambió durante el PDF. Actualice antes de exportar.");
            DocumentControlSupport.Audit(db,current.Id,DocumentControlSupport.Name(current),"EXPORT_MINILIS_COMPONENT_REVIEW_PDF","MiniLisComponentReviewExport",emission,$"Recibo {receiptId}; paquete {v.PackageFingerprint}; reglas {MiniLisIndicatorReviewCatalog.Version}; consulta {v.Fingerprint}; SHA-256 PDF {Convert.ToHexString(SHA256.HashData(bytes))}");
            await db.SaveChangesAsync();await tx.CommitAsync();
        }
        return new(bytes,$"MiniLIS_componentes_{v.From:yyyyMMdd}_{v.To:yyyyMMdd}_{emission:N}.pdf",report);
    }
}

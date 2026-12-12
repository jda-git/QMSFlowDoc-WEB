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

public enum EqaPdfKind { CATALOG, PROGRAM, ENROLLMENT, MAPPING, ROUNDS, ROUND, SAMPLE, DEVIATION }
public sealed record EqaPdfRequest(EqaPdfKind Kind, Guid? ProgramId=null, Guid? RoundId=null, Guid? RecordId=null, int? Year=null, bool IncludeDeleted=false);
public sealed record EqaPdfChoice(Guid Id, Guid? ParentId, string Label);
public sealed record EqaPdfChoices(IReadOnlyList<EqaPdfChoice> Programs, IReadOnlyList<EqaPdfChoice> Enrollments, IReadOnlyList<EqaPdfChoice> Mappings, IReadOnlyList<EqaPdfChoice> Rounds, IReadOnlyList<EqaPdfChoice> Samples, IReadOnlyList<EqaPdfChoice> Deviations);
public sealed record EqaPdfResult(byte[] Bytes,string FileName,string SnapshotHash,ControlledRecordReport Report);
public interface IEqaPdfRenderer { byte[] Render(ControlledRecordReport report); }
public sealed class EqaPdfRenderer : IEqaPdfRenderer
{
    public byte[] Render(ControlledRecordReport report)=>new ControlledRecordPdfService().Create(report);
}

public sealed class EqaPdfExportService(IDbContextFactory<QmsDbContext> contexts,ControlledRecordAccessService access,IEqaPdfRenderer renderer)
{
    public const string Limits="Copia de consulta: no evalúa, aprueba, envía resultados, cierra rondas/desviaciones ni crea CAPA. Estados, puntuación, cobertura/acreditación e integridad son datos declarados, no verificación independiente o liberación clínica. No recalcula indicadores ni reconstruye versiones históricas. No incorpora anexos, FCS, firmas, nombres/rutas de archivo, usuarios/URL de plataformas externas o auditoría global. No verifica existencia, hash, envío o recepción de evidencias. Fechas de origen sin conversión ni zona inferida; emisión UTC. No es PDF firmado, cifrado o custodiado automáticamente ni certifica conformidad ISO. Controle contenido sensible y destinatarios.";

    public async Task<EqaPdfChoices> GetChoicesAsync(ClaimsPrincipal principal,bool includeDeleted=false)
    {
        var actor=await access.RequireAsync(principal,"EQA",p=>p.CanPrint);
        await using var db=await contexts.CreateDbContextAsync(); await using var tx=await db.Database.BeginTransactionAsync(); await Require(db,actor.UserId);
        var s=await Load(db,null,includeDeleted);
        string Mark(bool deleted)=>deleted?" [PAPELERA]":"";
        EqaPdfChoice C(Guid id,Guid? parent,string label,bool deleted=false)=>new(id,parent,label+Mark(deleted)+" · "+id.ToString("N")[..8]);
        var choices=new EqaPdfChoices(
            s.Programs.OrderBy(p=>p.InternalCode).ThenBy(p=>p.Id).Select(p=>C(p.Id,null,p.InternalCode+" · "+p.Name,p.IsDeleted)).ToList(),
            s.Enrollments.OrderBy(e=>e.Year).ThenBy(e=>e.Id).Select(e=>C(e.Id,e.ProgramId,e.Year+" · "+e.Status,e.IsDeleted)).ToList(),
            s.Mappings.OrderBy(m=>m.InternalTestName).ThenBy(m=>m.Id).Select(m=>C(m.Id,m.ProgramId,m.InternalTestName,m.IsDeleted)).ToList(),
            s.Rounds.OrderBy(r=>r.Year).ThenBy(r=>r.RoundNumber).ThenBy(r=>r.Id).Select(r=>C(r.Id,r.ProgramId,$"{r.Year} · {r.ExternalCode} · n.º {r.RoundNumber} · {r.Status}",r.IsDeleted)).ToList(),
            s.Samples.OrderBy(x=>x.InternalCode).ThenBy(x=>x.Id).Select(x=>C(x.Id,x.RoundId,x.InternalCode)).ToList(),
            s.Deviations.OrderBy(d=>d.DeviationType).ThenBy(d=>d.Id).Select(d=>C(d.Id,d.RoundId,d.DeviationType+" · "+d.Status,d.IsDeleted)).ToList());
        await Require(db,actor.UserId); await tx.CommitAsync(); return choices;
    }

    public async Task<EqaPdfResult> ExportAsync(ClaimsPrincipal principal,EqaPdfRequest q)
    {
        Validate(q); var actor=await access.RequireAsync(principal,"EQA",p=>p.CanPrint);
        var capture=DateTime.UtcNow; var emission=Guid.NewGuid(); List<ControlledRecordField> fields; string laboratory;
        await using(var db=await contexts.CreateDbContextAsync())
        {
            await using var tx=await db.Database.BeginTransactionAsync(); await Require(db,actor.UserId);
            laboratory=await db.SystemSettings.AsNoTracking().Where(s=>s.Key=="Laboratory.OrganizationName").Select(s=>s.Value).FirstOrDefaultAsync()??"QMSFlowDoc";
            var s=await Load(db,q,q.IncludeDeleted);
            if(q.Kind is not(EqaPdfKind.CATALOG or EqaPdfKind.ROUNDS) && s.Programs.Count!=1) throw Unavailable();
            if(q.Kind==EqaPdfKind.ROUNDS && q.ProgramId.HasValue && s.Programs.Count!=1) throw Unavailable();
            if(q.Kind is EqaPdfKind.ROUND or EqaPdfKind.SAMPLE or EqaPdfKind.DEVIATION && s.Rounds.Count!=1) throw Unavailable();
            if(q.Kind==EqaPdfKind.ENROLLMENT && s.Enrollments.Count!=1 || q.Kind==EqaPdfKind.MAPPING && s.Mappings.Count!=1 || q.Kind==EqaPdfKind.SAMPLE && s.Samples.Count!=1 || q.Kind==EqaPdfKind.DEVIATION && s.Deviations.Count!=1) throw Unavailable();
            fields=new(){new("Ámbito y conservación",$"Modelo: {q.Kind}; programa ID: {V(q.ProgramId)}; ronda ID: {V(q.RoundId)}; registro ID: {V(q.RecordId)}\nAño guardado de ronda: {(q.Year.HasValue?q.Year.ToString():"Todos, incluidos no informados/atípicos; no aplica a otros modelos")}\nIncluir papelera y registros bajo padres en papelera: {V(q.IncludeDeleted)}. No se restauran ni se atribuye vigencia a registros archivados. Se excluyen huérfanos sin padre disponible. Sin límite de filas; captura nueva de datos guardados, no ediciones sin guardar.")};
            if(q.Kind==EqaPdfKind.CATALOG)
            {
                fields.Add(new("Catálogo de programas",$"Registros: {s.Programs.Count}. Orden por código e ID; incluye todos los estados, también HISTORICAL/SUSPENDED, no solo ACTIVE. No incluye inscripciones, coberturas o rondas: disponen de sus fichas."));
                foreach(var p in s.Programs.OrderBy(p=>p.InternalCode,StringComparer.OrdinalIgnoreCase).ThenBy(p=>p.Id)) Program(fields,p);
                if(s.Programs.Count==0) fields.Add(new("Resultado","No constan programas para este ámbito; no demuestra cobertura suficiente de la cartera."));
            }
            else if(q.Kind==EqaPdfKind.ROUNDS)
            {
                fields.Add(new("Listado de rondas",$"Rondas: {s.Rounds.Count}. Filtra el campo Year guardado, no la fecha de recepción/envío. Orden por año, número de ronda e ID; incluye canceladas y cerradas. Sin muestras, resultados, inscripciones o desviaciones detalladas."));
                foreach(var r in s.Rounds.OrderBy(r=>r.Year).ThenBy(r=>r.RoundNumber).ThenBy(r=>r.Id))
                { var p=s.Programs.Single(p=>p.Id==r.ProgramId); fields.Add(new("Ronda · "+r.Id,Context(p)+"\n"+RoundIdentity(r)+$"\nRecepción prevista: {V(r.ExpectedReceiptDate)}; real: {V(r.RealReceiptDate)}\nLímite envío: {V(r.SubmissionDeadline)}; envío real: {V(r.RealSubmissionDate)}\nInforme previsto: {V(r.ExpectedReportDate)}; real: {V(r.RealReportDate)}\nResultado global guardado: {r.GlobalOutcome}; puntuación: {V(r.GlobalScore)} (escala/unidad no guardadas)\nRequiere acción: {V(r.RequiresAction)}\n"+Deleted(r.IsDeleted,r.DeletedAt,r.DeletedByUserId),true)); }
                if(s.Rounds.Count==0) fields.Add(new("Resultado","No constan rondas para este ámbito/año; no acredita realización o cumplimiento de periodicidad."));
            }
            else
            {
                var p=s.Programs.Single();
                if(q.Kind==EqaPdfKind.PROGRAM)
                {
                    Program(fields,p);
                    fields.Add(new("Contenido de la ficha de programa",$"Inscripciones: {s.Enrollments.Count}; coberturas: {s.Mappings.Count}; rondas resumidas: {s.Rounds.Count}. Todos los años. Las características del programa son las actuales, no una versión histórica congelada por inscripción/ronda. Las muestras y desviaciones completas están en el expediente de cada ronda."));
                    foreach(var e in s.Enrollments.OrderBy(e=>e.Year).ThenBy(e=>e.Id)) Enrollment(fields,e);
                    foreach(var m in s.Mappings.OrderBy(m=>m.InternalTestName).ThenBy(m=>m.Id)) Mapping(fields,m);
                    foreach(var r in s.Rounds.OrderBy(r=>r.Year).ThenBy(r=>r.RoundNumber).ThenBy(r=>r.Id)) fields.Add(new("Referencia de ronda · "+r.Id,RoundIdentity(r)+"\n"+Deleted(r.IsDeleted,r.DeletedAt,r.DeletedByUserId)+"\nDetalle, evaluación, muestras y desviaciones en expediente de ronda.",true));
                }
                else
                {
                    fields.Add(new("Contexto mínimo del programa (actual)",Context(p)));
                    if(q.Kind==EqaPdfKind.ENROLLMENT) Enrollment(fields,s.Enrollments.Single());
                    else if(q.Kind==EqaPdfKind.MAPPING) Mapping(fields,s.Mappings.Single());
                    else
                    {
                        var r=s.Rounds.Single();
                        fields.Add(new("Contexto de ronda",RoundIdentity(r)+"\n"+Deleted(r.IsDeleted,r.DeletedAt,r.DeletedByUserId)));
                        if(q.Kind==EqaPdfKind.ROUND)
                        {
                            fields.Add(new("Recepción, envío e informe guardados",$"Recepción prevista: {V(r.ExpectedReceiptDate)}; real: {V(r.RealReceiptDate)}\nLímite envío: {V(r.SubmissionDeadline)}; envío real: {V(r.RealSubmissionDate)}\nInforme previsto: {V(r.ExpectedReportDate)}; real: {V(r.RealReportDate)}\nNotas: {V(r.Notes)}\nReferencia de informe declarada: {Present(r.ReportFileName,r.ReportFilePath)}\nReferencia de certificado declarada: {Present(r.CertificateFileName,r.CertificateFilePath)}",true));
                            fields.Add(new("Evaluación interna registrada",$"Resultado global: {r.GlobalOutcome}\nPuntuación: {V(r.GlobalScore)} (sin escala/unidad guardadas)\nComentarios del evaluador externo: {V(r.AssessorComments)}\nNotas internas: {V(r.InternalNotes)}\nRequiere acción: {V(r.RequiresAction)}\nFecha evaluación: {V(r.InternalEvaluationDate)}; evaluador ID: {V(r.EvaluatedByUserId)}\nEstado y fecha no acreditan firma, revisión independiente o versión aprobada inmutable; no se infiere eficacia de las acciones.",true));
                            fields.Add(new("Contenido de la ronda",$"Muestras: {s.Samples.Count}; desviaciones: {s.Deviations.Count}. Son los registros del ámbito elegido; la ausencia no significa que se haya evaluado la necesidad de acciones."));
                        }
                        foreach(var x in s.Samples.OrderBy(x=>x.InternalCode).ThenBy(x=>x.Id)) Sample(fields,x);
                        foreach(var d in s.Deviations.OrderBy(d=>d.DeviationType).ThenBy(d=>d.Id)) Deviation(fields,d);
                    }
                }
            }
            await tx.CommitAsync();
        }
        var hash=Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new{Schema=1,q,capture,fields})));
        fields.Insert(0,new("Emisión y límites",$"Centro: {laboratory}\nCaptura: {capture:dd/MM/yyyy HH:mm:ss} UTC; emisión: {emission}\nEmisor actual: {actor.Name}; cuenta: {actor.UserId}\nHuella de instantánea SHA-256: {hash}\n{Limits}"));
        var report=new ControlledRecordReport("QMSFlowDoc","QMS-EQA / "+emission.ToString("N")[..12],Title(q.Kind),"Copia de consulta","1.0",emission.ToString("N"),new[]{new ControlledRecordSection("QMS-EQA-"+q.Kind,"Evaluación externa registrada",fields)});
        var bytes=renderer.Render(report);
        await using(var db=await contexts.CreateDbContextAsync())
        {
            await using var tx=await db.Database.BeginTransactionAsync(); var user=await Require(db,actor.UserId);
            var type=q.Kind switch{EqaPdfKind.PROGRAM=>nameof(EQAProgram),EqaPdfKind.ENROLLMENT=>nameof(EQAEnrollment),EqaPdfKind.MAPPING=>nameof(EQAMapping),EqaPdfKind.ROUND=>nameof(EQARound),EqaPdfKind.SAMPLE=>nameof(EQASample),EqaPdfKind.DEVIATION=>nameof(EQADeviation),_=>"EqaPdf"};
            DocumentControlSupport.Audit(db,actor.UserId,DocumentControlSupport.Name(user),"EXPORT_EQA_PDF",type,q.RecordId??q.RoundId??(q.Kind==EqaPdfKind.PROGRAM?q.ProgramId:null)??Guid.Empty,$"Emisión {emission}; ámbito {JsonSerializer.Serialize(q)}; captura {capture:O}; instantánea SHA-256 {hash}; PDF SHA-256 {Convert.ToHexString(SHA256.HashData(bytes))}");
            await db.SaveChangesAsync(); await tx.CommitAsync();
        }
        return new(bytes,"QMS-EQA_"+q.Kind+"_"+emission.ToString("N")+".pdf",hash,report);
    }

    private sealed record Snapshot(List<EQAProgram> Programs,List<EQAEnrollment> Enrollments,List<EQAMapping> Mappings,List<EQARound> Rounds,List<EQASample> Samples,List<EQADeviation> Deviations);
    private static async Task<Snapshot> Load(QmsDbContext db,EqaPdfRequest? q,bool archived)
    {
        var pq=db.EQAPrograms.AsNoTracking(); if(archived)pq=pq.IgnoreQueryFilters(); if(q?.ProgramId is{} program)pq=pq.Where(p=>p.Id==program);
        var ps=await pq.ToListAsync(); var ids=ps.Select(p=>p.Id).ToList();
        var es=new List<EQAEnrollment>();var ms=new List<EQAMapping>();var rs=new List<EQARound>();var xs=new List<EQASample>();var ds=new List<EQADeviation>();
        if(q is null||q.Kind is EqaPdfKind.PROGRAM or EqaPdfKind.ENROLLMENT){var eq=db.EQAEnrollments.AsNoTracking();if(archived)eq=eq.IgnoreQueryFilters();eq=eq.Where(e=>ids.Contains(e.ProgramId));if(q?.RecordId is{} eid)eq=eq.Where(e=>e.Id==eid);es=await eq.ToListAsync();}
        if(q is null||q.Kind is EqaPdfKind.PROGRAM or EqaPdfKind.MAPPING){var mq=db.EQAMappings.AsNoTracking();if(archived)mq=mq.IgnoreQueryFilters();mq=mq.Where(m=>ids.Contains(m.ProgramId));if(q?.RecordId is{} mid)mq=mq.Where(m=>m.Id==mid);ms=await mq.ToListAsync();}
        if(q is null||q.Kind is EqaPdfKind.PROGRAM or EqaPdfKind.ROUNDS or EqaPdfKind.ROUND or EqaPdfKind.SAMPLE or EqaPdfKind.DEVIATION)
        {
            var rq=db.EQARounds.AsNoTracking();if(archived)rq=rq.IgnoreQueryFilters();rq=rq.Where(r=>ids.Contains(r.ProgramId));if(q?.RoundId is{} rid)rq=rq.Where(r=>r.Id==rid);if(q?.Year is{} year)rq=rq.Where(r=>r.Year==year);rs=await rq.ToListAsync();
            var rids=rs.Select(r=>r.Id).ToList();
            if(q is null||q.Kind is EqaPdfKind.ROUND or EqaPdfKind.SAMPLE){var xq=db.EQASamples.AsNoTracking().Where(x=>rids.Contains(x.RoundId));if(q?.RecordId is{} xid)xq=xq.Where(x=>x.Id==xid);xs=await xq.ToListAsync();}
            if(q is null||q.Kind is EqaPdfKind.ROUND or EqaPdfKind.DEVIATION){var dq=db.EQADeviations.AsNoTracking();if(archived)dq=dq.IgnoreQueryFilters();dq=dq.Where(d=>rids.Contains(d.RoundId));if(q?.RecordId is{} did)dq=dq.Where(d=>d.Id==did);ds=await dq.ToListAsync();}
        }
        return new(ps,es,ms,rs,xs,ds);
    }
    private static void Program(List<ControlledRecordField> f,EQAProgram p)
    {
        f.Add(new("Programa · "+p.Id,Context(p)+$"\nCoordinador: {V(p.CoordinatorEntity)}; área: {V(p.Area)}\nSubárea: {p.SubArea}; tipo de muestra: {p.SampleType}\nPeriodicidad: {V(p.Periodicity)}; rondas/año previstas: {p.ExpectedRoundsPerYear}; muestras/ronda previstas: {p.ExpectedSamplesPerRound}\nPruebas cubiertas: {V(p.CoveredTests)}\nParámetros evaluados: {V(p.EvaluatedParameters)}\nResultado objetivo: {V(p.TargetResult)}\nCriterios generales de aceptación: {V(p.GeneralAcceptanceCriteria)}\nResponsable ID: {V(p.ResponsibleUserId)}\nNotas: {V(p.Notes)}\n"+Deleted(p.IsDeleted,p.DeletedAt,p.DeletedByUserId),true));
    }
    private static void Enrollment(List<ControlledRecordField> f,EQAEnrollment e)=>f.Add(new("Inscripción · "+e.Id,$"Programa ID: {e.ProgramId}; año guardado: {e.Year}; estado: {e.Status}\nSolicitud: {V(e.RequestDate)}; confirmación: {V(e.ConfirmationDate)}\nCódigo de participante: {V(e.ParticipantCode)}\nResponsable ID: {V(e.ResponsibleUserId)}\nCoste: {V(e.Cost)} (moneda no guardada); criticidad declarada: {V(e.IsCritical)}\nEvidencia declarada: {Present(e.EvidenceFileName,e.EvidenceFilePath)}\nNotas: {V(e.Notes)}\n"+Deleted(e.IsDeleted,e.DeletedAt,e.DeletedByUserId)+"\nSe omiten usuario/URL de plataforma externa; no acredita inscripción efectiva, pago o acreditación.",true));
    private static void Mapping(List<ControlledRecordField> f,EQAMapping m)=>f.Add(new("Cobertura de prueba · "+m.Id,$"Programa ID: {m.ProgramId}; método ID: {V(m.MethodId)}\nPrueba interna: {V(m.InternalTestName)}\nPanel: {V(m.Panel)}; tipo resultado: {m.ResultType}\nNivel de cobertura declarado: {V(m.CoverageLevel)}; criticidad: {V(m.Criticidad)}\nAlcance acreditado, marca guardada: {V(m.AlcanceAcreditado)}\nNotas: {V(m.Notes)}\n"+Deleted(m.IsDeleted,m.DeletedAt,m.DeletedByUserId)+"\nNo consulta la ficha/versión del método ni verifica alcance de acreditación o cobertura suficiente.",true));
    private static void Sample(List<ControlledRecordField> f,EQASample x)
    {
        f.Add(new("Muestra · "+x.Id,$"Ronda ID: {x.RoundId}\nCódigo interno: {V(x.InternalCode)}; externo: {V(x.ExternalCode)}; tipo: {V(x.SampleType)}\nRecepción: {V(x.ReceiptDate)}; estado: {x.ReceiptStatus}; integridad declarada: {x.Integrity}\nTemperatura recepción: {V(x.TempAtReceipt)}; volumen recibido: {V(x.ReceivedVolume)} (unidades no guardadas)\nTransporte: {V(x.TransportConditions)}; anticoagulante: {V(x.Anticoagulant)}\nDescarga: {V(x.DownloadDate)}; referencia de archivo declarada: {Present(x.FileName)}\nFormato: {V(x.FileFormat)}; tamaño guardado: {V(x.FileSize)} bytes\nChecksum guardado, NO verificado: {V(x.IntegrityChecksum)}\nSoftware: {V(x.AnalysisSoftware)}; versión: {V(x.SoftwareVersion)}",true));
        f.Add(new("Procesamiento y envío de muestra · "+x.Id,$"Inicio: {V(x.ProcessingStart)}; fin: {V(x.ProcessingEnd)}\nDescripción: {V(x.ProcessDescription)}\nEquipo ID: {V(x.EquipmentId)}\nProcedimiento rutinario, declaración: {V(x.FollowedRoutineProcedure)}\nJustificación de desviaciones: {V(x.DeviationsJustification)}\nEvidencia de procesamiento declarada: {Present(x.ProcessingEvidencePath)}\nEvidencia de envío declarada: {Present(x.SubmittedEvidencePath)}\nRemitente ID: {V(x.SubmittedByUserId)}; fecha envío: {V(x.SubmissionDate)}\nNotas: {V(x.Notes)}\nNo consulta identidad/equipo, no prueba tratamiento rutinario, envío real o revisión independiente.",true));
        f.Add(new("Resultados enviados guardados · muestra "+x.Id,V(x.SubmittedResultsJson)+"\nCampo SubmittedResultsJson literal, sea JSON o texto libre. No se ejecuta, recalcula, deserializa como instrucciones o valida su estructura/unidades/concordancia con el informe externo."));
    }
    private static void Deviation(List<ControlledRecordField> f,EQADeviation d)=>f.Add(new("Desviación · "+d.Id,$"Ronda ID: {d.RoundId}; tipo: {V(d.DeviationType)}; gravedad: {d.Severity}\nCausa probable: {V(d.ProbableCause)}\nImpacto clínico declarado: {V(d.ClinicalImpact)}\nActuación registrada: {V(d.ActionTaken)}\nCAPA/NC referenciada ID: {V(d.LinkedCapaId)} (sin consultar contenido, existencia o cierre)\nEstado guardado: {V(d.Status)}\nEvidencia declarada: {Present(d.EvidenceFileName,d.EvidenceFilePath)}\nMétodo de eficacia: {V(d.EffectivenessMethod)}\nResultado de eficacia guardado: {V(d.EffectivenessOutcome)}; fecha: {V(d.EffectivenessEvaluationDate)}\nEvidencia de eficacia declarada: {Present(d.EffectivenessEvidencePath)}\n"+Deleted(d.IsDeleted,d.DeletedAt,d.DeletedByUserId)+"\nEl modelo no guarda fecha/actor de cierre ni verificador de eficacia separados. Estado/fecha/texto no acreditan cierre formal, independencia o eficacia favorable; no se inventan responsables/plazos.",true));
    private static string Context(EQAProgram p)=>$"Programa ID: {p.Id}; código actual: {V(p.InternalCode)}\nNombre actual: {V(p.Name)}; proveedor actual: {V(p.Provider)}\nEstado actual: {p.Status}; programa en papelera: {V(p.IsDeleted)}";
    private static string RoundIdentity(EQARound r)=>$"Ronda ID: {r.Id}; programa ID: {r.ProgramId}; año guardado: {r.Year}; número: {r.RoundNumber}\nCódigo externo: {V(r.ExternalCode)}; estado: {r.Status}; tipo: {r.RoundType}";
    private static string Deleted(bool deleted,DateTime? at,Guid? by)=>$"Papelera: {V(deleted)}; fecha registrada: {V(at)}; actor ID: {V(by)}";
    private static string Present(params string?[] values)=>values.Any(v=>!string.IsNullOrWhiteSpace(v))?"Sí, referencia guardada; no comprueba archivo ni disponibilidad":"No consta referencia";
    private static string V(object? value)=>value switch{null=>"No consta",string s when string.IsNullOrWhiteSpace(s)=>"No consta",DateTime d when d==DateTime.MinValue=>"No consta (fecha sin informar)",DateTime d=>d.ToString("dd/MM/yyyy HH:mm:ss",CultureInfo.InvariantCulture),bool b=>b?"Sí":"No",decimal n=>n.ToString(CultureInfo.InvariantCulture),_=>Convert.ToString(value,CultureInfo.InvariantCulture)??"No consta"};
    public static string Title(EqaPdfKind kind)=>kind switch{EqaPdfKind.CATALOG=>"Catálogo de programas EQA",EqaPdfKind.PROGRAM=>"Ficha de programa EQA",EqaPdfKind.ENROLLMENT=>"Inscripción a programa EQA",EqaPdfKind.MAPPING=>"Cobertura de prueba en EQA",EqaPdfKind.ROUNDS=>"Listado de rondas EQA",EqaPdfKind.ROUND=>"Expediente de ronda EQA",EqaPdfKind.SAMPLE=>"Muestra y resultados EQA",_=>"Desviación y seguimiento EQA"};
    private static DocumentWorkflowException Unavailable()=>new("El registro o su padre no están disponibles en el ámbito elegido. Compruebe selección y opción de papelera.");
    private static async Task<QMSFlowDoc.Domain.Identity.ApplicationUser> Require(QmsDbContext db,Guid id){var user=await DocumentControlSupport.PermissionAsync(db,id,"EQA",p=>p.CanPrint);if(user.LockoutEnabled&&user.LockoutEnd>DateTimeOffset.UtcNow)throw new UnauthorizedAccessException("Cuenta bloqueada.");return user;}
    private static void Validate(EqaPdfRequest q)
    {
        var child=q.Kind is EqaPdfKind.ENROLLMENT or EqaPdfKind.MAPPING or EqaPdfKind.SAMPLE or EqaPdfKind.DEVIATION;
        var round=q.Kind is EqaPdfKind.ROUND or EqaPdfKind.SAMPLE or EqaPdfKind.DEVIATION;
        if(!Enum.IsDefined(q.Kind)||q.ProgramId==Guid.Empty||q.RoundId==Guid.Empty||q.RecordId==Guid.Empty||
           q.Kind==EqaPdfKind.CATALOG&&q.ProgramId.HasValue||q.Kind is not(EqaPdfKind.CATALOG or EqaPdfKind.ROUNDS)&&!q.ProgramId.HasValue||
           round!=q.RoundId.HasValue||child!=q.RecordId.HasValue||q.Kind!=EqaPdfKind.ROUNDS&&q.Year.HasValue||q.Year is <1 or >9999)
            throw new DocumentWorkflowException("Seleccione un modelo EQA y sus registros de origen sin combinar ámbitos o años no válidos.");
    }
}

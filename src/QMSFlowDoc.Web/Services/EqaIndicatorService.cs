using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using QMSFlowDoc.Domain.Entities;
using QMSFlowDoc.Domain.Identity;
using QMSFlowDoc.Infrastructure.Persistence;
using QMSFlowDoc.Infrastructure.Services.Documents;

namespace QMSFlowDoc.Web.Services;

public sealed record EqaIndicatorQuery(int ReceiptYear, bool IncludeMethodLinks = true);
public enum EqaReceiptBucket { SATISFACTORY, UNSATISFACTORY, NOT_EVALUABLE_DECLARED, CANCELLED, PENDING_OR_INCONSISTENT }
public sealed record EqaReceiptRow(Guid Id, Guid ProgramId, string ProgramCode, EQAStatus ProgramStatus, int StoredYear, DateTime Receipt, DateTime? Evaluation, DateTime? Submission, EQARoundStatus Status, EQAPerformance Outcome);
public sealed record EqaReceiptSummary(int Received, int Satisfactory, int Unsatisfactory, int NotEvaluable, int Cancelled, int PendingOrInconsistent, int FutureReceipts, int UndatedAll, int UndatedStoredYear, int ArchivedOrMissingParent)
{
    public int EvaluatedDenominator => Satisfactory + Unsatisfactory;
    public decimal? ObservedPercentage => EvaluatedDenominator == 0 ? null : Math.Round(100m*Satisfactory/EvaluatedDenominator,2,MidpointRounding.AwayFromZero);
}
public sealed record EqaDeclaredLink(Guid Id, Guid? MethodId, Guid ProgramId, string ProgramCode, EQAStatus ProgramStatus, string DeclaredLevel, IReadOnlyList<Guid> DatedConfirmedEnrollments, int UndatedConfirmations, int FutureConfirmations);
public sealed record EqaMethodInventory(Guid Id, string Code, string Name, string? CurrentVersion, DateTime? EffectiveDate, int ApprovedCurrentVersionMatches, IReadOnlyList<EqaDeclaredLink> Links);
public sealed record EqaCoverageInventory(int EnrollmentYear, IReadOnlyList<EqaMethodInventory> ActiveMethods, IReadOnlyList<EqaDeclaredLink> UnreconciledLinks, int NonActiveMethods, int UnknownMethodStatus)
{
    public int WithDeclaredLinks => ActiveMethods.Count(m=>m.Links.Count>0);
    public int WithoutDeclaredLinks => ActiveMethods.Count-WithDeclaredLinks;
}
public sealed record EqaIndicatorSnapshot(EqaIndicatorQuery Query, Guid CaptureId, DateTime CapturedUtc, DateOnly LocalCut, string Laboratory, Guid EmitterId, string EmitterName, IReadOnlyList<EqaReceiptRow> Rounds, EqaReceiptSummary Summary, EqaCoverageInventory? Coverage, bool CanPrint, string Hash);
public sealed record EqaIndicatorPdf(byte[] Bytes,string FileName,ControlledRecordReport Report,EqaIndicatorSnapshot Snapshot);
public interface IEqaIndicatorRenderer{byte[] Render(ControlledRecordReport report);}
public sealed class EqaIndicatorRenderer:IEqaIndicatorRenderer{public byte[] Render(ControlledRecordReport report)=>new ControlledRecordPdfService().Create(report);}

/// <summary>Read-only reconciliation sources for I-05, not an approved indicator or certification of coverage.</summary>
public sealed class EqaIndicatorService(IDbContextFactory<QmsDbContext> contexts,ControlledRecordAccessService access,TimeProvider clock,IEqaIndicatorRenderer renderer)
{
    public const string Version="1.0-recepcion-inventario";
    public const string SubmissionRules="Si hay fecha de envío informada, no puede ser anterior al día de recepción, posterior al corte o posterior al día de evaluación. La cronología incoherente queda pendiente, no computable. Una fecha de envío ausente no prueba no participación. Se comparan días guardados, no instantes de una zona reconstruida.";
    public const string SatisfactionRule="Criterio de diseño confirmado por el laboratorio el 29/10/2026: SATISFACTORY, ACCEPTABLE y ACCEPTABLE_WITH_OBSERVATIONS se incluyen como satisfactorias, manteniendo su desglose. No es aprobación institucional de configuración/metas ni autorización clínica.";
    public const string Scope="Dos componentes separados de I-05 (IND-CIT-EVAL-001 v2.1, pendiente de aprobación). A: satisfacción observada entre rondas con evaluación computable, por año de recepción real. B: inventario ACTUAL de métodos activos y vínculos EQA declarados para conciliar cobertura, no una tasa de cobertura acreditada. No sumar ni compensar ambos componentes ni usar 100 menos UNSATISFACTORY de la antigua cohorte Year. No crea/modifica indicadores, metas, métodos, resultados, aprobaciones, acciones ni liberación clínica. Fuentes editables capturadas ahora: no reconstrucción histórica al 31 de diciembre. Sin pacientes, muestras EQA detalladas, scores, comentarios libres, credenciales, costes, informes o anexos. La ausencia de registros no prueba cumplimiento ni completitud del universo.";
    public const string RoundRules="A: RealReceiptDate informada, distinta de fecha mínima, año igual al elegido y día no posterior al corte actual Europe/Madrid. No se usa Year para asignar recepción ni RealReportDate como sustituto. Se preserva el calendario guardado, sin atribuir zona a fechas históricas. Programas/rondas no eliminados y padres existentes; todos los estados de programa se muestran como ACTUALES, no históricos. Canceladas y NOT_EVALUABLE declaradas se separan, sin convertirlas en satisfactorias. Computable: estado EVALUATED/CLOSED/CLOSED_WITH_ACTIONS, conclusión reconocida entre las cuatro evaluables, fecha interna de evaluación informada, no anterior al día de recepción ni posterior al corte. Denominador OBSERVADO: satisfactorias + UNSATISFACTORY computables. Pendientes, fechas incoherentes y códigos desconocidos se muestran aparte; no se ocultan como cumplimiento ni se supone evaluabilidad. NOT_EVALUABLE y falta de envío no acreditan causa ni aprobación de exclusión/no participación: faltan datos estructurados y contraste de evidencia primaria. Esta proporción no cierra el denominador institucional de rondas evaluables recibidas. Cero denominador: no calculable.";
    public const string CoverageRules="B al corte ACTUAL: TODOS los métodos ACTIVE guardados, también si falta fecha efectiva/versión o hay incoherencias, para no inflar cobertura. Aprobación de versión: solo coincidencia exacta de CurrentVersion con una versión APPROVED fechada no después del corte; no verifica informe ni vigencia clínica. Vínculos: mappings/programas no eliminados; nivel de cobertura es texto declarado, incluso el valor por defecto Completa, NO evidencia de cobertura completa. Inscripciones: CONFIRMED del año local actual con fecha válida no posterior al corte; confirmadas sin fecha se señalan aparte. Este año es independiente del año de recepción A. Programa activo, mapping e inscripción NO bastan para declarar cobertura. Faltan clasificación revisada de métodos que requieren cobertura, alcance/frecuencia/participación, alternativas aprobadas y fechas/evidencias de vigencia. No se calcula numerador/denominador ni porcentaje B. Sin vínculo no significa sin alternativa externa. Catálogo actual, no cartera histórica reconstruida.";

    public async Task<bool> CanReadMethodsAsync(ClaimsPrincipal p)
    {
        var actor=await access.RequireAsync(p,"Quality",x=>x.CanRead);
        await using var db=await contexts.CreateDbContextAsync();await Require(db,actor.UserId,new(2000,false),false);
        return (await access.GetAsync(p,"Methods"))?.Permissions.CanRead==true;
    }
    public static bool IsSatisfactory(EQAPerformance o)=>o is EQAPerformance.SATISFACTORY or EQAPerformance.ACCEPTABLE or EQAPerformance.ACCEPTABLE_WITH_OBSERVATIONS;
    public static EqaReceiptBucket Bucket(EqaReceiptRow r,DateOnly cut)
    {
        if(r.Status==EQARoundStatus.CANCELLED)return EqaReceiptBucket.CANCELLED;
        if(!Enum.IsDefined(r.Status)||!Enum.IsDefined(r.Outcome))return EqaReceiptBucket.PENDING_OR_INCONSISTENT;
        if(r.Outcome==EQAPerformance.NOT_EVALUABLE)return EqaReceiptBucket.NOT_EVALUABLE_DECLARED;
        if(r.Status is not(EQARoundStatus.EVALUATED or EQARoundStatus.CLOSED or EQARoundStatus.CLOSED_WITH_ACTIONS)||r.Evaluation==null||r.Evaluation.Value==DateTime.MinValue||r.Evaluation.Value.Date<r.Receipt.Date||DateOnly.FromDateTime(r.Evaluation.Value)>cut)return EqaReceiptBucket.PENDING_OR_INCONSISTENT;
        if(r.Submission.HasValue&&r.Submission!=DateTime.MinValue&&(r.Submission.Value.Date<r.Receipt.Date||DateOnly.FromDateTime(r.Submission.Value)>cut||r.Submission.Value.Date>r.Evaluation.Value.Date))return EqaReceiptBucket.PENDING_OR_INCONSISTENT;
        return IsSatisfactory(r.Outcome)?EqaReceiptBucket.SATISFACTORY:r.Outcome==EQAPerformance.UNSATISFACTORY?EqaReceiptBucket.UNSATISFACTORY:EqaReceiptBucket.PENDING_OR_INCONSISTENT;
    }
    public static string BucketLabel(EqaReceiptBucket b)=>b switch{EqaReceiptBucket.SATISFACTORY=>"Satisfactoria computable",EqaReceiptBucket.UNSATISFACTORY=>"No satisfactoria computable",EqaReceiptBucket.NOT_EVALUABLE_DECLARED=>"No evaluable declarada: causa/exclusión por contrastar",EqaReceiptBucket.CANCELLED=>"Cancelada: no computa como satisfactoria",_=>"Pendiente o incoherente: no acredita conclusión computable"};
    public async Task<EqaIndicatorSnapshot> ReadAsync(ClaimsPrincipal principal,EqaIndicatorQuery q)
    {
        if(q.ReceiptYear is <2000 or >2100)throw new ArgumentException("Seleccione año de recepción entre 2000 y 2100.");
        var actor=await access.RequireAsync(principal,"Quality",p=>p.CanRead);
        var print=actor.Permissions.CanPrint&&(await access.RequireAsync(principal,"EQA",p=>p.CanRead)).Permissions.CanPrint;
        if(q.IncludeMethodLinks)print&=(await access.RequireAsync(principal,"Methods",p=>p.CanRead)).Permissions.CanPrint;
        await using var db=await contexts.CreateDbContextAsync();await using var tx=await db.Database.BeginTransactionAsync();var user=await Require(db,actor.UserId,q,false);
        var captured=clock.GetUtcNow().UtcDateTime;var cut=DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(captured,TimeZoneInfo.FindSystemTimeZoneById("Europe/Madrid")));var end=cut.ToDateTime(TimeOnly.MinValue).AddDays(1);
        var raw=await(from r in db.EQARounds.AsNoTracking() join p in db.EQAPrograms.AsNoTracking() on r.ProgramId equals p.Id where !r.IsDeleted&&!p.IsDeleted&&r.RealReceiptDate.HasValue&&r.RealReceiptDate.Value!=DateTime.MinValue&&r.RealReceiptDate.Value.Year==q.ReceiptYear orderby r.RealReceiptDate,r.Id select new EqaReceiptRow(r.Id,p.Id,p.InternalCode,p.Status,r.Year,r.RealReceiptDate!.Value,r.InternalEvaluationDate,r.RealSubmissionDate,r.Status,r.GlobalOutcome)).ToListAsync();
        var received=raw.Where(r=>r.Receipt<end).ToArray();var groups=received.GroupBy(r=>Bucket(r,cut)).ToDictionary(g=>g.Key,g=>g.Count());int N(EqaReceiptBucket b)=>groups.GetValueOrDefault(b);
        var undated=await(from r in db.EQARounds.AsNoTracking() join p in db.EQAPrograms.AsNoTracking() on r.ProgramId equals p.Id where !r.IsDeleted&&!p.IsDeleted&&(!r.RealReceiptDate.HasValue||r.RealReceiptDate==DateTime.MinValue) select r.Year).ToListAsync();
        var archived=await db.EQARounds.IgnoreQueryFilters().AsNoTracking().CountAsync(r=>r.RealReceiptDate.HasValue&&r.RealReceiptDate.Value!=DateTime.MinValue&&r.RealReceiptDate.Value.Year==q.ReceiptYear&&r.RealReceiptDate<end&&(r.IsDeleted||!db.EQAPrograms.IgnoreQueryFilters().Any(p=>p.Id==r.ProgramId&&!p.IsDeleted)));
        var summary=new EqaReceiptSummary(received.Length,N(EqaReceiptBucket.SATISFACTORY),N(EqaReceiptBucket.UNSATISFACTORY),N(EqaReceiptBucket.NOT_EVALUABLE_DECLARED),N(EqaReceiptBucket.CANCELLED),N(EqaReceiptBucket.PENDING_OR_INCONSISTENT),raw.Count-received.Length,undated.Count,undated.Count(y=>y==q.ReceiptYear),archived);
        EqaCoverageInventory? coverage=q.IncludeMethodLinks?await ReadCoverage(db,cut):null;
        var lab=await db.SystemSettings.AsNoTracking().Where(s=>s.Key=="Laboratory.OrganizationName").Select(s=>s.Value).FirstOrDefaultAsync()??"QMSFlowDoc";var id=Guid.NewGuid();var name=DocumentControlSupport.Name(user);
        var hash=Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new{Version,SatisfactionRule,Scope,RoundRules,SubmissionRules,CoverageRules,q,id,captured,cut,lab,EmitterId=actor.UserId,EmitterName=name,received,summary,coverage})));
        await tx.CommitAsync();await using(var fresh=await contexts.CreateDbContextAsync())await Require(fresh,actor.UserId,q,false);
        return new(q,id,captured,cut,lab,actor.UserId,name,Array.AsReadOnly(received),summary,coverage,print,hash);
    }
    private static async Task<EqaCoverageInventory> ReadCoverage(QmsDbContext db,DateOnly cut)
    {
        var end=cut.ToDateTime(TimeOnly.MinValue).AddDays(1);
        var methods=await db.Methods.AsNoTracking().Where(m=>m.Status==MethodStatus.ACTIVE).OrderBy(m=>m.Code).ThenBy(m=>m.Id).Select(m=>new{m.Id,m.Code,m.Name,m.CurrentVersion,m.EffectiveDate}).ToListAsync();
        var versions=await db.MethodVersions.AsNoTracking().Select(v=>new{v.MethodId,v.Version,v.Status,v.ApprovedAt}).ToListAsync();
        var mappings=await(from m in db.EQAMappings.AsNoTracking() join p in db.EQAPrograms.AsNoTracking() on m.ProgramId equals p.Id where !m.IsDeleted&&!p.IsDeleted orderby m.Id select new{m.Id,m.MethodId,m.ProgramId,p.InternalCode,p.Status,m.CoverageLevel}).ToListAsync();
        var enrollments=await db.EQAEnrollments.AsNoTracking().Where(e=>!e.IsDeleted&&e.Year==cut.Year&&e.Status==EQAEnrollmentStatus.CONFIRMED).Select(e=>new{e.Id,e.ProgramId,e.ConfirmationDate}).ToListAsync();
        var links=mappings.Select(m=>new EqaDeclaredLink(m.Id,m.MethodId,m.ProgramId,m.InternalCode,m.Status,m.CoverageLevel,Array.AsReadOnly(enrollments.Where(e=>e.ProgramId==m.ProgramId&&e.ConfirmationDate.HasValue&&e.ConfirmationDate!=DateTime.MinValue&&e.ConfirmationDate<end).Select(e=>e.Id).OrderBy(x=>x).ToArray()),enrollments.Count(e=>e.ProgramId==m.ProgramId&&(!e.ConfirmationDate.HasValue||e.ConfirmationDate==DateTime.MinValue)),enrollments.Count(e=>e.ProgramId==m.ProgramId&&e.ConfirmationDate>=end))).ToArray();
        var active=methods.Select(m=>new EqaMethodInventory(m.Id,m.Code,m.Name,m.CurrentVersion,m.EffectiveDate,versions.Count(v=>v.MethodId==m.Id&&!string.IsNullOrWhiteSpace(m.CurrentVersion)&&v.Version==m.CurrentVersion&&string.Equals(v.Status,"APPROVED",StringComparison.OrdinalIgnoreCase)&&v.ApprovedAt.HasValue&&v.ApprovedAt!=DateTime.MinValue&&v.ApprovedAt<end),Array.AsReadOnly(links.Where(l=>l.MethodId==m.Id).ToArray()))).ToArray();
        var ids=methods.Select(m=>m.Id).ToHashSet();var states=await db.Methods.AsNoTracking().Select(m=>m.Status).ToListAsync();
        return new(cut.Year,Array.AsReadOnly(active),Array.AsReadOnly(links.Where(l=>!l.MethodId.HasValue||!ids.Contains(l.MethodId.Value)).ToArray()),states.Count(s=>s!=MethodStatus.ACTIVE),states.Count(s=>!Enum.IsDefined(s)));
    }
    public async Task<EqaIndicatorPdf> ExportAsync(ClaimsPrincipal principal,EqaIndicatorQuery q)
    {
        var actor=await access.RequireAsync(principal,"Quality",p=>p.CanPrint);await using(var db=await contexts.CreateDbContextAsync())await Require(db,actor.UserId,q,true);
        var s=await ReadAsync(principal,q);if(!s.CanPrint)throw new UnauthorizedAccessException("Permiso de impresión insuficiente en las fuentes elegidas.");
        var n=s.Summary;
        var sections=new List<ControlledRecordSection>{
            new("ALCANCE","I-05: fuentes separadas y corte",new ControlledRecordField[]{
                new("Identificación",$"Centro: {s.Laboratory}\nCaptura: {s.CapturedUtc:dd/MM/yyyy HH:mm:ss} UTC; ID: {s.CaptureId}\nEmisor: {s.EmitterName}; cuenta: {s.EmitterId}\nA: año de RECEPCIÓN {q.ReceiptYear}; evaluación disponible al corte actual {s.LocalCut:dd/MM/yyyy}\nB: {(s.Coverage==null?"No solicitado; no se consultó Métodos":"Inventario actual e inscripción "+s.Coverage.EnrollmentYear)}\nVersión: {Version}; SHA-256 de instantánea: {s.Hash}"),
                new("Alcance",Scope),new("Criterio de satisfacción confirmado",SatisfactionRule),new("Reglas del componente A",RoundRules),new("Comprobación de envío",SubmissionRules),new("Reglas del inventario B",q.IncludeMethodLinks?CoverageRules:"No solicitado; no se ha leído el catálogo de Métodos.")}),
            new("RESULTADO-A","Recepciones: proporción observada, no I-05 institucional cerrado",new ControlledRecordField[]{
                new("Resultado local",$"Recibidas seleccionadas: {n.Received}\nSatisfactorias computables (tres categorías): {n.Satisfactory}\nUNSATISFACTORY computables: {n.Unsatisfactory}\nDenominador observado evaluado: {n.EvaluatedDenominator}\nProporción observada: {Percent(n.ObservedPercentage)}\nPendientes/incoherentes: {n.PendingOrInconsistent}; NOT_EVALUABLE declaradas: {n.NotEvaluable}; canceladas: {n.Cancelled}\nRecepciones futuras del año, fuera de corte: {n.FutureReceipts}\nSin recepción en todos los Year: {n.UndatedAll}; de ellas con Year {q.ReceiptYear}: {n.UndatedStoredYear}\nRecibidas excluidas por papelera/padre ausente o eliminado: {n.ArchivedOrMissingParent}"),
                new("Desglose de satisfactorias",string.Join("\n",new[]{EQAPerformance.SATISFACTORY,EQAPerformance.ACCEPTABLE,EQAPerformance.ACCEPTABLE_WITH_OBSERVATIONS}.Select(o=>$"{o}: {s.Rounds.Count(r=>r.Outcome==o&&Bucket(r,s.LocalCut)==EqaReceiptBucket.SATISFACTORY)}"))),
                new("Faltantes y participación",$"Sin fecha de envío: {s.Rounds.Count(r=>!r.Submission.HasValue||r.Submission==DateTime.MinValue)}. No equivale a no participación: contraste evidencia y causa. No hay motivos tipificados de no evaluabilidad/exclusión; un texto libre no se considera justificación verificada. Pendientes, desconocidas y faltantes impiden presentar este recuento como toda la población evaluable recibida.")})};
        sections.Add(new("RONDAS-A","Todas las rondas seleccionadas, sin truncar filas",s.Rounds.Select(r=>new ControlledRecordField("Ronda · "+r.Id,$"Programa: {r.ProgramCode}; ID: {r.ProgramId}; estado ACTUAL: {r.ProgramStatus}\nYear guardado: {r.StoredYear} (no define esta cohorte)\nRecepción real: {Date(r.Receipt)}; evaluación interna: {Date(r.Evaluation)}; envío real: {Date(r.Submission)}\nEstado: {r.Status}; conclusión: {r.Outcome}\nClasificación: {BucketLabel(Bucket(r,s.LocalCut))}",true)).DefaultIfEmpty(new("Sin rondas","No hay recepciones seleccionadas; no equivale a cumplimiento.")).ToArray()));
        if(s.Coverage is{}c)
        {
            var fields=new List<ControlledRecordField>{new("Cobertura porcentual B: NO CALCULABLE",$"Inventario actual: {s.LocalCut:dd/MM/yyyy}; inscripciones año {c.EnrollmentYear}, independiente de A.\nMétodos ACTIVE: {c.ActiveMethods.Count}; con vínculos declarados: {c.WithDeclaredLinks}; sin vínculos declarados: {c.WithoutDeclaredLinks}\nMétodos fuera de ACTIVE: {c.NonActiveMethods}; de ellos estado desconocido: {c.UnknownMethodStatus}\nVínculos sin método activo conciliado: {c.UnreconciledLinks.Count}\nNo se conoce de forma estructurada qué métodos requieren cobertura, alternativas aprobadas ni vigencia. No dividir vínculos/métodos como cobertura certificada.")};
            fields.AddRange(c.ActiveMethods.Select(m=>new ControlledRecordField("Método ACTUAL · "+m.Code,$"ID: {m.Id}; nombre: {m.Name}\nVersión actual guardada: {m.CurrentVersion??"No consta"}; fecha efectiva: {Date(m.EffectiveDate)}\nCoincidencias APPROVED fechadas al corte: {m.ApprovedCurrentVersionMatches} (no firma, informe verificado ni vigencia clínica)\n{(m.Links.Count==0?"Sin vínculo EQA declarado: no prueba ausencia de alternativa externa.":string.Join("\n",m.Links.Select(LinkText)))}",true)));
            sections.Add(new("INVENTARIO-B","Catálogo actual y vínculos declarados: conciliación, no cobertura acreditada",fields));
            if(c.UnreconciledLinks.Count>0)sections.Add(new("VINCULOS-B","Vínculos sin método activo identificado",c.UnreconciledLinks.Select(l=>new ControlledRecordField("Mapping · "+l.Id,LinkText(l),true)).ToArray()));
        }
        var report=new ControlledRecordReport("QMSFlowDoc","I05-FUENTE / "+s.CaptureId.ToString("N")[..12],"EQA: recepción y conciliación de cobertura","Consulta provisional",Version,s.CaptureId.ToString("N"),sections);var bytes=renderer.Render(report);
        await using(var db=await contexts.CreateDbContextAsync())
        {
            await using var tx=await db.Database.BeginTransactionAsync();var user=await Require(db,actor.UserId,q,true);
            DocumentControlSupport.Audit(db,actor.UserId,DocumentControlSupport.Name(user),"EXPORT_EQA_INDICATOR_SOURCES_PDF","EqaIndicatorSources",s.CaptureId,$"Consulta {JsonSerializer.Serialize(q)}; versión {Version}; corte {s.CapturedUtc:O}; instantánea {s.Hash}; PDF SHA-256 {Convert.ToHexString(SHA256.HashData(bytes))}");await db.SaveChangesAsync();await tx.CommitAsync();
        }
        return new(bytes,$"EQA_fuentes_I05_{q.ReceiptYear}_{s.CaptureId:N}.pdf",report,s);
    }
    public static string Percent(decimal? value)=>value.HasValue?value.Value.ToString("0.00")+" %":"No calculable";
    public static string Date(DateTime? value)=>!value.HasValue||value==DateTime.MinValue?"No consta":value.Value.ToString("dd/MM/yyyy HH:mm:ss");
    public static string LinkText(EqaDeclaredLink l)=>$"Mapping {l.Id}; método: {l.MethodId?.ToString()??"Sin identidad"}; programa {l.ProgramCode} ({l.ProgramId}), estado ACTUAL {l.ProgramStatus}; nivel DECLARADO: {l.DeclaredLevel}\nInscripciones CONFIRMED fechadas año actual: {l.DatedConfirmedEnrollments.Count}; IDs: {string.Join(", ",l.DatedConfirmedEnrollments)}; confirmadas sin fecha: {l.UndatedConfirmations}; con fecha futura: {l.FutureConfirmations}. No demuestra cobertura aprobada/vigente.";
    private static async Task<ApplicationUser> Require(QmsDbContext db,Guid id,EqaIndicatorQuery q,bool print)
    {
        var user=await DocumentControlSupport.PermissionAsync(db,id,"Quality",p=>print?p.CanPrint:p.CanRead);await DocumentControlSupport.PermissionAsync(db,id,"EQA",p=>print?p.CanPrint:p.CanRead);if(q.IncludeMethodLinks)await DocumentControlSupport.PermissionAsync(db,id,"Methods",p=>print?p.CanPrint:p.CanRead);
        if(user.LockoutEnabled&&user.LockoutEnd>DateTimeOffset.UtcNow)throw new UnauthorizedAccessException("Cuenta bloqueada.");return user;
    }
}

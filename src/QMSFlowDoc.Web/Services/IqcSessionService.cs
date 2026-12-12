using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using QMSFlowDoc.Application.Services.Documents;
using QMSFlowDoc.Domain.Entities;
using QMSFlowDoc.Domain.Identity;
using QMSFlowDoc.Infrastructure.Persistence;
using QMSFlowDoc.Infrastructure.Auditing;
using QMSFlowDoc.Infrastructure.Services.Documents;

namespace QMSFlowDoc.Web.Services;

public sealed record IqcRequiredControl(Guid Id, string Name);
public sealed record IqcPlanRequest(Guid EquipmentId, DateTime RequiredBeforeLocal, string ProcedureReference, string[] RequiredControls, string PlanningEvidence, string Notes);
public sealed record IqcFactRequest(IqcSessionFactKind Kind, DateTime OccurredAtLocal, Guid? ControlId, IqcSessionOutcome? Outcome, DateTime? ValidUntilLocal, DateTime? EndAtLocal, string EvidenceReference, string Notes);
public sealed record IqcEquipmentChoice(Guid Id, string Label);
public sealed record IqcSessionAssessment(IqcSessionOutcome Outcome, string Explanation, bool Cancelled);
public sealed record IqcSessionCard(IqcScheduledSession Plan, IqcSessionAssessment Assessment, bool Reviewed, bool RetrospectivePlan, IqcScheduledSession? OriginalPlan = null, IReadOnlyList<IqcSessionRevision>? History = null);
public sealed record IqcProgramCorrection(string ProcedureReference, string PlanningEvidence, string PlanningNotes, IqcRequiredControl[] Controls);
public sealed record IqcAmendmentRequest(IqcRevisionKind Kind, Guid? TargetFactId, IqcFactRequest? Replacement, IqcProgramCorrection? Program, bool FactualErrorConfirmed, string Reason, string EvidenceReference);
public sealed record IqcSessionMonth(int Year, int Month, DateTime CaptureUtc, IReadOnlyList<IqcSessionCard> Sessions, IReadOnlyList<IqcEquipmentChoice> Equipment, int Due, int Excluded, int Conforming, int PendingReview, int Future, bool CanCreate, bool CanApprove, bool CanPrint, bool CanAmend = false, bool CanWithdraw = false)
{
    public int Denominator => Due - Excluded;
    public decimal? Percentage => Denominator == 0 ? null : Math.Round(100m * Conforming / Denominator, 2);
}
public sealed record IqcSessionPdf(byte[] Bytes, string FileName, ControlledRecordReport Report, string SnapshotHash);
public interface IIqcSessionRenderer { byte[] Render(ControlledRecordReport report); }
public sealed class IqcSessionRenderer : IIqcSessionRenderer
{
    public byte[] Render(ControlledRecordReport report) => new ControlledRecordPdfService().Create(report);
}

/// <summary>Declared local schedule/evidence; never an instrument/LIS release gate or an approved indicator configuration.</summary>
public sealed class IqcSessionService(IDbContextFactory<QmsDbContext> contexts, ControlledRecordAccessService access, UserManager<ApplicationUser> users, TimeProvider clock, IIqcSessionRenderer renderer, IAuditIntegrityKeyProvider? integrityKeys = null)
{
    public const string TimeZoneId = "Europe/Madrid";
    public const string Version = "1.1-jornada-citometro";
    public const string Scope = "Unidad confirmada por el laboratorio: una jornada por citómetro, sin duplicar equipo/día. Registro local declarado: no prueba que todas las jornadas del laboratorio estén programadas. El resultado mensual es provisional, no el I-04 institucional aprobado. Deben validarse el programa completo de QC de cada citómetro, criterios/validez, cobertura de intervalos de uso, fuente, calendario y configuración local. No se deduce una sesión de cada resultado IQC ni se autoriza el equipo o la liberación de resultados. Las referencias de evidencia son declaradas: el revisor debe contrastarlas en su repositorio primario. No introducir datos de pacientes. Un fallo se conserva aunque haya recuperación posterior. Sin metas o aprobaciones automáticas.";
    public const string Calculation = "Cohorte: jornadas programadas con fecha local en el mes seleccionado, exigibles al corte UTC. Denominador: exigibles menos cancelaciones anteriores a la necesidad de QC, justificadas y revisadas. Las jornadas sin QC, sin intervalos de uso o sin revisión siguen en el denominador; las futuras se muestran aparte. Numerador: jornadas con revisión autenticada y QC declarado válido en TODOS los intervalos asistenciales declarados. Para cada control requerido, el último intento estrictamente anterior al inicio del intervalo debe ser conforme y mantener su validez hasta su fin; una marca temporal idéntica no acredita el orden. Ningún fallo/no evaluable puede caer dentro del intervalo. Si se renueva QC o se interrumpe el uso, declarar los intervalos separados. El fin de la jornada debe haber pasado para revisarla, salvo cancelación. Una recuperación entre intervalos puede ser válida, pero no corrige uso previo sin QC válido. Solo se excluyen cancelaciones sin controles ni actividad registrada y previas al inicio previsto; es una restricción conservadora del circuito local, pendiente de validar. Cero denominador: no calculable. No inferir completitud de jornadas ni ausencia de resultados liberados sin QC desde este registro.";

    public static IReadOnlyList<IqcRequiredControl> Controls(IqcScheduledSession s) => JsonSerializer.Deserialize<IqcRequiredControl[]>(s.RequiredControlsJson) ?? [];
    public static DateTime Utc(DateTime local, string zone = TimeZoneId)
    {
        local = DateTime.SpecifyKind(local, DateTimeKind.Unspecified); var tz = TimeZoneInfo.FindSystemTimeZoneById(zone);
        if (tz.IsInvalidTime(local) || tz.IsAmbiguousTime(local)) throw new DocumentWorkflowException("Hora local inexistente o ambigua por cambio horario. Debe resolverse su desplazamiento antes de registrarla; no se supondrá una hora.");
        return TimeZoneInfo.ConvertTimeToUtc(local, tz);
    }
    public static IqcSessionAssessment Assess(IqcScheduledSession s)
    {
        if (s.Facts.Any(f => f.Kind == IqcSessionFactKind.CANCELLATION)) return new(IqcSessionOutcome.NOT_EVALUABLE, "Cancelación justificada anterior a necesidad de QC; excluible únicamente tras revisión autenticada.", true);
        var windows = s.Facts.Where(f => f.Kind == IqcSessionFactKind.USE_INTERVAL).ToList();
        if (windows.Count == 0) return new(IqcSessionOutcome.NOT_EVALUABLE, "Faltan intervalos asistenciales declarados. No consta que el QC cubra el uso.", false);
        var controls = Controls(s); if (controls.Count == 0) return new(IqcSessionOutcome.NOT_EVALUABLE, "Programa de QC no definido.", false);
        foreach (var window in windows)
        foreach (var required in controls)
        {
            var attempts = s.Facts.Where(f => f.Kind == IqcSessionFactKind.CONTROL && f.ControlId == required.Id).OrderByDescending(f => f.OccurredAtLocal).ToList();
            var before = attempts.FirstOrDefault(f => f.OccurredAtLocal < window.OccurredAtLocal);
            if (before == null) return new(IqcSessionOutcome.NOT_EVALUABLE, $"No consta QC previo: {required.Name}, intervalo {window.OccurredAtLocal:dd/MM HH:mm}.", false);
            var failure = attempts.FirstOrDefault(f => f.OccurredAtLocal < before.OccurredAtLocal && f.Outcome != IqcSessionOutcome.CONFORMING);
            if (before.Outcome == IqcSessionOutcome.CONFORMING && failure!=null && !attempts.Any(f=>f.OccurredAtLocal>failure.OccurredAtLocal && f.OccurredAtLocal<=before.OccurredAtLocal && f.Outcome==IqcSessionOutcome.CONFORMING && !string.IsNullOrWhiteSpace(f.Notes)))
                return new(IqcSessionOutcome.NOT_EVALUABLE, $"Falta gestión de recuperación tras rectificación/incorporación histórica: {required.Name}.", false);
            if (window.EndAtLocal == null || before.Outcome != IqcSessionOutcome.CONFORMING || before.ValidUntilLocal < window.EndAtLocal || before.ValidUntilLocal == null
                || attempts.Any(f => f.OccurredAtLocal >= window.OccurredAtLocal && f.OccurredAtLocal <= window.EndAtLocal && f.Outcome != IqcSessionOutcome.CONFORMING))
                return new(IqcSessionOutcome.FAILED, $"QC no conforme o sin validez durante todo el intervalo: {required.Name}, {window.OccurredAtLocal:dd/MM HH:mm}.", false);
        }
        return new(IqcSessionOutcome.CONFORMING, "El QC declarado cubre todos los intervalos declarados. Requiere revisión humana de completitud, evidencias e impacto; no habilita uso asistencial.", false);
    }

    public async Task<IqcSessionMonth> ReadAsync(ClaimsPrincipal principal, int year, int month)
    {
        ValidateMonth(year, month); var actor = await access.RequireAsync(principal, "Quality", p => p.CanRead);
        var equipmentAccess = await access.RequireAsync(principal, "Equipment", p => p.CanRead);
        await using var db = await contexts.CreateDbContextAsync(); await using var tx = await db.Database.BeginTransactionAsync(); await Require(db, principal, p => p.CanRead);
        var capture = Now; var from = new DateTime(year, month, 1); var to = from.AddMonths(1);
        var plans = await db.IqcScheduledSessions.AsNoTracking().Include(s => s.Facts).Include(s => s.Revisions).AsSplitQuery().Where(s => s.ScheduledDate >= from && s.ScheduledDate < to).OrderBy(s => s.ScheduledDate).ThenBy(s => s.EquipmentLabel).ToListAsync();
        await VerifyRevisionEvidence(db,plans);
        var equipment = await db.Equipments.AsNoTracking().Where(e => !e.IsDeleted).OrderBy(e => e.Name).Select(e => new IqcEquipmentChoice(e.Id, e.Name + " · " + e.InternalId)).ToListAsync();
        var cards = plans.Select(Card).ToList();
        var due = cards.Where(s => Utc(s.Plan.QcRequiredBeforeLocal, s.Plan.TimeZoneId) <= capture).ToList();
        return new(year, month, capture, cards, equipment, due.Count, due.Count(s => s.Reviewed && s.Assessment.Cancelled), due.Count(s => s.Reviewed && !s.Assessment.Cancelled && s.Assessment.Outcome == IqcSessionOutcome.CONFORMING), due.Count(s => !s.Reviewed), cards.Count - due.Count, actor.Permissions.CanCreate, actor.Permissions.CanApprove, actor.Permissions.CanPrint && equipmentAccess.Permissions.CanPrint, actor.Permissions.CanEdit && actor.Permissions.CanApprove, actor.IsAdmin);
    }

    public async Task<Guid> PlanAsync(ClaimsPrincipal principal, IqcPlanRequest request)
    {
        await using var db = await contexts.CreateDbContextAsync(); await using var tx = await db.Database.BeginTransactionAsync(); var user = await Require(db, principal, p => p.CanCreate);
        var local = Local(request.RequiredBeforeLocal); ValidateMonth(local.Year, local.Month); _ = Utc(local);
        var equipment = await db.Equipments.AsNoTracking().SingleOrDefaultAsync(e => e.Id == request.EquipmentId && !e.IsDeleted) ?? throw new DocumentWorkflowException("Seleccione un citómetro del inventario vigente.");
        var names = request.RequiredControls.Select(n => Clean(n, "Control requerido", 200)).ToArray();
        if (names.Length is < 1 or > 30 || names.Distinct(StringComparer.OrdinalIgnoreCase).Count() != names.Length) throw new DocumentWorkflowException("Declare entre 1 y 30 controles requeridos distintos; no se supondrá el programa de QC.");
        if (await db.IqcScheduledSessions.AnyAsync(s => s.EquipmentId == equipment.Id && s.ScheduledDate == local.Date)) throw new DocumentWorkflowException("Ya existe una jornada para ese citómetro y día. No cree un duplicado ni borre la original.");
        var plan = new IqcScheduledSession { Id = Guid.NewGuid(), EquipmentId = equipment.Id, EquipmentLabel = Clean(equipment.Name + (string.IsNullOrWhiteSpace(equipment.InternalId) ? "" : " · " + equipment.InternalId), "Equipo", 400), ScheduledDate = local.Date, QcRequiredBeforeLocal = local, TimeZoneId = TimeZoneId, ProcedureReference = Clean(request.ProcedureReference, "PNT/programa de QC y edición", 500), RequiredControlsJson = JsonSerializer.Serialize(names.Select(n => new IqcRequiredControl(Guid.NewGuid(), n))), PlanningEvidence = Clean(request.PlanningEvidence, "Evidencia de programación", 1000), PlanningNotes = Clean(request.Notes, "Notas de programación", 2000, false), CreatedAtUtc = Now, CreatedByUserId = user.Id, CreatedByName = DocumentControlSupport.Name(user) };
        db.IqcScheduledSessions.Add(plan); Audit(db, user, "PLAN_IQC_SESSION", plan.Id, JsonSerializer.Serialize(plan)); await db.SaveChangesAsync(); await tx.CommitAsync(); return plan.Id;
    }

    public async Task AppendAsync(ClaimsPrincipal principal, Guid sessionId, Guid revision, IqcFactRequest request)
    {
        await using var db = await contexts.CreateDbContextAsync(); await using var tx = await db.Database.BeginTransactionAsync(); var user = await Require(db, principal, p => p.CanCreate);
        var root = await Open(db, sessionId, revision); var s = IqcSessionRevisionHistory.Effective(root);
        var fact = PrepareFact(s,request,user,root.Revisions.Count==0);
        PersistFact(db,root,s,fact,IqcRevisionKind.APPEND_FACT,user);
        root.RevisionToken = Guid.NewGuid(); await db.SaveChangesAsync(); await tx.CommitAsync();
    }

    private IqcSessionFact PrepareFact(IqcScheduledSession s,IqcFactRequest request,ApplicationUser user,bool chronological,Guid? logicalId=null)
    {
        if (!Enum.IsDefined(request.Kind) || request.Kind == IqcSessionFactKind.REVIEW) throw new DocumentWorkflowException("Tipo de hecho no permitido; la revisión exige confirmación de identidad.");
        var when = Local(request.OccurredAtLocal);
        if (Utc(when, s.TimeZoneId) > Now) throw new DocumentWorkflowException("No se puede declarar como realizado un hecho futuro.");
        var fact = new IqcSessionFact { Id = logicalId ?? Guid.NewGuid(), SessionId = s.Id, Kind = request.Kind, OccurredAtLocal = when, EvidenceReference = Clean(request.EvidenceReference, "Referencia de evidencia primaria", 1000), Notes = Clean(request.Notes, "Gestión / justificación", 3000, false), RecordedAtUtc = Now, RecordedByUserId = user.Id, RecordedByName = DocumentControlSupport.Name(user) };
        if (s.Facts.Any(f => f.Kind == IqcSessionFactKind.CANCELLATION)) throw new DocumentWorkflowException("La jornada tiene una cancelación declarada. No puede añadirse actividad sin resolverla mediante enmienda trazable.");
        switch (request.Kind)
        {
            case IqcSessionFactKind.CONTROL:
                if (!Controls(s).Any(c => c.Id == request.ControlId) || request.Outcome == null || !Enum.IsDefined(request.Outcome.Value)) throw new DocumentWorkflowException("Seleccione un control requerido y su resultado.");
                if (when >= s.ScheduledDate.AddDays(1)) throw new DocumentWorkflowException("El control debe ser previo o corresponder a la jornada.");
                var attempts = s.Facts.Where(f => f.Kind == IqcSessionFactKind.CONTROL && f.ControlId == request.ControlId).OrderByDescending(f => f.OccurredAtLocal).ToList();
                if (attempts.Any(f=>f.OccurredAtLocal==when) || chronological && attempts.Any(f=>f.OccurredAtLocal>when)) throw new DocumentWorkflowException("No duplique marcas de un mismo control. En originales los intentos deben registrarse en orden; la incorporación retrospectiva requiere el circuito de enmienda.");
                var previous = attempts.FirstOrDefault(f=>f.OccurredAtLocal<when);
                fact.ControlId = request.ControlId; fact.Outcome = request.Outcome;
                if (request.Outcome == IqcSessionOutcome.CONFORMING)
                {
                    if (request.ValidUntilLocal == null) throw new DocumentWorkflowException("Indique hasta cuándo es válido el QC según su procedimiento; no se asigna una duración automática.");
                    fact.ValidUntilLocal = Local(request.ValidUntilLocal.Value);
                    if (Utc(fact.ValidUntilLocal.Value, s.TimeZoneId) < Utc(when, s.TimeZoneId)) throw new DocumentWorkflowException("La validez no puede terminar antes del control.");
                }
                if ((request.Outcome != IqcSessionOutcome.CONFORMING || previous?.Outcome is IqcSessionOutcome.FAILED or IqcSessionOutcome.NOT_EVALUABLE) && string.IsNullOrWhiteSpace(fact.Notes)) throw new DocumentWorkflowException("Documente la gestión del fallo/no evaluable o de la recuperación. El fallo original se conserva.");
                break;
            case IqcSessionFactKind.USE_INTERVAL:
                if (request.EndAtLocal == null) throw new DocumentWorkflowException("Indique el fin del intervalo de uso asistencial declarado.");
                fact.EndAtLocal = Local(request.EndAtLocal.Value);
                if (when.Date != s.ScheduledDate || fact.EndAtLocal <= when || fact.EndAtLocal > s.ScheduledDate.AddDays(1) || Utc(fact.EndAtLocal.Value, s.TimeZoneId) > Now) throw new DocumentWorkflowException("El intervalo debe estar concluido, comenzar en la jornada y terminar como máximo al inicio del día siguiente.");
                if (s.Facts.Any(f => f.Kind == IqcSessionFactKind.USE_INTERVAL && when < f.EndAtLocal && fact.EndAtLocal > f.OccurredAtLocal)) throw new DocumentWorkflowException("Los intervalos de uso no pueden solaparse.");
                break;
            case IqcSessionFactKind.CANCELLATION:
                if (when >= s.QcRequiredBeforeLocal || s.Facts.Any(f => f.Kind is IqcSessionFactKind.CONTROL or IqcSessionFactKind.USE_INTERVAL) || string.IsNullOrWhiteSpace(fact.Notes)) throw new DocumentWorkflowException("Solo se admite cancelación justificada previa a necesidad de QC, sin controles ni actividad registrados. Un QC fallido no se elimina del denominador cancelando la jornada.");
                break;
        }
        return fact;
    }

    private void PersistFact(QmsDbContext db,IqcScheduledSession root,IqcScheduledSession effective,IqcSessionFact fact,IqcRevisionKind kind,ApplicationUser user)
    {
        if(root.Revisions.Count==0) { db.IqcSessionFacts.Add(fact); Audit(db,user,kind==IqcRevisionKind.REVIEW?"REVIEW_IQC_SESSION":"APPEND_IQC_SESSION_FACT",fact.Id,JsonSerializer.Serialize(fact)); }
        else
        {
            effective.Facts.Add(fact);
            var r=IqcSessionRevisionHistory.Create(root,effective,kind,fact.Id,kind==IqcRevisionKind.REVIEW?"Nueva revisión autenticada sobre representación vigente":"Nuevo hecho tras enmienda; no altera originales",fact.EvidenceReference,Now,user.Id,DocumentControlSupport.Name(user));
            AddRevision(db,r,user);
        }
    }

    private static void AddRevision(QmsDbContext db,IqcSessionRevision r,ApplicationUser user)
    {
        db.IqcSessionRevisions.Add(r);
        DocumentControlSupport.Audit(db,user.Id,DocumentControlSupport.Name(user),"APPEND_IQC_SESSION_REVISION",nameof(IqcSessionRevision),r.Id,JsonSerializer.Serialize(r));
    }

    public async Task ReviewAsync(ClaimsPrincipal principal, Guid sessionId, Guid revision, bool complete, string evidence, string notes, string password)
    {
        if (!complete) throw new DocumentWorkflowException("Confirme que ha contrastado el programa completo de QC, todos los intervalos/evidencias de la jornada y la gestión de fallos e impacto.");
        await using var db = await contexts.CreateDbContextAsync(); var user = await Require(db, principal, p => p.CanApprove);
        // Authentication/failed-attempt counters must not roll back with a rejected record operation.
        await DocumentControlSupport.ConfirmAsync(db, users, user.Id, password);
        await using var write = await db.Database.BeginTransactionAsync(); user = await Require(db, principal, p => p.CanApprove); var root = await Open(db, sessionId, revision); var s = IqcSessionRevisionHistory.Effective(root);
        var a = Assess(s);
        if (!a.Cancelled && Utc(s.ScheduledDate.AddDays(1), s.TimeZoneId) > Now) throw new DocumentWorkflowException("La jornada aún no ha terminado. No cierre su revisión antes de finalizar el día local.");
        var fact = new IqcSessionFact { Id = Guid.NewGuid(), SessionId = s.Id, Kind = IqcSessionFactKind.REVIEW, Outcome = a.Outcome, OccurredAtLocal = TimeZoneInfo.ConvertTimeFromUtc(Now, TimeZoneInfo.FindSystemTimeZoneById(s.TimeZoneId)), RecordedAtUtc = Now, RecordedByUserId = user.Id, RecordedByName = DocumentControlSupport.Name(user), EvidenceReference = Clean(evidence, "Referencia de revisión/evidencias completas", 1000), Notes = Clean(notes, "Revisión de completitud, fallos e impacto", 3000) + $"\nEvaluación conservada; versión {Version}: " + a.Explanation };
        PersistFact(db,root,s,fact,IqcRevisionKind.REVIEW,user); root.RevisionToken = Guid.NewGuid(); await db.SaveChangesAsync(); await write.CommitAsync();
    }

    public async Task AmendAsync(ClaimsPrincipal principal,Guid sessionId,Guid revision,IqcAmendmentRequest request,string password)
    {
        if(request.Kind is not (IqcRevisionKind.AMEND_FACT or IqcRevisionKind.WITHDRAW_FACT or IqcRevisionKind.AMEND_PROGRAM or IqcRevisionKind.REOPEN) || !request.FactualErrorConfirmed)
            throw new DocumentWorkflowException("Confirme una corrección factual o reapertura justificada; no retire un fallo real para registrar una recuperación.");
        var reason=Clean(request.Reason,"Motivo factual / alcance e impacto de la corrección",3000); var evidence=Clean(request.EvidenceReference,"Evidencia primaria de la corrección",1000);
        await using var db=await contexts.CreateDbContextAsync(); var user=await Require(db,principal,p=>p.CanApprove); await DocumentControlSupport.PermissionAsync(db,user.Id,"Quality",p=>p.CanEdit);
        await DocumentControlSupport.ConfirmAsync(db,users,user.Id,password);
        await using var tx=await db.Database.BeginTransactionAsync(); user=await Require(db,principal,p=>p.CanApprove); await DocumentControlSupport.PermissionAsync(db,user.Id,"Quality",p=>p.CanEdit);
        var root=await Load(db,sessionId,revision); var s=IqcSessionRevisionHistory.Effective(root); Guid? target=request.TargetFactId;
        if(root.Revisions.Count==0)await VerifyAuthenticatedAudit(db);
        if(request.Kind==IqcRevisionKind.REOPEN)
        {
            target=s.Facts.SingleOrDefault(f=>f.Kind==IqcSessionFactKind.REVIEW)?.Id ?? throw new DocumentWorkflowException("La representación ya está pendiente de revisión.");
        }
        else if(request.Kind==IqcRevisionKind.AMEND_PROGRAM)
        {
            var program=request.Program??throw new DocumentWorkflowException("Faltan referencias/programa corregidos.");
            var controls=program.Controls.Select(c=>new IqcRequiredControl(c.Id,Clean(c.Name,"Control requerido",200))).ToArray();
            if(controls.Length is <1 or >30 || controls.Any(c=>c.Id==Guid.Empty) || controls.Select(c=>c.Id).Distinct().Count()!=controls.Length || controls.Select(c=>c.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count()!=controls.Length)
                throw new DocumentWorkflowException("Declare de 1 a 30 requisitos distintos con identidad estable.");
            var oldIds=Controls(s).Select(c=>c.Id).ToHashSet(); var newIds=controls.Select(c=>c.Id).ToHashSet();
            if(s.Facts.Any(f=>f.Kind==IqcSessionFactKind.CONTROL && f.ControlId.HasValue && !newIds.Contains(f.ControlId.Value))) throw new DocumentWorkflowException("No retire un requisito con controles vigentes. Si son registros erróneos, su retirada lógica exige primero administrador y evidencia.");
            if(controls.Any(c=>!oldIds.Contains(c.Id) && root.Facts.Any(f=>f.ControlId==c.Id))) throw new DocumentWorkflowException("No reutilice identidades históricas retiradas para otro requisito.");
            s.ProcedureReference=Clean(program.ProcedureReference,"PNT/programa y edición",500);s.PlanningEvidence=Clean(program.PlanningEvidence,"Evidencia de planificación",1000);s.PlanningNotes=Clean(program.PlanningNotes,"Notas de planificación",2000,false);s.RequiredControlsJson=JsonSerializer.Serialize(controls);target=null;
        }
        else
        {
            var old=s.Facts.SingleOrDefault(f=>f.Id==target)??throw new DocumentWorkflowException("Seleccione un hecho vigente de esta jornada.");
            if(old.Kind==IqcSessionFactKind.REVIEW)throw new DocumentWorkflowException("La conclusión de revisión no se edita. Reabra o corrija sus evidencias y realice una nueva revisión.");
            s.Facts.Remove(old);
            if(request.Kind==IqcRevisionKind.WITHDRAW_FACT)
            {
                var admin=await (from m in db.UserRoles join r in db.Roles on m.RoleId equals r.Id where m.UserId==user.Id && r.Name=="Administrador" select r.Id).AnyAsync();
                if(!admin)throw new UnauthorizedAccessException("Solo el administrador puede retirar lógicamente un hecho registrado por error. El original nunca se borra.");
            }
            else
            {
                var replacement=request.Replacement??throw new DocumentWorkflowException("Falta el hecho corregido.");
                if(replacement.Kind!=old.Kind)throw new DocumentWorkflowException("No puede convertir un tipo de hecho en otro; conserve su identidad y finalidad.");
                s.Facts.Add(PrepareFact(s,replacement,user,false,old.Id));
            }
        }
        s.Facts.RemoveAll(f=>f.Kind==IqcSessionFactKind.REVIEW);
        if(s.Facts.Any(f=>f.Kind==IqcSessionFactKind.CANCELLATION) && s.Facts.Any(f=>f.Kind is IqcSessionFactKind.CONTROL or IqcSessionFactKind.USE_INTERVAL))throw new DocumentWorkflowException("Una cancelación no puede coexistir con controles o actividad vigentes.");
        var entry=IqcSessionRevisionHistory.Create(root,s,request.Kind,target,reason,evidence,Now,user.Id,DocumentControlSupport.Name(user)); AddRevision(db,entry,user);root.RevisionToken=Guid.NewGuid(); await db.SaveChangesAsync();await tx.CommitAsync();
    }

    public async Task<IqcSessionPdf> ExportAsync(ClaimsPrincipal principal, int year, int month, Guid? sessionId = null)
    {
        var view = await ReadAsync(principal, year, month); if (!view.CanPrint) throw new UnauthorizedAccessException("Se requiere imprimir en Calidad y Equipamiento.");
        string lab; ApplicationUser emitter; await using (var db = await contexts.CreateDbContextAsync()) { emitter = await Require(db, principal, p => p.CanPrint, true); lab = await db.SystemSettings.AsNoTracking().Where(s => s.Key == "Laboratory.OrganizationName").Select(s => s.Value).FirstOrDefaultAsync() ?? "QMSFlowDoc"; }
        var selected = sessionId == null ? view.Sessions : view.Sessions.Where(s => s.Plan.Id == sessionId).ToArray();
        if (sessionId != null && selected.Count == 0) throw new DocumentWorkflowException("Jornada no encontrada en el mes seleccionado.");
        var emission = Guid.NewGuid(); var snapshot = JsonSerializer.SerializeToUtf8Bytes(new { Version, Scope, Calculation, lab, EmitterId = emitter.Id, EmitterName = DocumentControlSupport.Name(emitter), view.Year, view.Month, view.CaptureUtc, view.Due, view.Excluded, view.Conforming, view.Denominator, view.PendingReview, view.Future, view.Percentage, selected, emission });
        var hash = Convert.ToHexString(SHA256.HashData(snapshot));
        var sections = new List<ControlledRecordSection> { new("ALCANCE", "Jornadas IQC - identificación y alcance", new ControlledRecordField[] { new("Identificación", $"Centro: {lab}\nEmisor: {DocumentControlSupport.Name(emitter)}; cuenta: {emitter.Id}\nEmisión: {emission}; corte: {view.CaptureUtc:dd/MM/yyyy HH:mm:ss} UTC\nMes local: {month:00}/{year}; zona: {TimeZoneId}; versión de cálculo {Version}\nSHA-256 de la instantánea: {hash}"), new("Alcance", Scope), new("Reglas de cálculo", Calculation), new("Resultado local provisional al corte", $"Programadas: {view.Sessions.Count}; exigibles: {view.Due}; futuras: {view.Future}; canceladas revisadas excluidas: {view.Excluded}; denominador: {view.Denominator}; conformes revisadas: {view.Conforming}; pendientes de revisión: {view.PendingReview}; proporción: {(view.Percentage.HasValue ? view.Percentage.Value.ToString("0.00") + " %" : "No calculable")}.\nNo es una evaluación institucional ni certificación ISO. La impresión no es firma digital, cifrado o custodia definitiva. {(sessionId == null ? "Se incluye la cohorte local completa del mes al corte." : "Detalle de UNA jornada; los totales anteriores son la cohorte local del mes, no solo este detalle.")}") }) };
        foreach (var c in selected)
        {
            var s = c.Plan; var fields = new List<ControlledRecordField> { new("Programación vigente (original conservado)", $"ID: {s.Id}\nCitómetro: {s.EquipmentLabel}; ID inventario: {s.EquipmentId}\nJornada: {s.ScheduledDate:dd/MM/yyyy}; QC requerido antes de: {s.QcRequiredBeforeLocal:dd/MM/yyyy HH:mm:ss} ({s.TimeZoneId})\nProcedimiento y edición: {s.ProcedureReference}\nProgramación: {s.PlanningEvidence}\nNotas: {s.PlanningNotes}\nAlta ORIGINAL: {s.CreatedAtUtc:dd/MM/yyyy HH:mm:ss} UTC por {s.CreatedByName} ({s.CreatedByUserId})\nAlta retrospectiva: {(c.RetrospectivePlan ? "Sí; contrastar fuente de planificación" : "No")}\nRevisión vigente: {(c.Reviewed ? "Registrada" : "Pendiente")}; resultado: {Outcome(c.Assessment.Outcome)}\n{c.Assessment.Explanation}\nEntradas posteriores al original: {c.History?.Count??0}; una corrección/reapertura deja pendiente nueva revisión, no cambia la anterior."), new("Programa de QC declarado", string.Join("\n", Controls(s).Select(r => r.Name + " · ID: " + r.Id))) };
            foreach (var f in s.Facts.OrderBy(f => f.OccurredAtLocal).ThenBy(f => f.RecordedAtUtc).ThenBy(f => f.Id)) fields.Add(new("Hecho " + Kind(f.Kind), $"ID: {f.Id}; control: {Controls(s).FirstOrDefault(r => r.Id == f.ControlId)?.Name ?? "No procede"}\nOcurrió: {f.OccurredAtLocal:dd/MM/yyyy HH:mm:ss} ({s.TimeZoneId}); fin uso: {f.EndAtLocal:dd/MM/yyyy HH:mm:ss}; validez QC hasta: {f.ValidUntilLocal:dd/MM/yyyy HH:mm:ss}\nResultado: {(f.Outcome == null ? "No procede" : Outcome(f.Outcome.Value))}\nReferencia declarada: {f.EvidenceReference}\nGestión / revisión: {f.Notes}\nRegistrado: {f.RecordedAtUtc:dd/MM/yyyy HH:mm:ss} UTC por {f.RecordedByName} ({f.RecordedByUserId})", true));
            sections.Add(new("JORNADA", s.EquipmentLabel + " · " + s.ScheduledDate.ToString("dd/MM/yyyy"), fields));
            if(c.History?.Count>0 && c.OriginalPlan!=null)
            {
                var root=IqcSessionRevisionHistory.Original(c.OriginalPlan);root.Revisions=c.History.ToList();
                var originals=new List<ControlledRecordField>{new("Programa ORIGINAL sin sobrescritura",IqcSessionRevisionHistory.DescribeProgram(root))};
                originals.AddRange(root.Facts.OrderBy(f=>f.OccurredAtLocal).Select(f=>new ControlledRecordField("Hecho ORIGINAL",IqcSessionRevisionHistory.DescribeFact(root,f),true)));
                sections.Add(new("ORIGINALES",s.EquipmentLabel+" · "+s.ScheduledDate.ToString("dd/MM/yyyy"),originals));
                sections.Add(new("ENMIENDAS","Historial íntegro · "+s.ScheduledDate.ToString("dd/MM/yyyy"),c.History.OrderBy(r=>r.Sequence).Select(r=>new ControlledRecordField(IqcSessionRevisionHistory.Label(r.Kind)+" · entrada "+r.Sequence,IqcSessionRevisionHistory.DescribeChange(root,r))).ToArray()));
            }
        }
        var report = new ControlledRecordReport("QMSFlowDoc", "IQC-JORN / " + emission.ToString("N")[..12], "Registro de jornadas IQC", "Cálculo local provisional", Version, emission.ToString("N"), sections);
        var bytes = renderer.Render(report);
        await using (var db = await contexts.CreateDbContextAsync())
        {
            await using var tx = await db.Database.BeginTransactionAsync(); var user = await Require(db, principal, p => p.CanPrint, true);
            if(selected.Any(c=>c.History?.Count>0))await VerifyAuthenticatedAudit(db);
            Audit(db, user, "EXPORT_IQC_SESSION_PDF", emission, $"Corte {view.CaptureUtc:O}; mes {year}-{month:00}; detalle {sessionId}; instantánea {hash}; PDF SHA-256 {Convert.ToHexString(SHA256.HashData(bytes))}; versión {Version}"); await db.SaveChangesAsync(); await tx.CommitAsync();
        }
        return new(bytes, $"IQC_jornadas_{year}_{month:00}_{emission:N}.pdf", report, hash);
    }

    public static string Outcome(IqcSessionOutcome outcome) => outcome switch { IqcSessionOutcome.CONFORMING => "Conforme según evidencia declarada", IqcSessionOutcome.FAILED => "No conforme", _ => "No evaluable / faltante" };
    public static string Kind(IqcSessionFactKind k) => k switch { IqcSessionFactKind.CONTROL => "Intento QC", IqcSessionFactKind.USE_INTERVAL => "Intervalo de uso declarado", IqcSessionFactKind.CANCELLATION => "Cancelación justificada", _ => "Revisión autenticada" };
    public static IqcSessionCard Card(IqcScheduledSession s)
    {
        var effective=IqcSessionRevisionHistory.Effective(s); var review = effective.Facts.SingleOrDefault(f => f.Kind == IqcSessionFactKind.REVIEW);
        // Preserve the reviewed outcome/version rather than re-deciding historical reviews on each read.
        var assessment = review == null ? Assess(effective) : new IqcSessionAssessment(review.Outcome ?? IqcSessionOutcome.NOT_EVALUABLE, "Resultado conservado en la revisión vigente; las anteriores, si hay enmiendas, siguen en el historial.", effective.Facts.Any(f => f.Kind == IqcSessionFactKind.CANCELLATION));
        return new(effective, assessment, review != null, s.CreatedAtUtc > Utc(s.QcRequiredBeforeLocal, s.TimeZoneId),IqcSessionRevisionHistory.Original(s),s.Revisions.OrderBy(r=>r.Sequence).ToArray());
    }
    private DateTime Now => clock.GetUtcNow().UtcDateTime;
    private static DateTime Local(DateTime d) => DateTime.SpecifyKind(d, DateTimeKind.Unspecified);
    private static void ValidateMonth(int year, int month) { if (year is < 2000 or > 2100 || month is < 1 or > 12) throw new DocumentWorkflowException("Seleccione un mes válido entre 2000 y 2100."); }
    private static string Clean(string value, string label, int max, bool required = true)
    {
        value = (value ?? "").Trim(); if (value.Length > max || required && value.Length == 0 || value.Any(c => char.IsControl(c) && c != '\r' && c != '\n' && c != '\t')) throw new DocumentWorkflowException($"{label}: requerido y máximo {max} caracteres, sin caracteres de control."); return value;
    }
    private static async Task<ApplicationUser> Require(QmsDbContext db, ClaimsPrincipal p, Func<RolePermission, bool> allow, bool printing = false)
    {
        if (p.Identity?.IsAuthenticated != true || !Guid.TryParse(p.FindFirstValue(ClaimTypes.NameIdentifier), out var id)) throw new UnauthorizedAccessException("Identifíquese.");
        var user = await DocumentControlSupport.PermissionAsync(db, id, "Quality", allow); await DocumentControlSupport.PermissionAsync(db, id, "Equipment", q => printing ? q.CanPrint : q.CanRead);
        if (user.LockoutEnabled && user.LockoutEnd > DateTimeOffset.UtcNow) throw new UnauthorizedAccessException("Cuenta bloqueada."); return user;
    }
    private async Task<IqcScheduledSession> Load(QmsDbContext db, Guid id, Guid revision)
    {
        var s = await db.IqcScheduledSessions.Include(s => s.Facts).Include(s=>s.Revisions).AsSplitQuery().SingleOrDefaultAsync(s => s.Id == id) ?? throw new DocumentWorkflowException("Jornada no encontrada.");
        if (s.RevisionToken != revision) throw new DocumentWorkflowException("La jornada ha cambiado. Actualice y revise sus hechos antes de continuar.");
        await VerifyRevisionEvidence(db,[s]);
        return s;
    }
    private async Task<IqcScheduledSession> Open(QmsDbContext db,Guid id,Guid revision)
    {
        var s=await Load(db,id,revision);
        if(IqcSessionRevisionHistory.Effective(s).Facts.Any(f=>f.Kind==IqcSessionFactKind.REVIEW))throw new DocumentWorkflowException("Jornada revisada: requiere una enmienda o reapertura autenticada antes de añadir/corregir evidencias. Se conservará la revisión anterior.");return s;
    }
    private async Task VerifyAuthenticatedAudit(QmsDbContext db)
    {
        if(integrityKeys==null)throw new DocumentWorkflowException("La enmienda exige una clave de auditoría disponible; no se habilita un modo sin protección.");
        var result=await AuditChainIntegrityService.VerifyAsync(db,integrityKeys);
        if(!result.IsValid || !result.UsesAuthenticatedSequence)throw new DocumentWorkflowException("No se puede autenticar la auditoría de la jornada. Investigue la integridad antes de continuar.");
    }
    private async Task VerifyRevisionEvidence(QmsDbContext db,IReadOnlyList<IqcScheduledSession> roots)
    {
        var revisions=roots.SelectMany(s=>s.Revisions).ToArray();if(revisions.Length==0)return;
        await VerifyAuthenticatedAudit(db);var ids=revisions.Select(r=>r.Id).ToArray();
        var logs=await db.AuditLogs.AsNoTracking().Where(a=>a.EntityType==nameof(IqcSessionRevision)&&a.Action=="APPEND_IQC_SESSION_REVISION"&&a.EntityId.HasValue&&ids.Contains(a.EntityId.Value)).ToListAsync();
        foreach(var r in revisions)
        {
            var matches=logs.Where(a=>a.EntityId==r.Id&&a.UserId==r.RecordedByUserId).ToArray();
            IqcSessionRevision? signed=null;
            try{if(matches.Length==1)signed=JsonSerializer.Deserialize<IqcSessionRevision>(matches[0].Reason??"");}catch(JsonException){ }
            if(signed==null || typeof(IqcSessionRevision).GetProperties().Any(p=>!Equals(p.GetValue(r),p.GetValue(signed))))
                throw new DocumentWorkflowException("La enmienda no coincide con su evidencia auditada autenticada. No se calculará ni exportará como válida.");
        }
    }
    private static void Audit(QmsDbContext db, ApplicationUser user, string action, Guid id, string reason) => DocumentControlSupport.Audit(db, user.Id, DocumentControlSupport.Name(user), action, action == "PLAN_IQC_SESSION" ? nameof(IqcScheduledSession) : action == "EXPORT_IQC_SESSION_PDF" ? "IqcSessionMonth" : nameof(IqcSessionFact), id, reason);
}

using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using QMSFlowDoc.Domain.Entities;
using QMSFlowDoc.Domain.Identity;
using QMSFlowDoc.Infrastructure.Persistence;

namespace QMSFlowDoc.Web.Services;

public sealed record SecondaryUseAccess(ControlledRecordActor Actor, bool ReadAll, bool PrintAll, bool Manage, bool EditAll, bool Annul);

public sealed class SecondaryUseService(IDbContextFactory<QmsDbContext> contexts, ControlledRecordAccessService authorization, UserManager<ApplicationUser> users)
{
    public async Task<SecondaryUseAccess?> AccessAsync(ClaimsPrincipal user)
    {
        var own = await authorization.GetAsync(user, "SecondaryUse"); if (own?.Permissions.CanRead != true) return null;
        var other = await authorization.GetAsync(user, "SecondaryUseOversight"); var p = other?.Permissions; var all = p?.CanRead == true;
        return new(own, all, all && p!.CanPrint, all && p!.CanApprove, all && p!.CanEdit, all && p!.CanDelete && own.IsAdmin);
    }
    private async Task<SecondaryUseAccess> RequireAsync(ClaimsPrincipal user) => await AccessAsync(user) ?? throw new UnauthorizedAccessException();
    public async Task<List<SecondaryUseCase>> ListAsync(ClaimsPrincipal user)
    {
        var a = await RequireAsync(user); await using var db = await contexts.CreateDbContextAsync(); var member = "\"" + a.Actor.UserId + "\"";
        return await db.SecondaryUseCases.AsNoTracking().Where(c => a.ReadAll || c.RequesterUserId == a.Actor.UserId || c.ParticipantUsersJson.Contains(member))
            .Include(c => c.Batches).Include(c => c.Events).AsSplitQuery().OrderByDescending(c => c.CreatedAt).ToListAsync();
    }
    public async Task<SecondaryUseCase> GetAsync(ClaimsPrincipal user, Guid id, bool export = false)
    {
        var a = await RequireAsync(user); await using var db = await contexts.CreateDbContextAsync();
        var c = await db.SecondaryUseCases.AsNoTracking().Include(c => c.Batches).Include(c => c.Events).AsSplitQuery().SingleOrDefaultAsync(c => c.Id == id) ?? throw new UnauthorizedAccessException();
        CheckRead(a, c, export); return c;
    }
    public async Task<List<ImpartialityStaffOption>> StaffAsync(ClaimsPrincipal user)
    {
        await RequireAsync(user); await using var db = await contexts.CreateDbContextAsync();
        return await db.StaffProfiles.AsNoTracking().Where(s => s.IsActive && s.User != null && s.User.IsActive).OrderBy(s => s.User!.FullName)
            .Select(s => new ImpartialityStaffOption(s.Id, s.UserId!.Value, s.User!.FullName, s.PositionTitle, s.Department)).ToListAsync();
    }
    public async Task<Guid> SaveDraftAsync(ClaimsPrincipal user, Guid id, Guid revision, string title, SecondaryUsePlan input, string reason)
    {
        var a = await RequireAsync(user); Required(title, "título", 200); Required(reason, "motivo del alta/edición", 2000);
        await using var db = await contexts.CreateDbContextAsync(); var p = CleanPlan(input); var requester = await StaffAsync(db, p.RequesterStaffId);
        if (!(requester.UserId == a.Actor.UserId ? (id == Guid.Empty ? a.Actor.Permissions.CanCreate : a.Actor.Permissions.CanEdit) : a.EditAll)) throw new UnauthorizedAccessException();
        SecondaryUseCase c;
        if (id == Guid.Empty)
        {
            c = new() { Id = Guid.NewGuid(), CreatedByName = a.Actor.Name }; c.CaseNumber = $"USO-{DateTime.UtcNow:yyyyMMdd}-{c.Id.ToString("N")[..12].ToUpperInvariant()}"; db.SecondaryUseCases.Add(c);
        }
        else
        {
            c = await FindAsync(db, id, revision); CheckRead(a, c);
            if (c.RequesterUserId != a.Actor.UserId && !a.EditAll) throw new UnauthorizedAccessException();
            if (c.Status != SecondaryUseStatus.DRAFT) throw new ControlledRecordValidationException("Un plan autorizado no se sobrescribe: cree una nueva versión antes de aplicar cambios.");
        }
        var people = new List<ImpartialityStaffOption> { requester }; foreach (var person in p.ParticipantStaffIds) people.Add(await StaffAsync(db, person));
        c.RequesterUserId = requester.UserId; c.RequesterName = requester.Name; c.ParticipantUsersJson = JsonSerializer.Serialize(people.Select(s => s.UserId).Distinct());
        c.Title = title.Trim(); c.PlanJson = JsonSerializer.Serialize(p); c.ChangeReason = reason.Trim(); c.RevisionToken = Guid.NewGuid();
        Audit(db, a.Actor, id == Guid.Empty ? "CREATE" : "EDIT", nameof(SecondaryUseCase), c.Id, reason); await db.SaveChangesAsync(); return c.Id;
    }
    public async Task AuthoriseAsync(ClaimsPrincipal user, Guid id, Guid revision, string notes, string password)
    {
        var a = await RequireAsync(user); if (!a.Manage) throw new UnauthorizedAccessException(); Required(notes, "decisión y condiciones de autorización", 8000); await ConfirmAsync(a.Actor, password);
        await using var db = await contexts.CreateDbContextAsync(); var c = await FindAsync(db, id, revision);
        if (c.Status != SecondaryUseStatus.DRAFT) throw new ControlledRecordValidationException("Solo se autoriza un borrador.");
        if (c.RequesterUserId == a.Actor.UserId) throw new ControlledRecordValidationException("La comprobación final debe realizarla otra persona autorizada, distinta del solicitante.");
        var p = CleanPlan(SecondaryUseData.Plan(c)); var requester = await StaffAsync(db, p.RequesterStaffId);
        if (requester.UserId != c.RequesterUserId) throw new ControlledRecordValidationException("Cambió la vinculación del solicitante; actualice el borrador.");
        Required(requester.Position, "cargo del solicitante en Personal", 500); Required(requester.Department, "unidad del solicitante en Personal", 500);
        var evidence = ValidatePlan(p); var people = new List<ImpartialityStaffOption> { requester };
        foreach (var person in p.ParticipantStaffIds) people.Add(await StaffAsync(db, person));
        c.ParticipantsSnapshot = string.Join("\n", people.DistinctBy(s => s.UserId).Select(s => $"{s.Name}; {s.Position}; {s.Department}; ID {s.UserId}"));
        c.ParticipantUsersJson = JsonSerializer.Serialize(people.Select(s => s.UserId).Distinct()); c.AuthorisationEvidenceSnapshot = evidence;
        c.Status = SecondaryUseStatus.AUTHORISED; c.AuthorisedAt = DateTime.UtcNow; c.AuthorisedByName = a.Actor.Name;
        c.AuthorisationNotes = $"Roles QMS al confirmar: {await RolesAsync(db, a.Actor.UserId)}\n{notes.Trim()}"; c.RevisionToken = Guid.NewGuid();
        if (c.PreviousCaseId.HasValue)
        {
            var prior = await db.SecondaryUseCases.SingleAsync(x => x.Id == c.PreviousCaseId);
            if (prior.Status is not (SecondaryUseStatus.AUTHORISED or SecondaryUseStatus.SUSPENDED)) throw new ControlledRecordValidationException("La versión previa ya no admite sustitución; vuelva a consultar el expediente.");
            prior.Status = SecondaryUseStatus.SUPERSEDED; prior.RevisionToken = Guid.NewGuid(); EndNote(prior, a.Actor, $"Sustituido por versión {c.Version}");
            Audit(db, a.Actor, "SUPERSEDE", nameof(SecondaryUseCase), prior.Id, $"Nueva versión {c.Id}");
        }
        Audit(db, a.Actor, "AUTHORISE", nameof(SecondaryUseCase), id, notes); await db.SaveChangesAsync();
    }
    public async Task<Guid> NewVersionAsync(ClaimsPrincipal user, Guid id, Guid revision, string reason)
    {
        var a = await RequireAsync(user); Required(reason, "motivo y alcance del cambio", 2000); await using var db = await contexts.CreateDbContextAsync();
        var prior = await FindAsync(db, id, revision); CheckWrite(a, prior);
        if (prior.Status is not (SecondaryUseStatus.AUTHORISED or SecondaryUseStatus.SUSPENDED)) throw new ControlledRecordValidationException("Solo se versiona un plan autorizado o suspendido.");
        if (await db.SecondaryUseCases.AnyAsync(c => c.PreviousCaseId == id && c.Status == SecondaryUseStatus.DRAFT)) throw new ControlledRecordValidationException("Ya hay una versión en borrador.");
        var p = SecondaryUseData.Plan(prior); p.StartsOn = DateTime.Today; p.RequestedOn = DateTime.Today;
        p.Approvals = Enum.GetValues<SecondaryApprovalKind>().Select(k => new SecondaryUseApproval { Kind = k }).ToList();
        var next = new SecondaryUseCase { Id = Guid.NewGuid(), CaseNumber = prior.CaseNumber,
            Version = await db.SecondaryUseCases.Where(c => c.CaseNumber == prior.CaseNumber).MaxAsync(c => c.Version) + 1,
            PreviousCaseId = prior.Id, Title = prior.Title, PlanJson = JsonSerializer.Serialize(p), RequesterUserId = prior.RequesterUserId, RequesterName = prior.RequesterName,
            ParticipantUsersJson = prior.ParticipantUsersJson, CreatedByName = a.Actor.Name, ChangeReason = reason.Trim() };
        db.SecondaryUseCases.Add(next); prior.RevisionToken = Guid.NewGuid();
        Audit(db, a.Actor, "NEW_VERSION", nameof(SecondaryUseCase), next.Id, reason); await db.SaveChangesAsync(); return next.Id;
    }
    public async Task<Guid> SaveBatchAsync(ClaimsPrincipal user, Guid caseId, Guid caseRevision, Guid id, Guid revision, SecondaryUseBatchData input)
    {
        var a = await RequireAsync(user); await using var db = await contexts.CreateDbContextAsync(); var c = await FindAsync(db, caseId, caseRevision); CheckWrite(a, c); Active(c);
        await ActiveOperatorAsync(db, a.Actor.UserId); var p = CleanBatch(input);
        if (await db.SecondaryUseBatches.AnyAsync(b => b.CaseId == caseId && b.Code == p.Code && b.Id != id)) throw new ControlledRecordValidationException("Ya existe ese código de lote/intentona; no sobrescriba un lote anterior.");
        if (!string.IsNullOrWhiteSpace(p.PreviousAttemptCode) && !await db.SecondaryUseBatches.AnyAsync(b => b.CaseId == caseId && b.Code == p.PreviousAttemptCode && b.Status == SecondaryBatchStatus.BLOCKED)) throw new ControlledRecordValidationException("El intento previo debe identificar un lote bloqueado del mismo expediente.");
        SecondaryUseBatch batch;
        if (id == Guid.Empty) { batch = new() { Id = Guid.NewGuid(), CaseId = caseId, PreparedByUserId = a.Actor.UserId, PreparedByName = a.Actor.Name }; db.SecondaryUseBatches.Add(batch); }
        else
        {
            batch = await BatchAsync(db, id, revision); if (batch.CaseId != caseId) throw new UnauthorizedAccessException();
            if (batch.Status != SecondaryBatchStatus.DRAFT) throw new ControlledRecordValidationException("El lote comprobado, liberado o bloqueado no se edita. Registre un nuevo intento con código diferente.");
        }
        batch.Code = p.Code; batch.DataJson = JsonSerializer.Serialize(p); batch.RevisionToken = Guid.NewGuid(); c.RevisionToken = Guid.NewGuid();
        Audit(db, a.Actor, id == Guid.Empty ? "CREATE_BATCH" : "EDIT_BATCH", nameof(SecondaryUseBatch), batch.Id, "Lote de uso secundario; sin datos clínicos en QMS."); await db.SaveChangesAsync(); return batch.Id;
    }
    public async Task SubmitBatchAsync(ClaimsPrincipal user, Guid id, Guid revision, string password)
    {
        var a = await RequireAsync(user); await ConfirmAsync(a.Actor, password); await using var db = await contexts.CreateDbContextAsync(); var b = await BatchAsync(db, id, revision); var c = b.Case!;
        CheckWrite(a, c); Active(c); await ActiveOperatorAsync(db, a.Actor.UserId); if (b.Status != SecondaryBatchStatus.DRAFT) throw new ControlledRecordValidationException("Solo se confirma un lote en borrador.");
        ValidateBatch(c, SecondaryUseData.Batch(b), release: false);
        b.Status = SecondaryBatchStatus.AWAITING_REVIEW; b.CheckedAt = DateTime.UtcNow; b.CheckedByUserId = a.Actor.UserId; b.CheckedByName = a.Actor.Name;
        b.RevisionToken = Guid.NewGuid(); c.RevisionToken = Guid.NewGuid(); Audit(db, a.Actor, "SUBMIT_BATCH", nameof(SecondaryUseBatch), id, "Comprobación registrada; pendiente de decisión de uso."); await db.SaveChangesAsync();
    }
    public async Task DecideBatchAsync(ClaimsPrincipal user, Guid id, Guid revision, bool release, string reason, string password)
    {
        var a = await RequireAsync(user); Required(reason, "decisión, justificación y condiciones del lote", 8000); await ConfirmAsync(a.Actor, password);
        await using var db = await contexts.CreateDbContextAsync(); var b = await BatchAsync(db, id, revision); var c = b.Case!; CheckRead(a, c);
        if (release)
        {
            if (!a.Manage) throw new UnauthorizedAccessException(); Active(c);
            if (b.Status != SecondaryBatchStatus.AWAITING_REVIEW) throw new ControlledRecordValidationException("Confirme primero las comprobaciones; un lote bloqueado requiere un nuevo intento.");
            if (b.PreparedByUserId == a.Actor.UserId || b.CheckedByUserId == a.Actor.UserId) throw new ControlledRecordValidationException("La liberación requiere otra persona autorizada, distinta de quien preparó o confirmó el lote.");
            ValidateBatch(c, SecondaryUseData.Batch(b), release: true);
            b.Status = SecondaryBatchStatus.RELEASED; b.ReleasedAt = DateTime.UtcNow; b.ReleasedByName = a.Actor.Name; b.ReleaseDecision = reason.Trim();
        }
        else
        {
            CheckWrite(a, c); if (b.Status == SecondaryBatchStatus.BLOCKED) throw new ControlledRecordValidationException("El lote ya está bloqueado.");
            b.Status = SecondaryBatchStatus.BLOCKED; b.BlockedAt = DateTime.UtcNow; b.BlockedByName = a.Actor.Name; b.BlockReason = reason.Trim();
        }
        b.RevisionToken = Guid.NewGuid(); c.RevisionToken = Guid.NewGuid(); Audit(db, a.Actor, release ? "RELEASE_BATCH" : "BLOCK_BATCH", nameof(SecondaryUseBatch), id, reason); await db.SaveChangesAsync();
    }
    public async Task<Guid> AddEventAsync(ClaimsPrincipal user, Guid caseId, Guid caseRevision, SecondaryUseEventData input, string password)
    {
        var a = await RequireAsync(user); await ConfirmAsync(a.Actor, password); await using var db = await contexts.CreateDbContextAsync();
        var c = await FindAsync(db, caseId, caseRevision); CheckWrite(a, c); var p = JsonSerializer.Deserialize<SecondaryUseEventData>(JsonSerializer.Serialize(input))!;
        if (!Enum.IsDefined(p.Kind) || !Enum.IsDefined(p.Disposition) || p.OnDate == default || p.OnDate.Date > DateTime.Today) throw new ControlledRecordValidationException("Indique tipo y fecha válidos, sin fecha futura.");
        Required(p.Notes, "descripción y evidencia de la actuación, sin información clínica", 8000);
        var b = await db.SecondaryUseBatches.SingleOrDefaultAsync(b => b.Id == p.BatchId && b.CaseId == caseId) ?? throw new ControlledRecordValidationException("Seleccione un lote de esta versión del expediente.");
        var plan = SecondaryUseData.Plan(c); var past = await db.SecondaryUseEvents.AsNoTracking().Where(e => e.BatchId == b.Id && e.VoidedAt == null).ToListAsync();
        if (p.Kind is SecondaryEventKind.USE or SecondaryEventKind.DELIVERY)
        {
            await ActiveOperatorAsync(db, a.Actor.UserId);
            Active(c); if (b.Status != SecondaryBatchStatus.RELEASED || !b.ReleasedAt.HasValue || p.OnDate.Date < b.ReleasedAt.Value.ToLocalTime().Date) throw new ControlledRecordValidationException("Solo se registra uso de un lote liberado, en fecha posterior o igual a su liberación.");
            if (past.Any(e => SecondaryUseData.Event(e).Kind == SecondaryEventKind.DISPOSITION)) throw new ControlledRecordValidationException("El lote ya tiene destino final registrado; no admite nuevos usos.");
            if (!p.WithinAuthorisedScope) throw new ControlledRecordValidationException("Confirme que finalidad, elementos, destinatarios y condiciones coinciden con la autorización.");
            if (p.Recipients is null || p.Recipients.Count == 0 || p.Recipients.Any(r => !plan.Recipients.Contains(r, StringComparer.OrdinalIgnoreCase)) || !plan.Destinations.Contains(p.Destination, StringComparer.OrdinalIgnoreCase)) throw new ControlledRecordValidationException("Seleccione destinatarios y destino de la lista autorizada. Un cambio requiere nueva versión.");
            if (p.ExternalDelivery && !plan.ExternalRecipients) throw new ControlledRecordValidationException("No hay autorización de entrega externa.");
        }
        else if (p.Kind == SecondaryEventKind.INCIDENT)
        {
            Required(p.IncidentReference, "referencia al circuito RIES/DPD/institucional, sin duplicar datos sensibles", 1000);
            if (c.Status == SecondaryUseStatus.AUTHORISED) { c.Status = SecondaryUseStatus.SUSPENDED; EndNote(c, a.Actor, "Suspensión por incidencia: " + p.IncidentReference); }
        }
        else
        {
            if (past.Any(e => SecondaryUseData.Event(e).Kind == SecondaryEventKind.DISPOSITION)) throw new ControlledRecordValidationException("Ya consta un destino final. Solicite enmienda justificada si fue erróneo.");
            if (!plan.Destinations.Contains(p.Destination, StringComparer.OrdinalIgnoreCase)) throw new ControlledRecordValidationException("Seleccione un destino final de la lista autorizada.");
            if (p.Disposition == SecondaryDisposition.DESTRUCTION && (plan.RetentionHold || DateTime.Today < plan.RetentionUntil.Date || p.OnDate.Date < plan.RetentionUntil.Date)) throw new ControlledRecordValidationException("No puede declarar destrucción antes del plazo de conservación ni con obligación de custodia vigente.");
            if (p.OnDate.Date < b.CreatedAt.ToLocalTime().Date) throw new ControlledRecordValidationException("El destino final no puede ser anterior al lote.");
            if (past.Select(SecondaryUseData.Event).Any(e => (e.Kind is SecondaryEventKind.USE or SecondaryEventKind.DELIVERY) && e.OnDate.Date > p.OnDate.Date)) throw new ControlledRecordValidationException("El destino final no puede ser anterior al último uso/entrega registrado.");
            RestrictedEvidenceData.Require(p.Evidence);
        }
        if (p.Recipients?.Count > 30 || p.Destination?.Length > 1000 || p.IncidentReference?.Length > 1000) throw new ControlledRecordValidationException("Compruebe la longitud de las referencias y el número de destinatarios.");
        RestrictedEvidenceData.Snapshot(p.Evidence);
        var record = new SecondaryUseEvent { Id = Guid.NewGuid(), CaseId = c.Id, BatchId = b.Id, DataJson = JsonSerializer.Serialize(p), RecordedByUserId = a.Actor.UserId, RecordedByName = a.Actor.Name };
        db.SecondaryUseEvents.Add(record); c.RevisionToken = Guid.NewGuid(); b.RevisionToken = Guid.NewGuid();
        Audit(db, a.Actor, "ADD_EVENT", nameof(SecondaryUseEvent), record.Id, $"{p.Kind}; lote {b.Code}"); await db.SaveChangesAsync(); return record.Id;
    }
    public async Task VoidEventAsync(ClaimsPrincipal user, Guid id, Guid revision, string reason, string password)
    {
        var a = await RequireAsync(user); if (!a.Manage) throw new UnauthorizedAccessException(); Required(reason, "motivo de enmienda y actuación correctora", 2000); await ConfirmAsync(a.Actor, password);
        await using var db = await contexts.CreateDbContextAsync(); var e = await db.SecondaryUseEvents.Include(e => e.Case).SingleOrDefaultAsync(e => e.Id == id) ?? throw new ControlledRecordValidationException("No se encontró la actuación.");
        if (e.RevisionToken != revision) throw new DbUpdateConcurrencyException(); if (e.VoidedAt.HasValue) throw new ControlledRecordValidationException("La actuación ya está enmendada.");
        e.VoidedAt = DateTime.UtcNow; e.VoidedByName = a.Actor.Name; e.VoidReason = reason.Trim(); e.RevisionToken = Guid.NewGuid(); e.Case!.RevisionToken = Guid.NewGuid();
        if (e.Case.Status == SecondaryUseStatus.CLOSED) { e.Case.Status = SecondaryUseStatus.SUSPENDED; EndNote(e.Case, a.Actor, "Cierre afectado por enmienda de actuación " + id + ": " + reason); }
        Audit(db, a.Actor, "VOID_EVENT", nameof(SecondaryUseEvent), e.Id, reason); await db.SaveChangesAsync();
    }
    public async Task EndCaseAsync(ClaimsPrincipal user, Guid id, Guid revision, SecondaryUseStatus status, string reason, RestrictedEvidenceReference evidence, string password)
    {
        var a = await RequireAsync(user); Required(reason, "decisión y justificación", 8000); await ConfirmAsync(a.Actor, password); await using var db = await contexts.CreateDbContextAsync();
        var c = await FindAsync(db, id, revision); CheckRead(a, c);
        if (status == SecondaryUseStatus.SUSPENDED) { CheckWrite(a, c); if (c.Status != SecondaryUseStatus.AUTHORISED) throw new ControlledRecordValidationException("Solo se suspende un plan autorizado."); }
        else if (status == SecondaryUseStatus.ANNULLED) { if (!a.Annul) throw new UnauthorizedAccessException(); if (c.Status != SecondaryUseStatus.DRAFT) throw new ControlledRecordValidationException("Solo se anula un borrador; no se borra su contenido."); }
        else if (status == SecondaryUseStatus.REJECTED) { if (!a.Manage) throw new UnauthorizedAccessException(); if (c.Status != SecondaryUseStatus.DRAFT) throw new ControlledRecordValidationException("Solo se rechaza una solicitud en borrador."); }
        else if (status == SecondaryUseStatus.CLOSED)
        {
            if (!a.Manage) throw new UnauthorizedAccessException(); if (c.RequesterUserId == a.Actor.UserId) throw new ControlledRecordValidationException("El cierre debe comprobarlo otra persona autorizada.");
            if (c.Status is not (SecondaryUseStatus.AUTHORISED or SecondaryUseStatus.SUSPENDED)) throw new ControlledRecordValidationException("El estado no admite cierre.");
            var batches = await db.SecondaryUseBatches.Where(b => b.CaseId == id).ToListAsync();
            if (batches.Any(b => b.Status is SecondaryBatchStatus.DRAFT or SecondaryBatchStatus.AWAITING_REVIEW)) throw new ControlledRecordValidationException("Resuelva todos los lotes: decida su uso o bloquéelos antes de cerrar.");
            var events = await db.SecondaryUseEvents.AsNoTracking().Where(e => e.CaseId == id && e.VoidedAt == null).ToListAsync();
            if (batches.Any(b => !events.Any(e => e.BatchId == b.Id && SecondaryUseData.Event(e).Kind == SecondaryEventKind.DISPOSITION))) throw new ControlledRecordValidationException("Documente el destino final de cada lote, también de los bloqueados. Archivo no significa eliminación.");
            reason += "\nEvidencia de cierre: " + RestrictedEvidenceData.Require(evidence);
        }
        else throw new ControlledRecordValidationException("Operación de cierre/estado no válida.");
        c.Status = status; c.RevisionToken = Guid.NewGuid(); EndNote(c, a.Actor, reason); Audit(db, a.Actor, "SET_" + status, nameof(SecondaryUseCase), id, reason); await db.SaveChangesAsync();
    }
    public async Task<string> LaboratoryAsync(ClaimsPrincipal user)
    {
        await RequireAsync(user); await using var db = await contexts.CreateDbContextAsync(); return await db.SystemSettings.AsNoTracking().Where(s => s.Key == "Laboratory.OrganizationName").Select(s => s.Value).SingleOrDefaultAsync() ?? "Laboratorio no configurado - QMSFlowDoc";
    }
    public async Task LogExportAsync(ClaimsPrincipal user, Guid? id, string hash, string filter)
    {
        var a = await RequireAsync(user); if (id.HasValue) await GetAsync(user, id.Value, true); else if (!(a.ReadAll ? a.PrintAll : a.Actor.Permissions.CanPrint)) throw new UnauthorizedAccessException();
        await using var db = await contexts.CreateDbContextAsync(); Audit(db, a.Actor, "EXPORT", nameof(SecondaryUseCase), id ?? Guid.Empty, $"{filter}; SHA-256 del PDF: {hash}"); await db.SaveChangesAsync();
    }

    public static bool IsMember(SecondaryUseAccess a, SecondaryUseCase c) => c.RequesterUserId == a.Actor.UserId || SecondaryUseData.Read<List<Guid>>(c.ParticipantUsersJson).Contains(a.Actor.UserId);
    private static void CheckRead(SecondaryUseAccess a, SecondaryUseCase c, bool export = false)
    {
        var member = IsMember(a, c);
        if ((!a.ReadAll && !member) || (export && !(member ? a.Actor.Permissions.CanPrint : a.PrintAll))) throw new UnauthorizedAccessException();
    }
    private static void CheckWrite(SecondaryUseAccess a, SecondaryUseCase c)
    {
        CheckRead(a, c); if (!(IsMember(a, c) ? a.Actor.Permissions.CanEdit : a.EditAll)) throw new UnauthorizedAccessException();
    }
    public static bool IsActive(SecondaryUseCase c)
    {
        var p = SecondaryUseData.Plan(c); var day = DateTime.Today;
        return c.Status == SecondaryUseStatus.AUTHORISED && c.AuthorisedAt.HasValue && p.StartsOn.Date <= day && p.EndsOn.Date >= day && p.ReviewDueOn.Date >= day;
    }
    private static void Active(SecondaryUseCase c) { if (!IsActive(c)) throw new ControlledRecordValidationException("El plan no está autorizado y vigente (inicio, fin y revisión). No puede preparar, liberar ni utilizar nuevos lotes. Actualice por nueva versión o registre la incidencia/destino final."); }
    private static SecondaryUsePlan CleanPlan(SecondaryUsePlan source)
    {
        if (source is null || source.ParticipantStaffIds is null || source.ParticipantStaffIds.Count > 30 || source.Approvals is null || source.Approvals.Count != Enum.GetValues<SecondaryApprovalKind>().Length)
            throw new ControlledRecordValidationException("Compruebe participantes y los ocho circuitos de autorización.");
        var p = JsonSerializer.Deserialize<SecondaryUsePlan>(JsonSerializer.Serialize(source))!;
        if (!Enum.IsDefined(p.Purpose) || !Enum.IsDefined(p.Material) || !Enum.IsDefined(p.Protection) || !Enum.IsDefined(p.MaximumResidualRisk)) throw new ControlledRecordValidationException("Seleccione finalidad, material, protección y riesgo válidos.");
        foreach (var field in typeof(SecondaryUsePlan).GetProperties().Where(f => f.PropertyType == typeof(string))) Limit((string?)field.GetValue(p), 8000);
        p.ParticipantStaffIds = p.ParticipantStaffIds.Distinct().ToList(); p.Recipients = CleanList(p.Recipients, 30, 250); p.Destinations = CleanList(p.Destinations, 30, 1000);
        if (p.Approvals.Any(v => v is null || !Enum.IsDefined(v.Kind) || !Enum.IsDefined(v.Outcome)) || p.Approvals.Select(v => v.Kind).Distinct().Count() != p.Approvals.Count)
            throw new ControlledRecordValidationException("No repita ni omita tipos de autorización.");
        foreach (var v in p.Approvals) Limit(v.Rationale, 4000);
        return p;
    }
    private static string ValidatePlan(SecondaryUsePlan p)
    {
        foreach (var pair in new[] { (p.PurposeAndScope, "finalidad y alcance"), (p.MaterialsDescription, "elementos/materiales"), (p.OriginalRepository, "repositorio de originales"),
            (p.ActivityClassification, "clasificación de la actividad y su justificación"), (p.LegalBasisAndConsent, "base jurídica, consentimiento o condiciones institucionales aplicables"),
            (p.MinimisationProcedure, "procedimiento de minimización/anonimización"), (p.ReidentificationAssessment, "riesgo de reidentificación"),
            (p.ClinicalPriorityAndResources, "prioridad asistencial, muestras necesarias y recursos"), (p.RiskAcceptanceCriteria, "criterios de aceptación del riesgo"),
            (p.RetentionRule, "regla de conservación y obligaciones de custodia"), (p.FinalDispositionPlan, "destino final previsto") }) Required(pair.Item1, pair.Item2, 8000);
        if (p.RequestedOn == default || p.RequestedOn.Date > DateTime.Today || p.StartsOn.Date < DateTime.Today || p.EndsOn.Date < p.StartsOn.Date || p.StartsOn.Year >= 9999 ||
            p.ReviewDueOn.Date < p.StartsOn.Date || p.ReviewDueOn.Date > p.StartsOn.Date.AddYears(1) || p.ReviewDueOn.Date > p.EndsOn.Date || p.RetentionUntil.Date < p.EndsOn.Date)
            throw new ControlledRecordValidationException("Compruebe fechas: solicitud no futura; inicio no anterior a la autorización; fin y conservación posteriores; revisión como máximo anual y no posterior al fin.");
        if (!p.ClinicalPriorityProtected) throw new ControlledRecordValidationException("Confirme que no consume muestra necesaria ni interfiere con diagnóstico, trazabilidad o TAT asistencial.");
        if (p.Recipients.Count == 0 || p.Destinations.Count == 0) throw new ControlledRecordValidationException("Identifique destinatarios y repositorios/destinos autorizados.");
        if (p.HasLinkageKey && p.Protection == SecondaryUseProtection.ANONYMISED) throw new ControlledRecordValidationException("Si hay clave de correspondencia, no puede declarar anonimización irreversible.");
        if (p.HasLinkageKey || p.Protection == SecondaryUseProtection.PSEUDONYMISED) Required(p.SeparateKeyCustodyAssurance, "garantía de custodia separada de información adicional, sin copiar la clave", 8000);
        if (p.MaximumResidualRisk == SecondaryResidualRisk.HIGH) throw new ControlledRecordValidationException("No se autoriza un plan que prevea liberar riesgo residual alto.");
        if (p.Purpose == SecondaryUsePurpose.PUBLICATION && (p.Protection != SecondaryUseProtection.ANONYMISED || p.MaximumResidualRisk != SecondaryResidualRisk.LOW))
            throw new ControlledRecordValidationException("La difusión/publicación requiere anonimización estricta y riesgo residual bajo, además del circuito institucional.");
        if (p.Material == SecondaryUseMaterial.FCS && !p.IncludesFcs) throw new ControlledRecordValidationException("El material FCS requiere completar su configuración verificada.");
        var evidence = new List<string> { "Inventario marco de origen: " + RestrictedEvidenceData.Require(p.SourceInventory) };
        var dossier = RestrictedEvidenceData.Snapshot(p.EquivalentDossier); if (dossier is not null) evidence.Add("Dossier equivalente (no duplicar archivos): " + dossier);
        if (p.IncludesFcs)
        {
            if (p.Material is not (SecondaryUseMaterial.FCS or SecondaryUseMaterial.MIXED)) throw new ControlledRecordValidationException("Seleccione FCS o conjunto mixto cuando incluya FCS.");
            Required(p.FcsSoftwareVersion, "versión/compilación de Infinicyt verificada", 1000); Required(p.FcsConfiguration, "identificador de configuración/opciones verificadas", 1000);
            Required(p.FcsExportInstructions, "instrucción local completada y controlada de exportación", 8000); Required(p.FinalInspectionMethod, "método/herramienta autorizado de inspección del archivo final", 8000);
            evidence.Add("Verificación local FCS/INF-006: " + RestrictedEvidenceData.Require(p.FcsLocalVerification));
        }
        var required = p.Purpose switch
        {
            SecondaryUsePurpose.QUALITY => new HashSet<SecondaryApprovalKind> { SecondaryApprovalKind.QUALITY, SecondaryApprovalKind.PROCESS_OWNER },
            SecondaryUsePurpose.VALIDATION => new HashSet<SecondaryApprovalKind> { SecondaryApprovalKind.TECHNICAL, SecondaryApprovalKind.QUALITY },
            SecondaryUsePurpose.INTERNAL_TEACHING => new HashSet<SecondaryApprovalKind> { SecondaryApprovalKind.TEACHING_FACULTY },
            SecondaryUsePurpose.PUBLICATION => new HashSet<SecondaryApprovalKind> { SecondaryApprovalKind.INSTITUTION },
            SecondaryUsePurpose.RESEARCH => new HashSet<SecondaryApprovalKind> { SecondaryApprovalKind.INSTITUTION, SecondaryApprovalKind.ETHICS_COMMITTEE },
            _ => new HashSet<SecondaryApprovalKind> { SecondaryApprovalKind.TECHNICAL, SecondaryApprovalKind.INSTITUTION }
        };
        if (p.ClassificationWasUncertain || p.ResearchOrProductTriggers || p.ExternalRecipients || p.MaximumResidualRisk == SecondaryResidualRisk.MEDIUM) required.Add(SecondaryApprovalKind.INSTITUTION);
        if (p.ExternalRecipients) required.Add(SecondaryApprovalKind.DATA_SHARING);
        if (p.ExternalRecipients && p.Protection != SecondaryUseProtection.ANONYMISED) required.Add(SecondaryApprovalKind.DATA_PROTECTION);
        foreach (var approval in p.Approvals)
        {
            Required(approval.Rationale, "justificación de cada autorización obtenida o no requerida", 4000);
            if (approval.Outcome == SecondaryApprovalOutcome.PENDING || (required.Contains(approval.Kind) && approval.Outcome != SecondaryApprovalOutcome.OBTAINED))
                throw new ControlledRecordValidationException($"Falta resolver/obtener autorización aplicable: {SecondaryUseData.Approval(approval.Kind)}. QMS no sustituye la decisión institucional.");
            evidence.Add($"{SecondaryUseData.Approval(approval.Kind)}: {SecondaryUseData.Outcome(approval.Outcome)}; {approval.Rationale}" +
                (approval.Outcome == SecondaryApprovalOutcome.OBTAINED ? "\n" + RestrictedEvidenceData.Require(approval.Evidence) : ""));
        }
        return string.Join("\n\n", evidence);
    }
    private static SecondaryUseBatchData CleanBatch(SecondaryUseBatchData source)
    {
        if (source is null || source.Checks is null || source.Checks.Count != Enum.GetValues<SecondaryCheckKind>().Length || source.Checks.Any(c => c is null || !Enum.IsDefined(c.Kind) || !Enum.IsDefined(c.Outcome)) ||
            source.Checks.Select(c => c.Kind).Distinct().Count() != source.Checks.Count || !Enum.IsDefined(source.ResidualRisk)) throw new ControlledRecordValidationException("Complete los once controles sin omisiones ni duplicados y seleccione riesgo válido.");
        var p = JsonSerializer.Deserialize<SecondaryUseBatchData>(JsonSerializer.Serialize(source))!;
        Required(p.Code, "código de lote/intentona", 100); p.Code = p.Code.Trim().ToUpperInvariant(); p.PreviousAttemptCode = (p.PreviousAttemptCode ?? "").Trim().ToUpperInvariant();
        foreach (var f in typeof(SecondaryUseBatchData).GetProperties().Where(f => f.PropertyType == typeof(string))) Limit((string?)f.GetValue(p), 8000);
        foreach (var check in p.Checks) Limit(check.Notes, 2000); return p;
    }
    private static void ValidateBatch(SecondaryUseCase c, SecondaryUseBatchData b, bool release)
    {
        b = CleanBatch(b); var p = SecondaryUseData.Plan(c);
        if (b.PreparedOn == default || b.PreparedOn.Date > DateTime.Today || b.PreparedOn.Date < c.AuthorisedAt!.Value.ToLocalTime().Date || b.PreparedOn.Date < p.StartsOn.Date || b.ElementCount is < 1 or > 1000000)
            throw new ControlledRecordValidationException("Compruebe fecha y número de elementos: preparación no futura ni anterior a la autorización/inicio; de 1 a 1000000 elementos.");
        RestrictedEvidenceData.Require(b.FinalInventory);
        if (!p.Destinations.Contains(b.Destination, StringComparer.OrdinalIgnoreCase)) throw new ControlledRecordValidationException("El lote debe estar en un destino/repositorio autorizado.");
        Required(b.InspectionAndAnalyticalComparison, "método aplicado, revisión de copia final, asociados y concordancia analítica", 8000); Required(b.ResidualRiskRationale, "valoración del riesgo residual y medidas aplicadas", 8000);
        if (p.IncludesFcs) { Required(b.FcsSoftwareVersion, "versión FCS utilizada", 1000); Required(b.FcsConfiguration, "configuración FCS utilizada", 1000); }
        if (!release) return;
        if (b.ResidualRisk == SecondaryResidualRisk.HIGH || b.ResidualRisk > p.MaximumResidualRisk) throw new ControlledRecordValidationException("El riesgo residual no cumple las condiciones de liberación del plan.");
        if (p.IncludesFcs && (!string.Equals(b.FcsSoftwareVersion.Trim(), p.FcsSoftwareVersion.Trim(), StringComparison.OrdinalIgnoreCase) || !string.Equals(b.FcsConfiguration.Trim(), p.FcsConfiguration.Trim(), StringComparison.OrdinalIgnoreCase)))
            throw new ControlledRecordValidationException("La versión o configuración FCS no coincide con la verificada. Reevalúe antes de usarla.");
        foreach (var check in b.Checks)
        {
            if (check.Outcome is SecondaryCheckOutcome.FAIL or SecondaryCheckOutcome.NOT_CHECKED) throw new ControlledRecordValidationException("Hay comprobaciones pendientes o incumplimientos: no puede liberar el lote.");
            if (check.Outcome == SecondaryCheckOutcome.NOT_APPLICABLE)
            {
                Required(check.Notes, "justificación de cada no aplicación", 2000);
                if (check.Kind is SecondaryCheckKind.ORIGINALS_PRESERVED or SecondaryCheckKind.AUTHORISATIONS or SecondaryCheckKind.RESTRICTED_REPOSITORY ||
                    (p.IncludesFcs && check.Kind is SecondaryCheckKind.VERIFIED_FCS_CONFIGURATION or SecondaryCheckKind.ANALYTICAL_INTEGRITY or SecondaryCheckKind.FINAL_METADATA) ||
                    (p.Protection == SecondaryUseProtection.ANONYMISED && check.Kind is SecondaryCheckKind.DIRECT_IDENTIFIERS or SecondaryCheckKind.INDIRECT_IDENTIFIERS or SecondaryCheckKind.DATES_MINIMISED) ||
                    (p.HasLinkageKey && check.Kind == SecondaryCheckKind.KEY_SEPARATION))
                    throw new ControlledRecordValidationException("Una comprobación obligatoria para este material/protección no admite 'No aplica'.");
            }
        }
    }
    private static List<string> CleanList(List<string> source, int maximum, int length)
    {
        if (source is null || source.Count > maximum || source.Any(s => s is null || s.Length > length)) throw new ControlledRecordValidationException("Compruebe el número y longitud de destinatarios/destinos.");
        return source.Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => s.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }
    private static async Task<ImpartialityStaffOption> StaffAsync(QmsDbContext db, Guid? id) => await db.StaffProfiles.AsNoTracking().Where(s => s.Id == id && s.IsActive && s.User != null && s.User.IsActive)
        .Select(s => new ImpartialityStaffOption(s.Id, s.UserId!.Value, s.User!.FullName, s.PositionTitle, s.Department)).SingleOrDefaultAsync() ?? throw new ControlledRecordValidationException("Seleccione un profesional activo con cuenta vinculada en Personal.");
    private static async Task ActiveOperatorAsync(QmsDbContext db, Guid id) { if (!await db.StaffProfiles.AnyAsync(s => s.UserId == id && s.IsActive)) throw new ControlledRecordValidationException("La operación requiere perfil activo del operador en Personal, además de cuenta y permisos vigentes."); }
    private static async Task<SecondaryUseCase> FindAsync(QmsDbContext db, Guid id, Guid revision)
    {
        var c = await db.SecondaryUseCases.SingleOrDefaultAsync(c => c.Id == id) ?? throw new ControlledRecordValidationException("No se encontró el expediente.");
        if (c.RevisionToken != revision) throw new DbUpdateConcurrencyException(); return c;
    }
    private static async Task<SecondaryUseBatch> BatchAsync(QmsDbContext db, Guid id, Guid revision)
    {
        var b = await db.SecondaryUseBatches.Include(b => b.Case).SingleOrDefaultAsync(b => b.Id == id) ?? throw new ControlledRecordValidationException("No se encontró el lote.");
        if (b.RevisionToken != revision) throw new DbUpdateConcurrencyException(); return b;
    }
    private async Task ConfirmAsync(ControlledRecordActor actor, string password)
    {
        var user = await users.FindByIdAsync(actor.UserId.ToString()); await using var db = await contexts.CreateDbContextAsync(); var current = await db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == actor.UserId);
        if (user is null || current is null || !current.IsActive || string.IsNullOrEmpty(password) || (current.LockoutEnabled && current.LockoutEnd > DateTimeOffset.UtcNow)) throw new ControlledRecordValidationException("Confirme con su contraseña actual; la cuenta debe estar activa y no bloqueada.");
        if (user.PasswordHash != current.PasswordHash || user.SecurityStamp != current.SecurityStamp) throw new ControlledRecordValidationException("La credencial cambió: cierre sesión y vuelva a identificarse.");
        user.AccessFailedCount = current.AccessFailedCount; user.LockoutEnabled = current.LockoutEnabled; user.LockoutEnd = current.LockoutEnd;
        if (!await users.CheckPasswordAsync(user, password)) { await users.AccessFailedAsync(user); throw new ControlledRecordValidationException("No se pudo confirmar la identidad."); } await users.ResetAccessFailedCountAsync(user);
    }
    private static async Task<string> RolesAsync(QmsDbContext db, Guid id) => string.Join(", ", await (from m in db.UserRoles join r in db.Roles on m.RoleId equals r.Id where m.UserId == id orderby r.Name select r.Name).ToListAsync());
    private static void EndNote(SecondaryUseCase c, ControlledRecordActor actor, string reason) { c.EndedAt = DateTime.UtcNow; c.EndedByName = actor.Name; c.EndReason = (c.EndReason is null ? "" : c.EndReason + "\n\n") + $"{c.EndedAt:dd/MM/yyyy HH:mm} UTC; {actor.Name}; {c.Status}: {reason}"; }
    private static void Required(string? text, string label, int max) { if (string.IsNullOrWhiteSpace(text) || text.Length > max) throw new ControlledRecordValidationException($"Indique {label} (máximo {max} caracteres)."); }
    private static void Limit(string? value, int max) { if (value?.Length > max) throw new ControlledRecordValidationException($"Hay texto que supera {max} caracteres."); }
    private static void Audit(QmsDbContext db, ControlledRecordActor actor, string action, string type, Guid id, string reason) => db.AuditLogs.Add(new AuditLog { UserId = actor.UserId, UserName = actor.Name, Action = action, EntityType = type, EntityId = id, Reason = reason, Details = "Control de uso secundario; información restringida", Result = "Success" });
}

using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using QMSFlowDoc.Application.Services.Identity;
using QMSFlowDoc.Domain.Entities;
using QMSFlowDoc.Domain.Identity;
using QMSFlowDoc.Infrastructure.Persistence;

namespace QMSFlowDoc.Web.Services;

/// <summary>Operaciones aisladas, autorizadas y auditadas. El estado se comprueba en cada escritura.</summary>
public sealed class ContingencyRecordService(
    IDbContextFactory<QmsDbContext> contextFactory,
    IPermissionService permissions,
    UserManager<ApplicationUser> users)
{
    public async Task<PermissionSettingDto> AccessAsync(ClaimsPrincipal user)
    {
        if (user.Identity?.IsAuthenticated != true || !Guid.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
            return new(false, false, false, false, false, false);
        await using var db = await contextFactory.CreateDbContextAsync();
        if (!await db.Users.AsNoTracking().AnyAsync(u => u.Id == userId && u.IsActive))
            return new(false, false, false, false, false, false);
        var roles = await (from membership in db.UserRoles join role in db.Roles on membership.RoleId equals role.Id
                           where membership.UserId == userId select role.Name).ToListAsync();
        var claims = user.Claims.Where(c => c.Type != ClaimTypes.Role).ToList();
        claims.AddRange(roles.Where(r => r is not null).Select(r => new Claim(ClaimTypes.Role, r!)));
        return await permissions.GetPermissionsForUserAsync(new ClaimsPrincipal(new ClaimsIdentity(claims, "QMS-current-user")), "Quality");
    }

    private async Task RequireAsync(ClaimsPrincipal user, Func<PermissionSettingDto, bool> allowed)
    {
        var access = await AccessAsync(user);
        if (user.Identity?.IsAuthenticated != true || !access.CanRead || !allowed(access))
            throw new UnauthorizedAccessException("Su perfil no tiene permiso para esta operación de contingencia.");
    }

    public async Task<List<ContingencyIncident>> ListAsync(ClaimsPrincipal user)
    {
        await RequireAsync(user, _ => true);
        await using var db = await contextFactory.CreateDbContextAsync();
        return await db.ContingencyIncidents.AsNoTracking().OrderByDescending(i => i.ActivatedAt).ToListAsync();
    }

    public async Task<List<Document>> DocumentsAsync(ClaimsPrincipal user)
    {
        await RequireAsync(user, _ => true);
        await using var db = await contextFactory.CreateDbContextAsync();
        return await db.Documents.AsNoTracking().OrderBy(d => d.DocCode).ThenBy(d => d.Title).ToListAsync();
    }

    public async Task<ContingencyIncident> GetAsync(ClaimsPrincipal user, Guid id, bool forExport = false)
    {
        await RequireAsync(user, p => !forExport || p.CanPrint);
        await using var db = await contextFactory.CreateDbContextAsync();
        return await db.ContingencyIncidents.AsNoTracking()
            .Include(i => i.EvidenceDocument).Include(i => i.AffectedStudies).Include(i => i.ManualProcessings)
            .AsSplitQuery().SingleOrDefaultAsync(i => i.Id == id)
            ?? throw new ContingencyValidationException("No se encontró el episodio de contingencia.");
    }

    public async Task<Guid> CreateAsync(ClaimsPrincipal user, ContingencyIncident input)
    {
        await RequireAsync(user, p => p.CanCreate);
        Required(input.Cause, "causa", 1000); Required(input.AffectedSystems, "sistemas afectados", 1000);
        Required(input.AffectedScope, "alcance", 2000); Required(input.ResponsiblePerson, "responsable", 200);
        if (input.Level is not ("Leve" or "Moderado" or "Grave" or "Crítico"))
            throw new ContingencyValidationException("Seleccione un nivel de contingencia válido.");
        await using var db = await contextFactory.CreateDbContextAsync();
        if (input.EvidenceDocumentId.HasValue && !await db.Documents.AnyAsync(d => d.Id == input.EvidenceDocumentId))
            throw new ContingencyValidationException("El documento anexo no está disponible en el gestor documental.");
        var now = DateTime.UtcNow;
        var record = new ContingencyIncident
        {
            Id = Guid.NewGuid(), CreatedAt = now, ActivatedAt = now, CreatedByName = Name(user),
            Level = input.Level, Cause = input.Cause.Trim(), AffectedSystems = input.AffectedSystems.Trim(),
            AffectedScope = input.AffectedScope.Trim(), ResponsiblePerson = input.ResponsiblePerson.Trim(),
            Communications = input.Communications, NextReviewAt = Utc(input.NextReviewAt), EvidenceDocumentId = input.EvidenceDocumentId
        };
        record.IncidentNumber = $"CNT-{now:yyyyMMdd}-{record.Id:N}";
        db.ContingencyIncidents.Add(record);
        Audit(db, user, "CREATE", nameof(ContingencyIncident), record.Id, "Activación REG-CIT-GEN-008-01.");
        await db.SaveChangesAsync();
        return record.Id;
    }

    public async Task AddStudyAsync(ClaimsPrincipal user, Guid id, Guid expectedRevision, ContingencyAffectedStudy input)
    {
        await RequireAsync(user, p => p.CanEdit);
        Required(input.ReferenceCode, "referencia seudonimizada", 150); Required(input.StudyOrProcess, "estudio/proceso", 500);
        Required(input.Decision, "decisión", 1000); Required(input.Priority, "prioridad", 50);
        await using var db = await contextFactory.CreateDbContextAsync();
        await ActiveAsync(db, id, expectedRevision);
        var item = new ContingencyAffectedStudy
        {
            Id = Guid.NewGuid(), ContingencyIncidentId = id, ReferenceCode = input.ReferenceCode.Trim(),
            StudyOrProcess = input.StudyOrProcess.Trim(), Priority = input.Priority, Decision = input.Decision.Trim(),
            StabilityDeadline = Utc(input.StabilityDeadline), LimitationOrCommunication = input.LimitationOrCommunication,
            RecordedAt = DateTime.UtcNow, RecordedByName = Name(user)
        };
        db.ContingencyAffectedStudies.Add(item);
        Audit(db, user, "CREATE", nameof(ContingencyAffectedStudy), item.Id, $"REG-CIT-GEN-008-02; episodio {id}.");
        await db.SaveChangesAsync();
    }

    public async Task AddProcessingAsync(ClaimsPrincipal user, Guid id, Guid expectedRevision, ContingencyManualProcessing input)
    {
        await RequireAsync(user, p => p.CanEdit);
        Required(input.RequestReference, "referencia de solicitud", 150); Required(input.Activity, "actividad", 1000);
        Required(input.PerformedBy, "profesional", 200);
        await using var db = await contextFactory.CreateDbContextAsync();
        await ActiveAsync(db, id, expectedRevision);
        var item = new ContingencyManualProcessing
        {
            Id = Guid.NewGuid(), ContingencyIncidentId = id, RequestReference = input.RequestReference.Trim(),
            Activity = input.Activity.Trim(), PerformedBy = input.PerformedBy.Trim(), RecordedAt = DateTime.UtcNow
        };
        db.ContingencyManualProcessings.Add(item);
        Audit(db, user, "CREATE", nameof(ContingencyManualProcessing), item.Id, $"REG-CIT-GEN-008-03; episodio {id}.");
        await db.SaveChangesAsync();
    }

    public async Task ReconcileAsync(ClaimsPrincipal user, Guid id, Guid expectedRevision, Guid processingId)
    {
        await RequireAsync(user, p => p.CanEdit);
        await using var db = await contextFactory.CreateDbContextAsync();
        await ActiveAsync(db, id, expectedRevision);
        var item = await db.ContingencyManualProcessings.SingleOrDefaultAsync(p => p.Id == processingId && p.ContingencyIncidentId == id)
            ?? throw new ContingencyValidationException("No se encontró la actividad en este episodio.");
        if (item.ReconciledWithLis) throw new ContingencyValidationException("La actividad ya estaba conciliada.");
        item.ReconciledWithLis = true; item.ReconciledAt = DateTime.UtcNow; item.ReconciledByName = Name(user);
        item.ReconciliationNotes = "Conciliación con LIS confirmada por el usuario autenticado.";
        Audit(db, user, "RECONCILE", nameof(ContingencyManualProcessing), item.Id, $"Conciliación LIS; episodio {id}.");
        await db.SaveChangesAsync();
    }

    public async Task CloseAsync(ClaimsPrincipal user, Guid id, Guid expectedRevision, ContingencyIncident input, string password)
    {
        await RequireAsync(user, p => p.CanApprove);
        Required(input.ClosureSummary, "resumen de cierre", 10000); Required(input.ReconciliationSummary, "conciliación", 10000);
        Required(input.EffectivenessReview, "revisión de eficacia", 10000);
        var account = await users.GetUserAsync(user);
        if (account is null || string.IsNullOrEmpty(password) || await users.IsLockedOutAsync(account))
            throw new ContingencyValidationException("Debe confirmar el cierre con su contraseña actual.");
        if (!await users.CheckPasswordAsync(account, password))
        {
            await users.AccessFailedAsync(account);
            throw new ContingencyValidationException("No se ha podido confirmar la identidad para el cierre.");
        }
        await users.ResetAccessFailedCountAsync(account);
        await using var db = await contextFactory.CreateDbContextAsync();
        var incident = await ActiveAsync(db, id, expectedRevision);
        if (await db.ContingencyManualProcessings.AnyAsync(p => p.ContingencyIncidentId == id && !p.ReconciledWithLis))
            throw new ContingencyValidationException("No se puede cerrar: quedan actividades manuales pendientes de conciliación con LIS.");
        incident.ClosureSummary = input.ClosureSummary.Trim(); incident.ReconciliationSummary = input.ReconciliationSummary.Trim();
        incident.EffectivenessReview = input.EffectivenessReview.Trim(); incident.Status = ContingencyIncidentStatus.CLOSED;
        incident.ClosedAt = DateTime.UtcNow; incident.ClosedByUserId = account.Id; incident.ClosedByName = Name(user);
        Audit(db, user, "CLOSE", nameof(ContingencyIncident), id, "Cierre REG-CIT-GEN-008-05; identidad confirmada con contraseña.");
        await db.SaveChangesAsync();
    }

    public async Task LogExportAsync(ClaimsPrincipal user, Guid id, string sha256)
    {
        await RequireAsync(user, p => p.CanPrint);
        await using var db = await contextFactory.CreateDbContextAsync();
        Audit(db, user, "EXPORT", nameof(ContingencyIncident), id, $"Expediente PDF exportado; SHA-256 del archivo: {sha256}");
        await db.SaveChangesAsync();
    }

    private static async Task<ContingencyIncident> ActiveAsync(QmsDbContext db, Guid id, Guid expectedRevision)
    {
        var incident = await db.ContingencyIncidents.SingleOrDefaultAsync(i => i.Id == id)
            ?? throw new ContingencyValidationException("No se encontró el episodio de contingencia.");
        if (incident.Status != ContingencyIncidentStatus.ACTIVE)
            throw new ContingencyValidationException("El episodio está cerrado o anulado. No se admiten modificaciones.");
        if (incident.RevisionToken != expectedRevision)
            throw new DbUpdateConcurrencyException("Otro usuario modificó el expediente. Recárguelo antes de continuar.");
        // Todo cambio de hijos modifica también el padre: una carrera con el cierre
        // aborta la transacción de SaveChanges en lugar de escribir sobre un cierre.
        incident.RevisionToken = Guid.NewGuid();
        return incident;
    }

    private static void Required([System.Diagnostics.CodeAnalysis.NotNull] string? value, string label, int maximum)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > maximum)
            throw new ContingencyValidationException($"Indique {label} (máximo {maximum} caracteres).");
    }

    private static DateTime? Utc(DateTime? value) => value?.ToUniversalTime();
    private static string Name(ClaimsPrincipal user) => user.Identity?.Name ?? "Usuario";
    private static void Audit(QmsDbContext db, ClaimsPrincipal user, string action, string type, Guid id, string details) =>
        db.AuditLogs.Add(new AuditLog
        {
            UserId = Guid.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var userId) ? userId : null,
            UserName = Name(user), Action = action, EntityType = type, EntityId = id, Details = details, Result = "Success"
        });
}

public sealed class ContingencyValidationException(string message) : Exception(message);

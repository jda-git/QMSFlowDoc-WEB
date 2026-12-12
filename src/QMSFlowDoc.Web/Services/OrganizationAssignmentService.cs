using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using QMSFlowDoc.Domain.Entities;
using QMSFlowDoc.Domain.Identity;
using QMSFlowDoc.Infrastructure.Persistence;

namespace QMSFlowDoc.Web.Services;

public sealed record OrganizationStaffOption(Guid Id, string Name);
public sealed record OrganizationEvidenceOption(Guid Id, string Label);

public sealed class OrganizationAssignmentService(
    IDbContextFactory<QmsDbContext> contexts,
    ControlledRecordAccessService authorization,
    UserManager<ApplicationUser> users)
{
    private const string Section = "Organization";
    // SQLite se despliega con un único servidor web. Serializa la comprobación
    // de cobertura y su aprobación entre circuitos de ese servidor.
    private static readonly SemaphoreSlim ApprovalGate = new(1, 1);

    public Task<ControlledRecordActor?> AccessAsync(ClaimsPrincipal user) => authorization.GetAsync(user, Section);

    public async Task<List<OrganizationAssignment>> ListAsync(ClaimsPrincipal user)
    {
        await authorization.RequireAsync(user, Section, _ => true);
        await using var db = await contexts.CreateDbContextAsync();
        var records=await db.OrganizationAssignments.AsNoTracking().Include(a=>a.PeriodicReviews).AsSplitQuery().OrderBy(a => a.FunctionName).ThenByDescending(a => a.Version).ToListAsync();
        await OrganizationPeriodicReviewService.AnnotateAsync(db,records);return records;
    }

    public async Task<List<OrganizationStaffOption>> StaffAsync(ClaimsPrincipal user)
    {
        await authorization.RequireAsync(user, Section, _ => true);
        await using var db = await contexts.CreateDbContextAsync();
        return await db.StaffProfiles.AsNoTracking().Where(s => s.IsActive && s.User != null && s.User.IsActive)
            .OrderBy(s => s.User!.FullName).Select(s => new OrganizationStaffOption(s.Id, s.User!.FullName)).ToListAsync();
    }

    public async Task<List<OrganizationEvidenceOption>> EvidenceAsync(ClaimsPrincipal user)
    {
        await authorization.RequireAsync(user, Section, _ => true);
        await using var db = await contexts.CreateDbContextAsync();
        return await (from version in db.DocumentVersions.AsNoTracking() join doc in db.Documents on version.DocumentId equals doc.Id
                      where doc.Status == DocumentStatus.APPROVED && version.IsCurrent && version.MimeType == "application/pdf"
                      orderby doc.DocCode
                      select new OrganizationEvidenceOption(version.Id, doc.DocCode + " - " + doc.Title + " · v" + version.VersionLabel)).ToListAsync();
    }

    public async Task<OrganizationAssignment> GetAsync(ClaimsPrincipal user, Guid id, bool export = false)
    {
        await authorization.RequireAsync(user, Section, p => !export || p.CanPrint);
        await using var db = await contexts.CreateDbContextAsync();
        var record=await db.OrganizationAssignments.AsNoTracking().Include(a=>a.PeriodicReviews).SingleOrDefaultAsync(a => a.Id == id)
            ?? throw new ControlledRecordValidationException("No se encontró el registro organizativo.");
        await OrganizationPeriodicReviewService.AnnotateAsync(db,new[]{record});return record;
    }

    public async Task<Guid> SaveDraftAsync(ClaimsPrincipal user, OrganizationAssignment input, string reason)
    {
        var actor = await authorization.RequireAsync(user, Section, p => input.Id == Guid.Empty ? p.CanCreate : p.CanEdit);
        Required(reason, "motivo del alta o cambio", 2000);
        await using var db = await contexts.CreateDbContextAsync();
        OrganizationAssignment record;
        if (input.Id == Guid.Empty)
        {
            record = new() { Id = Guid.NewGuid(), CreatedAt = DateTime.UtcNow, CreatedByName = actor.Name };
            record.RecordNumber = $"ORG-{DateTime.UtcNow:yyyyMMdd}-{record.Id.ToString("N")[..12].ToUpperInvariant()}";
            db.OrganizationAssignments.Add(record);
        }
        else
        {
            record = await FindAsync(db, input.Id, input.RevisionToken);
            if (record.Status != OrganizationAssignmentStatus.DRAFT)
                throw new ControlledRecordValidationException("Un registro aprobado no se edita. Cree una nueva revisión.");
        }
        await CopyAndValidateAsync(db, input, record);
        record.ChangeReason = reason.Trim(); record.UpdatedAt = DateTime.UtcNow; record.RevisionToken = Guid.NewGuid();
        Audit(db, actor, input.Id == Guid.Empty ? "CREATE" : "EDIT", record.Id, reason);
        await db.SaveChangesAsync();
        return record.Id;
    }

    public async Task<Guid> NewRevisionAsync(ClaimsPrincipal user, Guid id, Guid revision, string reason)
    {
        var actor = await authorization.RequireAsync(user, Section, p => p.CanCreate);
        Required(reason, "motivo de la nueva revisión", 2000);
        await using var db = await contexts.CreateDbContextAsync();
        var previous = await FindAsync(db, id, revision);
        if (previous.Status != OrganizationAssignmentStatus.APPROVED)
            throw new ControlledRecordValidationException("Solo se puede revisar una designación aprobada no sustituida.");
        if (await db.OrganizationAssignments.AnyAsync(a => a.PreviousAssignmentId == id && a.Status == OrganizationAssignmentStatus.DRAFT))
            throw new ControlledRecordValidationException("Ya hay una revisión en borrador de esta designación.");
        var next = new OrganizationAssignment
        {
            Id = Guid.NewGuid(), RecordNumber = previous.RecordNumber, Version = previous.Version + 1,
            PreviousAssignmentId = previous.Id, CreatedAt = DateTime.UtcNow, CreatedByName = actor.Name,
            FunctionName = previous.FunctionName, AuthorityScope = previous.AuthorityScope, Duties = previous.Duties,
            Limitations = previous.Limitations, Type = previous.Type, SubstitutionReason = previous.SubstitutionReason,
            HolderStaffId = previous.HolderStaffId, SubstituteStaffId = previous.SubstituteStaffId,
            HolderName = previous.HolderName, SubstituteName = previous.SubstituteName,
            EffectiveFrom = DateTime.Today, EffectiveUntil = previous.EffectiveUntil, ReviewDueDate = DateTime.Today.AddYears(1),
            AppointmentReference = previous.AppointmentReference, ChangeReason = reason.Trim()
            // No se reutilizan aceptaciones ni anexos: deben aportarse para la nueva designación.
        };
        db.OrganizationAssignments.Add(next); Audit(db, actor, "CREATE_REVISION", next.Id, reason);
        await db.SaveChangesAsync(); return next.Id;
    }

    public async Task ApproveAsync(ClaimsPrincipal user, Guid id, Guid revision, string password, string notes)
    {
        var actor = await authorization.RequireAsync(user, Section, p => p.CanApprove);
        Required(notes, "justificación de aprobación", 2000);
        await ConfirmIdentityAsync(actor, password);
        await ApprovalGate.WaitAsync();
        try
        {
        await using var db = await contexts.CreateDbContextAsync();
        var record = await FindAsync(db, id, revision);
        if (record.Status != OrganizationAssignmentStatus.DRAFT) throw new ControlledRecordValidationException("El registro ya no es un borrador.");
        await CopyAndValidateAsync(db, record, record);
        if (record.Type == OrganizationAssignmentType.PERMANENT && record.SubstituteStaffId is null)
            throw new ControlledRecordValidationException("Las funciones permanentes requieren un suplente identificado.");
        if (!record.HolderAcceptedOn.HasValue || record.HolderAcceptedOn.Value.Date > DateTime.Today)
            throw new ControlledRecordValidationException("Indique la fecha real de aceptación firmada del titular.");
        if (record.SubstituteStaffId.HasValue && (!record.SubstituteAcceptedOn.HasValue || record.SubstituteAcceptedOn.Value.Date > DateTime.Today))
            throw new ControlledRecordValidationException("Indique la fecha real de aceptación firmada del suplente.");
        if (record.EffectiveUntil?.Date < DateTime.Today || record.ReviewDueDate.Date < DateTime.Today)
            throw new ControlledRecordValidationException("No se puede aprobar una designación o revisión ya vencida.");
        var approved = await db.OrganizationAssignments.AsNoTracking()
            .Where(a => a.Status == OrganizationAssignmentStatus.APPROVED && a.Type == record.Type && a.Id != record.Id)
            .ToListAsync();
        if (approved.Any(a => a.Id != record.PreviousAssignmentId &&
            string.Equals(a.FunctionName.Trim(), record.FunctionName.Trim(), StringComparison.OrdinalIgnoreCase) &&
            a.EffectiveFrom.Date <= (record.EffectiveUntil?.Date ?? DateTime.MaxValue.Date) &&
            record.EffectiveFrom.Date <= (a.EffectiveUntil?.Date ?? DateTime.MaxValue.Date)))
            throw new ControlledRecordValidationException("Ya existe una designación aprobada de esta función y tipo con fechas solapadas. Cree una nueva revisión del registro vigente.");
        var evidence = new StringBuilder();
        evidence.AppendLine(await EvidenceSnapshotAsync(db, record.AppointmentEvidenceVersionId, "Acto de designación"));
        evidence.AppendLine(await EvidenceSnapshotAsync(db, record.HolderAcceptanceVersionId, "Aceptación firmada del titular"));
        if (record.SubstituteStaffId.HasValue)
            evidence.AppendLine(await EvidenceSnapshotAsync(db, record.SubstituteAcceptanceVersionId, "Aceptación firmada del suplente"));
        record.EvidenceSnapshot = evidence.ToString();
        if (record.PreviousAssignmentId.HasValue)
        {
            if (record.EffectiveFrom.Date > DateTime.Today)
                throw new ControlledRecordValidationException("La nueva revisión no puede sustituir aún a la vigente: su fecha de efecto es futura. Manténgala en borrador hasta esa fecha.");
            var previous = await db.OrganizationAssignments.SingleAsync(a => a.Id == record.PreviousAssignmentId);
            if (previous.Status != OrganizationAssignmentStatus.APPROVED)
                throw new ControlledRecordValidationException("La designación de origen ya no está aprobada. Revise el expediente.");
            previous.Status = OrganizationAssignmentStatus.SUPERSEDED; previous.EndedAt = DateTime.UtcNow;
            previous.EndedByName = actor.Name; previous.EndReason = $"Sustituida por revisión {record.Version}.";
            previous.RevisionToken = Guid.NewGuid(); Audit(db, actor, "SUPERSEDE", previous.Id, previous.EndReason);
        }
        record.Status = OrganizationAssignmentStatus.APPROVED; record.ApprovedAt = DateTime.UtcNow;
        record.ApprovedByUserId = actor.UserId; record.ApprovedByName = actor.Name; record.ApprovalNotes = notes.Trim();
        record.RevisionToken = Guid.NewGuid(); record.UpdatedAt = DateTime.UtcNow;
        Audit(db, actor, "APPROVE", record.Id, notes); await db.SaveChangesAsync();
        }
        finally { ApprovalGate.Release(); }
    }

    public async Task EndAsync(ClaimsPrincipal user, Guid id, Guid revision, bool annul, string reason, string password)
    {
        var actor = await authorization.RequireAsync(user, Section, p => annul ? p.CanDelete : p.CanApprove);
        if (annul && !actor.IsAdmin) throw new UnauthorizedAccessException("Solo Administración puede anular un registro.");
        Required(reason, "motivo de revocación o anulación", 2000); await ConfirmIdentityAsync(actor, password);
        await using var db = await contexts.CreateDbContextAsync();
        var record = await FindAsync(db, id, revision);
        if (record.Status is not (OrganizationAssignmentStatus.DRAFT or OrganizationAssignmentStatus.APPROVED) ||
            (!annul && record.Status != OrganizationAssignmentStatus.APPROVED))
            throw new ControlledRecordValidationException("El estado actual no admite esta operación.");
        record.Status = annul ? OrganizationAssignmentStatus.ANNULLED : OrganizationAssignmentStatus.REVOKED;
        record.EndReason = reason.Trim(); record.EndedAt = DateTime.UtcNow; record.EndedByName = actor.Name;
        record.RevisionToken = Guid.NewGuid(); record.UpdatedAt = DateTime.UtcNow;
        Audit(db, actor, annul ? "ANNUL" : "REVOKE", record.Id, reason); await db.SaveChangesAsync();
    }

    public async Task LogExportAsync(ClaimsPrincipal user, Guid id, string hash)
    {
        var actor = await authorization.RequireAsync(user, Section, p => p.CanPrint);
        await using var db = await contexts.CreateDbContextAsync();
        Audit(db, actor, "EXPORT", id, $"PDF exportado. SHA-256: {hash}"); await db.SaveChangesAsync();
    }

    public async Task LogListExportAsync(ClaimsPrincipal user, string hash, string filter)
    {
        var actor = await authorization.RequireAsync(user, Section, p => p.CanPrint);
        Required(filter, "criterio de selección", 1000);
        await using var db = await contexts.CreateDbContextAsync();
        Audit(db, actor, "EXPORT_LIST", Guid.Empty, $"PDF listado; filtro: {filter}; SHA-256: {hash}");
        await db.SaveChangesAsync();
    }

    public async Task<List<AuditLog>> HistoryAsync(ClaimsPrincipal user, Guid id)
    {
        await authorization.RequireAsync(user, Section, _ => true);
        await using var db = await contexts.CreateDbContextAsync();
        return await db.AuditLogs.AsNoTracking().Where(a => a.EntityType == nameof(OrganizationAssignment) && a.EntityId == id)
            .OrderByDescending(a => a.Timestamp).ThenByDescending(a => a.Id).ToListAsync();
    }

    private static async Task CopyAndValidateAsync(QmsDbContext db, OrganizationAssignment input, OrganizationAssignment record)
    {
        Required(input.FunctionName, "función", 200); Required(input.AuthorityScope, "ámbito de autoridad", 4000);
        Required(input.Duties, "responsabilidades", 4000); Required(input.AppointmentReference, "referencia del acto de designación", 500);
        if (input.Limitations?.Length > 4000 || input.SubstitutionReason?.Length > 4000)
            throw new ControlledRecordValidationException("Las limitaciones y el motivo de suplencia admiten como máximo 4000 caracteres cada uno.");
        if (!Enum.IsDefined(input.Type)) throw new ControlledRecordValidationException("Tipo de designación no válido.");
        if (input.SubstituteStaffId == input.HolderStaffId) throw new ControlledRecordValidationException("Titular y suplente deben ser personas distintas.");
        var holder = await ActiveStaffAsync(db, input.HolderStaffId);
        var substitute = input.SubstituteStaffId.HasValue ? await ActiveStaffAsync(db, input.SubstituteStaffId.Value) : null;
        if (input.EffectiveFrom == default || input.ReviewDueDate.Date < input.EffectiveFrom.Date || input.EffectiveUntil?.Date < input.EffectiveFrom.Date)
            throw new ControlledRecordValidationException("Revise las fechas de vigencia y revisión.");
        if (input.Type == OrganizationAssignmentType.TEMPORARY && (string.IsNullOrWhiteSpace(input.SubstitutionReason) || !input.EffectiveUntil.HasValue))
            throw new ControlledRecordValidationException("La suplencia temporal requiere un motivo y fecha final.");
        record.FunctionName = input.FunctionName.Trim(); record.AuthorityScope = input.AuthorityScope.Trim(); record.Duties = input.Duties.Trim();
        record.Limitations = input.Limitations; record.Type = input.Type; record.SubstitutionReason = input.SubstitutionReason;
        record.AppointmentReference = input.AppointmentReference.Trim(); record.HolderStaffId = input.HolderStaffId;
        record.HolderName = holder.User!.FullName; record.SubstituteStaffId = input.SubstituteStaffId; record.SubstituteName = substitute?.User?.FullName;
        record.EffectiveFrom = input.EffectiveFrom.Date; record.EffectiveUntil = input.EffectiveUntil?.Date; record.ReviewDueDate = input.ReviewDueDate.Date;
        record.HolderAcceptedOn = input.HolderAcceptedOn?.Date; record.SubstituteAcceptedOn = input.SubstituteAcceptedOn?.Date;
        record.AppointmentEvidenceVersionId = input.AppointmentEvidenceVersionId; record.HolderAcceptanceVersionId = input.HolderAcceptanceVersionId;
        record.SubstituteAcceptanceVersionId = input.SubstituteAcceptanceVersionId;
    }

    private static async Task<StaffProfile> ActiveStaffAsync(QmsDbContext db, Guid id) =>
        await db.StaffProfiles.Include(s => s.User).SingleOrDefaultAsync(s => s.Id == id && s.IsActive && s.User != null && s.User.IsActive)
        ?? throw new ControlledRecordValidationException("Seleccione un profesional activo de Personal y Formación.");

    private static async Task<string> EvidenceSnapshotAsync(QmsDbContext db, Guid? id, string label)
    {
        var evidence = await (from version in db.DocumentVersions join doc in db.Documents on version.DocumentId equals doc.Id
                              where version.Id == id && version.IsCurrent && doc.Status == DocumentStatus.APPROVED && version.MimeType == "application/pdf"
                              select new { version.Id, version.DocumentId, version.VersionLabel, version.Sha256, version.FileName, doc.DocCode, doc.Title }).SingleOrDefaultAsync();
        if (evidence is null || string.IsNullOrWhiteSpace(evidence.Sha256))
            throw new ControlledRecordValidationException($"{label}: seleccione una versión PDF vigente, aprobada y con hash en el Gestor Documental.");
        return $"{label}: {evidence.DocCode} - {evidence.Title}; versión {evidence.VersionLabel}; archivo {evidence.FileName}; ID de versión {evidence.Id}; SHA-256 {evidence.Sha256}";
    }

    private async Task ConfirmIdentityAsync(ControlledRecordActor actor, string password)
    {
        var account = await users.FindByIdAsync(actor.UserId.ToString());
        if (account is null || !account.IsActive || string.IsNullOrEmpty(password) || await users.IsLockedOutAsync(account))
            throw new ControlledRecordValidationException("Confirme su identidad con su contraseña actual.");
        if (!await users.CheckPasswordAsync(account, password))
        {
            await users.AccessFailedAsync(account); throw new ControlledRecordValidationException("No se ha podido confirmar la identidad.");
        }
        await users.ResetAccessFailedCountAsync(account);
    }

    private static async Task<OrganizationAssignment> FindAsync(QmsDbContext db, Guid id, Guid revision)
    {
        var record = await db.OrganizationAssignments.SingleOrDefaultAsync(a => a.Id == id)
            ?? throw new ControlledRecordValidationException("No se encontró el registro organizativo.");
        if (record.RevisionToken != revision) throw new DbUpdateConcurrencyException("El registro ha sido modificado por otro usuario.");
        return record;
    }

    private static void Required([System.Diagnostics.CodeAnalysis.NotNull] string? text, string label, int maximum)
    {
        if (string.IsNullOrWhiteSpace(text) || text.Length > maximum)
            throw new ControlledRecordValidationException($"Indique {label} (máximo {maximum} caracteres).");
    }
    private static void Audit(QmsDbContext db, ControlledRecordActor actor, string action, Guid id, string reason) =>
        db.AuditLogs.Add(new AuditLog { UserId = actor.UserId, UserName = actor.Name, Action = action,
            EntityType = nameof(OrganizationAssignment), EntityId = id, Reason = reason, Details = "REG-CIT-GEN-001-01", Result = "Success" });
}

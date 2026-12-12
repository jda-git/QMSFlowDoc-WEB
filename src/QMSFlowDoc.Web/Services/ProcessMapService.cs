using System.Globalization;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using QMSFlowDoc.Domain.Entities;
using QMSFlowDoc.Domain.Identity;
using QMSFlowDoc.Infrastructure.Persistence;

namespace QMSFlowDoc.Web.Services;

public sealed record ProcessDocumentOption(Guid Id, string Label);
public sealed record ProcessIndicatorOption(Guid Id, string Label);

public static class ProcessMapData
{
    public static List<ProcessMapRow> Rows(ProcessMapRecord record)
    {
        try { return JsonSerializer.Deserialize<List<ProcessMapRow>>(record.MatrixJson) ?? new(); }
        catch (JsonException) { throw new ControlledRecordValidationException("La matriz guardada no tiene un formato válido."); }
    }
    public static string DefinitionHash(ProcessMapRecord map) => Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new
    { map.Id, map.MapNumber, map.Version, map.Title, map.Scope, map.MatrixJson, map.GraphDocumentVersionId, map.GraphEvidenceSnapshot, map.EffectiveFrom, map.InitialReviewDueDate })));
    public static DateTime NextReview(ProcessMapRecord map) => map.Reviews.Where(r => !r.IsAnnulled)
        .OrderByDescending(r => r.ReviewDate).ThenByDescending(r => r.ConfirmedAt).FirstOrDefault()?.NextReviewDate ?? map.InitialReviewDueDate;
    public static string Category(ProcessCategory value) => value switch
    { ProcessCategory.STRATEGIC => "Estratégico", ProcessCategory.PREANALYTICAL => "Preanalítico", ProcessCategory.ANALYTICAL => "Analítico", ProcessCategory.POSTANALYTICAL => "Postanalítico", ProcessCategory.SUPPORT => "Apoyo", _ => "Mejora" };
    public static string Status(ProcessMapRecord map) => map.Status switch
    {
        ProcessMapStatus.DRAFT => "Borrador - no vigente", ProcessMapStatus.SUPERSEDED => "Sustituido",
        ProcessMapStatus.OBSOLETE => "Obsoleto", ProcessMapStatus.ANNULLED => "Anulado",
        _ when map.EffectiveFrom.Date > DateTime.Today => "Aprobado - efecto futuro",
        _ when NextReview(map).Date < DateTime.Today => "Aprobado - revisión vencida", _ => "Aprobado"
    };
}

public sealed class ProcessMapService(IDbContextFactory<QmsDbContext> contexts, ControlledRecordAccessService authorization, UserManager<ApplicationUser> users)
{
    private const string Section = "Processes";
    public Task<ControlledRecordActor?> AccessAsync(ClaimsPrincipal user) => authorization.GetAsync(user, Section);

    public async Task<List<ProcessMapRecord>> ListAsync(ClaimsPrincipal user)
    {
        await authorization.RequireAsync(user, Section, _ => true);
        await using var db = await contexts.CreateDbContextAsync();
        return await db.ProcessMaps.AsNoTracking().Include(m => m.Reviews).AsSplitQuery().OrderBy(m => m.Title).ThenByDescending(m => m.Version).ToListAsync();
    }
    public async Task<ProcessMapRecord> GetAsync(ClaimsPrincipal user, Guid id, bool export = false)
    {
        await authorization.RequireAsync(user, Section, p => !export || p.CanPrint);
        await using var db = await contexts.CreateDbContextAsync();
        return await db.ProcessMaps.AsNoTracking().Include(m => m.Reviews).AsSplitQuery().SingleOrDefaultAsync(m => m.Id == id)
            ?? throw new ControlledRecordValidationException("No se encontró la revisión del mapa.");
    }
    public async Task<List<OrganizationStaffOption>> StaffAsync(ClaimsPrincipal user)
    {
        await authorization.RequireAsync(user, Section, _ => true);
        await using var db = await contexts.CreateDbContextAsync();
        return await db.StaffProfiles.AsNoTracking().Where(s => s.IsActive && s.User != null && s.User.IsActive)
            .OrderBy(s => s.User!.FullName).Select(s => new OrganizationStaffOption(s.Id, s.User!.FullName)).ToListAsync();
    }
    public async Task<List<ProcessDocumentOption>> DocumentsAsync(ClaimsPrincipal user)
    {
        await authorization.RequireAsync(user, Section, _ => true);
        await using var db = await contexts.CreateDbContextAsync();
        return await (from v in db.DocumentVersions.AsNoTracking() join d in db.Documents on v.DocumentId equals d.Id
                      where v.IsCurrent && d.Status == DocumentStatus.APPROVED orderby d.DocCode
                      select new ProcessDocumentOption(v.Id, d.DocCode + " - " + d.Title + " / v" + v.VersionLabel)).ToListAsync();
    }
    public async Task<List<ProcessIndicatorOption>> IndicatorsAsync(ClaimsPrincipal user)
    {
        await authorization.RequireAsync(user, Section, _ => true);
        await using var db = await contexts.CreateDbContextAsync();
        return await db.QualityIndicators.AsNoTracking().OrderBy(i => i.Name).ThenByDescending(i => i.Period)
            .Select(i => new ProcessIndicatorOption(i.Id, i.Name + " / " + i.Period)).ToListAsync();
    }

    public async Task<Guid> SaveDraftAsync(ClaimsPrincipal user, ProcessMapRecord input, IReadOnlyList<ProcessMapRow> rows, string reason)
    {
        var actor = await authorization.RequireAsync(user, Section, p => input.Id == Guid.Empty ? p.CanCreate : p.CanEdit);
        Required(input.Title, "título", 200); Required(input.Scope, "alcance", 4000); Required(reason, "motivo del alta o cambio", 2000);
        Dates(input.EffectiveFrom, input.InitialReviewDueDate);
        await using var db = await contexts.CreateDbContextAsync();
        var cleanRows = await ValidateRowsAsync(db, rows, false);
        ProcessMapRecord record;
        if (input.Id == Guid.Empty)
        {
            record = new() { Id = Guid.NewGuid(), CreatedByName = actor.Name };
            record.MapNumber = $"MAP-{DateTime.UtcNow:yyyyMMdd}-{record.Id.ToString("N")[..12].ToUpperInvariant()}";
            db.ProcessMaps.Add(record);
        }
        else
        {
            record = await FindAsync(db, input.Id, input.RevisionToken);
            if (record.Status != ProcessMapStatus.DRAFT) throw new ControlledRecordValidationException("La matriz aprobada no se sobrescribe: cree una nueva revisión.");
        }
        record.Title = input.Title.Trim(); record.Scope = input.Scope.Trim(); record.MatrixJson = JsonSerializer.Serialize(cleanRows);
        record.EffectiveFrom = input.EffectiveFrom.Date; record.InitialReviewDueDate = input.InitialReviewDueDate.Date;
        record.GraphDocumentVersionId = input.GraphDocumentVersionId; record.GraphEvidenceSnapshot = null;
        record.ChangeReason = reason.Trim(); record.UpdatedAt = DateTime.UtcNow; record.RevisionToken = Guid.NewGuid();
        Audit(db, actor, input.Id == Guid.Empty ? "CREATE" : "EDIT", nameof(ProcessMapRecord), record.Id, reason);
        await db.SaveChangesAsync(); return record.Id;
    }

    public async Task ApproveAsync(ClaimsPrincipal user, Guid id, Guid revision, string password, string notes)
    {
        var actor = await authorization.RequireAsync(user, Section, p => p.CanApprove);
        Required(notes, "justificación de aprobación", 2000); await ConfirmAsync(actor, password);
        await using var db = await contexts.CreateDbContextAsync();
        var record = await FindAsync(db, id, revision);
        if (record.Status != ProcessMapStatus.DRAFT) throw new ControlledRecordValidationException("La revisión ya no es un borrador.");
        Dates(record.EffectiveFrom, record.InitialReviewDueDate);
        if (record.InitialReviewDueDate.Date < DateTime.Today) throw new ControlledRecordValidationException("La fecha de revisión inicial ya está vencida.");
        record.MatrixJson = JsonSerializer.Serialize(await ValidateRowsAsync(db, ProcessMapData.Rows(record), true));
        record.GraphEvidenceSnapshot = record.GraphDocumentVersionId.HasValue ? await DocumentSnapshotAsync(db, record.GraphDocumentVersionId) : null;
        if (record.PreviousMapId.HasValue)
        {
            if (record.EffectiveFrom.Date > DateTime.Today) throw new ControlledRecordValidationException("Mantenga en borrador la sustitución hasta su fecha de efecto.");
            var previous = await db.ProcessMaps.SingleAsync(m => m.Id == record.PreviousMapId);
            if (previous.Status != ProcessMapStatus.APPROVED) throw new ControlledRecordValidationException("La revisión de origen ya no está vigente.");
            previous.Status = ProcessMapStatus.SUPERSEDED; previous.EndedAt = DateTime.UtcNow; previous.EndedByName = actor.Name;
            previous.EndReason = $"Sustituida por v{record.Version}"; previous.RevisionToken = Guid.NewGuid();
            Audit(db, actor, "SUPERSEDE", nameof(ProcessMapRecord), previous.Id, previous.EndReason);
        }
        record.Status = ProcessMapStatus.APPROVED; record.ApprovedAt = DateTime.UtcNow; record.ApprovedByName = actor.Name;
        record.ApprovedByUserId = actor.UserId; record.ApprovalNotes = notes.Trim(); record.UpdatedAt = DateTime.UtcNow; record.RevisionToken = Guid.NewGuid();
        Audit(db, actor, "APPROVE", nameof(ProcessMapRecord), id, notes); await db.SaveChangesAsync();
    }

    public async Task<Guid> NewVersionAsync(ClaimsPrincipal user, Guid id, Guid revision, string reason)
    {
        var actor = await authorization.RequireAsync(user, Section, p => p.CanCreate); Required(reason, "motivo de revisión", 2000);
        await using var db = await contexts.CreateDbContextAsync();
        var previous = await FindAsync(db, id, revision);
        if (previous.Status != ProcessMapStatus.APPROVED) throw new ControlledRecordValidationException("Solo se puede revisar un mapa aprobado no sustituido.");
        if (await db.ProcessMaps.AnyAsync(m => m.PreviousMapId == id && m.Status == ProcessMapStatus.DRAFT))
            throw new ControlledRecordValidationException("Ya existe un borrador de la siguiente revisión.");
        var next = new ProcessMapRecord
        {
            Id = Guid.NewGuid(), MapNumber = previous.MapNumber, Version = previous.Version + 1, PreviousMapId = id,
            Title = previous.Title, Scope = previous.Scope, CreatedByName = actor.Name, ChangeReason = reason.Trim(),
            MatrixJson = JsonSerializer.Serialize(await ValidateRowsAsync(db, ProcessMapData.Rows(previous), false)),
            GraphDocumentVersionId = previous.GraphDocumentVersionId
        };
        db.ProcessMaps.Add(next); Audit(db, actor, "CREATE_REVISION", nameof(ProcessMapRecord), next.Id, reason);
        await db.SaveChangesAsync(); return next.Id;
    }

    public async Task<Guid> ReviewAsync(ClaimsPrincipal user, Guid id, Guid revision, ProcessMapReview input, string password)
    {
        var actor = await authorization.RequireAsync(user, Section, p => p.CanApprove); await ConfirmAsync(actor, password);
        Required(input.Participants, "participantes", 2000); Required(input.Conclusions, "conclusiones", 8000);
        if (!Enum.IsDefined(input.Decision) || input.ReviewDate.Date > DateTime.Today) throw new ControlledRecordValidationException("Revise la decisión y fecha de revisión.");
        Dates(input.ReviewDate, input.NextReviewDate);
        await using var db = await contexts.CreateDbContextAsync();
        var map = await FindAsync(db, id, revision);
        if (map.Status != ProcessMapStatus.APPROVED) throw new ControlledRecordValidationException("La revisión periódica requiere un mapa aprobado no sustituido.");
        if (input.ReviewDate.Date < map.ApprovedAt!.Value.Date) throw new ControlledRecordValidationException("La revisión no puede ser anterior a la aprobación del mapa.");
        string? actionOwner = null;
        if (input.Decision == ProcessReviewDecision.CHANGES_REQUIRED)
        {
            Required(input.ActionPlan, "acciones necesarias", 8000);
            if (!input.ActionOwnerStaffId.HasValue || !input.ActionDueDate.HasValue || input.ActionDueDate.Value.Date < input.ReviewDate.Date)
                throw new ControlledRecordValidationException("Las acciones requieren responsable activo y plazo no anterior a la revisión.");
            actionOwner = await StaffNameAsync(db, input.ActionOwnerStaffId);
        }
        else
        {
            if (!string.IsNullOrWhiteSpace(input.ActionPlan) || input.ActionOwnerStaffId.HasValue || input.ActionDueDate.HasValue)
                throw new ControlledRecordValidationException("Si hay acciones, seleccione 'Requiere cambios' para hacer su seguimiento.");
            var original = ProcessMapData.Rows(map);
            var current = await ValidateRowsAsync(db, original, true);
            if (current.Where((row, index) => row.DocumentsSnapshot != original[index].DocumentsSnapshot || row.IndicatorsSnapshot != original[index].IndicatorsSnapshot).Any())
                throw new ControlledRecordValidationException("Han cambiado las referencias o definiciones de indicadores. Registre 'Requiere cambios' y revise la matriz.");
            if (map.GraphDocumentVersionId.HasValue && await DocumentSnapshotAsync(db, map.GraphDocumentVersionId) != map.GraphEvidenceSnapshot)
                throw new ControlledRecordValidationException("El anexo gráfico ha cambiado. Registre los cambios y revise la matriz.");
        }
        var review = new ProcessMapReview
        {
            Id = Guid.NewGuid(), ProcessMapRecordId = id, ReviewDate = input.ReviewDate.Date, Participants = input.Participants.Trim(),
            Decision = input.Decision, Conclusions = input.Conclusions.Trim(), ActionPlan = input.ActionPlan?.Trim(),
            ActionOwnerStaffId = input.ActionOwnerStaffId, ActionOwnerName = actionOwner, ActionDueDate = input.ActionDueDate?.Date,
            NextReviewDate = input.NextReviewDate.Date, ConfirmedByName = actor.Name, ConfirmedByUserId = actor.UserId,
            ReviewedVersionSnapshot = $"{map.MapNumber} / v{map.Version}; SHA-256 de definición: {ProcessMapData.DefinitionHash(map)}",
            EvidenceDocumentVersionId = input.EvidenceDocumentVersionId,
            EvidenceSnapshot = input.EvidenceDocumentVersionId.HasValue ? await DocumentSnapshotAsync(db, input.EvidenceDocumentVersionId) : null
        };
        review.ReviewNumber = $"REV-MAP-{DateTime.UtcNow:yyyyMMdd}-{review.Id.ToString("N")[..12].ToUpperInvariant()}";
        db.ProcessMapReviews.Add(review); map.RevisionToken = Guid.NewGuid();
        Audit(db, actor, "REVIEW", nameof(ProcessMapReview), review.Id, $"Revisión del mapa {id}; decisión {review.Decision}.");
        await db.SaveChangesAsync(); return review.Id;
    }

    public async Task CompleteActionsAsync(ClaimsPrincipal user, Guid id, Guid revision, string effectiveness, string password)
    {
        var actor = await authorization.RequireAsync(user, Section, p => p.CanApprove);
        Required(effectiveness, "comprobación de eficacia y evidencias de cierre", 8000); await ConfirmAsync(actor, password);
        await using var db = await contexts.CreateDbContextAsync();
        var review = await ReviewRecordAsync(db, id, revision);
        if (review.IsAnnulled || review.Decision != ProcessReviewDecision.CHANGES_REQUIRED || review.ActionsCompletedAt.HasValue)
            throw new ControlledRecordValidationException("No hay acciones pendientes que puedan cerrarse en esta revisión.");
        review.ActionsCompletedAt = DateTime.UtcNow; review.ActionsCompletedByName = actor.Name;
        review.EffectivenessReview = effectiveness.Trim(); review.RevisionToken = Guid.NewGuid();
        Audit(db, actor, "COMPLETE_ACTIONS", nameof(ProcessMapReview), id, effectiveness); await db.SaveChangesAsync();
    }

    public async Task AnnulReviewAsync(ClaimsPrincipal user, Guid id, Guid revision, string reason, string password)
    {
        var actor = await authorization.RequireAsync(user, Section, p => p.CanDelete);
        if (!actor.IsAdmin) throw new UnauthorizedAccessException(); Required(reason, "motivo de anulación", 2000); await ConfirmAsync(actor, password);
        await using var db = await contexts.CreateDbContextAsync();
        var review = await ReviewRecordAsync(db, id, revision);
        if (review.IsAnnulled) throw new ControlledRecordValidationException("La revisión ya está anulada.");
        review.IsAnnulled = true; review.AnnulledAt = DateTime.UtcNow; review.AnnulledByName = actor.Name;
        review.AnnulmentReason = reason.Trim(); review.RevisionToken = Guid.NewGuid();
        var map = await db.ProcessMaps.SingleAsync(m => m.Id == review.ProcessMapRecordId); map.RevisionToken = Guid.NewGuid();
        Audit(db, actor, "ANNUL", nameof(ProcessMapReview), id, reason); await db.SaveChangesAsync();
    }

    public async Task EndAsync(ClaimsPrincipal user, Guid id, Guid revision, bool annul, string reason, string password)
    {
        var actor = await authorization.RequireAsync(user, Section, p => annul ? p.CanDelete : p.CanApprove);
        if (annul && !actor.IsAdmin) throw new UnauthorizedAccessException(); Required(reason, "motivo de retirada", 2000); await ConfirmAsync(actor, password);
        await using var db = await contexts.CreateDbContextAsync(); var map = await FindAsync(db, id, revision);
        if (map.Status is not (ProcessMapStatus.DRAFT or ProcessMapStatus.APPROVED) || (!annul && map.Status != ProcessMapStatus.APPROVED))
            throw new ControlledRecordValidationException("El estado actual no admite esta operación.");
        map.Status = annul ? ProcessMapStatus.ANNULLED : ProcessMapStatus.OBSOLETE; map.EndReason = reason.Trim();
        map.EndedAt = DateTime.UtcNow; map.EndedByName = actor.Name; map.RevisionToken = Guid.NewGuid();
        Audit(db, actor, annul ? "ANNUL" : "OBSOLETE", nameof(ProcessMapRecord), id, reason); await db.SaveChangesAsync();
    }

    public async Task LogExportAsync(ClaimsPrincipal user, Guid id, string hash, string title)
    {
        var actor = await authorization.RequireAsync(user, Section, p => p.CanPrint);
        await using var db = await contexts.CreateDbContextAsync();
        Audit(db, actor, "EXPORT", nameof(ProcessMapRecord), id, $"{title}; SHA-256 del PDF: {hash}"); await db.SaveChangesAsync();
    }

    private static async Task<List<ProcessMapRow>> ValidateRowsAsync(QmsDbContext db, IReadOnlyList<ProcessMapRow> rows, bool approval)
    {
        if (rows.Count is < 1 or > 100 || rows.Any(r => r is null)) throw new ControlledRecordValidationException("La matriz debe contener de 1 a 100 procesos.");
        var clean = new List<ProcessMapRow>(); var codes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var source in rows)
        {
            Required(source.Code, "código de proceso", 80); Required(source.Name, "nombre del proceso", 200);
            if (!codes.Add(source.Code.Trim()) || !Enum.IsDefined(source.Category)) throw new ControlledRecordValidationException("Hay códigos duplicados o una categoría de proceso no válida.");
            foreach (var value in new[] { source.Inputs, source.Outputs, source.Interfaces, source.RisksAndControls, source.EvidenceReferences, source.ExternalIndicatorReferences })
                if (value?.Length > 4000) throw new ControlledRecordValidationException("Cada campo de proceso admite como máximo 4000 caracteres.");
            var row = new ProcessMapRow
            {
                Code = source.Code.Trim(), Name = source.Name.Trim(), Category = source.Category, OwnerStaffId = source.OwnerStaffId,
                Inputs = source.Inputs, Outputs = source.Outputs, Interfaces = source.Interfaces, RisksAndControls = source.RisksAndControls,
                EvidenceReferences = source.EvidenceReferences, ExternalIndicatorReferences = source.ExternalIndicatorReferences,
                GoverningDocumentVersionId = source.GoverningDocumentVersionId,
                RelatedDocumentVersionIds = source.RelatedDocumentVersionIds.Distinct().ToList(), IndicatorIds = source.IndicatorIds.Distinct().ToList()
            };
            if (row.RelatedDocumentVersionIds.Count > 30 || row.IndicatorIds.Count > 30) throw new ControlledRecordValidationException("Cada proceso admite hasta 30 documentos asociados y 30 indicadores QMS.");
            if (approval)
            {
                foreach (var pair in new[] { (row.Inputs, "entradas"), (row.Outputs, "salidas"), (row.Interfaces, "interfaces"), (row.RisksAndControls, "riesgos/controles"), (row.EvidenceReferences, "evidencias y repositorio") }) Required(pair.Item1, pair.Item2, 4000);
                row.OwnerName = await StaffNameAsync(db, row.OwnerStaffId);
                var docs = new List<string> { "PNT rector: " + await DocumentSnapshotAsync(db, row.GoverningDocumentVersionId) };
                foreach (var version in row.RelatedDocumentVersionIds.Where(v => v != row.GoverningDocumentVersionId)) docs.Add("Documento asociado: " + await DocumentSnapshotAsync(db, version));
                row.DocumentsSnapshot = string.Join("\n", docs);
                var indicators = new List<string>();
                foreach (var id in row.IndicatorIds)
                {
                    var indicator = await db.QualityIndicators.AsNoTracking().SingleOrDefaultAsync(i => i.Id == id)
                        ?? throw new ControlledRecordValidationException("Un indicador seleccionado ya no está disponible.");
                    indicators.Add($"{indicator.Name}; periodo {indicator.Period}; unidad {indicator.Unit}; objetivo {indicator.TargetRule} {indicator.TargetValue.ToString(CultureInfo.InvariantCulture)}; ID {indicator.Id}");
                }
                row.IndicatorsSnapshot = string.Join("\n", indicators);
                if (row.IndicatorIds.Count == 0 && string.IsNullOrWhiteSpace(row.ExternalIndicatorReferences))
                    throw new ControlledRecordValidationException("Identifique al menos un indicador QMS, una referencia externa o una justificación explícita de no aplicación para cada proceso.");
            }
            else if (row.OwnerStaffId.HasValue)
                row.OwnerName = await StaffNameAsync(db, row.OwnerStaffId);
            clean.Add(row);
        }
        return clean;
    }
    private static async Task<string> StaffNameAsync(QmsDbContext db, Guid? id) =>
        await db.StaffProfiles.AsNoTracking().Where(s => s.Id == id && s.IsActive && s.User != null && s.User.IsActive).Select(s => s.User!.FullName).SingleOrDefaultAsync()
        ?? throw new ControlledRecordValidationException("Seleccione un responsable activo de Personal y Formación.");
    private static async Task<string> DocumentSnapshotAsync(QmsDbContext db, Guid? id)
    {
        var doc = await (from v in db.DocumentVersions join d in db.Documents on v.DocumentId equals d.Id
                         where v.Id == id && v.IsCurrent && d.Status == DocumentStatus.APPROVED
                         select new { d.DocCode, d.Title, v.VersionLabel, v.Sha256, v.Id }).SingleOrDefaultAsync();
        if (doc is null || string.IsNullOrWhiteSpace(doc.Sha256)) throw new ControlledRecordValidationException("Seleccione versiones documentales vigentes, aprobadas y con huella. Puede registrar 'Requiere cambios' si las referencias del mapa han quedado obsoletas.");
        return $"{doc.DocCode} - {doc.Title}; v{doc.VersionLabel}; ID {doc.Id}; SHA-256 {doc.Sha256}";
    }
    private static async Task<ProcessMapRecord> FindAsync(QmsDbContext db, Guid id, Guid revision)
    {
        var map = await db.ProcessMaps.SingleOrDefaultAsync(m => m.Id == id) ?? throw new ControlledRecordValidationException("No se encontró el mapa.");
        if (map.RevisionToken != revision) throw new DbUpdateConcurrencyException(); return map;
    }
    private static async Task<ProcessMapReview> ReviewRecordAsync(QmsDbContext db, Guid id, Guid revision)
    {
        var review = await db.ProcessMapReviews.SingleOrDefaultAsync(r => r.Id == id) ?? throw new ControlledRecordValidationException("No se encontró la revisión.");
        if (review.RevisionToken != revision) throw new DbUpdateConcurrencyException(); return review;
    }
    private async Task ConfirmAsync(ControlledRecordActor actor, string password)
    {
        var account = await users.FindByIdAsync(actor.UserId.ToString());
        if (account is null || !account.IsActive || string.IsNullOrEmpty(password) || await users.IsLockedOutAsync(account)) throw new ControlledRecordValidationException("Confirme la operación con su contraseña actual.");
        if (!await users.CheckPasswordAsync(account, password)) { await users.AccessFailedAsync(account); throw new ControlledRecordValidationException("No se ha podido confirmar la identidad."); }
        await users.ResetAccessFailedCountAsync(account);
    }
    private static void Dates(DateTime start, DateTime next)
    {
        if (start == default || start.Year >= 9999 || next.Date <= start.Date || next.Date > start.Date.AddYears(1))
            throw new ControlledRecordValidationException("La revisión debe programarse después de la fecha de inicio/revisión y como máximo a un año.");
    }
    private static void Required([System.Diagnostics.CodeAnalysis.NotNull] string? text, string label, int maximum)
    { if (string.IsNullOrWhiteSpace(text) || text.Length > maximum) throw new ControlledRecordValidationException($"Indique {label} (máximo {maximum} caracteres)."); }
    private static void Audit(QmsDbContext db, ControlledRecordActor actor, string action, string type, Guid id, string reason) =>
        db.AuditLogs.Add(new AuditLog { UserId = actor.UserId, UserName = actor.Name, Action = action, EntityType = type, EntityId = id, Reason = reason, Details = "Control del mapa de procesos", Result = "Success" });
}

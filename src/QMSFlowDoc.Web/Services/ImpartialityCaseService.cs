using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using QMSFlowDoc.Domain.Entities;
using QMSFlowDoc.Domain.Identity;
using QMSFlowDoc.Infrastructure.Persistence;

namespace QMSFlowDoc.Web.Services;

public sealed record ImpartialityAccess(ControlledRecordActor Actor, bool ReadAll, bool PrintAll, bool Manage, bool RegisterOthers, bool EditAll, bool Annul);
public sealed record ImpartialityStaffOption(Guid Id, Guid UserId, string Name, string? Position, string? Department);
public static class ImpartialityData
{
    public static ImpartialityStatement Statement(ImpartialityCase record) => Read<ImpartialityStatement>(record.StatementJson);
    public static ImpartialityAssessment Assessment(ImpartialityCaseReview review) => Read<ImpartialityAssessment>(review.AssessmentJson);
    public static List<Guid> Involved(ImpartialityCase record) => Read<List<Guid>>(record.InvolvedUsersJson);
    private static T Read<T>(string json) { try { return JsonSerializer.Deserialize<T>(json) ?? throw new JsonException(); } catch (JsonException) { throw new ControlledRecordValidationException("El expediente tiene un formato no válido."); } }
    public static string Risk(ImpartialityRiskLevel value) => value switch { ImpartialityRiskLevel.NONE => "Nulo", ImpartialityRiskLevel.LOW => "Bajo / menor o aparente", ImpartialityRiskLevel.MODERATE => "Moderado", _ => "Alto / relevante" };
    public static string Measure(ImpartialityMeasure value) => value switch { ImpartialityMeasure.DECLARATION_ONLY => "Declaración simple", ImpartialityMeasure.SUPERVISION => "Supervisión", ImpartialityMeasure.ABSTENTION => "Abstención", ImpartialityMeasure.WITHDRAWAL => "Retirada de la decisión", _ => "Escalado institucional" };
    public static string Reason(DeclarationReason value) => value switch { DeclarationReason.ENTRY => "Incorporación", DeclarationReason.ANNUAL => "Anual", _ => "Cambio sobrevenido" };
    public static string Status(ImpartialityCaseStatus value) => value switch { ImpartialityCaseStatus.DRAFT => "Borrador", ImpartialityCaseStatus.SUBMITTED => "Declarado - pendiente de evaluación", ImpartialityCaseStatus.ASSESSED => "Evaluado - seguimiento pendiente", ImpartialityCaseStatus.REVIEW_CLOSED => "Revisión cerrada (comprobar medidas vigentes)", _ => "Anulado" };
    public static bool ActiveMeasure(ImpartialityCaseReview review) => review.ClosedAt.HasValue && review.MeasuresContinue && !review.MeasuresEndedAt.HasValue;
}

public sealed class ImpartialityCaseService(IDbContextFactory<QmsDbContext> contexts, ControlledRecordAccessService authorization, UserManager<ApplicationUser> users)
{
    // SQLite se opera desde un único servidor web. Evita dos confirmaciones anuales
    // simultáneas de expedientes distintos para la misma persona y año.
    private static readonly SemaphoreSlim SubmissionGate = new(1, 1);
    public async Task<ImpartialityAccess?> AccessAsync(ClaimsPrincipal user)
    {
        var own = await authorization.GetAsync(user, "Impartiality"); if (own?.Permissions.CanRead != true) return null;
        var custody = await authorization.GetAsync(user, "ImpartialityOversight"); var p = custody?.Permissions;
        var all = p?.CanRead == true;
        return new(own, all, all && p!.CanPrint, all && p!.CanApprove, all && p!.CanCreate, all && p!.CanEdit, all && p!.CanDelete && own.IsAdmin);
    }
    private async Task<ImpartialityAccess> RequireAsync(ClaimsPrincipal user) => await AccessAsync(user) ?? throw new UnauthorizedAccessException();
    public async Task<List<ImpartialityCase>> ListAsync(ClaimsPrincipal user)
    {
        var access = await RequireAsync(user); await using var db = await contexts.CreateDbContextAsync();
        return await db.ImpartialityCases.AsNoTracking().Where(c => access.ReadAll || c.DeclarantUserId == access.Actor.UserId)
            .Include(c => c.Reviews).AsSplitQuery().OrderByDescending(c => c.CreatedAt).ToListAsync();
    }
    public async Task<ImpartialityCase> GetAsync(ClaimsPrincipal user, Guid id, bool export = false)
    {
        var a = await RequireAsync(user); await using var db = await contexts.CreateDbContextAsync();
        var record = await db.ImpartialityCases.AsNoTracking().Include(c => c.Reviews).AsSplitQuery().SingleOrDefaultAsync(c => c.Id == id) ?? throw new UnauthorizedAccessException();
        CheckRead(a, record, export); return record;
    }
    public async Task<List<ImpartialityStaffOption>> StaffAsync(ClaimsPrincipal user)
    {
        await RequireAsync(user); await using var db = await contexts.CreateDbContextAsync();
        return await db.StaffProfiles.AsNoTracking().Where(s => s.IsActive && s.User != null && s.User.IsActive).OrderBy(s => s.User!.FullName)
            .Select(s => new ImpartialityStaffOption(s.Id, s.UserId!.Value, s.User!.FullName, s.PositionTitle, s.Department)).ToListAsync();
    }
    public async Task<List<ProcessDocumentOption>> DocumentsAsync(ClaimsPrincipal user)
    {
        // No se expone el catálogo completo a quien solo presenta su declaración.
        var a = await RequireAsync(user); if (!a.ReadAll) return new();
        await using var db = await contexts.CreateDbContextAsync();
        return await (from v in db.DocumentVersions.AsNoTracking() join d in db.Documents on v.DocumentId equals d.Id
                      where v.IsCurrent && d.Status == DocumentStatus.APPROVED orderby d.DocCode
                      select new ProcessDocumentOption(v.Id, d.DocCode + " - " + d.Title + " / v" + v.VersionLabel)).ToListAsync();
    }
    public async Task<List<ImpartialityDeclaration>> LegacyAsync(ClaimsPrincipal user)
    {
        var a = await RequireAsync(user); if (!a.ReadAll) throw new UnauthorizedAccessException(); await using var db = await contexts.CreateDbContextAsync();
        return await db.ImpartialityDeclarations.AsNoTracking().OrderByDescending(d => d.DeclaredAt).ToListAsync();
    }
    public async Task<Guid> SaveDraftAsync(ClaimsPrincipal user, Guid id, Guid revision, ImpartialityStatement input, string reason)
    {
        var a = await RequireAsync(user); Required(reason, "motivo del alta o modificación", 2000);
        if (!a.ReadAll && input.SignedEvidenceVersionId.HasValue) throw new UnauthorizedAccessException();
        await using var db = await contexts.CreateDbContextAsync(); var staff = await StaffAsync(db, input.DeclarantStaffId);
        var own = staff.UserId == a.Actor.UserId;
        if (id == Guid.Empty ? !(own ? a.Actor.Permissions.CanCreate : a.RegisterOthers) : !(own ? a.Actor.Permissions.CanEdit : a.EditAll)) throw new UnauthorizedAccessException();
        ImpartialityCase record;
        if (id == Guid.Empty)
        {
            record = new() { Id = Guid.NewGuid(), CreatedByUserId = a.Actor.UserId, CreatedByName = a.Actor.Name };
            record.CaseNumber = $"IMP-{DateTime.UtcNow:yyyyMMdd}-{record.Id.ToString("N")[..12].ToUpperInvariant()}"; db.ImpartialityCases.Add(record);
        }
        else
        {
            record = await FindAsync(db, id, revision); CheckRead(a, record);
            if (record.DeclarantUserId != a.Actor.UserId && !a.EditAll) throw new UnauthorizedAccessException();
            if (record.Status != ImpartialityCaseStatus.DRAFT) throw new ControlledRecordValidationException("La declaración confirmada no se sobrescribe. Registre un cambio sobrevenido.");
        }
        var statement = Clean(input); record.StatementJson = JsonSerializer.Serialize(statement);
        record.DeclarantUserId = staff.UserId; record.DeclarantName = staff.Name; record.DeclarantPosition = staff.Position; record.DeclarantDepartment = staff.Department;
        record.ChangeReason = reason.Trim(); record.RevisionToken = Guid.NewGuid();
        Audit(db, a.Actor, id == Guid.Empty ? "CREATE" : "EDIT", record.Id, reason); await db.SaveChangesAsync(); return record.Id;
    }
    public async Task SubmitAsync(ClaimsPrincipal user, Guid id, Guid revision, string password)
    {
        var a = await RequireAsync(user); await ConfirmAsync(a.Actor, password);
        await SubmissionGate.WaitAsync();
        try
        {
        await using var db = await contexts.CreateDbContextAsync();
        var record = await FindAsync(db, id, revision); CheckRead(a, record); var p = ImpartialityData.Statement(record);
        var own = record.DeclarantUserId == a.Actor.UserId;
        if (!(own ? a.Actor.Permissions.CanCreate : a.RegisterOthers)) throw new UnauthorizedAccessException();
        if (record.Status != ImpartialityCaseStatus.DRAFT) throw new ControlledRecordValidationException("La declaración ya no es un borrador.");
        var staff = await StaffAsync(db, p.DeclarantStaffId);
        if (staff.UserId != record.DeclarantUserId) throw new ControlledRecordValidationException("Ha cambiado la vinculación del profesional. Actualice el borrador.");
        Required(staff.Position, "cargo en Personal y Formación", 500); Required(staff.Department, "unidad en Personal y Formación", 500);
        if (!p.TruthfulnessAcknowledged) throw new ControlledRecordValidationException("Confirme la veracidad y el deber de comunicar cambios.");
        Required(p.Description, "descripción de conflicto o declaración negativa expresa", 8000);
        if (p.DeclarationDate == default || p.DeclarationDate.Date > DateTime.Today) throw new ControlledRecordValidationException("La fecha de declaración debe ser válida y no futura.");
        AnnualDates(p.DeclarationDate, p.NextDeclarationDate);
        if (!own && !p.SignedEvidenceVersionId.HasValue && string.IsNullOrWhiteSpace(p.ExternalSignedEvidence?.Code)) throw new ControlledRecordValidationException("Para registrar la declaración de otra persona vincule su PDF firmado o la referencia controlada de su custodia restringida. Su contraseña no sustituye su firma.");
        var externalSigned = ExternalSnapshot(p.ExternalSignedEvidence);
        if (p.SignedEvidenceVersionId.HasValue && externalSigned is not null) throw new ControlledRecordValidationException("Seleccione una única vía para el PDF firmado: documento QMS o referencia de custodia restringida.");
        record.SignedEvidenceSnapshot = p.SignedEvidenceVersionId.HasValue ? await DocumentAsync(db, p.SignedEvidenceVersionId, pdfOnly: true) : externalSigned;
        var involved = new List<ImpartialityStaffOption> { staff };
        foreach (var personId in p.InvolvedStaffIds.Distinct()) involved.Add(await StaffAsync(db, personId));
        var involvedUsers = involved.Select(s => s.UserId).Distinct().ToList();
        record.InvolvedUsersJson = JsonSerializer.Serialize(involvedUsers);
        record.InvolvedPeopleSnapshot = string.Join("\n", involved.DistinctBy(s => s.UserId).Select(s => $"{s.Name}; {s.Position}; {s.Department}; ID {s.UserId}"));
        record.RequiresInstitutionalReview = p.AffectsLeadership || await (from m in db.UserRoles join r in db.Roles on m.RoleId equals r.Id
            where involvedUsers.Contains(m.UserId) && (r.Name == "Responsable calidad" || r.Name == "Director") select m.UserId).AnyAsync();
        if (p.Reason == DeclarationReason.ANNUAL)
        {
            var prior = await db.ImpartialityCases.AsNoTracking().Where(c => c.DeclarantUserId == record.DeclarantUserId && c.Id != id && c.SubmittedAt != null && c.Status != ImpartialityCaseStatus.ANNULLED).ToListAsync();
            if (prior.Any(c => ImpartialityData.Statement(c).Reason == DeclarationReason.ANNUAL && ImpartialityData.Statement(c).DeclarationDate.Year == p.DeclarationDate.Year))
                throw new ControlledRecordValidationException("Ya consta una declaración anual de ese año. Utilice cambio sobrevenido si cambió la situación.");
        }
        record.DeclarantName = staff.Name; record.DeclarantPosition = staff.Position; record.DeclarantDepartment = staff.Department;
        record.SubmittedAt = DateTime.UtcNow; record.SubmittedByName = a.Actor.Name; record.SubmittedByDeclarant = own;
        record.Status = ImpartialityCaseStatus.SUBMITTED; record.RevisionToken = Guid.NewGuid();
        Audit(db, a.Actor, "SUBMIT", id, own ? "Confirmación personal mediante reautenticación; no es firma digital cualificada." : "Registro de declaración ajena con PDF firmado vinculado."); await db.SaveChangesAsync();
        }
        finally { SubmissionGate.Release(); }
    }
    public async Task<Guid> AssessAsync(ClaimsPrincipal user, Guid id, Guid revision, ImpartialityAssessment input, string password)
    {
        var a = await RequireAsync(user); if (!a.Manage) throw new UnauthorizedAccessException(); await ConfirmAsync(a.Actor, password);
        await using var db = await contexts.CreateDbContextAsync(); var record = await FindAsync(db, id, revision); Independent(a.Actor, record);
        if (record.Status is not (ImpartialityCaseStatus.SUBMITTED or ImpartialityCaseStatus.REVIEW_CLOSED)) throw new ControlledRecordValidationException("Confirme primero la declaración o cierre la evaluación anterior antes de añadir otra.");
        if (!Enum.IsDefined(input.InitialRisk) || !Enum.IsDefined(input.PlannedResidualRisk) || !Enum.IsDefined(input.Measure)) throw new ControlledRecordValidationException("Seleccione niveles y medida válidos.");
        Required(input.ImpactRationale, "impacto y justificación del riesgo", 8000); Required(input.Measures, "decisión y medidas concretas", 8000); Required(input.IndependenceStatement, "justificación de independencia del decisor", 4000);
        Limit(input.InstitutionalAuthority, 4000);
        AnnualDates(DateTime.Today, input.NextReviewDate);
        if (!input.ActionDueDate.HasValue || input.ActionDueDate.Value.Date < DateTime.Today) throw new ControlledRecordValidationException("Indique un plazo de actuación no anterior a hoy.");
        if (input.InitialRisk >= ImpartialityRiskLevel.MODERATE && input.Measure == ImpartialityMeasure.DECLARATION_ONLY) throw new ControlledRecordValidationException("El riesgo moderado o alto requiere medidas, no basta una declaración simple.");
        var p = JsonSerializer.Deserialize<ImpartialityAssessment>(JsonSerializer.Serialize(input))!;
        var involvedNow = ImpartialityData.Involved(record).Append(record.DeclarantUserId).Distinct().ToList();
        var leadershipNow = await (from membership in db.UserRoles join role in db.Roles on membership.RoleId equals role.Id
            where involvedNow.Contains(membership.UserId) && (role.Name == "Responsable calidad" || role.Name == "Director") select membership.UserId).AnyAsync();
        var institutional = record.RequiresInstitutionalReview || leadershipNow || p.InitialRisk == ImpartialityRiskLevel.HIGH || p.Measure == ImpartialityMeasure.ESCALATION;
        if (p.InitialRisk == ImpartialityRiskLevel.HIGH && !p.WithdrawalConfirmed) throw new ControlledRecordValidationException("El riesgo relevante requiere confirmar la retirada de la decisión afectada y documentar el escalado.");
        var owner = await StaffAsync(db, p.OwnerStaffId); var evidence = new List<string>();
        var externalResolution = ExternalSnapshot(p.ExternalInstitutionalEvidence);
        if (p.InstitutionalEvidenceVersionId.HasValue && externalResolution is not null) throw new ControlledRecordValidationException("Seleccione una única vía para la resolución institucional.");
        var resolution = p.InstitutionalEvidenceVersionId.HasValue ? await DocumentAsync(db, p.InstitutionalEvidenceVersionId) : externalResolution;
        if (institutional)
        {
            Required(p.InstitutionalAuthority, "responsable institucional independiente y justificación del escalado", 4000);
            evidence.Add("Resolución institucional independiente: " + (resolution ?? throw new ControlledRecordValidationException("Vincule la resolución institucional aprobada o su referencia de custodia restringida.")));
        }
        else if (resolution is not null) evidence.Add(resolution);
        evidence.AddRange(await EvidenceAsync(db, p.EvidenceVersionIds, p.ExternalEvidence));
        var review = new ImpartialityCaseReview { Id = Guid.NewGuid(), CaseId = id, Number = await db.ImpartialityCaseReviews.CountAsync(r => r.CaseId == id) + 1,
            AssessmentJson = JsonSerializer.Serialize(p), OwnerName = owner.Name, EvidenceSnapshot = string.Join("\n", evidence),
            AssessedByUserId = a.Actor.UserId, AssessedByName = a.Actor.Name, AssessedByRoles = string.Join(", ", await RolesAsync(db, a.Actor.UserId)) };
        db.ImpartialityCaseReviews.Add(review); record.Status = ImpartialityCaseStatus.ASSESSED; record.RevisionToken = Guid.NewGuid();
        AuditReview(db, a.Actor, "CREATE_ASSESSMENT", review.Id, $"Evaluación {review.Number} del caso {record.CaseNumber}");
        Audit(db, a.Actor, "ASSESS", id, $"Evaluación {review.Number}; decisión independiente; riesgo {p.InitialRisk}."); await db.SaveChangesAsync(); return review.Id;
    }
    public async Task CloseReviewAsync(ClaimsPrincipal user, Guid reviewId, Guid revision, ImpartialityClosure input, string password)
    {
        var a = await RequireAsync(user); if (!a.Manage) throw new UnauthorizedAccessException(); await ConfirmAsync(a.Actor, password);
        await using var db = await contexts.CreateDbContextAsync(); var review = await ReviewAsync(db, reviewId, revision); var record = review.Case!; Independent(a.Actor, record);
        if (record.Status != ImpartialityCaseStatus.ASSESSED || review.ClosedAt.HasValue) throw new ControlledRecordValidationException("La evaluación ya no admite cierre.");
        Required(input.Effectiveness, "comprobación de eficacia, evidencia y justificación del riesgo residual real", 8000);
        if (!Enum.IsDefined(input.ActualResidualRisk)) throw new ControlledRecordValidationException("Indique riesgo residual real válido.");
        var assessment = ImpartialityData.Assessment(review);
        if (input.MeasuresContinue) AnnualDates(DateTime.Today, input.MeasureReviewDate ?? default);
        if (input.ActualResidualRisk >= ImpartialityRiskLevel.MODERATE && !input.MeasuresContinue) throw new ControlledRecordValidationException("El riesgo residual moderado/alto no permite extinguir las medidas al cerrar.");
        if (input.ActualResidualRisk == ImpartialityRiskLevel.HIGH && (!assessment.WithdrawalConfirmed || (!assessment.InstitutionalEvidenceVersionId.HasValue && string.IsNullOrWhiteSpace(assessment.ExternalInstitutionalEvidence?.Code)))) throw new ControlledRecordValidationException("El riesgo residual alto exige retirada y resolución institucional independiente documentadas.");
        var closingEvidence = await EvidenceAsync(db, input.EvidenceVersionIds, input.ExternalEvidence);
        if (assessment.Measure != ImpartialityMeasure.DECLARATION_ONLY && closingEvidence.Count == 0) throw new ControlledRecordValidationException("Vincule evidencia documental aprobada de la implantación/eficacia de las medidas.");
        review.ClosureEvidenceSnapshot = string.Join("\n", closingEvidence);
        review.EffectivenessVerification = input.Effectiveness.Trim(); review.ActualResidualRisk = input.ActualResidualRisk; review.MeasuresContinue = input.MeasuresContinue;
        review.MeasureReviewDate = input.MeasuresContinue ? input.MeasureReviewDate!.Value.Date : null;
        review.ClosedAt = DateTime.UtcNow; review.ClosedByName = a.Actor.Name; review.RevisionToken = Guid.NewGuid();
        record.Status = ImpartialityCaseStatus.REVIEW_CLOSED; record.RevisionToken = Guid.NewGuid();
        AuditReview(db, a.Actor, "CLOSE_ASSESSMENT", review.Id, input.Effectiveness);
        Audit(db, a.Actor, "CLOSE_REVIEW", record.Id, $"Evaluación {review.Number}; medidas continúan: {input.MeasuresContinue}; {input.Effectiveness}"); await db.SaveChangesAsync();
    }
    public async Task EndMeasureAsync(ClaimsPrincipal user, Guid reviewId, Guid revision, string reason, List<Guid> evidenceIds, ImpartialityRiskLevel finalRisk, string password, List<RestrictedEvidenceReference>? externalEvidence = null)
    {
        var a = await RequireAsync(user); if (!a.Manage) throw new UnauthorizedAccessException(); await ConfirmAsync(a.Actor, password);
        await using var db = await contexts.CreateDbContextAsync(); var review = await ReviewAsync(db, reviewId, revision); Independent(a.Actor, review.Case!);
        if (!ImpartialityData.ActiveMeasure(review) || review.Case!.Status == ImpartialityCaseStatus.ANNULLED) throw new ControlledRecordValidationException("No hay una medida vigente que pueda finalizarse.");
        Required(reason, "motivo, nueva valoración del riesgo y evidencia para finalizar la medida", 8000);
        if (!Enum.IsDefined(finalRisk) || finalRisk >= ImpartialityRiskLevel.MODERATE) throw new ControlledRecordValidationException("Para extinguir las medidas el riesgo residual debe ser nulo o bajo y estar justificado con evidencia.");
        var evidence = await EvidenceAsync(db, evidenceIds, externalEvidence ?? new());
        if (evidence.Count == 0) throw new ControlledRecordValidationException("Vincule la resolución/evidencia de finalización.");
        review.MeasuresEndReason = $"Riesgo residual al finalizar: {ImpartialityData.Risk(finalRisk)}\n" + reason.Trim() + "\n" + string.Join("\n", evidence);
        review.MeasuresEndedAt = DateTime.UtcNow; review.MeasuresEndedByName = a.Actor.Name; review.RevisionToken = Guid.NewGuid();
        review.Case.RevisionToken = Guid.NewGuid(); Audit(db, a.Actor, "END_MEASURE", review.CaseId, reason); AuditReview(db, a.Actor, "END_ASSESSMENT_MEASURE", review.Id, reason); await db.SaveChangesAsync();
    }
    public async Task AnnulAsync(ClaimsPrincipal user, Guid id, Guid revision, string reason, string password)
    {
        var a = await RequireAsync(user); if (!a.Annul) throw new UnauthorizedAccessException(); Required(reason, "motivo de anulación", 2000); await ConfirmAsync(a.Actor, password);
        await using var db = await contexts.CreateDbContextAsync(); var record = await FindAsync(db, id, revision);
        if (record.Status is not (ImpartialityCaseStatus.DRAFT or ImpartialityCaseStatus.SUBMITTED) || await db.ImpartialityCaseReviews.AnyAsync(r => r.CaseId == id)) throw new ControlledRecordValidationException("Un caso evaluado no se anula: documente una nueva evaluación y la finalización de medidas, conservando el historial.");
        if (record.Status != ImpartialityCaseStatus.DRAFT) Independent(a.Actor, record);
        record.Status = ImpartialityCaseStatus.ANNULLED; record.AnnulledAt = DateTime.UtcNow; record.AnnulledByName = a.Actor.Name; record.AnnulmentReason = reason.Trim(); record.RevisionToken = Guid.NewGuid();
        Audit(db, a.Actor, "ANNUL", id, reason); await db.SaveChangesAsync();
    }
    public async Task<string> LaboratoryAsync(ClaimsPrincipal user)
    {
        await RequireAsync(user); await using var db = await contexts.CreateDbContextAsync();
        return await db.SystemSettings.AsNoTracking().Where(s => s.Key == "Laboratory.OrganizationName").Select(s => s.Value).SingleOrDefaultAsync() ?? "Laboratorio no configurado - QMSFlowDoc";
    }
    public async Task LogExportAsync(ClaimsPrincipal user, Guid? id, bool legacy, string hash, string filter)
    {
        var a = await RequireAsync(user);
        if (legacy) { if (!a.PrintAll) throw new UnauthorizedAccessException(); }
        else if (id.HasValue) { await GetAsync(user, id.Value, true); }
        else if (!(a.ReadAll ? a.PrintAll : a.Actor.Permissions.CanPrint)) throw new UnauthorizedAccessException();
        await using var db = await contexts.CreateDbContextAsync(); Audit(db, a.Actor, "EXPORT", id ?? Guid.Empty, $"{filter}; histórico: {legacy}; SHA-256 PDF: {hash}"); await db.SaveChangesAsync();
    }
    private static void CheckRead(ImpartialityAccess a, ImpartialityCase c, bool export = false)
    {
        var own = c.DeclarantUserId == a.Actor.UserId;
        if ((!own && !a.ReadAll) || (export && !(own ? a.Actor.Permissions.CanPrint : a.PrintAll))) throw new UnauthorizedAccessException();
    }
    private static void Independent(ControlledRecordActor actor, ImpartialityCase record)
    {
        if (record.DeclarantUserId == actor.UserId || ImpartialityData.Involved(record).Contains(actor.UserId)) throw new ControlledRecordValidationException("Nadie puede evaluar ni resolver su propio caso o uno en el que figure implicado. Derive a un responsable independiente.");
    }
    private static ImpartialityStatement Clean(ImpartialityStatement p)
    {
        if (p is null || !Enum.IsDefined(p.Reason) || p.InvolvedStaffIds is null || p.InvolvedStaffIds.Count > 30) throw new ControlledRecordValidationException("Compruebe el motivo y las personas implicadas (máximo 30).");
        Required(p.Scope, "actividad/ámbito afectado", 300); Limit(p.Description, 8000);
        return new() { DeclarantStaffId = p.DeclarantStaffId, Reason = p.Reason, DeclarationDate = p.DeclarationDate.Date, NextDeclarationDate = p.NextDeclarationDate.Date,
            Scope = p.Scope.Trim(), HasConflict = p.HasConflict, Description = (p.Description ?? "").Trim(), AffectsLeadership = p.AffectsLeadership, InvolvedStaffIds = p.InvolvedStaffIds.Distinct().ToList(),
            SignedEvidenceVersionId = p.SignedEvidenceVersionId, ExternalSignedEvidence = p.ExternalSignedEvidence ?? new(), TruthfulnessAcknowledged = p.TruthfulnessAcknowledged };
    }
    private static async Task<ImpartialityStaffOption> StaffAsync(QmsDbContext db, Guid? id) => await db.StaffProfiles.AsNoTracking().Where(s => s.Id == id && s.IsActive && s.User != null && s.User.IsActive)
        .Select(s => new ImpartialityStaffOption(s.Id, s.UserId!.Value, s.User!.FullName, s.PositionTitle, s.Department)).SingleOrDefaultAsync() ?? throw new ControlledRecordValidationException("Seleccione un profesional activo con cuenta vinculada en Personal y Formación.");
    private static async Task<List<string>> EvidenceAsync(QmsDbContext db, List<Guid> ids, List<RestrictedEvidenceReference> external)
    {
        if (ids is null || external is null || ids.Count + external.Count > 30) throw new ControlledRecordValidationException("Seleccione hasta 30 evidencias por operación.");
        var result = new List<string>(); foreach (var id in ids.Distinct()) result.Add(await DocumentAsync(db, id));
        foreach (var item in external) { var snapshot = ExternalSnapshot(item); if (snapshot is not null) result.Add(snapshot); } return result;
    }
    private static string? ExternalSnapshot(RestrictedEvidenceReference? p)
    {
        if (p is null || (string.IsNullOrWhiteSpace(p.Code) && string.IsNullOrWhiteSpace(p.RepositoryReference) && string.IsNullOrWhiteSpace(p.Sha256) && string.IsNullOrWhiteSpace(p.Version) && string.IsNullOrWhiteSpace(p.ApprovedBy) && !p.ApprovedOn.HasValue)) return null;
        Required(p.Code, "código de evidencia de custodia restringida", 100); Required(p.Version, "edición de evidencia", 80); Required(p.RepositoryReference, "referencia recuperable en repositorio restringido (sin contraseña ni enlace público)", 1000); Required(p.ApprovedBy, "responsable de aprobación de la evidencia", 200);
        if (!p.ApprovedOn.HasValue || p.ApprovedOn.Value == default || p.ApprovedOn.Value.Date > DateTime.Today || p.Sha256 is null || p.Sha256.Length != 64 || !p.Sha256.All(Uri.IsHexDigit)) throw new ControlledRecordValidationException("La referencia restringida necesita fecha de aprobación válida y huella SHA-256 de 64 caracteres hexadecimales, comprobadas por el custodio.");
        return $"Custodia externa restringida: {p.Code}; edición {p.Version}; referencia {p.RepositoryReference}; aprobada por {p.ApprovedBy}, {p.ApprovedOn:dd/MM/yyyy}; SHA-256 {p.Sha256.ToUpperInvariant()}. Metadatos declarados y comprobados por quien registra; QMS no accede al archivo ni verifica su firma.";
    }
    private static async Task<string> DocumentAsync(QmsDbContext db, Guid? id, bool pdfOnly = false)
    {
        var d = await (from v in db.DocumentVersions join doc in db.Documents on v.DocumentId equals doc.Id where v.Id == id && v.IsCurrent && doc.Status == DocumentStatus.APPROVED
                       select new { doc.DocCode, doc.Title, v.VersionLabel, v.Id, v.Sha256, v.MimeType }).SingleOrDefaultAsync();
        if (d is null || string.IsNullOrWhiteSpace(d.Sha256) || (pdfOnly && d.MimeType != "application/pdf")) throw new ControlledRecordValidationException("Seleccione una evidencia vigente y aprobada del Gestor Documental, PDF firmado para declaraciones ajenas.");
        return $"{d.DocCode} - {d.Title}; v{d.VersionLabel}; ID {d.Id}; SHA-256 {d.Sha256}";
    }
    private static async Task<ImpartialityCase> FindAsync(QmsDbContext db, Guid id, Guid revision)
    {
        var c = await db.ImpartialityCases.SingleOrDefaultAsync(c => c.Id == id) ?? throw new ControlledRecordValidationException("No se encontró el caso.");
        if (c.RevisionToken != revision) throw new DbUpdateConcurrencyException(); return c;
    }
    private static async Task<ImpartialityCaseReview> ReviewAsync(QmsDbContext db, Guid id, Guid revision)
    {
        var r = await db.ImpartialityCaseReviews.Include(r => r.Case).SingleOrDefaultAsync(r => r.Id == id) ?? throw new ControlledRecordValidationException("No se encontró la evaluación.");
        if (r.RevisionToken != revision) throw new DbUpdateConcurrencyException(); return r;
    }
    private async Task ConfirmAsync(ControlledRecordActor actor, string password)
    {
        var account = await users.FindByIdAsync(actor.UserId.ToString()); await using var db = await contexts.CreateDbContextAsync(); var current = await db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == actor.UserId);
        if (account is null || current is null || !current.IsActive || string.IsNullOrEmpty(password) || (current.LockoutEnabled && current.LockoutEnd > DateTimeOffset.UtcNow)) throw new ControlledRecordValidationException("Confirme con su contraseña actual; la cuenta debe estar activa y no bloqueada.");
        if (account.PasswordHash != current.PasswordHash || account.SecurityStamp != current.SecurityStamp) throw new ControlledRecordValidationException("La credencial cambió: cierre sesión y vuelva a identificarse.");
        account.AccessFailedCount = current.AccessFailedCount; account.LockoutEnabled = current.LockoutEnabled; account.LockoutEnd = current.LockoutEnd;
        if (!await users.CheckPasswordAsync(account, password)) { await users.AccessFailedAsync(account); throw new ControlledRecordValidationException("No se ha podido confirmar la identidad."); } await users.ResetAccessFailedCountAsync(account);
    }
    private static Task<List<string?>> RolesAsync(QmsDbContext db, Guid id) => (from m in db.UserRoles join r in db.Roles on m.RoleId equals r.Id where m.UserId == id orderby r.Name select r.Name).ToListAsync();
    private static void AnnualDates(DateTime start, DateTime next) { if (start == default || start.Year >= 9999 || next.Date <= start.Date || next.Date > start.Date.AddYears(1)) throw new ControlledRecordValidationException("La próxima revisión debe ser posterior y como máximo a un año."); }
    private static void Limit(string? value, int max) { if (value?.Length > max) throw new ControlledRecordValidationException($"Hay texto que supera {max} caracteres."); }
    private static void Required(string? value, string label, int max) { if (string.IsNullOrWhiteSpace(value) || value.Length > max) throw new ControlledRecordValidationException($"Indique {label} (máximo {max} caracteres)."); }
    private static void Audit(QmsDbContext db, ControlledRecordActor actor, string action, Guid id, string reason) => db.AuditLogs.Add(new AuditLog { UserId = actor.UserId, UserName = actor.Name, Action = action, EntityType = nameof(ImpartialityCase), EntityId = id, Reason = reason, Details = "Registro integrado de imparcialidad", Result = "Success" });
    private static void AuditReview(QmsDbContext db, ControlledRecordActor actor, string action, Guid id, string reason) => db.AuditLogs.Add(new AuditLog { UserId = actor.UserId, UserName = actor.Name, Action = action, EntityType = nameof(ImpartialityCaseReview), EntityId = id, Reason = reason, Details = "Evaluación de imparcialidad", Result = "Success" });
}

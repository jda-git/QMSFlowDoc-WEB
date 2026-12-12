using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using QMSFlowDoc.Domain.Entities;
using QMSFlowDoc.Domain.Identity;
using QMSFlowDoc.Infrastructure.Persistence;

namespace QMSFlowDoc.Web.Services;

public sealed record PortfolioMethodOption(Guid Id, string Code, string Name, string? Version, MethodStatus Status);
public static class PortfolioData
{
    public static PortfolioPayload Read(PortfolioRecord record)
    {
        try { return JsonSerializer.Deserialize<PortfolioPayload>(record.PayloadJson) ?? throw new JsonException(); }
        catch (JsonException) { throw new ControlledRecordValidationException("El expediente de cartera no tiene un formato válido."); }
    }
    public static string Code(PortfolioRecordKind kind) => kind == PortfolioRecordKind.ANNUAL_REVIEW ? "REG-CIT-GEN-003-01" : "REG-CIT-GEN-003-02";
    public static string Kind(PortfolioRecordKind kind) => kind == PortfolioRecordKind.ANNUAL_REVIEW ? "Revisión anual" : "Control de cambio";
    public static string Status(PortfolioRecordStatus value) => value switch { PortfolioRecordStatus.DRAFT => "Borrador", PortfolioRecordStatus.APPROVED => "Evaluado - pendiente de cierre", PortfolioRecordStatus.CLOSED => "Cerrado", PortfolioRecordStatus.SUPERSEDED => "Evaluación sustituida", _ => "Anulado" };
    public static string Decision(PortfolioDecision value) => value switch { PortfolioDecision.APPROVED => "Aprobado", PortfolioDecision.REJECTED => "Rechazado", PortfolioDecision.PENDING => "Pendiente", PortfolioDecision.PILOT => "Piloto", _ => "Excepcional" };
    public static string Action(PortfolioAction value) => value switch { PortfolioAction.MAINTAIN => "Mantener sin cambios", PortfolioAction.MODIFY => "Modificar", PortfolioAction.ADD => "Nueva prueba", PortfolioAction.ACCREDITATION_PLAN => "Candidata a acreditación", PortfolioAction.SUSPEND => "Suspender", PortfolioAction.REFER => "Derivar", _ => "Retirar" };
    public static string Evaluation(ServiceEvaluation value) => value switch { ServiceEvaluation.APPROVED => "Aprobada", ServiceEvaluation.IN_PROGRESS => "En curso", _ => "Pendiente de contraste" };
    public static string Change(PortfolioChangeKind value) => value switch { PortfolioChangeKind.ADDITION => "Alta", PortfolioChangeKind.MODIFICATION => "Modificación", PortfolioChangeKind.SUSPENSION => "Suspensión", PortfolioChangeKind.REFERRAL => "Derivación", PortfolioChangeKind.WITHDRAWAL => "Retirada", _ => "Cambio de acreditación" };
    public static string Validation(PortfolioValidationNeed value) => value switch { PortfolioValidationNeed.NONE => "No necesaria (justificada)", PortfolioValidationNeed.PARTIAL => "Parcial", _ => "Completa" };
    public static string Communication(PortfolioCommunication value) => value switch { PortfolioCommunication.NOT_APPLICABLE => "No aplica (justificado)", PortfolioCommunication.REQUIRED => "Necesaria", _ => "Realizada" };
    public static string DefinitionHash(PortfolioRecord record) => Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new { record.Id, record.Kind, record.Title, record.TemplateVersion, record.PayloadJson })));
    public static string State(PortfolioServiceState state) => $"Disponibilidad {state.Availability}; V/V {Evaluation(state.Evaluation)}; dossier {state.DossierReference}; acreditación {state.Accreditation}; planificación {state.AccreditationPlan}\n{state.AccreditationEvidenceSnapshot}";
}

public sealed class PortfolioRecordService(IDbContextFactory<QmsDbContext> contexts, ControlledRecordAccessService authorization, UserManager<ApplicationUser> users)
{
    private const string Section = "Portfolio";
    public Task<ControlledRecordActor?> AccessAsync(ClaimsPrincipal user) => authorization.GetAsync(user, Section);
    public async Task<string> LaboratoryAsync(ClaimsPrincipal user)
    {
        await authorization.RequireAsync(user, Section, p => p.CanPrint); await using var db = await contexts.CreateDbContextAsync();
        return await db.SystemSettings.AsNoTracking().Where(s => s.Key == "Laboratory.OrganizationName").Select(s => s.Value).SingleOrDefaultAsync() ?? "Laboratorio no configurado - QMSFlowDoc";
    }
    public async Task<List<PortfolioRecord>> ListAsync(ClaimsPrincipal user)
    {
        await authorization.RequireAsync(user, Section, _ => true); await using var db = await contexts.CreateDbContextAsync();
        return await db.PortfolioRecords.AsNoTracking().OrderByDescending(r => r.CreatedAt).ToListAsync();
    }
    public async Task<PortfolioRecord> GetAsync(ClaimsPrincipal user, Guid id, bool export = false)
    {
        await authorization.RequireAsync(user, Section, p => !export || p.CanPrint); await using var db = await contexts.CreateDbContextAsync();
        return await db.PortfolioRecords.AsNoTracking().SingleOrDefaultAsync(r => r.Id == id) ?? throw new ControlledRecordValidationException("No se encontró el expediente.");
    }
    public async Task<List<OrganizationStaffOption>> StaffAsync(ClaimsPrincipal user)
    {
        await authorization.RequireAsync(user, Section, _ => true); await using var db = await contexts.CreateDbContextAsync();
        return await db.StaffProfiles.AsNoTracking().Where(s => s.IsActive && s.User != null && s.User.IsActive)
            .OrderBy(s => s.User!.FullName).Select(s => new OrganizationStaffOption(s.Id, s.User!.FullName)).ToListAsync();
    }
    public async Task<List<ProcessDocumentOption>> DocumentsAsync(ClaimsPrincipal user)
    {
        await authorization.RequireAsync(user, Section, _ => true); await using var db = await contexts.CreateDbContextAsync();
        return await (from v in db.DocumentVersions.AsNoTracking() join d in db.Documents on v.DocumentId equals d.Id
                      where v.IsCurrent && d.Status == DocumentStatus.APPROVED orderby d.DocCode
                      select new ProcessDocumentOption(v.Id, d.DocCode + " - " + d.Title + " / v" + v.VersionLabel)).ToListAsync();
    }
    public async Task<List<PortfolioMethodOption>> MethodsAsync(ClaimsPrincipal user)
    {
        await authorization.RequireAsync(user, Section, _ => true); await using var db = await contexts.CreateDbContextAsync();
        return await db.Methods.AsNoTracking().OrderBy(m => m.Code).Select(m => new PortfolioMethodOption(m.Id, m.Code, m.Name, m.CurrentVersion, m.Status)).ToListAsync();
    }
    public async Task<Guid> SaveDraftAsync(ClaimsPrincipal user, PortfolioRecord input, PortfolioPayload payload, string reason)
    {
        var actor = await authorization.RequireAsync(user, Section, p => input.Id == Guid.Empty ? p.CanCreate : p.CanEdit);
        Required(input.Title, "título", 200); Required(reason, "motivo del alta o modificación", 2000);
        if (!Enum.IsDefined(input.Kind)) throw new ControlledRecordValidationException("Seleccione un tipo de expediente válido.");
        await using var db = await contexts.CreateDbContextAsync(); PortfolioRecord record;
        if (input.Id == Guid.Empty)
        {
            record = new() { Id = Guid.NewGuid(), Kind = input.Kind, CreatedByName = actor.Name };
            record.RecordNumber = $"CAR-{DateTime.UtcNow:yyyyMMdd}-{record.Id.ToString("N")[..12].ToUpperInvariant()}"; db.PortfolioRecords.Add(record);
        }
        else
        {
            record = await FindAsync(db, input.Id, input.RevisionToken);
            if (record.Status != PortfolioRecordStatus.DRAFT || record.Kind != input.Kind) throw new ControlledRecordValidationException("Solo se puede editar un borrador, sin cambiar su tipo.");
        }
        var clean = await ValidateAsync(db, payload, record.Kind, false);
        record.Title = input.Title.Trim(); record.PayloadJson = JsonSerializer.Serialize(clean); record.ChangeReason = reason.Trim();
        record.UpdatedAt = DateTime.UtcNow; record.RevisionToken = Guid.NewGuid();
        Audit(db, actor, input.Id == Guid.Empty ? "CREATE" : "EDIT", record.Id, reason); await db.SaveChangesAsync(); return record.Id;
    }
    public async Task ApproveAsync(ClaimsPrincipal user, Guid id, Guid revision, string password, string notes)
    {
        var actor = await authorization.RequireAsync(user, Section, p => p.CanApprove);
        Required(notes, "justificación de la evaluación", 4000); await ConfirmAsync(actor, password);
        await using var db = await contexts.CreateDbContextAsync(); var record = await FindAsync(db, id, revision);
        if (record.Status != PortfolioRecordStatus.DRAFT) throw new ControlledRecordValidationException("El expediente evaluado no se sobrescribe.");
        var clean = await ValidateAsync(db, PortfolioData.Read(record), record.Kind, true);
        record.PayloadJson = JsonSerializer.Serialize(clean); record.Status = PortfolioRecordStatus.APPROVED;
        record.ApprovedAt = DateTime.UtcNow; record.ApprovedByUserId = actor.UserId; record.ApprovedByName = actor.Name;
        record.ApprovalNotes = $"Cargo/roles QMS al confirmar: {await RolesAsync(db, actor.UserId)}\n{notes.Trim()}"; record.RevisionToken = Guid.NewGuid();
        if (record.PreviousRecordId.HasValue)
        {
            var previous = await db.PortfolioRecords.SingleAsync(r => r.Id == record.PreviousRecordId);
            if (previous.Status != PortfolioRecordStatus.APPROVED) throw new ControlledRecordValidationException("La evaluación anterior ya no está abierta. Actualice el expediente.");
            previous.Status = PortfolioRecordStatus.SUPERSEDED; previous.RevisionToken = Guid.NewGuid();
            Audit(db, actor, "SUPERSEDE", previous.Id, $"Reevaluación documentada en {record.RecordNumber}; contenido original conservado.");
        }
        Audit(db, actor, "APPROVE", id, $"{notes}; decisión {clean.Decision}. Evaluación del expediente, no autorización clínica automática."); await db.SaveChangesAsync();
    }
    public async Task<Guid> ReevaluateAsync(ClaimsPrincipal user, Guid id, Guid revision, string reason)
    {
        var actor = await authorization.RequireAsync(user, Section, p => p.CanCreate); Required(reason, "motivo de reevaluación", 2000);
        await using var db = await contexts.CreateDbContextAsync(); var previous = await FindAsync(db, id, revision);
        if (previous.Status != PortfolioRecordStatus.APPROVED) throw new ControlledRecordValidationException("Solo se puede reevaluar un expediente evaluado aún abierto.");
        if (await db.PortfolioRecords.AnyAsync(r => r.PreviousRecordId == id && r.Status == PortfolioRecordStatus.DRAFT)) throw new ControlledRecordValidationException("Ya existe una reevaluación en borrador de este expediente.");
        var next = new PortfolioRecord { Id = Guid.NewGuid(), Kind = previous.Kind, Title = previous.Title, PreviousRecordId = id, CreatedByName = actor.Name, ChangeReason = reason.Trim() };
        next.RecordNumber = previous.RecordNumber;
        next.EvaluationVersion = await db.PortfolioRecords.Where(r => r.RecordNumber == previous.RecordNumber).MaxAsync(r => r.EvaluationVersion) + 1;
        next.PayloadJson = JsonSerializer.Serialize(await ValidateAsync(db, PortfolioData.Read(previous), previous.Kind, false));
        db.PortfolioRecords.Add(next); previous.RevisionToken = Guid.NewGuid();
        Audit(db, actor, "REEVALUATE", next.Id, $"{reason}; anterior {previous.RecordNumber}"); await db.SaveChangesAsync(); return next.Id;
    }
    public async Task CloseAsync(ClaimsPrincipal user, Guid id, Guid revision, PortfolioClosureInput input, string password)
    {
        var actor = await authorization.RequireAsync(user, Section, p => p.CanApprove); await ConfirmAsync(actor, password);
        await using var db = await contexts.CreateDbContextAsync(); var record = await FindAsync(db, id, revision);
        if (record.Status != PortfolioRecordStatus.APPROVED) throw new ControlledRecordValidationException("Solo se puede cerrar un expediente evaluado y abierto.");
        var payload = PortfolioData.Read(record);
        if (payload.Decision == PortfolioDecision.PENDING) throw new ControlledRecordValidationException("Una decisión pendiente no permite cerrar. Registre una reevaluación con la decisión definitiva, conservando la evaluación original.");
        if (await db.PortfolioRecords.AnyAsync(r => r.PreviousRecordId == id && r.Status == PortfolioRecordStatus.DRAFT)) throw new ControlledRecordValidationException("Resuelva la reevaluación en borrador antes del cierre (apróbela o anúlela).");
        Required(input.Verification, "seguimiento, eficacia y verificación de implantación (o archivo del rechazo)", 8000);
        Required(input.Reconciliation, "conciliación de ANX-CIT-006/007/008/010, PNT, dossier, panel, SIL e informe", 8000);
        Required(input.ReleaseVerification, "comprobación de aptitud, controles y autorizaciones, o justificación de no liberación", 8000);
        if (payload.Communication != PortfolioCommunication.NOT_APPLICABLE && payload.Decision != PortfolioDecision.REJECTED)
            Required(input.CommunicationEvidence, "evidencia de comunicación a usuarios: fecha, destinatarios, canal y referencia", 8000);
        Limit(input.CommunicationEvidence, 8000);
        if (input.EvidenceVersionIds is null || input.EvidenceVersionIds.Count > 40) throw new ControlledRecordValidationException("Seleccione hasta 40 evidencias de cierre.");
        var snapshots = new List<string>(); var codes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var docId in input.EvidenceVersionIds.Distinct())
        {
            var doc = await DocumentAsync(db, docId); snapshots.Add(doc.Snapshot); codes.Add(doc.Code);
        }
        // El estado oficial se publica en documentos maestros, no a partir de esta instantánea.
        if (payload.Decision != PortfolioDecision.REJECTED)
            foreach (var code in new[] { "ANX-CIT-006", "ANX-CIT-007", "ANX-CIT-008", "ANX-CIT-010" })
                if (!codes.Contains(code)) throw new ControlledRecordValidationException($"Vincule la versión aprobada conciliada de {code}. Si no cambió, puede vincular la misma versión vigente.");
        record.ClosureDocumentsSnapshot = string.Join("\n", snapshots); record.ClosureVerification = $"Cargo/roles QMS al cerrar: {await RolesAsync(db, actor.UserId)}\n{input.Verification.Trim()}"; record.ReconciliationEvidence = input.Reconciliation.Trim();
        record.CommunicationEvidence = input.CommunicationEvidence.Trim(); record.ReleaseVerification = input.ReleaseVerification.Trim();
        record.ClosedAt = DateTime.UtcNow; record.ClosedByName = actor.Name; record.Status = PortfolioRecordStatus.CLOSED; record.RevisionToken = Guid.NewGuid();
        Audit(db, actor, "CLOSE", id, input.Verification); await db.SaveChangesAsync();
    }
    public async Task AnnulAsync(ClaimsPrincipal user, Guid id, Guid revision, string reason, string password)
    {
        var actor = await authorization.RequireAsync(user, Section, p => p.CanDelete);
        if (!actor.IsAdmin) throw new UnauthorizedAccessException(); Required(reason, "motivo de anulación", 2000); await ConfirmAsync(actor, password);
        await using var db = await contexts.CreateDbContextAsync(); var record = await FindAsync(db, id, revision);
        if (record.Status == PortfolioRecordStatus.ANNULLED) throw new ControlledRecordValidationException("El expediente ya está anulado.");
        record.Status = PortfolioRecordStatus.ANNULLED; record.AnnulledAt = DateTime.UtcNow; record.AnnulledByName = actor.Name;
        record.AnnulmentReason = reason.Trim(); record.RevisionToken = Guid.NewGuid(); Audit(db, actor, "ANNUL", id, reason); await db.SaveChangesAsync();
    }
    public async Task LogExportAsync(ClaimsPrincipal user, Guid id, string hash, string filter)
    {
        var actor = await authorization.RequireAsync(user, Section, p => p.CanPrint); await using var db = await contexts.CreateDbContextAsync();
        Audit(db, actor, "EXPORT", id, $"{filter}; SHA-256 del PDF: {hash}"); await db.SaveChangesAsync();
    }

    private static async Task<PortfolioPayload> ValidateAsync(QmsDbContext db, PortfolioPayload source, PortfolioRecordKind kind, bool approval)
    {
        if (source is null || source.Items is null || source.EvidenceVersionIds is null || source.Items.Count is < 1 or > 100 || source.EvidenceVersionIds.Count > 40)
            throw new ControlledRecordValidationException("Incluya de 1 a 100 prestaciones/matrices y hasta 40 evidencias.");
        var p = JsonSerializer.Deserialize<PortfolioPayload>(JsonSerializer.Serialize(source))!;
        p.ParticipantsSnapshot = null; p.DocumentsSnapshot = null;
        if (!Enum.IsDefined(p.Decision) || !Enum.IsDefined(p.ChangeKind) || !Enum.IsDefined(p.ValidationNeed) || !Enum.IsDefined(p.Communication))
            throw new ControlledRecordValidationException("Hay una clasificación de expediente no válida.");
        foreach (var property in typeof(PortfolioPayload).GetProperties().Where(x => x.PropertyType == typeof(string))) Limit((string?)property.GetValue(p), 8000);
        var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var row in p.Items)
        {
            if (row is null || row.Before is null || row.After is null || !Enum.IsDefined(row.Action)) throw new ControlledRecordValidationException("Hay una fila o decisión no válida.");
            row.OwnerName = row.MethodSnapshot = null; row.Before.AccreditationEvidenceSnapshot = row.After.AccreditationEvidenceSnapshot = null;
            Required(row.Code, "código de prestación", 80); Required(row.Name, "nombre de prestación", 200); Required(row.Matrix, "matriz o tipo de muestra", 200);
            row.Code = row.Code.Trim(); row.Name = row.Name.Trim(); row.Matrix = row.Matrix.Trim();
            if (!keys.Add(row.Code + "|" + row.Matrix)) throw new ControlledRecordValidationException("No repita la misma prestación y matriz.");
            foreach (var property in typeof(PortfolioReviewItem).GetProperties().Where(x => x.PropertyType == typeof(string))) Limit((string?)property.GetValue(row), 4000);
            await ValidateStateAsync(db, row.Before, approval); await ValidateStateAsync(db, row.After, approval);
            if (row.MethodId.HasValue)
            {
                var method = await db.Methods.AsNoTracking().SingleOrDefaultAsync(m => m.Id == row.MethodId) ?? throw new ControlledRecordValidationException("Un método vinculado ya no existe.");
                if (!string.Equals(row.Code, method.Code, StringComparison.OrdinalIgnoreCase)) throw new ControlledRecordValidationException("El código de la prestación debe coincidir con el método vinculado.");
                if (approval)
                {
                    var versions = await db.MethodVersions.AsNoTracking().Where(v => v.MethodId == method.Id).OrderBy(v => v.Version).Select(v => new { v.Id, v.Version, v.Status, v.ApprovedAt, v.ApprovedBy }).ToListAsync();
                    row.MethodSnapshot = $"{method.Code} - {method.Name}; ID {method.Id}\nEstado QMS: {method.Status}; versión actual {method.CurrentVersion ?? "No consta"}; clasificación {method.RegulatoryClassification}\nUso previsto: {method.IntendedUse ?? "No consta"}\nMuestras declaradas: {method.SpecimenTypes ?? "No consta"}\n" +
                        string.Join("\n", versions.Select(v => $"Versión {v.Version}; estado {v.Status}; ID {v.Id}; aprobada por {v.ApprovedBy ?? "No consta"}; fecha {v.ApprovedAt?.ToString("dd/MM/yyyy HH:mm 'UTC'") ?? "No consta"}"));
                }
            }
            if (row.OwnerStaffId.HasValue || approval) row.OwnerName = await StaffNameAsync(db, row.OwnerStaffId);
            if (approval)
            {
                Required(row.DiagnosticArea, "área diagnóstica", 4000); Required(row.IntendedUse, "uso previsto (población, indicación, prioridad y limitaciones)", 4000);
                Required(row.Rationale, "datos revisados y justificación por prestación", 4000); Required(row.Actions, "acciones o seguimiento habitual", 4000);
                if (!row.DueDate.HasValue || row.DueDate.Value.Date < p.ReviewDate.Date) throw new ControlledRecordValidationException("Cada prestación debe tener responsable y plazo no anterior a la revisión.");
                if (row.Action == PortfolioAction.MAINTAIN && !SameState(row.Before, row.After)) throw new ControlledRecordValidationException("Mantener sin cambios exige estados previo y posterior iguales.");
            }
        }
        if (!approval) return p;
        if (p.ReviewDate == default || p.ReviewDate.Date > DateTime.Today || p.ReviewDate.Year >= 9999)
            throw new ControlledRecordValidationException("La fecha de evaluación debe ser válida y no futura.");
        if (kind == PortfolioRecordKind.ANNUAL_REVIEW)
        {
            if (p.PeriodFrom == default || p.PeriodTo.Date < p.PeriodFrom.Date || p.PeriodTo.Date > p.ReviewDate.Date || p.NextReviewDate.Date <= p.ReviewDate.Date || p.NextReviewDate.Date > p.ReviewDate.Date.AddYears(1))
                throw new ControlledRecordValidationException("Compruebe el periodo revisado y programe la siguiente revisión como máximo a un año.");
            if (p.Decision != PortfolioDecision.APPROVED) throw new ControlledRecordValidationException("La revisión anual debe concluir con decisiones y un plan aprobado.");
            var represented = p.Items.Where(r => r.MethodId.HasValue).Select(r => r.MethodId!.Value).ToHashSet();
            var active = await db.Methods.AsNoTracking().Where(m => m.Status == MethodStatus.ACTIVE).Select(m => new { m.Id, m.Code }).ToListAsync();
            var missing = active.Where(m => !represented.Contains(m.Id)).ToList();
            if (missing.Count != 0) throw new ControlledRecordValidationException("La revisión anual debe incluir todos los métodos activos de QMS. Faltan: " + string.Join(", ", missing.Select(m => m.Code)));
            foreach (var text in new[] { p.ActivityAndTat, p.QualityAndIncidents, p.ValidationAndPanels, p.ResourcesAndFeedback }) Required(text, "datos revisados (actividad/TAT, calidad, validaciones/paneles y recursos/usuarios)", 8000);
        }
        else
        {
            Required(p.ChangeDescription, "descripción del cambio", 8000); Required(p.ImpactAssessment, "evaluación de impacto técnico, clínico, recursos, TAT y acreditación", 8000);
            Required(p.ValidationPlan, "plan de validación/verificación o justificación de no necesidad", 8000); Required(p.ReleaseConditions, "condiciones de liberación segura", 8000);
        }
        foreach (var text in new[] { p.Reason, p.RisksAndActions, p.ScopeReconciliation, p.DocumentsAffected, p.CommunicationPlan }) Required(text, "motivo, riesgos, conciliación, documentos afectados y comunicación", 8000);
        p.ParticipantsSnapshot = $"Responsable técnico: {await StaffNameAsync(db, p.TechnicalLeadStaffId)}\nResponsable de Calidad: {await StaffNameAsync(db, p.QualityLeadStaffId)}\nFacultativo: {await StaffNameAsync(db, p.ClinicalLeadStaffId)}\nOtros: {p.OtherParticipants}";
        var master = await DocumentAsync(db, p.MasterDocumentVersionId);
        if (!string.Equals(master.Code, "ANX-CIT-008", StringComparison.OrdinalIgnoreCase)) throw new ControlledRecordValidationException("La fuente maestra debe ser una versión aprobada de ANX-CIT-008.");
        var documents = new List<string> { "Fuente maestra: " + master.Snapshot };
        foreach (var id in p.EvidenceVersionIds.Distinct()) documents.Add((await DocumentAsync(db, id)).Snapshot);
        p.DocumentsSnapshot = string.Join("\n", documents); return p;
    }
    private static bool SameState(PortfolioServiceState a, PortfolioServiceState b) => a.Availability == b.Availability && a.Evaluation == b.Evaluation && a.Accreditation == b.Accreditation && a.DossierReference.Trim() == b.DossierReference.Trim() && a.AccreditationPlan.Trim() == b.AccreditationPlan.Trim() && a.AccreditationEvidenceVersionId == b.AccreditationEvidenceVersionId;
    private static async Task ValidateStateAsync(QmsDbContext db, PortfolioServiceState state, bool approval)
    {
        if (!Enum.IsDefined(state.Availability) || !Enum.IsDefined(state.Evaluation) || !Enum.IsDefined(state.Accreditation)) throw new ControlledRecordValidationException("Clasificación de disponibilidad, V/V o acreditación no válida.");
        Limit(state.DossierReference, 2000); Limit(state.AccreditationPlan, 2000);
        if (!approval) return;
        Required(state.DossierReference, "dossier/edición/aprobación de V/V o justificación de su estado", 2000);
        Required(state.AccreditationPlan, "plan de acreditación o indicación de que no aplica", 2000);
        if (state.Accreditation == ServiceAccreditation.ACR)
            state.AccreditationEvidenceSnapshot = "Concesión y alcance aplicable declarados por el evaluador: " + (await DocumentAsync(db, state.AccreditationEvidenceVersionId)).Snapshot;
        else { state.AccreditationEvidenceVersionId = null; state.AccreditationEvidenceSnapshot = null; }
    }
    private static async Task<(string Code, string Snapshot)> DocumentAsync(QmsDbContext db, Guid? id)
    {
        var doc = await (from v in db.DocumentVersions join d in db.Documents on v.DocumentId equals d.Id where v.Id == id && v.IsCurrent && d.Status == DocumentStatus.APPROVED
                         select new { d.DocCode, d.Title, v.Id, v.VersionLabel, v.Sha256 }).SingleOrDefaultAsync();
        if (doc is null || string.IsNullOrWhiteSpace(doc.Sha256)) throw new ControlledRecordValidationException("Seleccione versiones vigentes y aprobadas del Gestor Documental, con huella de integridad.");
        return (doc.DocCode, $"{doc.DocCode} - {doc.Title}; v{doc.VersionLabel}; ID {doc.Id}; SHA-256 {doc.Sha256}");
    }
    private static async Task<string> StaffNameAsync(QmsDbContext db, Guid? id) => await db.StaffProfiles.AsNoTracking().Where(s => s.Id == id && s.IsActive && s.User != null && s.User.IsActive).Select(s => s.User!.FullName).SingleOrDefaultAsync() ?? throw new ControlledRecordValidationException("Seleccione participantes y responsables activos de Personal y Formación.");
    private static async Task<PortfolioRecord> FindAsync(QmsDbContext db, Guid id, Guid revision)
    {
        var record = await db.PortfolioRecords.SingleOrDefaultAsync(r => r.Id == id) ?? throw new ControlledRecordValidationException("No se encontró el expediente.");
        if (record.RevisionToken != revision) throw new DbUpdateConcurrencyException(); return record;
    }
    private async Task ConfirmAsync(ControlledRecordActor actor, string password)
    {
        var account = await users.FindByIdAsync(actor.UserId.ToString());
        await using var db = await contexts.CreateDbContextAsync();
        var current = await db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == actor.UserId);
        if (account is null || current is null || !current.IsActive || string.IsNullOrEmpty(password) ||
            (current.LockoutEnabled && current.LockoutEnd > DateTimeOffset.UtcNow)) throw new ControlledRecordValidationException("Confirme con su contraseña actual; la cuenta debe estar activa y no bloqueada.");
        if (account.PasswordHash != current.PasswordHash || account.SecurityStamp != current.SecurityStamp)
            throw new ControlledRecordValidationException("La credencial cambió desde que abrió esta sesión. Cierre sesión y vuelva a identificarse.");
        account.AccessFailedCount = current.AccessFailedCount; account.LockoutEnabled = current.LockoutEnabled; account.LockoutEnd = current.LockoutEnd;
        if (!await users.CheckPasswordAsync(account, password)) { await users.AccessFailedAsync(account); throw new ControlledRecordValidationException("No se ha podido confirmar la identidad."); }
        await users.ResetAccessFailedCountAsync(account);
    }
    private static async Task<string> RolesAsync(QmsDbContext db, Guid userId) => string.Join(", ", await (from membership in db.UserRoles join role in db.Roles on membership.RoleId equals role.Id where membership.UserId == userId orderby role.Name select role.Name).ToListAsync());
    private static void Limit(string? value, int maximum) { if (value?.Length > maximum) throw new ControlledRecordValidationException($"Hay un texto que supera {maximum} caracteres."); }
    private static void Required(string? value, string label, int maximum) { if (string.IsNullOrWhiteSpace(value) || value.Length > maximum) throw new ControlledRecordValidationException($"Indique {label} (máximo {maximum} caracteres)."); }
    private static void Audit(QmsDbContext db, ControlledRecordActor actor, string action, Guid id, string reason) => db.AuditLogs.Add(new AuditLog { UserId = actor.UserId, UserName = actor.Name, Action = action, EntityType = nameof(PortfolioRecord), EntityId = id, Reason = reason, Details = "Revisión y cambios de cartera", Result = "Success" });
}

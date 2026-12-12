using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using QMSFlowDoc.Application.Services.Documents;
using QMSFlowDoc.DocumentStorage;
using QMSFlowDoc.Domain.Entities;
using QMSFlowDoc.Domain.Identity;
using QMSFlowDoc.Infrastructure.Auditing;
using QMSFlowDoc.Infrastructure.Persistence;
using QMSFlowDoc.Infrastructure.Services.Documents;

namespace QMSFlowDoc.Web.Services;

public sealed record CoverageChoice(Guid Id, string Label, Guid? MethodId = null);
public sealed record EqaCoverageCard(Guid MethodId, string MethodCode, string MethodName, Guid? RecordId,
    Guid Token, EqaCoverageEntry? Draft, EqaCoverageEntry? Approval, string State, bool ClassificationCurrent,
    bool Covered, IReadOnlyList<EqaCoverageEntry> History, bool Active = true);
public sealed record EqaCoverageView(DateTime CapturedUtc, DateTime LocalDay, string Laboratory,
    IReadOnlyList<EqaCoverageCard> Methods, IReadOnlyList<CoverageChoice> Mappings,
    IReadOnlyList<CoverageChoice> Documents, bool CanEdit, bool CanApprove, bool CanWithdraw, bool CanPrint, int UnknownMethodStatuses = 0)
{
    public int Unclassified => Methods.Count(m => m.Active && !m.ClassificationCurrent);
    public int Required => Methods.Count(m => m.Active && m.ClassificationCurrent && EqaCoverageService.Form(m.Approval!).Requirement == EqaCoverageRequirement.REQUIRED);
    public int NotRequired => Methods.Count(m => m.Active && m.ClassificationCurrent && EqaCoverageService.Form(m.Approval!).Requirement == EqaCoverageRequirement.NOT_REQUIRED);
    public int Covered => Methods.Count(m => m.Active && m.ClassificationCurrent && m.Covered);
    public decimal? LocalPercentage => UnknownMethodStatuses != 0 || Unclassified != 0 || Required == 0 ? null : Math.Round(100m * Covered / Required, 2);
}
public sealed record EqaCoveragePdf(byte[] Bytes, string FileName, ControlledRecordReport Report);

/// <summary>Reviewed coverage assessments. Does not establish institutional universe, accreditation or clinical authorisation.</summary>
public sealed class EqaCoverageService(IDbContextFactory<QmsDbContext> contexts, UserManager<ApplicationUser> users,
    IDocumentStorageService storage, TimeProvider clock, IAuditIntegrityKeyProvider keys, IEqaIndicatorRenderer renderer)
{
    public const string Version = "1.0-cobertura-revisada";
    public const string Scope = "Evaluaciones locales de cobertura externa por método ACTIVE actual. No se infiere necesidad de cobertura, equivalencia, participación o aprobación desde un mapping. Cada conclusión exige revisión explícita, contraseña y evidencia documental fijada a una versión. Sin pacientes. El porcentaje local solo aparece si TODOS los métodos activos tienen clasificación aprobada y vigente; no acredita completitud de la cartera ni constituye I-05 institucional, acreditación o autorización clínica. Cero métodos que requieren cobertura: no calculable. No sumar este componente con satisfacción de rondas.";
    private DateTime Now => clock.GetUtcNow().UtcDateTime;
    private DateTime Day => TimeZoneInfo.ConvertTimeFromUtc(Now, TimeZoneInfo.FindSystemTimeZoneById("Europe/Madrid")).Date;
    private static string Encode<T>(T value) => JsonSerializer.Serialize(value);
    private static string EntryStamp(EqaCoverageEntry e) => Encode(new { e.Id, e.RecordId, e.MethodId, e.Sequence, e.PreviousEntryId, e.TargetEntryId, e.Kind, e.FormJson, e.SourcesJson, e.Reason, RecordedTicks = e.RecordedUtc.Ticks, e.RecordedByUserId, e.RecordedByName });
    public static EqaCoverageForm Form(EqaCoverageEntry e) => JsonSerializer.Deserialize<EqaCoverageForm>(e.FormJson) ?? throw new DocumentWorkflowException("Formato de cobertura no interpretable.");
    public static string RequirementLabel(EqaCoverageRequirement r) => r switch { EqaCoverageRequirement.REQUIRED => "Requiere cobertura", EqaCoverageRequirement.NOT_REQUIRED => "No requiere: justificación revisada", _ => "Sin clasificar" };
    public static string RouteLabel(EqaCoverageRoute r) => r switch { EqaCoverageRoute.EQA => "Programa EQA/PEEC", EqaCoverageRoute.ALTERNATIVE => "Alternativa evaluada", _ => "Sin cobertura declarada" };
    public static string ConclusionLabel(EqaCoverageConclusion r) => r switch { EqaCoverageConclusion.CONFORMING => "Conforme con los criterios revisados", EqaCoverageConclusion.NOT_CONFORMING => "No conforme / brecha", _ => "No evaluada" };
    public static string EntryLabel(EqaCoverageEntryKind k) => k switch { EqaCoverageEntryKind.DRAFT_SAVED => "Borrador guardado, sin aprobación", EqaCoverageEntryKind.APPROVED => "Aprobación autenticada", EqaCoverageEntryKind.WITHDRAWN => "Retirada administrativa", _ => "Entrada no reconocida" };

    private static async Task<ApplicationUser> Require(QmsDbContext db, ClaimsPrincipal p, Func<RolePermission, bool> allow, bool print = false)
    {
        if (p.Identity?.IsAuthenticated != true || !Guid.TryParse(p.FindFirstValue(ClaimTypes.NameIdentifier), out var id)) throw new UnauthorizedAccessException("Identifíquese.");
        var u = await DocumentControlSupport.PermissionAsync(db, id, "EQA", allow);
        foreach (var s in new[] { "Quality", "Methods", "Documents" }) await DocumentControlSupport.PermissionAsync(db, id, s, r => print ? r.CanPrint : r.CanRead);
        if (u.LockoutEnabled && u.LockoutEnd > DateTimeOffset.UtcNow) throw new UnauthorizedAccessException("Cuenta bloqueada.");
        return u;
    }
    private static async Task<bool> Has(QmsDbContext db, ClaimsPrincipal p, Func<RolePermission, bool> allow, bool print = false)
    {
        try { await Require(db, p, allow, print); return true; }
        catch (DocumentWorkflowException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
    }
    private async Task<List<EqaCoverageRecord>> LoadHistory(QmsDbContext db)
    {
        var roots = await db.EqaCoverageRecords.Include(r => r.Entries).AsSplitQuery().ToListAsync();
        var logs = await db.AuditLogs.AsNoTracking().Where(a => a.EntityType == nameof(EqaCoverageRecord) && a.Action == "CREATE_EQA_COVERAGE"
            || a.EntityType == nameof(EqaCoverageEntry) && a.Action == "APPEND_EQA_COVERAGE").ToListAsync();
        if (roots.Count == 0 && logs.Count == 0 && !await db.AuditLogs.AnyAsync()) return roots;
        var integrity = await AuditChainIntegrityService.VerifyAsync(db, keys);
        if (!integrity.IsValid || !integrity.UsesAuthenticatedSequence) throw new DocumentWorkflowException("La auditoría de cobertura no se puede autenticar. Investigue la integridad.");
        var creations = logs.Where(l => l.Action == "CREATE_EQA_COVERAGE").ToArray();
        if (creations.Length != roots.Count) throw new DocumentWorkflowException("Faltan expedientes o altas autenticadas de cobertura.");
        var entries = roots.SelectMany(r => r.Entries).ToArray();
        var recorded = logs.Where(l => l.Action == "APPEND_EQA_COVERAGE").ToArray();
        if (recorded.Length != entries.Length) throw new DocumentWorkflowException("Faltan entradas del historial autenticado de cobertura.");
        foreach (var root in roots)
        {
            if (creations.Count(l => l.EntityId == root.Id && l.Reason == Encode(new { root.Id, root.MethodId })) != 1) throw new DocumentWorkflowException("La identidad del expediente no coincide con su alta autenticada.");
            Guid? prev = null; int sequence = 0; EqaCoverageEntry? approval = null;
            foreach (var entry in root.Entries.OrderBy(e => e.Sequence))
            {
                if (entry.RecordId != root.Id || entry.MethodId != root.MethodId || entry.Sequence != ++sequence || entry.PreviousEntryId != prev
                    || !Enum.IsDefined(entry.Kind) || recorded.Count(a => a.EntityId == entry.Id && a.UserId == entry.RecordedByUserId && a.Reason == EntryStamp(entry)) != 1)
                    throw new DocumentWorkflowException("El historial de cobertura no coincide con su evidencia autenticada.");
                if (entry.Kind == EqaCoverageEntryKind.APPROVED)
                {
                    var draft = root.Entries.SingleOrDefault(e => e.Id == prev);
                    if (draft?.Kind != EqaCoverageEntryKind.DRAFT_SAVED || entry.TargetEntryId != draft.Id || entry.FormJson != draft.FormJson) throw new DocumentWorkflowException("Secuencia de aprobación incoherente.");
                    approval = entry;
                }
                if (entry.Kind == EqaCoverageEntryKind.WITHDRAWN)
                {
                    if (approval == null || entry.TargetEntryId != approval.Id || entry.FormJson != approval.FormJson || entry.SourcesJson != approval.SourcesJson) throw new DocumentWorkflowException("Secuencia de retirada incoherente.");
                    approval = null;
                }
                prev = entry.Id;
            }
        }
        return roots;
    }
    private static EqaCoverageEntry? CurrentApproval(EqaCoverageRecord? root)
    {
        EqaCoverageEntry? current = null;
        foreach (var e in root?.Entries.OrderBy(e => e.Sequence) ?? Enumerable.Empty<EqaCoverageEntry>())
        { if (e.Kind == EqaCoverageEntryKind.APPROVED) current = e; if (e.Kind == EqaCoverageEntryKind.WITHDRAWN) current = null; }
        return current;
    }
    private static string MethodStamp(Method m) => Encode(new { m.Id, m.Code, m.Name, m.CurrentVersion, m.Status, m.RegulatoryClassification, m.ResultType, m.IntendedUse, m.SpecimenTypes, m.Measurands, m.MeasurementRange, m.ClinicalDecisionLimits, m.PreAnalyticalRequirements, m.EquipmentConfiguration, m.PanelDescription, m.DataAnalysisProcedure, m.Limitations });
    private sealed record Sources(string Method, string MethodApproval, Guid VersionId, string DocumentCode, string VersionLabel, string Hash, string DocumentStamp, string Program);
    private async Task<string> SourcesAsync(QmsDbContext db, Method method, EqaCoverageForm form, bool verifyFile, bool checkRoute)
    {
        var mv = await db.MethodVersions.AsNoTracking().SingleOrDefaultAsync(v => v.MethodId == method.Id && v.Version == method.CurrentVersion);
        if (mv == null || !string.Equals(mv.Status, "APPROVED", StringComparison.OrdinalIgnoreCase) || !mv.ApprovedAt.HasValue || mv.ApprovedAt > Now
            || string.IsNullOrWhiteSpace(mv.ApprovedBy) || !method.EffectiveDate.HasValue || method.EffectiveDate > Now)
            throw new DocumentWorkflowException("La versión actual del método debe estar aprobada, con autoría, fecha y entrada en vigor identificadas. Regularice Métodos; no se completa aquí su aprobación.");
        var v = await db.DocumentVersions.AsNoTracking().SingleOrDefaultAsync(v => v.Id == form.EvidenceVersionId) ?? throw new DocumentWorkflowException("Seleccione una versión de evidencia del Gestor Documental.");
        var d = await db.Documents.AsNoTracking().SingleOrDefaultAsync(d => d.Id == v.DocumentId) ?? throw new DocumentWorkflowException("La evidencia documental no está disponible.");
        if (d.IsDeleted || d.Status != DocumentStatus.APPROVED || !v.IsCurrent || v.IsCandidate || v.ApprovedByUserId == null || v.ApprovalDate == null || v.ApprovalDate > Now
            || v.EffectiveFrom == null || v.EffectiveFrom > Now || v.UrgentValidUntil.HasValue || d.NextReviewDue?.Date < Day
            || v.Sha256?.Length != 64 || !v.Sha256.All(Uri.IsHexDigit))
            throw new DocumentWorkflowException("La evidencia debe ser una versión actual, aprobada y en vigor, con huella válida y sin revisión vencida ni autorización urgente.");
        if (verifyFile) await DocumentControlSupport.VerifyFileAsync(storage, v);
        var programStamp = "";
        if (form.Route == EqaCoverageRoute.EQA && checkRoute)
        {
            var link = await db.EQAMappings.AsNoTracking().SingleOrDefaultAsync(m => m.Id == form.MappingId && m.MethodId == method.Id && !m.IsDeleted) ?? throw new DocumentWorkflowException("Seleccione un vínculo EQA de este método.");
            var p = await db.EQAPrograms.AsNoTracking().SingleOrDefaultAsync(p => p.Id == link.ProgramId && !p.IsDeleted && p.Status == EQAStatus.ACTIVE) ?? throw new DocumentWorkflowException("El programa EQA no está activo.");
            var enrolled = await db.EQAEnrollments.AsNoTracking().Where(e => e.ProgramId == p.Id && e.Year == Day.Year && !e.IsDeleted && e.Status == EQAEnrollmentStatus.CONFIRMED
                && e.ConfirmationDate.HasValue && e.ConfirmationDate != DateTime.MinValue && e.ConfirmationDate < Day.AddDays(1)).OrderBy(e => e.Id).Select(e => new { e.Id, ConfirmationTicks = e.ConfirmationDate!.Value.Ticks }).ToListAsync();
            if (enrolled.Count == 0) throw new DocumentWorkflowException("No consta inscripción CONFIRMED fechada al corte para el año actual. La inscripción por sí sola no acredita participación.");
            programStamp = Encode(new { link.Id, link.MethodId, link.ProgramId, link.InternalTestName, link.Panel, link.ResultType, link.CoverageLevel, p.InternalCode, p.Name, p.CoveredTests, p.EvaluatedParameters, p.GeneralAcceptanceCriteria, p.Periodicity, p.ExpectedRoundsPerYear, p.SubArea, p.SampleType, p.TargetResult, Year = Day.Year, Enrollments = enrolled });
        }
        return Encode(new Sources(MethodStamp(method), Encode(new { mv.Id, mv.Version, mv.Status, mv.ApprovedBy, mv.Manufacturer, mv.InstructionsForUseVersion, mv.EvaluationScope, mv.AcceptanceCriteria, mv.StudyDesign, mv.ValidationReportDocumentId, ApprovedTicks = mv.ApprovedAt?.Ticks, EffectiveTicks = method.EffectiveDate?.Ticks }), v.Id, d.DocCode, v.VersionLabel, v.Sha256!, Encode(new { d.Id, d.DocCode, d.Status, v.VersionLabel, v.Sha256, v.ApprovedByUserId, ApprovalTicks = v.ApprovalDate?.Ticks, EffectiveTicks = v.EffectiveFrom?.Ticks }), programStamp));
    }
    public async Task<EqaCoverageView> ReadAsync(ClaimsPrincipal p)
    {
        await using var db = await contexts.CreateDbContextAsync(); await using var tx = await db.Database.BeginTransactionAsync();
        await Require(db, p, r => r.CanRead); var roots = await LoadHistory(db);
        var recordedMethods = roots.Select(r => r.MethodId).ToArray();
        var methods = await db.Methods.AsNoTracking().Where(m => m.Status == MethodStatus.ACTIVE || recordedMethods.Contains(m.Id)).OrderBy(m => m.Status != MethodStatus.ACTIVE).ThenBy(m => m.Code).ThenBy(m => m.Id).ToListAsync();
        var cards = new List<EqaCoverageCard>();
        foreach (var method in methods)
        {
            var root = roots.SingleOrDefault(r => r.MethodId == method.Id); var approval = CurrentApproval(root); var last = root?.Entries.OrderBy(e => e.Sequence).LastOrDefault();
            bool classified = false, covered = false; var state = "Sin evaluación aprobada"; string? detail = null;
            if (approval != null)
            {
                var f = Form(approval); var source = JsonSerializer.Deserialize<Sources>(approval.SourcesJson) ?? throw new DocumentWorkflowException("Fuentes de cobertura no interpretables.");
                if (approval.RecordedUtc > Now) state = "Aprobación con fecha futura: revisar cronología";
                else if (source.Method != MethodStamp(method)) state = "Método modificado: requiere nueva revisión";
                else if (f.ValidFrom?.Date > Day) state = "Aprobada, aún no vigente";
                else if (!f.ValidFrom.HasValue || !f.ValidUntil.HasValue || !f.ReviewDueOn.HasValue || f.ValidUntil.Value.Date < Day || f.ReviewDueOn.Value.Date < Day) state = "Vencida o pendiente de revisión";
                else
                {
                    try
                    {
                        var current = JsonSerializer.Deserialize<Sources>(await SourcesAsync(db, method, f, false, false))!;
                        if ((current with { Program = source.Program }) != source) throw new DocumentWorkflowException("La evidencia documental ha cambiado: requiere nueva revisión.");
                        classified = f.Requirement is EqaCoverageRequirement.REQUIRED or EqaCoverageRequirement.NOT_REQUIRED;
                        state = f.Requirement == EqaCoverageRequirement.NOT_REQUIRED ? "No requiere cobertura: justificación vigente" : "Requiere cobertura: sin conformidad vigente";
                        if (f.Requirement == EqaCoverageRequirement.REQUIRED && f.Conclusion == EqaCoverageConclusion.CONFORMING && f.Route != EqaCoverageRoute.NONE)
                        {
                            var actual = await SourcesAsync(db, method, f, false, true);
                            if (actual != approval.SourcesJson) throw new DocumentWorkflowException("El programa/alcance EQA ha cambiado: requiere nueva revisión.");
                            covered = true; state = "Cobertura local revisada vigente";
                        }
                    }
                    catch (DocumentWorkflowException ex) { detail = ex.Message; state = classified ? "Requiere cobertura: brecha sobrevenida" : "Evidencia no vigente: revisar clasificación"; }
                }
            }
            if (detail != null) state += ". " + detail;
            if (method.Status != MethodStatus.ACTIVE) { classified = covered = false; state = "Método no activo: solo consulta histórica, fuera del denominador"; }
            cards.Add(new(method.Id, method.Code, method.Name, root?.Id, root?.RevisionToken ?? Guid.Empty, last?.Kind == EqaCoverageEntryKind.DRAFT_SAVED ? last : null, approval, state, classified, covered, Array.AsReadOnly(root?.Entries.OrderBy(e => e.Sequence).ToArray() ?? []), method.Status == MethodStatus.ACTIVE));
        }
        var mappings = await (from m in db.EQAMappings.AsNoTracking() join pr in db.EQAPrograms.AsNoTracking() on m.ProgramId equals pr.Id
            where !m.IsDeleted && !pr.IsDeleted select new CoverageChoice(m.Id, pr.InternalCode + " · " + m.InternalTestName, m.MethodId)).ToListAsync();
        var documents = await (from v in db.DocumentVersions.AsNoTracking() join d in db.Documents.AsNoTracking() on v.DocumentId equals d.Id
            where !d.IsDeleted && d.Status == DocumentStatus.APPROVED && v.IsCurrent && !v.IsCandidate select new CoverageChoice(v.Id, d.DocCode + " · " + d.Title + " · v" + v.VersionLabel, null)).ToListAsync();
        var lab = await db.SystemSettings.Where(s => s.Key == "Laboratory.OrganizationName").Select(s => s.Value).FirstOrDefaultAsync() ?? "QMSFlowDoc";
        var canEdit = await Has(db, p, r => r.CanEdit); var canApprove = canEdit && await Has(db, p, r => r.CanApprove);
        var id = Guid.Parse(p.FindFirstValue(ClaimTypes.NameIdentifier)!); var admin = await (from ur in db.UserRoles join role in db.Roles on ur.RoleId equals role.Id where ur.UserId == id && role.Name == "Administrador" select role.Id).AnyAsync();
        var print = await Has(db, p, r => r.CanPrint, true);
        var unknown = await db.Methods.CountAsync(m => m.Status != MethodStatus.ACTIVE && m.Status != MethodStatus.DRAFT && m.Status != MethodStatus.OBSOLETE);
        await tx.CommitAsync();
        await using(var fresh = await contexts.CreateDbContextAsync()) await Require(fresh, p, r => r.CanRead);
        return new(Now, Day, lab, cards.AsReadOnly(), mappings.AsReadOnly(), documents.AsReadOnly(), canEdit, canApprove, admin && canApprove, print, unknown);
    }
    public async Task SaveDraftAsync(ClaimsPrincipal p, Guid methodId, Guid expectedToken, EqaCoverageForm input, string reason)
    {
        var f = JsonSerializer.Deserialize<EqaCoverageForm>(Encode(input))!; Validate(f, false); DocumentReviewPolicy.Required(reason, "motivo del alta/cambio", 2000);
        await using var db = await contexts.CreateDbContextAsync(); await using var tx = await db.Database.BeginTransactionAsync(); var user = await Require(db, p, r => r.CanEdit);
        var method = await db.Methods.SingleOrDefaultAsync(m => m.Id == methodId && m.Status == MethodStatus.ACTIVE) ?? throw new DocumentWorkflowException("El método no está activo.");
        var roots = await LoadHistory(db); var root = roots.SingleOrDefault(r => r.MethodId == methodId);
        if (root == null)
        {
            if (expectedToken != Guid.Empty) throw new DbUpdateConcurrencyException();
            root = new() { Id = Guid.NewGuid(), MethodId = method.Id, RevisionToken = Guid.NewGuid() }; db.EqaCoverageRecords.Add(root);
            DocumentControlSupport.Audit(db, user.Id, DocumentControlSupport.Name(user), "CREATE_EQA_COVERAGE", nameof(EqaCoverageRecord), root.Id, Encode(new { root.Id, root.MethodId }));
        }
        else if (root.RevisionToken != expectedToken) throw new DbUpdateConcurrencyException();
        Append(db, root, user, EqaCoverageEntryKind.DRAFT_SAVED, Encode(f), "", reason, null);
        await db.SaveChangesAsync(); await tx.CommitAsync();
    }
    public async Task ApproveAsync(ClaimsPrincipal p, Guid methodId, Guid token, string password, string reason)
    {
        DocumentReviewPolicy.Required(reason, "conclusión/motivo de aprobación", 2000);
        await using var db = await contexts.CreateDbContextAsync(); var actor = await Require(db, p, r => r.CanEdit && r.CanApprove);
        await DocumentControlSupport.ConfirmAsync(db, users, actor.Id, password);
        await using var tx = await db.Database.BeginTransactionAsync(); actor = await Require(db, p, r => r.CanEdit && r.CanApprove);
        var roots = await LoadHistory(db); var root = roots.SingleOrDefault(r => r.MethodId == methodId) ?? throw new DocumentWorkflowException("Guarde primero el borrador.");
        if (root.RevisionToken != token) throw new DbUpdateConcurrencyException();
        var draft = root.Entries.OrderBy(e => e.Sequence).LastOrDefault();
        if (draft?.Kind != EqaCoverageEntryKind.DRAFT_SAVED) throw new DocumentWorkflowException("Debe existir un borrador nuevo antes de aprobar.");
        var form = Form(draft); Validate(form, true);
        var method = await db.Methods.AsNoTracking().SingleOrDefaultAsync(m => m.Id == methodId && m.Status == MethodStatus.ACTIVE) ?? throw new DocumentWorkflowException("El método no está activo.");
        if (string.IsNullOrWhiteSpace(method.CurrentVersion)) throw new DocumentWorkflowException("El método debe tener versión actual identificada.");
        var source = await SourcesAsync(db, method, form, true, form.Route == EqaCoverageRoute.EQA);
        await Require(db, p, r => r.CanEdit && r.CanApprove);
        Append(db, root, actor, EqaCoverageEntryKind.APPROVED, draft.FormJson, source, reason, draft.Id);
        await db.SaveChangesAsync(); await tx.CommitAsync();
    }
    public async Task WithdrawAsync(ClaimsPrincipal p, Guid methodId, Guid token, string password, string reason)
    {
        DocumentReviewPolicy.Required(reason, "motivo de retirada por error", 2000);
        await using var db = await contexts.CreateDbContextAsync(); var actor = await Require(db, p, r => r.CanEdit && r.CanApprove);
        async Task Admin() { if (!await (from ur in db.UserRoles join r in db.Roles on ur.RoleId equals r.Id where ur.UserId == actor.Id && r.Name == "Administrador" select r.Id).AnyAsync()) throw new UnauthorizedAccessException("La retirada exige administrador."); }
        await Admin(); await DocumentControlSupport.ConfirmAsync(db, users, actor.Id, password);
        await using var tx = await db.Database.BeginTransactionAsync(); await Require(db, p, r => r.CanEdit && r.CanApprove); await Admin();
        var root = (await LoadHistory(db)).SingleOrDefault(r => r.MethodId == methodId) ?? throw new DocumentWorkflowException("No existe expediente.");
        if (root.RevisionToken != token) throw new DbUpdateConcurrencyException();
        var approval = CurrentApproval(root) ?? throw new DocumentWorkflowException("No hay aprobación actual que retirar.");
        Append(db, root, actor, EqaCoverageEntryKind.WITHDRAWN, approval.FormJson, approval.SourcesJson, reason, approval.Id);
        await db.SaveChangesAsync(); await tx.CommitAsync();
    }
    private void Append(QmsDbContext db, EqaCoverageRecord root, ApplicationUser u, EqaCoverageEntryKind kind, string form, string sources, string reason, Guid? target)
    {
        var prev = root.Entries.OrderBy(e => e.Sequence).LastOrDefault();
        var e = new EqaCoverageEntry { Id = Guid.NewGuid(), RecordId = root.Id, MethodId = root.MethodId, Sequence = (prev?.Sequence ?? 0) + 1, PreviousEntryId = prev?.Id, TargetEntryId = target, Kind = kind, FormJson = form, SourcesJson = sources, Reason = reason, RecordedUtc = Now, RecordedByUserId = u.Id, RecordedByName = DocumentControlSupport.Name(u) };
        root.Entries.Add(e); db.EqaCoverageEntries.Add(e); root.RevisionToken = Guid.NewGuid();
        DocumentControlSupport.Audit(db, u.Id, DocumentControlSupport.Name(u), "APPEND_EQA_COVERAGE", nameof(EqaCoverageEntry), e.Id, EntryStamp(e));
    }
    private void Validate(EqaCoverageForm f, bool approval)
    {
        if (!Enum.IsDefined(f.Requirement) || !Enum.IsDefined(f.Route) || !Enum.IsDefined(f.Conclusion)) throw new DocumentWorkflowException("Categoría de cobertura no válida.");
        foreach(var s in new[] { f.Rationale, f.Scope, f.FrequencyAndPlan, f.ParticipationEvidence, f.AcceptanceCriteria, f.Evaluation }) if(s == null || s.Length > 6000) throw new DocumentWorkflowException("Los textos admiten hasta 6000 caracteres.");
        if (!approval) return;
        if (f.Requirement == EqaCoverageRequirement.UNREVIEWED) throw new DocumentWorkflowException("Clasifique si el método requiere cobertura; no se presupone.");
        DocumentReviewPolicy.Required(f.Rationale, "justificación de necesidad/no necesidad", 6000); DocumentReviewPolicy.Required(f.Scope, "alcance evaluado", 6000);
        DocumentReviewPolicy.Required(f.Evaluation, "evaluación y conclusión", 6000);
        if (!f.EvidenceChecked || !f.EvidenceVersionId.HasValue) throw new DocumentWorkflowException("Debe revisar la evidencia y seleccionar su versión documental.");
        if (!f.ValidFrom.HasValue || !f.ValidUntil.HasValue || !f.ReviewDueOn.HasValue || f.ValidFrom.Value == default || f.ValidUntil.Value.Date < f.ValidFrom.Value.Date
            || f.ReviewDueOn.Value.Date < f.ValidFrom.Value.Date || f.ReviewDueOn.Value.Date > f.ValidUntil.Value.Date || f.ValidUntil.Value.Date < Day || f.ReviewDueOn.Value.Date < Day)
            throw new DocumentWorkflowException("Indique inicio, fin de vigencia y revisión coherentes y no vencidos. La fecha de aprobación real se conserva; no se retrodata.");
        if (f.Requirement == EqaCoverageRequirement.NOT_REQUIRED)
        {
            if (f.Route != EqaCoverageRoute.NONE || f.MappingId.HasValue || f.Conclusion != EqaCoverageConclusion.NOT_ASSESSED) throw new DocumentWorkflowException("No requiere cobertura: no asigne programa, alternativa ni conformidad.");
        }
        else
        {
            DocumentReviewPolicy.Required(f.FrequencyAndPlan, "frecuencia y planificación", 6000);
            if (f.Route == EqaCoverageRoute.NONE && (f.Conclusion == EqaCoverageConclusion.CONFORMING || f.MappingId.HasValue)) throw new DocumentWorkflowException("Sin cobertura no puede declararse conformidad ni vínculo EQA.");
            if (f.Route == EqaCoverageRoute.ALTERNATIVE && f.MappingId.HasValue) throw new DocumentWorkflowException("La alternativa no debe llevar un mapping EQA.");
            if (f.Route != EqaCoverageRoute.NONE)
            {
                DocumentReviewPolicy.Required(f.AcceptanceCriteria, "criterios de aceptación", 6000);
                DocumentReviewPolicy.Required(f.ParticipationEvidence, "evidencia de participación/ejecución y resultados", 6000);
            }
        }
    }
    public async Task<EqaCoveragePdf> ExportAsync(ClaimsPrincipal p, Guid methodId)
    {
        ApplicationUser emitter;
        await using(var db = await contexts.CreateDbContextAsync()) emitter = await Require(db, p, r => r.CanPrint, true);
        var v = await ReadAsync(p); var card = v.Methods.SingleOrDefault(m => m.MethodId == methodId) ?? throw new DocumentWorkflowException("Método activo no encontrado.");
        var fields = new List<ControlledRecordField> { new("Método y estado", $"{card.MethodCode} · {card.MethodName}\nMétodo ID: {methodId}; expediente: {card.RecordId}\nCorte: {v.LocalDay:dd/MM/yyyy}; captura: {v.CapturedUtc:dd/MM/yyyy HH:mm:ss} UTC\nEmisor: {DocumentControlSupport.Name(emitter)} ({emitter.Id})\nEstado: {card.State}\nClasificación vigente: {(card.ClassificationCurrent?"Sí":"No")}; cobertura local vigente: {(card.Covered?"Sí":"No")}"), new("Alcance", Scope) };
        if(card.Approval != null) fields.Add(new("Evaluación aprobada actual", Describe(card.Approval)));
        if(card.Draft != null) fields.Add(new("BORRADOR: no sustituye la aprobación", Describe(card.Draft)));
        var sections = new List<ControlledRecordSection> { new("COBERTURA", "Evaluación de cobertura externa por método", fields) };
        sections.Add(new("HISTORIA", "Todas las entradas conservadas, sin truncar", card.History.Select(e => new ControlledRecordField($"Entrada {e.Sequence} · {EntryLabel(e.Kind)}", Describe(e), true)).DefaultIfEmpty(new("Sin entradas", "No consta evaluación; no demuestra ausencia de cobertura externa.")).ToArray()));
        var report = new ControlledRecordReport(v.Laboratory, "EQA-COB / " + methodId.ToString("N")[..12], "Evaluación de cobertura externa", card.State, Version, card.Token.ToString("N"), sections);
        var bytes = renderer.Render(report);
        await using(var db = await contexts.CreateDbContextAsync())
        {
            await using var tx = await db.Database.BeginTransactionAsync(); var u = await Require(db, p, r => r.CanPrint, true);
            var root = (await LoadHistory(db)).SingleOrDefault(r => r.MethodId == methodId);
            if ((root?.RevisionToken ?? Guid.Empty) != card.Token) throw new DbUpdateConcurrencyException("El expediente ha cambiado durante la exportación. Actualice y repita.");
            DocumentControlSupport.Audit(db, u.Id, DocumentControlSupport.Name(u), "EXPORT_EQA_COVERAGE_PDF", "EqaCoverageExport", methodId, $"Captura {v.CapturedUtc:O}; revisión {card.Token}; SHA-256 PDF {Convert.ToHexString(SHA256.HashData(bytes))}");
            await db.SaveChangesAsync(); await tx.CommitAsync();
        }
        return new(bytes, $"EQA_cobertura_{methodId:N}.pdf", report);
    }
    public static string Describe(EqaCoverageEntry e)
    {
        var f = Form(e);
        return $"Entrada: {e.Id}; anterior: {e.PreviousEntryId?.ToString()??"No procede"}; referencia: {e.TargetEntryId?.ToString()??"No procede"}\n{EntryLabel(e.Kind)}; autor: {e.RecordedByName} ({e.RecordedByUserId}); registrado: {e.RecordedUtc:dd/MM/yyyy HH:mm:ss} UTC\nMotivo: {e.Reason}\n{RequirementLabel(f.Requirement)}; {RouteLabel(f.Route)}; {ConclusionLabel(f.Conclusion)}\nJustificación: {f.Rationale}\nAlcance: {f.Scope}\nFrecuencia/plan: {f.FrequencyAndPlan}\nParticipación/ejecución: {f.ParticipationEvidence}\nCriterios: {f.AcceptanceCriteria}\nEvaluación: {f.Evaluation}\nVigencia declarada: {f.ValidFrom:dd/MM/yyyy} a {f.ValidUntil:dd/MM/yyyy}; revisión: {f.ReviewDueOn:dd/MM/yyyy}\nEvidencia versión ID: {f.EvidenceVersionId?.ToString()??"No consta"}; mapping ID: {f.MappingId?.ToString()??"No procede"}; comprobada por revisor: {(f.EvidenceChecked?"Sí":"No")}\nFuentes fijadas al aprobar:\n{DescribeSources(e.SourcesJson)}";
    }
    private static string DescribeSources(string json)
    {
        if (string.IsNullOrWhiteSpace(json)) return "Borrador: fuentes aún no fijadas ni verificadas.";
        var s = JsonSerializer.Deserialize<Sources>(json) ?? throw new DocumentWorkflowException("Fuentes no interpretables.");
        using var method = JsonDocument.Parse(s.Method); var m = method.RootElement;
        using var approval = JsonDocument.Parse(s.MethodApproval); var a = approval.RootElement;
        var result = $"Método: {m.GetProperty("Code").GetString()} · {m.GetProperty("Name").GetString()}; versión {m.GetProperty("CurrentVersion").GetString()}; ID {m.GetProperty("Id").GetString()}\nVersión de método ID {a.GetProperty("Id").GetString()}; aprobador registrado: {a.GetProperty("ApprovedBy").GetString()}\nDocumento: {s.DocumentCode} · v{s.VersionLabel}; versión ID {s.VersionId}\nSHA-256 del archivo comprobado: {s.Hash}";
        if (!string.IsNullOrWhiteSpace(s.Program))
        {
            using var program = JsonDocument.Parse(s.Program); var p = program.RootElement;
            result += $"\nPrograma EQA: {p.GetProperty("InternalCode").GetString()} · {p.GetProperty("Name").GetString()}; ID {p.GetProperty("ProgramId").GetString()}; mapping {p.GetProperty("Id").GetString()}; año {p.GetProperty("Year").GetInt32()}";
        }
        return result + "\nSHA-256 de todos los metadatos fijados: " + Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(json))) + "\nFuentes y estados completos conservados en el expediente y vinculados a auditoría HMAC; estas huellas sin clave no son una firma digital.";
    }
}

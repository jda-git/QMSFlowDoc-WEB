using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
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

public sealed record AmfeCard(AmfeRecord Record, AmfeRevision Revision, AmfeSnapshot Form);
public sealed record AmfeMethodChoice(Guid Id, string Edition, AmfeMethod Rules);
public sealed record AmfeDocumentChoice(Guid Id, string Label);
public sealed record AmfeReferenceChoice(string Type, Guid Id, string Label);
public sealed record AmfeView(IReadOnlyList<AmfeCard> Cases, IReadOnlyList<AmfeMethodChoice> Methods,
    IReadOnlyList<AmfeDocumentChoice> Documents, IReadOnlyList<CoverageChoice> People,
    bool CanEdit, bool CanApprove, bool IsDirector, bool CanPrint, IReadOnlyList<AmfeReferenceChoice> References);

/// <summary>AMFE master: immutable revisions authenticated by the existing audit chain, not legacy P x I conversion.</summary>
public sealed partial class AmfeService(IDbContextFactory<QmsDbContext> contexts, UserManager<ApplicationUser> users,
    IDocumentStorageService storage, TimeProvider clock, IAuditIntegrityKeyProvider keys, IQualityPdfRenderer renderer)
{
    private DateTime Now => clock.GetUtcNow().UtcDateTime;
    private DateTime Today => TimeZoneInfo.ConvertTimeFromUtc(Now, TimeZoneInfo.FindSystemTimeZoneById("Europe/Madrid")).Date;
    private static string Encode<T>(T value) => JsonSerializer.Serialize(value);
    private static T Copy<T>(T value) => JsonSerializer.Deserialize<T>(Encode(value))!;
    private static string Digest<T>(T value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Encode(value))));
    private static string RootStamp(AmfeRecord r) => AmfeAuditStamp.Root(r);
    private static string RevisionStamp(AmfeRevision r) => AmfeAuditStamp.Revision(r);
    public static AmfeSnapshot Form(AmfeRevision r) => JsonSerializer.Deserialize<AmfeSnapshot>(r.SnapshotJson)
        ?? throw new DocumentWorkflowException("Revisión AMFE no interpretable.");
    private static AmfeRevision Latest(AmfeRecord r) => r.Revisions.MaxBy(e => e.Sequence)
        ?? throw new DocumentWorkflowException("Expediente AMFE sin revisiones.");
    private static readonly string[] DirectorRoles = ["Director", "Dirección", "Direccion"];
    private static readonly string[] QualityRoles = ["Responsable calidad", "Responsable de Calidad"];

    private static async Task<ApplicationUser> Require(QmsDbContext db, ClaimsPrincipal principal, Func<RolePermission, bool> allow)
    {
        if (principal.Identity?.IsAuthenticated != true ||
            !Guid.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var id) || id == Guid.Empty)
            throw new UnauthorizedAccessException("Identifíquese para acceder a la matriz AMFE.");
        var user = await DocumentControlSupport.PermissionAsync(db, id, "Quality", allow);
        if (user.LockoutEnabled && user.LockoutEnd > DateTimeOffset.UtcNow)
            throw new UnauthorizedAccessException("La cuenta está bloqueada.");
        return user;
    }

    private static async Task<(bool Approver, bool Director)> Authority(QmsDbContext db, Guid id)
    {
        var roles = await (from membership in db.UserRoles join role in db.Roles on membership.RoleId equals role.Id
                           where membership.UserId == id select role.Name).ToListAsync();
        bool director = roles.Any(r => r != null && DirectorRoles.Contains(r));
        return (director || roles.Any(r => r != null && QualityRoles.Contains(r)), director);
    }

    private async Task<List<AmfeRecord>> History(QmsDbContext db)
    {
        try { return await AmfeHistoryGuard.ReadAsync(db, keys); }
        catch (AmfeIntegrityException ex) { throw new DocumentWorkflowException(ex.Message); }
    }

    private static List<AmfeMethodChoice> Methods(IEnumerable<AmfeRecord> roots) =>
        roots.Where(r => r.Kind == AmfeRecordKind.Method).SelectMany(r => r.Revisions)
            .Where(e => e.Action == "APPROVE_METHOD").OrderByDescending(e => e.RecordedUtc)
            .Select(e => new AmfeMethodChoice(e.Id, Form(e).Method!.Edition, Form(e).Method!)).ToList();

    public async Task<AmfeView> ReadAsync(ClaimsPrincipal principal)
    {
        await using var db = await contexts.CreateDbContextAsync();
        await using var tx = await db.Database.BeginTransactionAsync();
        var user = await Require(db, principal, p => p.CanRead);
        var roots = await History(db);
        var authority = await Authority(db, user.Id);
        bool edit = false, print = false;
        try { await Require(db, principal, p => p.CanCreate || p.CanEdit); edit = true; } catch (DocumentWorkflowException) { }
        try { await Require(db, principal, p => p.CanPrint); print = true; } catch (DocumentWorkflowException) { }
        var documents = new List<AmfeDocumentChoice>();
        try
        {
            await DocumentControlSupport.PermissionAsync(db, user.Id, "Documents", p => p.CanRead);
            documents = await (from version in db.DocumentVersions.AsNoTracking()
                join document in db.Documents.AsNoTracking() on version.DocumentId equals document.Id
                where !document.IsDeleted && document.Status == DocumentStatus.APPROVED && version.ApprovalDate != null
                orderby document.DocCode, version.VersionMajor descending, version.VersionMinor descending
                select new AmfeDocumentChoice(version.Id, document.DocCode + " · " + document.Title + " · " + version.VersionLabel))
                .ToListAsync();
        }
        catch (DocumentWorkflowException) { }
        var people = await db.Users.AsNoTracking().Where(u => u.IsActive)
            .Select(u => new CoverageChoice(u.Id, u.FullName ?? u.UserName ?? "Cuenta", null)).ToListAsync();
        var references = new List<AmfeReferenceChoice>();
        references.AddRange(await db.Nonconformities.AsNoTracking().Where(x => !x.IsDeleted).Select(x => new AmfeReferenceChoice("NC", x.Id, x.Title)).ToListAsync());
        references.AddRange(await db.CapaActions.AsNoTracking().Where(x => !x.IsDeleted).Select(x => new AmfeReferenceChoice("CAPA", x.Id, x.Description)).ToListAsync());
        references.AddRange((await db.Complaints.AsNoTracking().Where(x => !x.IsDeleted).Select(x => new { x.Id, x.Date }).ToListAsync()).Select(x => new AmfeReferenceChoice("Complaint", x.Id, "Reclamación " + x.Date.ToString("dd/MM/yyyy"))));
        references.AddRange(await db.QualityIndicators.AsNoTracking().Select(x => new AmfeReferenceChoice("Indicator", x.Id, x.Name + " · " + x.Period)).ToListAsync());
        foreach (var section in new[] { "Methods", "Equipment", "EQA", "Documents" })
        {
            try
            {
                await DocumentControlSupport.PermissionAsync(db, user.Id, section, p => p.CanRead);
                if (section == "Methods") references.AddRange(await db.Methods.AsNoTracking().Select(x => new AmfeReferenceChoice("Method", x.Id, x.Code + " · " + x.Name)).ToListAsync());
                if (section == "Equipment") references.AddRange(await db.Equipments.AsNoTracking().Select(x => new AmfeReferenceChoice("Equipment", x.Id, x.InternalId + " · " + x.Name)).ToListAsync());
                if (section == "EQA") references.AddRange(await db.EQARounds.AsNoTracking().Select(x => new AmfeReferenceChoice("EQA", x.Id, x.ExternalCode)).ToListAsync());
                if (section == "Documents") references.AddRange(await db.Documents.AsNoTracking().Where(x => !x.IsDeleted).Select(x => new AmfeReferenceChoice("Document", x.Id, x.DocCode + " · " + x.Title)).ToListAsync());
            }
            catch (DocumentWorkflowException) { }
        }
        await tx.CommitAsync();
        return new(roots.Select(r => new AmfeCard(r, Latest(r), Form(Latest(r)))).OrderBy(c => c.Record.Code, StringComparer.Ordinal).ToList(),
            Methods(roots), documents, people, edit, authority.Approver && edit, authority.Director && edit, print, references);
    }

    private async Task Evidence(QmsDbContext db, Guid userId, Guid? versionId)
    {
        if (!versionId.HasValue || versionId == Guid.Empty) throw new DocumentWorkflowException("Seleccione una versión documental aprobada como evidencia.");
        await DocumentControlSupport.PermissionAsync(db, userId, "Documents", p => p.CanRead);
        var version = await db.DocumentVersions.AsNoTracking().SingleOrDefaultAsync(v => v.Id == versionId);
        if (version == null || version.ApprovalDate == null ||
            !await db.Documents.AnyAsync(d => d.Id == version.DocumentId && !d.IsDeleted && d.Status == DocumentStatus.APPROVED))
            throw new DocumentWorkflowException("La evidencia no corresponde a una versión documental aprobada y accesible.");
        await DocumentControlSupport.VerifyFileAsync(storage, version);
    }

    private async Task ValidateRisk(QmsDbContext db, ApplicationUser user, AmfeRisk risk, List<AmfeRecord> roots, bool approve)
    {
        foreach (var v in new[] { risk.Probability, risk.Severity, risk.Detection, risk.PlannedProbability, risk.PlannedDetection, risk.ObservedProbability, risk.ObservedDetection })
            if (v is < 1 or > 5) throw new DocumentWorkflowException("Las puntuaciones P/S/D deben estar entre 1 y 5.");
        if (((int)risk.ClinicalTriggers & ~7) != 0) throw new DocumentWorkflowException("Supuesto clínico no válido.");
        var method = Methods(roots).SingleOrDefault(m => m.Id == risk.MethodRevisionId);
        if (risk.MethodRevisionId.HasValue && method == null) throw new DocumentWorkflowException("La metodología debe referenciar una revisión AMFE aprobada.");
        await Links(db, user.Id, risk.Links);
        if (!approve) return; // Emergency risks and immediate containment remain recordable as drafts.
        if (method == null || string.IsNullOrWhiteSpace(risk.Title) || string.IsNullOrWhiteSpace(risk.Phase) ||
            string.IsNullOrWhiteSpace(risk.FailureMode) || string.IsNullOrWhiteSpace(risk.Causes) ||
            string.IsNullOrWhiteSpace(risk.ClinicalHarm) || string.IsNullOrWhiteSpace(risk.CurrentControls) ||
            string.IsNullOrWhiteSpace(risk.InformationSource) || string.IsNullOrWhiteSpace(risk.Responsible) ||
            !risk.NextReviewDate.HasValue || risk.NextReviewDate.Value.Date < Today)
            throw new DocumentWorkflowException("Complete método, fase, fallo, causas, daño clínico, controles actuales, fuente, responsable y próxima revisión.");
        var initial = AmfeCalculator.Rate(method.Rules, risk, AmfeStage.Initial);
        if (!initial.Npr.HasValue) throw new DocumentWorkflowException("Complete la evaluación inicial P/S/D.");
        if (initial.Level >= AmfeLevel.High && (string.IsNullOrWhiteSpace(risk.MitigationPlan) ||
            string.IsNullOrWhiteSpace(risk.Resources) || !risk.DueDate.HasValue))
            throw new DocumentWorkflowException("Los riesgos altos/críticos requieren plan, recursos, responsable y plazo.");
        var maximumReview = initial.Level >= AmfeLevel.High ? Today.AddMonths(3) : Today.AddYears(1);
        if (risk.NextReviewDate!.Value.Date > maximumReview)
            throw new DocumentWorkflowException("Programe revisión como máximo trimestral para riesgos altos/críticos y anual para los demás.");
        if (risk.PlannedProbability.HasValue != risk.PlannedDetection.HasValue)
            throw new DocumentWorkflowException("Complete P y D del residual previsto o deje ambos sin informar.");
        if (risk.ObservedProbability.HasValue || risk.ObservedDetection.HasValue)
        {
            var observed = AmfeCalculator.Rate(method.Rules, risk, AmfeStage.ObservedResidual);
            if (!observed.Npr.HasValue || observed.EffectivenessMissing ||
                risk.EffectivenessVerifiedOn!.Value.Date > Today || risk.ControlsImplementedOn!.Value.Date > Today ||
                !await db.Users.AnyAsync(u => u.Id == risk.VerifiedByUserId && u.IsActive))
                throw new DocumentWorkflowException("El residual observado exige P/D, implantación, verificación real, verificador activo y evidencia. Documente un rodaje mínimo de 3-6 meses según el método, o una prueba trazadora.");
            await Evidence(db, user.Id, risk.EvidenceDocumentVersionId);
        }
    }

    private static async Task Links(QmsDbContext db, Guid userId, List<AmfeLink> links)
    {
        if (links == null || links.Count > 30 || links.Distinct().Count() != links.Count)
            throw new DocumentWorkflowException("Indique hasta 30 referencias distintas.");
        foreach (var link in links)
        {
            var (section, exists) = link.Type switch
            {
                "NC" => ("Quality", await db.Nonconformities.AnyAsync(x => x.Id == link.RecordId && !x.IsDeleted)),
                "CAPA" => ("Quality", await db.CapaActions.AnyAsync(x => x.Id == link.RecordId && !x.IsDeleted)),
                "Complaint" => ("Quality", await db.Complaints.AnyAsync(x => x.Id == link.RecordId && !x.IsDeleted)),
                "Indicator" => ("Quality", await db.QualityIndicators.AnyAsync(x => x.Id == link.RecordId)),
                "EQA" => ("EQA", await db.EQARounds.AnyAsync(x => x.Id == link.RecordId)),
                "Method" => ("Methods", await db.Methods.AnyAsync(x => x.Id == link.RecordId)),
                "Equipment" => ("Equipment", await db.Equipments.AnyAsync(x => x.Id == link.RecordId)),
                "Document" => ("Documents", await db.Documents.AnyAsync(x => x.Id == link.RecordId && !x.IsDeleted)),
                _ => throw new DocumentWorkflowException("Tipo de referencia AMFE no válido.")
            };
            await DocumentControlSupport.PermissionAsync(db, userId, section, p => p.CanRead);
            if (link.RecordId == Guid.Empty || !exists) throw new DocumentWorkflowException("La referencia AMFE no existe o no está disponible.");
        }
    }

    private void Append(QmsDbContext db, AmfeRecord record, AmfeSnapshot form, ApplicationUser user, string action, string reason)
    {
        if (string.IsNullOrWhiteSpace(reason) || reason.Length > 6000) throw new DocumentWorkflowException("Indique motivo/decisión (máximo 6000 caracteres).");
        var json = Encode(form);
        if (json.Length > 120000) throw new DocumentWorkflowException("La ficha supera el tamaño máximo admitido.");
        var entry = new AmfeRevision { Id = Guid.NewGuid(), RecordId = record.Id,
            Sequence = record.Revisions.Count + 1, PreviousRevisionId = record.Revisions.Count == 0 ? null : record.RevisionToken,
            SnapshotJson = json, Action = action, Reason = reason.Trim(), RecordedUtc = Now,
            RecordedByUserId = user.Id, RecordedByName = DocumentControlSupport.Name(user) };
        record.RevisionToken = entry.Id;
        record.Revisions.Add(entry);
        db.AmfeRevisions.Add(entry);
        DocumentControlSupport.Audit(db, user.Id, entry.RecordedByName, "AMFE_APPEND", nameof(AmfeRevision), entry.Id, RevisionStamp(entry));
    }

    private AmfeRecord New(QmsDbContext db, AmfeRecordKind kind, string code, ApplicationUser user)
    {
        var root = new AmfeRecord { Id = Guid.NewGuid(), Kind = kind, Code = code, CreatedUtc = Now, CreatedByUserId = user.Id };
        db.AmfeRecords.Add(root);
        DocumentControlSupport.Audit(db, user.Id, DocumentControlSupport.Name(user), "AMFE_CREATE", nameof(AmfeRecord), root.Id, RootStamp(root));
        return root;
    }

    public async Task<Guid> SaveAsync(ClaimsPrincipal principal, AmfeRecordKind kind, Guid? recordId,
        Guid token, AmfeSnapshot input, string reason)
    {
        if (!Enum.IsDefined(kind)) throw new DocumentWorkflowException("Tipo de registro no válido.");
        await using var db = await contexts.CreateDbContextAsync();
        await using var tx = await db.Database.BeginTransactionAsync();
        var user = await Require(db, principal, p => recordId.HasValue ? p.CanEdit : p.CanCreate);
        var roots = await History(db);
        if ((kind == AmfeRecordKind.Method ? input.Method == null || input.Risk != null || input.Opportunity != null :
            kind == AmfeRecordKind.Risk ? input.Risk == null || input.Method != null || input.Opportunity != null :
            input.Opportunity == null || input.Method != null || input.Risk != null))
            throw new DocumentWorkflowException("La ficha no corresponde al tipo de expediente.");
        var form = Copy(input);
        form.State = AmfeState.Draft; form.ResidualClinicalOverrideCleared = false; form.DecisionConditions = "";
        if (form.Method is { } method)
        {
            method.Edition = method.Edition.Trim();
            try { AmfeCalculator.Validate(method); } catch (ArgumentException e) { throw new DocumentWorkflowException(e.Message); }
            if (Methods(roots).Any(m => m.Edition == method.Edition))
                throw new DocumentWorkflowException("Esa edición metodológica ya fue aprobada. Use una edición nueva para modificar las reglas.");
        }
        if (form.Risk is { } risk) await ValidateRisk(db, user, risk, roots, false);
        if (form.Opportunity is { } opp) await Links(db, user.Id, opp.Links);
        AmfeRecord root;
        if (recordId.HasValue)
        {
            root = roots.SingleOrDefault(r => r.Id == recordId && r.Kind == kind) ?? throw new DocumentWorkflowException("No se encuentra el expediente.");
            if (root.RevisionToken != token) throw new DocumentWorkflowException("Otra persona ha actualizado la ficha; recargue antes de guardar.");
            if (Form(Latest(root)).State == AmfeState.Retired) throw new DocumentWorkflowException("El expediente está retirado. Su historia permanece consultable.");
            db.Attach(root);
        }
        else
        {
            var prefix = kind == AmfeRecordKind.Method ? "AMFE-METODO-" : kind == AmfeRecordKind.Risk ? "AMFE-" : "OPP-";
            int next = 1;
            while (roots.Any(r => r.Code == prefix + next.ToString("D2"))) next++;
            root = New(db, kind, prefix + next.ToString("D2"), user);
        }
        Append(db, root, form, user, "SAVE_DRAFT", reason);
        await db.SaveChangesAsync(); await tx.CommitAsync();
        return root.Id;
    }

    public async Task DecideAsync(ClaimsPrincipal principal, Guid recordId, Guid token, string action, string reason, string password)
    {
        if (action is not ("REVIEW" or "APPROVE" or "CLEAR_OVERRIDE" or "ACCEPT" or "RETIRE"))
            throw new DocumentWorkflowException("Decisión AMFE no válida.");
        await using var db = await contexts.CreateDbContextAsync();
        var user = await Require(db, principal, p => p.CanEdit);
        var authority = await Authority(db, user.Id);
        if (action != "REVIEW")
        {
            if (!authority.Approver) throw new DocumentWorkflowException("La decisión requiere Dirección o Responsable de Calidad; ser administrador no concede autoridad clínica.");
            await DocumentControlSupport.ConfirmAsync(db, users, user.Id, password);
        }
        await using var tx = await db.Database.BeginTransactionAsync();
        user = await Require(db, principal, p => p.CanEdit);
        authority = await Authority(db, user.Id); // Memberships are checked again after password confirmation.
        if (action != "REVIEW" && !authority.Approver) throw new DocumentWorkflowException("Su autorización clínica ha cambiado.");
        var roots = await History(db);
        var root = roots.SingleOrDefault(r => r.Id == recordId) ?? throw new DocumentWorkflowException("Expediente no localizado.");
        if (root.RevisionToken != token) throw new DocumentWorkflowException("La revisión ha cambiado; recargue la ficha.");
        var form = Copy(Form(Latest(root)));
        if (form.State == AmfeState.Retired) throw new DocumentWorkflowException("No se modifica un expediente retirado.");
        if (action == "REVIEW")
        {
            if (form.State != AmfeState.Draft) throw new DocumentWorkflowException("Solo se revisan borradores. Una edición nueva invalida la aprobación actual.");
            if (form.Risk is { } risk) await ValidateRisk(db, user, risk, roots, true);
            if (form.Method is { } method) AmfeCalculator.Validate(method);
            if (form.Opportunity is { } opp) ValidateOpportunity(opp, false);
            form.State = AmfeState.Reviewed;
        }
        else if (action == "APPROVE")
        {
            if (form.State != AmfeState.Reviewed) throw new DocumentWorkflowException("Registre primero la revisión de esta ficha.");
            if (form.Method is { } method)
            {
                AmfeCalculator.Validate(method);
                if (Methods(roots).Any(m => m.Edition == method.Edition)) throw new DocumentWorkflowException("Edición metodológica ya aprobada.");
                await Evidence(db, user.Id, method.SourceDocumentVersionId);
            }
            if (form.Risk is { } risk) await ValidateRisk(db, user, risk, roots, true);
            if (form.Opportunity is { } opp) { ValidateOpportunity(opp, false); await Links(db, user.Id, opp.Links); }
            form.State = AmfeState.Approved;
        }
        else if (action == "CLEAR_OVERRIDE")
        {
            if (!authority.Director || form.Risk == null || form.State != AmfeState.Approved ||
                form.Risk.ClinicalTriggers == AmfeClinicalTrigger.None || form.ResidualClinicalOverrideCleared)
                throw new DocumentWorkflowException("Solo Dirección puede levantar un override cualitativo de un riesgo aprobado con residual observado verificado.");
            await ValidateRisk(db, user, form.Risk, roots, true);
            var method = Methods(roots).Single(m => m.Id == form.Risk.MethodRevisionId);
            var observed = AmfeCalculator.Rate(method.Rules, form.Risk, AmfeStage.ObservedResidual);
            if (!observed.Npr.HasValue || observed.EffectivenessMissing)
                throw new DocumentWorkflowException("No existe residual observado con evidencia de eficacia.");
            form.ResidualClinicalOverrideCleared = true;
            form.DecisionConditions = reason;
        }
        else if (action == "ACCEPT")
        {
            if (form.State != AmfeState.Approved || form.Method != null) throw new DocumentWorkflowException("La ficha debe estar aprobada antes de aceptarse/cerrarse.");
            if (form.Risk is { } risk)
            {
                await ValidateRisk(db, user, risk, roots, true);
                var method = Methods(roots).Single(m => m.Id == risk.MethodRevisionId);
                var rating = AmfeCalculator.Rate(method.Rules, risk, AmfeStage.ObservedResidual, form.ResidualClinicalOverrideCleared);
                if (!rating.Npr.HasValue || rating.EffectivenessMissing) throw new DocumentWorkflowException("No se acepta un riesgo basándose en el residual previsto.");
                if (rating.Level >= AmfeLevel.High && !authority.Director)
                    throw new DocumentWorkflowException("La aceptación excepcional de un residual alto/crítico exige Dirección, condiciones y próxima revisión.");
            }
            if (form.Opportunity is { } opp) { ValidateOpportunity(opp, true); await Evidence(db, user.Id, opp.EvidenceDocumentVersionId); }
            form.State = AmfeState.Accepted;
            form.DecisionConditions = (string.IsNullOrWhiteSpace(form.DecisionConditions) ? "" : form.DecisionConditions + "\n") + reason;
        }
        else
        {
            if (root.Kind == AmfeRecordKind.Method) throw new DocumentWorkflowException("La metodología se sustituye por una nueva edición; no retire referencias históricas.");
            form.State = AmfeState.Retired; form.DecisionConditions = reason;
        }
        db.Attach(root);
        Append(db, root, form, user, action == "APPROVE" && form.Method != null ? "APPROVE_METHOD" : action, reason);
        await db.SaveChangesAsync(); await tx.CommitAsync();
    }

    private static void ValidateOpportunity(AmfeOpportunity opp, bool close)
    {
        if (new[] { opp.Title, opp.Scope, opp.Origin, opp.ExpectedBenefit, opp.Feasibility, opp.Resources, opp.NewRisksAndControls, opp.Responsible }.Any(string.IsNullOrWhiteSpace) ||
            !opp.DueDate.HasValue || close && string.IsNullOrWhiteSpace(opp.BenefitEvidence))
            throw new DocumentWorkflowException("Complete ámbito, origen, beneficio, factibilidad, recursos, nuevos riesgos/controles, responsable y plazo. El cierre exige evidencia del beneficio.");
    }
}

using System.Security.Claims;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using QMSFlowDoc.Application.Services.Documents;
using QMSFlowDoc.Domain.Entities;
using QMSFlowDoc.Infrastructure.Persistence;
using QMSFlowDoc.Infrastructure.Services.Documents;

namespace QMSFlowDoc.Web.Services;

public sealed partial class DocumentPublicationService
{
    public static DocumentUrgencyPlan? Urgency(DocumentPublication p)
    {
        if (p.UrgencyPlanJson == null) return null;
        try { return JsonSerializer.Deserialize<DocumentUrgencyPlan>(p.UrgencyPlanJson) ?? throw new JsonException(); }
        catch (JsonException) { throw new DocumentWorkflowException("El plan urgente no tiene un formato válido; no se interpreta como publicación ordinaria."); }
    }
    public static string UrgencyStatus(DocumentPublication p, DateTime today)
    {
        var plan = Urgency(p); if (plan == null) return "Circuito ordinario";
        if (p.RegularizedAt.HasValue) return "Urgencia cerrada con decisión conservada";
        if (p.Status == DocumentPublicationStatus.CANCELLED) return "Preparación urgente cancelada";
        if (p.Status != DocumentPublicationStatus.PUBLISHED) return "Urgencia autorizada; NO VIGENTE";
        if (plan.ValidUntil.Date < today.Date) return "NO USAR: vigencia temporal vencida; requiere retirada/sustitución";
        return plan.RegularizeBy.Date < today.Date ? "Regularización vencida: requiere actuación responsable" : "Urgencia vigente; regularización pendiente";
    }
    public static string ActionNotes(DocumentPublicationAction action)
    {
        try
        {
            if (action.Action == "AUTHORIZE_URGENT_PLAN")
            {
                var p = JsonSerializer.Deserialize<DocumentUrgencyPlan>(action.Notes) ?? throw new JsonException();
                return $"Motivo/riesgo: {p.ReasonAndRisk}\nAlcance: {p.Scope}\nSeguridad/competencia: {p.SafetyAndCompetence}\nComunicación esencial: {p.EssentialCommunicationEvidence}\nPendientes: {p.PendingFormalities}\nResponsable: {p.ResponsibleName}; perfil {p.ResponsibleStaffId}; cuenta {p.ResponsibleUserId}\nVigencia hasta {p.ValidUntil:dd/MM/yyyy}; regularizar antes de finalizar {p.RegularizeBy:dd/MM/yyyy}; seguridad esencial confirmada: {(p.EssentialSafetyConfirmed ? "Sí" : "No")}.";
            }
            if (action.Action is "REGULARIZE_URGENT_PUBLICATION" or "CLOSE_URGENT_WITHDRAWN_OR_REPLACED")
            {
                var p = JsonSerializer.Deserialize<DocumentUrgencyClosure>(action.Notes) ?? throw new JsonException();
                return $"Formación/comunicación: {p.TrainingAndCommunication}\nÍndice, copias y eficacia: {p.IndexCopiesAndEffectiveness}\nConclusión: {p.Conclusion}\nRetirada/sustitución: {(p.EndedByWithdrawalOrReplacement ? "Sí" : "No")}\nEvidencia: {p.Evidence.Code}, edición {p.Evidence.Version}; {p.Evidence.RepositoryReference}\nAprobación/custodia: {p.Evidence.ApprovedBy}; {p.Evidence.ApprovedOn:dd/MM/yyyy}\nSHA-256: {p.Evidence.Sha256}";
            }
        }
        catch (JsonException) { return "Formato histórico no interpretable; revisar incidencia. Fuente conservada: " + action.Notes; }
        return action.Notes;
    }
    public async Task AuthorizeUrgencyAsync(ClaimsPrincipal user, Guid id, Guid revision, DocumentUrgencyPlan form, string password)
    {
        var a = await RequireAsync(user); if (!a.Approve) throw new UnauthorizedAccessException(); ValidateUrgency(form, Today);
        await using var db = await contexts.CreateDbContextAsync(); await DocumentControlSupport.ConfirmAsync(db, users, a.Actor.UserId, password);
        await using var tx = await db.Database.BeginTransactionAsync(); await PermissionsAsync(db, a.Actor.UserId, true);
        await UrgencyActorAsync(db, a.Actor.UserId);
        var p = await FindAsync(db, id, revision); if (p.Status != DocumentPublicationStatus.PREPARING) throw new DocumentWorkflowException("El plan urgente solo se autoriza o corrige antes de aprobar el contenido; después se conserva sin ampliar plazos.");
        var (d, v, previous) = await SourcesAsync(db, p); UnchangedBase(p, d, previous); await DocumentControlSupport.VerifyFileAsync(storage, v);
        var owner = await (from s in db.StaffProfiles join u in db.Users on s.UserId equals u.Id where s.Id == form.ResponsibleStaffId && s.IsActive && u.IsActive select new { s.Id, UserId = u.Id, u.FullName, u.UserName }).SingleOrDefaultAsync()
            ?? throw new DocumentWorkflowException("Seleccione responsable de regularización con perfil y cuenta activos.");
        // Use a detached copy: never trust or mutate caller-provided identity labels.
        var plan = JsonSerializer.Deserialize<DocumentUrgencyPlan>(JsonSerializer.Serialize(form))!;
        plan.ResponsibleUserId = owner.UserId; plan.ResponsibleName = string.IsNullOrWhiteSpace(owner.FullName) ? owner.UserName! : owner.FullName;
        p.UrgencyPlanJson = JsonSerializer.Serialize(plan); p.RevisionToken = Guid.NewGuid();
        Action(db, p, a.Actor, "AUTHORIZE_URGENT_PLAN", p.UrgencyPlanJson); await db.SaveChangesAsync(); await tx.CommitAsync();
    }
    public async Task RegularizeUrgencyAsync(ClaimsPrincipal user, Guid id, Guid revision, DocumentUrgencyClosure form, string password)
    {
        var a = await RequireAsync(user); if (!a.Approve) throw new UnauthorizedAccessException();
        Required(form.TrainingAndCommunication, "evidencia de comunicación y formación formalizada"); Required(form.IndexCopiesAndEffectiveness, "índice, copias y comprobación de eficacia"); Required(form.Conclusion, "conclusión y acciones"); DocumentReviewPolicy.Evidence(form.Evidence, "cierre de la urgencia");
        await using var db = await contexts.CreateDbContextAsync(); await DocumentControlSupport.ConfirmAsync(db, users, a.Actor.UserId, password); await using var tx = await db.Database.BeginTransactionAsync(); await PermissionsAsync(db, a.Actor.UserId, true);
        await DocumentControlSupport.PermissionAsync(db, a.Actor.UserId, "DocumentReviews", x => x.CanApprove); await UrgencyActorAsync(db, a.Actor.UserId);
        var p = await FindAsync(db, id, revision); var plan = Urgency(p) ?? throw new DocumentWorkflowException("No hay plan urgente que regularizar.");
        if (p.Status != DocumentPublicationStatus.PUBLISHED || p.RegularizedAt.HasValue) throw new DocumentWorkflowException("Solo se cierra una urgencia publicada y pendiente; no se reescribe un cierre anterior.");
        var d = await db.Documents.SingleAsync(d => d.Id == p.DocumentId); var v = await db.DocumentVersions.SingleAsync(v => v.Id == p.CandidateVersionId);
        if (form.EndedByWithdrawalOrReplacement)
        {
            if (!d.IsDeleted && d.Status == DocumentStatus.APPROVED && v.IsCurrent) throw new DocumentWorkflowException("La fuente sigue operativa. Retírela por su circuito o publique la sustituta antes de cerrar como retirada/sustituida.");
        }
        else
        {
            if (plan.ValidUntil.Date < Today || v.UrgentValidUntil != plan.ValidUntil.Date) throw new DocumentWorkflowException("La vigencia urgente venció o cambió. No se rehabilita ni amplía: tramite una sustituta o retirada y cierre con esa evidencia.");
            if (d.IsDeleted || d.Status != DocumentStatus.APPROVED || !v.IsCurrent || v.IsCandidate || v.EffectiveFrom != p.PublishedAt || v.ApprovalDate != p.ApprovedAt || v.ApprovedByUserId != p.ApprovedByUserId || d.NextReviewDue?.Date <= Today || d.NextReviewDue == null || p.CandidateFingerprint != DocumentReviewPolicy.Fingerprint(d, v, DocumentReviewKind.VERSION_APPROVAL, false)) throw new DocumentWorkflowException("La fuente publicada o su revisión ya no coinciden; no se regulariza otra versión silenciosamente.");
            if (await db.DocumentPublications.AnyAsync(x => x.DocumentId == d.Id && x.OpenSlot != null)) throw new DocumentWorkflowException("Resuelva la preparación sucesora abierta antes de regularizar para no cambiar sus condiciones de base.");
            await DocumentControlSupport.VerifyFileAsync(storage, v); await UrgencyOwnerAsync(db, plan); v.UrgentValidUntil = null;
        }
        p.RegularizedAt = UtcNow; p.RegularizedByUserId = a.Actor.UserId; p.RegularizedByName = a.Actor.Name; p.RegularizationJson = JsonSerializer.Serialize(form); p.RevisionToken = Guid.NewGuid();
        Action(db, p, a.Actor, form.EndedByWithdrawalOrReplacement ? "CLOSE_URGENT_WITHDRAWN_OR_REPLACED" : "REGULARIZE_URGENT_PUBLICATION", p.RegularizationJson); await db.SaveChangesAsync(); await tx.CommitAsync();
    }
    private static void ValidateUrgency(DocumentUrgencyPlan plan, DateTime today)
    {
        foreach (var pair in new[] { (plan.ReasonAndRisk,"motivo urgente y riesgo de esperar"), (plan.Scope,"alcance temporal y personal afectado"), (plan.SafetyAndCompetence,"seguridad, validez, competencia, autorización y supervisión"), (plan.EssentialCommunicationEvidence,"evidencia de instrucciones esenciales y comunicación"), (plan.PendingFormalities,"trámites documentales pendientes y plan de regularización") }) Required(pair.Item1, pair.Item2);
        if (!plan.EssentialSafetyConfirmed || plan.ResponsibleStaffId == Guid.Empty || plan.RegularizeBy.Date < today.Date || plan.ValidUntil.Date < plan.RegularizeBy.Date || plan.ValidUntil.Date > today.AddYears(2).Date) throw new DocumentWorkflowException("Confirme seguridad esencial, responsable activo y fechas: regularización no pasada, dentro de la vigencia temporal (límite técnico dos años, no plazo recomendado).");
    }
    private static async Task UrgencyOwnerAsync(QmsDbContext db, DocumentUrgencyPlan plan)
    {
        if (!await db.StaffProfiles.AnyAsync(s => s.Id == plan.ResponsibleStaffId && s.UserId == plan.ResponsibleUserId && s.IsActive) || !await db.Users.AnyAsync(u => u.Id == plan.ResponsibleUserId && u.IsActive)) throw new DocumentWorkflowException("El responsable urgente ya no tiene perfil/cuenta activos; resuelva el plan, sin sustituir su identidad silenciosamente.");
    }
    private static async Task UrgencyActorAsync(QmsDbContext db, Guid id)
    {
        if (!await db.StaffProfiles.AnyAsync(s => s.UserId == id && s.IsActive)) throw new DocumentWorkflowException("La autorización urgente y su cierre requieren perfil activo en Personal.");
    }
    public async Task<List<DocumentReaderOption>> UrgencyOwnersAsync(ClaimsPrincipal user)
    {
        var a = await RequireAsync(user); if (!a.Approve) throw new UnauthorizedAccessException(); await using var db = await contexts.CreateDbContextAsync();
        return await (from s in db.StaffProfiles join u in db.Users on s.UserId equals u.Id where s.IsActive && u.IsActive orderby u.FullName select new DocumentReaderOption(s.Id, u.FullName + " · " + s.PositionTitle)).ToListAsync();
    }
}

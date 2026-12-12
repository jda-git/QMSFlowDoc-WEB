using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using QMSFlowDoc.Application.Services.Documents;
using QMSFlowDoc.DocumentStorage;
using QMSFlowDoc.Domain.Entities;
using QMSFlowDoc.Domain.Identity;
using QMSFlowDoc.Infrastructure.Persistence;
using QMSFlowDoc.Infrastructure.Services.Documents;

namespace QMSFlowDoc.Web.Services;

public sealed record DocumentReviewAccess(ControlledRecordActor Actor, bool Create, bool Edit, bool Approve, bool Print, bool Annul);
public sealed record DocumentReviewOption(Guid Id, Guid DocumentId, string Label, DocumentStatus Status, bool IsCandidate = false);
public sealed class DocumentReviewService(IDbContextFactory<QmsDbContext> contexts, ControlledRecordAccessService authorization, UserManager<ApplicationUser> users, IDocumentStorageService storage)
{
    public async Task<DocumentReviewAccess?> AccessAsync(ClaimsPrincipal user)
    {
        var own = await authorization.GetAsync(user, "DocumentReviews"); var docs = await authorization.GetAsync(user, "Documents");
        if (own?.Permissions.CanRead != true || docs?.Permissions.CanRead != true) return null;
        return new(own, own.Permissions.CanCreate, own.Permissions.CanEdit, own.Permissions.CanApprove && docs.Permissions.CanApprove, own.Permissions.CanPrint && docs.Permissions.CanPrint, own.IsAdmin && own.Permissions.CanDelete);
    }
    private async Task<DocumentReviewAccess> RequireAsync(ClaimsPrincipal user) => await AccessAsync(user) ?? throw new UnauthorizedAccessException();
    public async Task<List<DocumentReviewRecord>> ListAsync(ClaimsPrincipal user)
    {
        await RequireAsync(user); await using var db = await contexts.CreateDbContextAsync();
        // Retain the review ledger after archival without making archived sources eligible for new decisions.
        return await db.DocumentReviewRecords.IgnoreQueryFilters().AsNoTracking().Include(r => r.Actions).OrderByDescending(r => r.CreatedAt).ToListAsync();
    }
    public async Task<List<DocumentReviewOption>> SourcesAsync(ClaimsPrincipal user)
    {
        await RequireAsync(user); await using var db = await contexts.CreateDbContextAsync();
        return await (from v in db.DocumentVersions.AsNoTracking() join d in db.Documents on v.DocumentId equals d.Id
            where (v.IsCurrent || v.IsCandidate && v.ApprovalDate == null) && v.MimeType == "application/pdf" && (d.Status == DocumentStatus.DRAFT || d.Status == DocumentStatus.REVIEW || d.Status == DocumentStatus.APPROVED)
            orderby d.DocCode select new DocumentReviewOption(v.Id, d.Id, d.DocCode + " · " + d.Title + " · v" + v.VersionLabel + (v.IsCandidate ? " · PREPARACIÓN, NO VIGENTE" : ""), v.IsCandidate ? DocumentStatus.DRAFT : d.Status, v.IsCandidate)).ToListAsync();
    }
    public async Task<DocumentReviewRecord> GetAsync(ClaimsPrincipal user, Guid id, bool export = false)
    {
        var a = await RequireAsync(user); if (export && !a.Print) throw new UnauthorizedAccessException(); await using var db = await contexts.CreateDbContextAsync();
        return await db.DocumentReviewRecords.IgnoreQueryFilters().AsNoTracking().Include(r => r.Actions).SingleOrDefaultAsync(r => r.Id == id) ?? throw new DocumentWorkflowException("No se encontró el registro.");
    }
    public async Task<Guid?> ReadyTokenAsync(ClaimsPrincipal user, Guid versionId)
    {
        await RequireAsync(user); await using var db = await contexts.CreateDbContextAsync();
        return await db.DocumentReviewRecords.IgnoreQueryFilters().AsNoTracking().Where(r => r.DocumentVersionId == versionId && r.Kind == DocumentReviewKind.VERSION_APPROVAL && r.Status == DocumentReviewStatus.READY_FOR_APPROVAL).Select(r => (Guid?)r.RevisionToken).SingleOrDefaultAsync();
    }
    public async Task<Guid> SaveAsync(ClaimsPrincipal user, Guid id, Guid revision, Guid versionId, DocumentReviewKind kind, DocumentReviewForm input)
    {
        var a = await RequireAsync(user); if (!(id == Guid.Empty ? a.Create : a.Edit)) throw new UnauthorizedAccessException();
        var form = Clone(input); DocumentReviewPolicy.Limits(form); DocumentReviewPolicy.Required(form.Reason, "motivo del alta o edición", 6000);
        await using var db = await contexts.CreateDbContextAsync(); var (d, v) = await SourceAsync(db, versionId); DocumentReviewPolicy.Source(d, v, kind);
        var r = id == Guid.Empty ? new DocumentReviewRecord { Id = Guid.NewGuid(), DocumentId = d.Id, DocumentVersionId = v.Id, Kind = kind, CreatedByUserId = a.Actor.UserId, CreatedByName = a.Actor.Name } : await FindAsync(db, id, revision);
        if (r.Status != DocumentReviewStatus.DRAFT) throw new DocumentWorkflowException("La revisión confirmada no se sobrescribe: devuélvala a borrador con motivo si aún no está completada.");
        if (id != Guid.Empty && (r.CreatedByUserId != a.Actor.UserId && !a.Approve)) throw new UnauthorizedAccessException();
        if (r.DocumentVersionId != versionId || r.Kind != kind) throw new DocumentWorkflowException("No cambie la versión ni la finalidad de un expediente existente. Cierre el erróneo y cree otro.");
        if (id == Guid.Empty)
        {
            if (await db.DocumentReviewRecords.IgnoreQueryFilters().AnyAsync(x => x.DocumentVersionId == versionId && x.OpenSlot != null)) throw new DocumentWorkflowException("Ya existe un control abierto de esta versión; continúe o finalice ese registro antes de crear otro.");
            r.RecordNumber = "RD-" + DateTime.UtcNow.ToString("yyyyMMdd") + "-" + r.Id.ToString("N")[..12].ToUpperInvariant(); db.DocumentReviewRecords.Add(r);
        }
        r.FormJson = JsonSerializer.Serialize(form); r.SourceFingerprint = DocumentReviewPolicy.Fingerprint(d, v, kind); r.SourceSnapshot = DocumentReviewPolicy.Snapshot(d, v); r.PreviousReviewDue = d.NextReviewDue; r.RevisionToken = Guid.NewGuid();
        DocumentControlSupport.Action(db, r, a.Actor.UserId, a.Actor.Name, id == Guid.Empty ? "CREATE" : "EDIT", form.Reason); await db.SaveChangesAsync(); return r.Id;
    }
    public async Task TechnicalAsync(ClaimsPrincipal user, Guid id, Guid revision, string notes, string password)
    {
        var a = await RequireAsync(user); if (!a.Edit) throw new UnauthorizedAccessException(); DocumentReviewPolicy.Required(notes, "dictamen técnico", 4000);
        await using var db = await contexts.CreateDbContextAsync(); await DocumentControlSupport.ConfirmAsync(db, users, a.Actor.UserId, password);
        await using var transaction = await db.Database.BeginTransactionAsync(); var r = await FindAsync(db, id, revision);
        if (r.Status != DocumentReviewStatus.DRAFT) throw new DocumentWorkflowException("La revisión técnica solo se confirma desde borrador.");
        await DocumentControlSupport.PermissionAsync(db, a.Actor.UserId, "DocumentReviews", p => p.CanEdit);
        await DocumentControlSupport.PermissionAsync(db, a.Actor.UserId, "Documents", p => p.CanRead);
        await ActiveStaffAsync(db, a.Actor.UserId); var (d, v) = await SourceAsync(db, r.DocumentVersionId); DocumentReviewPolicy.Unchanged(r, d, v); DocumentReviewPolicy.Validate(r, v); await DocumentControlSupport.VerifyFileAsync(storage, v);
        r.Status = DocumentReviewStatus.TECHNICALLY_REVIEWED; r.TechnicalReviewerUserId = a.Actor.UserId; r.TechnicalReviewerName = a.Actor.Name; r.TechnicalReviewedAt = DateTime.UtcNow; r.RevisionToken = Guid.NewGuid();
        DocumentControlSupport.Action(db, r, a.Actor.UserId, a.Actor.Name, "TECHNICAL_REVIEW", notes.Trim()); await db.SaveChangesAsync(); await transaction.CommitAsync();
    }
    public async Task QualityAsync(ClaimsPrincipal user, Guid id, Guid revision, string notes, string password)
    {
        var a = await RequireAsync(user); if (!a.Approve) throw new UnauthorizedAccessException(); DocumentReviewPolicy.Required(notes, "dictamen de calidad", 4000);
        await using var db = await contexts.CreateDbContextAsync(); await DocumentControlSupport.ConfirmAsync(db, users, a.Actor.UserId, password);
        await using var transaction = await db.Database.BeginTransactionAsync(); var r = await FindAsync(db, id, revision);
        if (r.Status != DocumentReviewStatus.TECHNICALLY_REVIEWED || !r.TechnicalReviewerUserId.HasValue) throw new DocumentWorkflowException("Confirme antes la revisión técnica identificada.");
        await DocumentControlSupport.PermissionAsync(db, a.Actor.UserId, "DocumentReviews", p => p.CanApprove);
        await DocumentControlSupport.PermissionAsync(db, a.Actor.UserId, "Documents", p => p.CanApprove);
        await ActiveStaffAsync(db, a.Actor.UserId); var (d, v) = await SourceAsync(db, r.DocumentVersionId); DocumentReviewPolicy.Unchanged(r, d, v); DocumentReviewPolicy.Validate(r, v); await DocumentControlSupport.VerifyFileAsync(storage, v);
        r.QualityReviewerUserId = a.Actor.UserId; r.QualityReviewerName = a.Actor.Name; r.QualityReviewedAt = DateTime.UtcNow; r.RevisionToken = Guid.NewGuid();
        if (r.Kind == DocumentReviewKind.PERIODIC_NO_CHANGE)
        {
            d.NextReviewDue = DocumentReviewPolicy.Form(r).NextReviewOn.Date; d.UpdatedAt = DateTime.UtcNow;
            r.Status = DocumentReviewStatus.COMPLETED; r.OpenSlot = null; r.CompletedAt = DateTime.UtcNow; r.CompletedByUserId = a.Actor.UserId; r.CompletedByName = a.Actor.Name; r.CompletionNotes = notes.Trim();
            DocumentControlSupport.Audit(db, a.Actor.UserId, a.Actor.Name, "REVIEW_NO_CHANGE", nameof(Document), d.Id, notes.Trim());
        }
        else r.Status = DocumentReviewStatus.READY_FOR_APPROVAL;
        DocumentControlSupport.Action(db, r, a.Actor.UserId, a.Actor.Name, r.Kind == DocumentReviewKind.PERIODIC_NO_CHANGE ? "CONFIRM_NO_CHANGE" : "QUALITY_REVIEW", notes.Trim()); await db.SaveChangesAsync(); await transaction.CommitAsync();
    }
    public async Task ReturnToDraftAsync(ClaimsPrincipal user, Guid id, Guid revision, string notes, string password)
    {
        var a = await RequireAsync(user); if (!a.Approve) throw new UnauthorizedAccessException(); DocumentReviewPolicy.Required(notes, "motivo de devolución", 4000);
        await using var db = await contexts.CreateDbContextAsync(); await DocumentControlSupport.ConfirmAsync(db, users, a.Actor.UserId, password);
        var r = await FindAsync(db, id, revision); if (r.Status is not (DocumentReviewStatus.TECHNICALLY_REVIEWED or DocumentReviewStatus.READY_FOR_APPROVAL)) throw new DocumentWorkflowException("Solo se devuelve un expediente revisado pero no completado.");
        r.Status = DocumentReviewStatus.DRAFT; r.TechnicalReviewerUserId = r.QualityReviewerUserId = null; r.TechnicalReviewerName = r.QualityReviewerName = null; r.TechnicalReviewedAt = r.QualityReviewedAt = null; r.RevisionToken = Guid.NewGuid();
        DocumentControlSupport.Action(db, r, a.Actor.UserId, a.Actor.Name, "RETURN_DRAFT", notes.Trim()); await db.SaveChangesAsync();
    }
    public async Task EndAsync(ClaimsPrincipal user, Guid id, Guid revision, bool annul, string notes, string password)
    {
        var a = await RequireAsync(user); if (annul ? !a.Annul : !a.Approve) throw new UnauthorizedAccessException(); DocumentReviewPolicy.Required(notes, "motivo y acciones necesarias", 4000);
        await using var db = await contexts.CreateDbContextAsync(); await DocumentControlSupport.ConfirmAsync(db, users, a.Actor.UserId, password);
        var r = await FindAsync(db, id, revision); if (r.Status is DocumentReviewStatus.COMPLETED or DocumentReviewStatus.ANNULLED or DocumentReviewStatus.REJECTED || annul && r.Status != DocumentReviewStatus.DRAFT) throw new DocumentWorkflowException("El expediente no admite esa finalización; las decisiones completadas no se borran ni anulan retrospectivamente.");
        r.Status = annul ? DocumentReviewStatus.ANNULLED : DocumentReviewStatus.REJECTED; r.OpenSlot = null; r.CompletedAt = DateTime.UtcNow; r.CompletedByUserId = a.Actor.UserId; r.CompletedByName = a.Actor.Name; r.CompletionNotes = notes.Trim(); r.RevisionToken = Guid.NewGuid();
        DocumentControlSupport.Action(db, r, a.Actor.UserId, a.Actor.Name, annul ? "ANNUL" : "REJECT", notes.Trim()); await db.SaveChangesAsync();
    }
    public async Task LogExportAsync(ClaimsPrincipal user, Guid? id, byte[] content)
    {
        var a = await RequireAsync(user); if (!a.Print) throw new UnauthorizedAccessException(); await using var db = await contexts.CreateDbContextAsync();
        if (id.HasValue && !await db.DocumentReviewRecords.IgnoreQueryFilters().AnyAsync(r => r.Id == id)) throw new DocumentWorkflowException("No existe el registro.");
        DocumentControlSupport.Audit(db, a.Actor.UserId, a.Actor.Name, "PRINT", nameof(DocumentReviewRecord), id ?? Guid.Empty, "PDF de seguimiento; SHA-256 " + Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(content))); await db.SaveChangesAsync();
    }
    public async Task<string> LaboratoryAsync() { await using var db = await contexts.CreateDbContextAsync(); return await db.SystemSettings.Where(s => s.Key == "LaboratoryName").Select(s => s.Value).FirstOrDefaultAsync() ?? "QMSFlowDoc"; }
    private static async Task<(Document, DocumentVersion)> SourceAsync(QmsDbContext db, Guid id)
    {
        var v = await db.DocumentVersions.SingleOrDefaultAsync(v => v.Id == id) ?? throw new DocumentWorkflowException("No existe la versión.");
        var d = await db.Documents.SingleOrDefaultAsync(d => d.Id == v.DocumentId) ?? throw new DocumentWorkflowException("No existe el documento activo."); return (d, v);
    }
    private static async Task<DocumentReviewRecord> FindAsync(QmsDbContext db, Guid id, Guid revision) { var r = await db.DocumentReviewRecords.IgnoreQueryFilters().SingleOrDefaultAsync(r => r.Id == id) ?? throw new DocumentWorkflowException("No se encontró el registro."); if (r.RevisionToken != revision) throw new DbUpdateConcurrencyException(); return r; }
    private static async Task ActiveStaffAsync(QmsDbContext db, Guid id) { if (!await db.StaffProfiles.AnyAsync(s => s.UserId == id && s.IsActive)) throw new DocumentWorkflowException("El revisor debe tener perfil activo vinculado en Personal, además de permisos vigentes."); }
    private static DocumentReviewForm Clone(DocumentReviewForm p) => DocumentReviewPolicy.Form(new() { FormJson = JsonSerializer.Serialize(p) });
    public static string Kind(DocumentReviewKind k) => k == DocumentReviewKind.VERSION_APPROVAL ? "Control previo de versión" : "Revisión periódica sin cambios";
    public static string Status(DocumentReviewStatus s) => s switch { DocumentReviewStatus.DRAFT => "Borrador", DocumentReviewStatus.TECHNICALLY_REVIEWED => "Revisión técnica confirmada", DocumentReviewStatus.READY_FOR_APPROVAL => "Calidad conforme; pendiente de aprobación de la versión", DocumentReviewStatus.COMPLETED => "Completado", DocumentReviewStatus.REJECTED => "No conforme / rechazado; requiere acciones", _ => "Borrador anulado" };
    public static string Check(DocumentReviewCheck k) => k switch { DocumentReviewCheck.IDENTITY => "Identificación: código, título, versión, fechas y responsables", DocumentReviewCheck.SCOPE_NO_DUPLICATION => "Objeto y alcance claros, sin duplicar otro PNT", DocumentReviewCheck.RESPONSIBILITIES => "Responsabilidades acordes a organización real", DocumentReviewCheck.PRACTICAL_APPLICABILITY => "Contenido técnicamente correcto y práctica real aplicable", DocumentReviewCheck.RECORDS_AND_REPOSITORIES => "Registros generados y ubicación de archivo identificados", DocumentReviewCheck.CROSS_REFERENCES => "Referencias cruzadas y fuentes comprobadas", DocumentReviewCheck.TRAINING_ASSESSMENT => "Necesidad de lectura/formación evaluada y resuelta", DocumentReviewCheck.TECHNICAL_IMPACT => "Impacto en paneles, reactivos, equipos, software o LIS evaluado", _ => "Condiciones de entrada en vigor, comunicación, índice y retirada comprobadas" };
    public static string Outcome(DocumentReviewOutcome k) => k switch { DocumentReviewOutcome.NOT_CHECKED => "Pendiente", DocumentReviewOutcome.PASS => "Sí / conforme", DocumentReviewOutcome.FAIL => "No / no conforme", _ => "No aplica (justificar)" };
}

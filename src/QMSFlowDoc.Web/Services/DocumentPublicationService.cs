using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using PdfSharp.Pdf.IO;
using QMSFlowDoc.Application.Services.Documents;
using QMSFlowDoc.DocumentStorage;
using QMSFlowDoc.Domain.Entities;
using QMSFlowDoc.Domain.Identity;
using QMSFlowDoc.Infrastructure.Persistence;
using QMSFlowDoc.Infrastructure.Services.Documents;

namespace QMSFlowDoc.Web.Services;

public sealed record DocumentPublicationAccess(ControlledRecordActor Actor, bool Create, bool Approve, bool Print);
public sealed partial class DocumentPublicationService(IDbContextFactory<QmsDbContext> contexts, ControlledRecordAccessService access, UserManager<ApplicationUser> users, IDocumentStorageService storage, TimeProvider? timeProvider = null)
{
    private DateTime Today => (timeProvider ?? TimeProvider.System).GetLocalNow().Date;
    private DateTime UtcNow => (timeProvider ?? TimeProvider.System).GetUtcNow().UtcDateTime;
    public async Task<DocumentPublicationAccess?> AccessAsync(ClaimsPrincipal user)
    {
        var a = await access.GetAsync(user, "DocumentPublications"); var d = await access.GetAsync(user, "Documents");
        if (a?.Permissions.CanRead != true || d?.Permissions.CanRead != true) return null;
        return new(a, a.Permissions.CanCreate && d.Permissions.CanEdit, a.Permissions.CanApprove && d.Permissions.CanApprove, a.Permissions.CanPrint && d.Permissions.CanPrint);
    }
    private async Task<DocumentPublicationAccess> RequireAsync(ClaimsPrincipal u) => await AccessAsync(u) ?? throw new UnauthorizedAccessException();
    public async Task<List<DocumentPublication>> ListAsync(ClaimsPrincipal u) { await RequireAsync(u); await using var db = await contexts.CreateDbContextAsync(); return await db.DocumentPublications.AsNoTracking().Include(p => p.Actions).OrderByDescending(p => p.CreatedAt).ToListAsync(); }
    public async Task<DocumentPublication> GetAsync(ClaimsPrincipal u, Guid id, bool export = false)
    { var a = await RequireAsync(u); if (export && !a.Print) throw new UnauthorizedAccessException(); return (await ListAsync(u)).SingleOrDefault(p => p.Id == id) ?? throw new DocumentWorkflowException("No se encontró el expediente de publicación."); }
    public async Task<List<DocumentReviewOption>> SourcesAsync(ClaimsPrincipal u)
    {
        await RequireAsync(u); await using var db = await contexts.CreateDbContextAsync();
        return await (from d in db.Documents join v in db.DocumentVersions on d.Id equals v.DocumentId where d.Status == DocumentStatus.APPROVED && v.IsCurrent && v.ApprovalDate != null && v.EffectiveFrom != null && v.EffectiveFrom <= DateTime.UtcNow orderby d.DocCode select new DocumentReviewOption(v.Id, d.Id, d.DocCode + " · " + d.Title + " · v" + v.VersionLabel, d.Status, false)).ToListAsync();
    }
    public async Task<Guid> PrepareAsync(ClaimsPrincipal user, Guid baseVersionId, string versionLabel, string instructions, byte[] bytes, string filename)
    {
        var a = await RequireAsync(user); if (!a.Create) throw new UnauthorizedAccessException(); Required(instructions, "motivo, cambios y alcance");
        if (bytes.Length is < 5 or > 30_000_000 || !Path.GetExtension(filename).Equals(".pdf", StringComparison.OrdinalIgnoreCase) || !bytes.AsSpan(0, 5).SequenceEqual("%PDF-"u8)) throw new DocumentWorkflowException("Seleccione un PDF válido de hasta 30 MB.");
        try { using var parsed = PdfReader.Open(new MemoryStream(bytes), PdfDocumentOpenMode.Import); if (parsed.PageCount == 0) throw new InvalidOperationException(); }
        catch (Exception) { throw new DocumentWorkflowException("No se puede abrir el PDF; compruebe el archivo y que no necesite contraseña."); }
        var parts = versionLabel.Trim().Split('.'); if (parts.Length != 2 || !int.TryParse(parts[0], out var major) || !int.TryParse(parts[1], out var minor) || major < 1 || minor < 0) throw new DocumentWorkflowException("Use una edición numérica mayor.menor, por ejemplo 2.0.");
        var label = $"{major}.{minor}"; DocumentStorageResult? saved = null;
        await using var db = await contexts.CreateDbContextAsync(); await using var tx = await db.Database.BeginTransactionAsync();
        try
        {
            await PermissionsAsync(db, a.Actor.UserId, false); var current = await db.DocumentVersions.SingleOrDefaultAsync(v => v.Id == baseVersionId) ?? throw new DocumentWorkflowException("No existe la versión base."); var d = await db.Documents.SingleAsync(d => d.Id == current.DocumentId); BaseEligible(d, current);
            if (major < current.VersionMajor || major == current.VersionMajor && minor <= current.VersionMinor || await db.DocumentVersions.AnyAsync(v => v.DocumentId == d.Id && v.VersionLabel == label)) throw new DocumentWorkflowException("La edición debe ser posterior a la vigente y no existir ya, incluso si se canceló una preparación anterior.");
            if (await db.DocumentPublications.AnyAsync(p => p.DocumentId == d.Id && p.OpenSlot != null)) throw new DocumentWorkflowException("Ya existe una sucesora abierta de este documento.");
            await DocumentControlSupport.VerifyFileAsync(storage, current); using var stream = new MemoryStream(bytes); saved = await storage.SaveFileAsync(stream, Path.GetFileName(filename), "Documentos/Preparacion");
            var v = new DocumentVersion { Id = Guid.NewGuid(), DocumentId = d.Id, VersionMajor = major, VersionMinor = minor, VersionLabel = label, ChangeSummary = instructions.Trim(), CreatedByUserId = a.Actor.UserId, LocalFilePath = saved.RelativePath, FileName = Path.GetFileName(filename), MimeType = "application/pdf", Sha256 = saved.Sha256Hash, IsCurrent = false, IsCandidate = true };
            db.DocumentVersions.Add(v); var p = new DocumentPublication { Id = Guid.NewGuid(), DocumentId = d.Id, BaseVersionId = current.Id, CandidateVersionId = v.Id, BaseFingerprint = BaseFingerprint(d, current), BaseSnapshot = DocumentReviewPolicy.Snapshot(d, current), CandidateSnapshot = DocumentReviewPolicy.Snapshot(d, v), Instructions = instructions.Trim(), CreatedByUserId = a.Actor.UserId, CreatedByName = a.Actor.Name };
            p.RecordNumber = "PUB-" + DateTime.UtcNow.ToString("yyyyMMdd") + "-" + p.Id.ToString("N")[..12].ToUpperInvariant(); db.DocumentPublications.Add(p); Action(db, p, a.Actor, "PREPARE_SUCCESSOR", instructions);
            await db.SaveChangesAsync(); await tx.CommitAsync(); return p.Id;
        }
        catch { await tx.RollbackAsync(); if (saved != null) await storage.ArchiveFileAsync(saved.RelativePath); throw; }
    }
    public async Task<List<DocumentReviewOption>> InitialSourcesAsync(ClaimsPrincipal user)
    {
        await RequireAsync(user); await using var db = await contexts.CreateDbContextAsync();
        return await (from d in db.Documents join v in db.DocumentVersions on d.Id equals v.DocumentId
            where (d.Status == DocumentStatus.DRAFT || d.Status == DocumentStatus.REVIEW) && v.IsCurrent && !v.IsCandidate && v.ApprovalDate == null && v.ApprovedByUserId == null && v.EffectiveFrom == null && v.MimeType == "application/pdf" && !db.DocumentPublications.Any(p => p.CandidateVersionId == v.Id)
            orderby d.DocCode select new DocumentReviewOption(v.Id, d.Id, d.DocCode + " · " + d.Title + " · v" + v.VersionLabel + " · INICIAL NO VIGENTE", d.Status, false)).ToListAsync();
    }
    public async Task<Guid> PrepareInitialAsync(ClaimsPrincipal user, Guid versionId, string instructions)
    {
        var a = await RequireAsync(user); if (!a.Create) throw new UnauthorizedAccessException(); Required(instructions, "motivo y condiciones de publicación inicial");
        await using var db = await contexts.CreateDbContextAsync(); await using var tx = await db.Database.BeginTransactionAsync(); await PermissionsAsync(db, a.Actor.UserId, false);
        var v = await db.DocumentVersions.SingleOrDefaultAsync(v => v.Id == versionId) ?? throw new DocumentWorkflowException("No existe la versión inicial seleccionada."); var d = await db.Documents.SingleAsync(d => d.Id == v.DocumentId);
        if (d.Status is not (DocumentStatus.DRAFT or DocumentStatus.REVIEW) || !v.IsCurrent || v.IsCandidate || v.ApprovalDate != null || v.ApprovedByUserId != null || v.EffectiveFrom != null || !v.CreatedByUserId.HasValue || v.MimeType != "application/pdf" || string.IsNullOrWhiteSpace(v.LocalFilePath)) throw new DocumentWorkflowException("Seleccione un PDF inicial actual, sin aprobar ni entrar en vigor, con autoría identificada y documento en borrador/revisión.");
        if (await db.DocumentVersions.CountAsync(x => x.DocumentId == d.Id && x.IsCurrent) != 1 || await db.DocumentVersions.AnyAsync(x => x.DocumentId == d.Id && x.Id != v.Id && x.VersionLabel == v.VersionLabel)) throw new DocumentWorkflowException("La versión inicial debe ser única y su edición no estar duplicada.");
        await CheckInitialHistoryAsync(db, d.Id, v.Id);
        if (await db.DocumentPublications.AnyAsync(p => p.DocumentId == d.Id && p.OpenSlot != null)) throw new DocumentWorkflowException("Ya existe una publicación abierta de este documento.");
        if (await db.DocumentPublications.AnyAsync(p => p.CandidateVersionId == v.Id)) throw new DocumentWorkflowException("Esta versión ya tuvo un expediente de publicación. Si necesita otra preparación diferida, cargue otra edición identificada; no se reutiliza el expediente anterior.");
        if (await db.DocumentReviewRecords.IgnoreQueryFilters().AnyAsync(r => r.DocumentVersionId == v.Id && r.OpenSlot != null)) throw new DocumentWorkflowException("Ya hay un control previo abierto. Finalícelo con motivo antes de preparar la publicación inicial; no se alteran sus fuentes ni dictámenes silenciosamente.");
        await DocumentControlSupport.VerifyFileAsync(storage, v);
        v.IsCurrent = false; v.IsCandidate = true;
        var p = new DocumentPublication { Id = Guid.NewGuid(), DocumentId = d.Id, BaseVersionId = null, CandidateVersionId = v.Id,
            BaseFingerprint = DocumentReviewPolicy.Fingerprint(d, v, DocumentReviewKind.VERSION_APPROVAL), BaseSnapshot = "PUBLICACIÓN INICIAL: no existe versión operativa anterior. El documento no estará vigente hasta la activación final.", CandidateSnapshot = DocumentReviewPolicy.Snapshot(d, v), Instructions = instructions.Trim(), CreatedByUserId = a.Actor.UserId, CreatedByName = a.Actor.Name };
        p.RecordNumber = "PUB-" + DateTime.UtcNow.ToString("yyyyMMdd") + "-" + p.Id.ToString("N")[..12].ToUpperInvariant(); db.DocumentPublications.Add(p); Action(db, p, a.Actor, "PREPARE_INITIAL_PUBLICATION", instructions);
        await db.SaveChangesAsync(); await tx.CommitAsync(); return p.Id;
    }
    public async Task ApproveAsync(ClaimsPrincipal user, Guid id, Guid revision, Guid expectedControlRevision, DateTime plannedOn, IReadOnlyList<Guid> staffIds, string notes, string password)
    {
        var a = await RequireAsync(user); if (!a.Approve) throw new UnauthorizedAccessException(); Required(notes, "condiciones de implantación y justificación del personal seleccionado (o de no exigir lectura nominal)");
        if (plannedOn.Date < Today || plannedOn.Date > Today.AddYears(2) || staffIds.Count > 200 || staffIds.Distinct().Count() != staffIds.Count) throw new DocumentWorkflowException("Fije fecha prevista no pasada, hasta dos años, y hasta 200 perfiles distintos.");
        await using var db = await contexts.CreateDbContextAsync(); await DocumentControlSupport.ConfirmAsync(db, users, a.Actor.UserId, password); await using var tx = await db.Database.BeginTransactionAsync(); await PermissionsAsync(db, a.Actor.UserId, true);
        await DocumentControlSupport.PermissionAsync(db, a.Actor.UserId, "DocumentReviews", p => p.CanApprove);
        var p = await FindAsync(db, id, revision); if (p.Status != DocumentPublicationStatus.PREPARING) throw new DocumentWorkflowException("Solo se aprueba una preparación aún no decidida.");
        var urgency = Urgency(p);
        if (urgency == null && plannedOn.Date <= Today) throw new DocumentWorkflowException("La vía ordinaria requiere fecha posterior a hoy. Para publicar hoy debe autorizar primero una urgencia con seguridad y regularización documentadas.");
        if (urgency != null) { ValidateUrgency(urgency, Today); await UrgencyOwnerAsync(db, urgency); if (plannedOn.Date > urgency.RegularizeBy.Date || plannedOn.Date > urgency.ValidUntil.Date) throw new DocumentWorkflowException("La publicación prevista debe estar dentro de la vigencia y plazo de regularización urgentes."); }
        var (d, v, previous) = await SourcesAsync(db, p); UnchangedBase(p, d, previous);
        if (!v.IsCandidate || v.IsCurrent || v.ApprovalDate != null || v.CreatedByUserId == a.Actor.UserId || !v.CreatedByUserId.HasValue) throw new DocumentWorkflowException("La sucesora debe estar sin aprobar y con autor de carga identificado, distinto del aprobador.");
        var control = await db.DocumentReviewRecords.IgnoreQueryFilters().SingleOrDefaultAsync(r => r.DocumentVersionId == v.Id && r.Kind == DocumentReviewKind.VERSION_APPROVAL && r.Status == DocumentReviewStatus.READY_FOR_APPROVAL) ?? throw new DocumentWorkflowException("Complete antes las revisiones técnica y de Calidad de la versión candidata.");
        if (control.RevisionToken != expectedControlRevision || control.TechnicalReviewerUserId == null || control.QualityReviewerUserId == null) throw new DocumentWorkflowException("El control previo cambió o está incompleto; vuelva a consultarlo.");
        DocumentReviewPolicy.Unchanged(control, d, v); DocumentReviewPolicy.Validate(control, v); var form = DocumentReviewPolicy.Form(control);
        if (form.NominalReadingPlanned && staffIds.Count == 0) throw new DocumentWorkflowException("El control previo exige lectura nominal antes de publicar. Debe fijar al menos un lector afectado; no se elimina esa condición al aprobar.");
        if (form.NextReviewOn.Date <= plannedOn.Date) throw new DocumentWorkflowException("La revisión prevista debe ser posterior a la fecha de implantación planificada.");
        await DocumentControlSupport.VerifyFileAsync(storage, v); if (previous != null) await DocumentControlSupport.VerifyFileAsync(storage, previous);
        var readers = await (from s in db.StaffProfiles join u in db.Users on s.UserId equals u.Id where staffIds.Contains(s.Id) && s.IsActive && u.IsActive select new { Staff = s, User = u }).ToListAsync();
        if (readers.Count != staffIds.Count || readers.Select(r => r.User.Id).Distinct().Count() != readers.Count) throw new DocumentWorkflowException("Los lectores deben tener perfiles únicos y cuentas activas.");
        if (readers.Count > 0) await DocumentControlSupport.PermissionAsync(db, a.Actor.UserId, "DocumentReadings", x => x.CanCreate && x.CanEdit);
        var now = UtcNow; v.ApprovedByUserId = a.Actor.UserId; v.ApprovalDate = now; // EffectiveFrom remains null until actual controlled publication.
        p.Status = DocumentPublicationStatus.APPROVED_PENDING; p.ApprovedByUserId = a.Actor.UserId; p.ApprovedByName = a.Actor.Name; p.ApprovedAt = now; p.PlannedEffectiveOn = plannedOn.Date; p.NextReviewOn = form.NextReviewOn.Date; p.RevisionToken = Guid.NewGuid(); p.CandidateFingerprint = DocumentReviewPolicy.Fingerprint(d, v, DocumentReviewKind.VERSION_APPROVAL); p.CandidateSnapshot = DocumentReviewPolicy.Snapshot(d, v);
        p.RequiredReadersJson = JsonSerializer.Serialize(readers.Select(r => new PublicationReader(r.Staff.Id, r.User.Id, DocumentControlSupport.Name(r.User))));
        foreach (var reader in readers) DocumentReadingService.AddPreparationReading(db, p, d, v, reader.Staff, reader.User, a.Actor, notes);
        control.Status = DocumentReviewStatus.COMPLETED; control.OpenSlot = null; control.CompletedAt = now; control.CompletedByUserId = a.Actor.UserId; control.CompletedByName = a.Actor.Name; control.CompletionNotes = "Aprobada, NO VIGENTE, pendiente de publicación controlada. " + notes.Trim(); control.RevisionToken = Guid.NewGuid();
        DocumentControlSupport.Action(db, control, a.Actor.UserId, a.Actor.Name, "APPROVE_PENDING_PUBLICATION", notes.Trim()); Action(db, p, a.Actor, "APPROVE_PENDING_PUBLICATION", notes); await db.SaveChangesAsync(); await tx.CommitAsync();
    }
    public async Task PublishAsync(ClaimsPrincipal user, Guid id, Guid revision, string evidence, string password, bool readinessConfirmed)
    {
        var a = await RequireAsync(user); if (!a.Approve) throw new UnauthorizedAccessException(); Required(evidence, "evidencia de comunicación, índice, adaptación, formación y plan/constancia de retirada de copias");
        if (!readinessConfirmed) throw new DocumentWorkflowException("Confirme expresamente que las condiciones de implantación segura están resueltas.");
        await using var db = await contexts.CreateDbContextAsync(); await DocumentControlSupport.ConfirmAsync(db, users, a.Actor.UserId, password); await using var tx = await db.Database.BeginTransactionAsync(); await PermissionsAsync(db, a.Actor.UserId, true);
        var p = await FindAsync(db, id, revision); if (p.Status != DocumentPublicationStatus.APPROVED_PENDING || !p.PlannedEffectiveOn.HasValue || p.PlannedEffectiveOn.Value.Date > Today || p.NextReviewOn == null || p.NextReviewOn.Value.Date <= Today) throw new DocumentWorkflowException("La publicación requiere aprobación pendiente, fecha prevista alcanzada y próxima revisión aún futura.");
        var urgency = Urgency(p); if (urgency != null) { ValidateUrgency(urgency, Today); await UrgencyOwnerAsync(db, urgency); }
        var (d, v, previous) = await SourcesAsync(db, p); UnchangedBase(p, d, previous);
        if (!v.IsCandidate || v.IsCurrent || v.EffectiveFrom.HasValue || v.ApprovedByUserId != p.ApprovedByUserId || v.ApprovalDate != p.ApprovedAt || p.CandidateFingerprint != DocumentReviewPolicy.Fingerprint(d, v, DocumentReviewKind.VERSION_APPROVAL)) throw new DocumentWorkflowException("La sucesora aprobada ha cambiado o perdió su aprobación; no se publica.");
        var readers = Readers(p); var assignments = await db.DocumentReadingAssignments.IgnoreQueryFilters().Where(r => r.PreparationPublicationId == p.Id).ToListAsync();
        foreach (var reader in readers)
        {
            if (!await db.StaffProfiles.AnyAsync(s => s.Id == reader.StaffProfileId && s.UserId == reader.UserId && s.IsActive) || !await db.Users.AnyAsync(u => u.Id == reader.UserId && u.IsActive) || !assignments.Any(r => r.ReaderUserId == reader.UserId && r.StaffProfileId == reader.StaffProfileId && r.DocumentVersionId == v.Id && r.Status == DocumentReadingStatus.ACKNOWLEDGED && r.AcknowledgedAt.HasValue)) throw new DocumentWorkflowException("Faltan lecturas personales del alcance aprobado o hay destinatarios inactivos/consultas sin resolver. No se excluyen silenciosamente.");
        }
        await DocumentControlSupport.VerifyFileAsync(storage, v); if (previous != null) await DocumentControlSupport.VerifyFileAsync(storage, previous);
        var now = UtcNow; if (previous != null) previous.IsCurrent = false; v.IsCurrent = true; v.IsCandidate = false; v.EffectiveFrom = now; v.UrgentValidUntil = urgency?.ValidUntil.Date; d.Status = DocumentStatus.APPROVED; d.NextReviewDue = p.NextReviewOn; d.UpdatedAt = now;
        p.Status = DocumentPublicationStatus.PUBLISHED; p.OpenSlot = null; p.PublishedAt = now; p.PublishedByUserId = a.Actor.UserId; p.PublishedByName = a.Actor.Name; p.PublicationEvidence = evidence.Trim(); p.RevisionToken = Guid.NewGuid();
        Action(db, p, a.Actor, p.BaseVersionId.HasValue ? "PUBLISH_SUCCESSOR" : "PUBLISH_INITIAL_VERSION", evidence); DocumentControlSupport.Audit(db, a.Actor.UserId, a.Actor.Name, "EFFECTIVE_VERSION", nameof(DocumentVersion), v.Id, evidence); await db.SaveChangesAsync(); await tx.CommitAsync();
    }
    public async Task CancelAsync(ClaimsPrincipal user, Guid id, Guid revision, string reason, string password)
    {
        var a = await RequireAsync(user); if (!a.Approve) throw new UnauthorizedAccessException(); Required(reason, "motivo de cancelación y acciones"); await using var db = await contexts.CreateDbContextAsync(); await DocumentControlSupport.ConfirmAsync(db, users, a.Actor.UserId, password); await using var tx = await db.Database.BeginTransactionAsync(); await PermissionsAsync(db, a.Actor.UserId, true);
        var p = await FindAsync(db, id, revision); if (p.Status is DocumentPublicationStatus.PUBLISHED or DocumentPublicationStatus.CANCELLED) throw new DocumentWorkflowException("No se cancela retrospectivamente una publicación o decisión ya finalizada.");
        var v = await db.DocumentVersions.SingleAsync(v => v.Id == p.CandidateVersionId); v.IsCandidate = false; p.Status = DocumentPublicationStatus.CANCELLED; p.OpenSlot = null; p.RevisionToken = Guid.NewGuid();
        // A never-approved initial PDF can return to ordinary draft preparation. An approved
        // cancelled candidate must stay non-current: its approval is not overwritten/reused.
        if (!p.BaseVersionId.HasValue && v.ApprovalDate == null && v.ApprovedByUserId == null && v.EffectiveFrom == null && !await db.DocumentVersions.AnyAsync(x => x.DocumentId == p.DocumentId && x.IsCurrent)) v.IsCurrent = true;
        foreach (var r in await db.DocumentReadingAssignments.IgnoreQueryFilters().Where(r => r.PreparationPublicationId == p.Id && r.OpenSlot != null).ToListAsync()) { r.Status = DocumentReadingStatus.CANCELLED; r.OpenSlot = null; r.RevisionToken = Guid.NewGuid(); db.DocumentReadingActions.Add(new() { Id = Guid.NewGuid(), AssignmentId = r.Id, Action = "CANCEL_PUBLICATION", UserId = a.Actor.UserId, UserName = a.Actor.Name, Notes = reason.Trim() }); DocumentControlSupport.Audit(db, a.Actor.UserId, a.Actor.Name, "CANCEL_PUBLICATION", nameof(DocumentReadingAssignment), r.Id, reason); }
        foreach (var r in await db.DocumentReviewRecords.IgnoreQueryFilters().Where(r => r.DocumentVersionId == v.Id && r.OpenSlot != null).ToListAsync()) { r.Status = DocumentReviewStatus.REJECTED; r.OpenSlot = null; r.CompletedAt = DateTime.UtcNow; r.CompletedByUserId = a.Actor.UserId; r.CompletedByName = a.Actor.Name; r.CompletionNotes = "Preparación cancelada: " + reason; r.RevisionToken = Guid.NewGuid(); DocumentControlSupport.Action(db, r, a.Actor.UserId, a.Actor.Name, "CANCEL_PUBLICATION", reason); }
        Action(db, p, a.Actor, "CANCEL_PUBLICATION", reason); await db.SaveChangesAsync(); await tx.CommitAsync();
    }
    public async Task LogExportAsync(ClaimsPrincipal user, Guid? id, byte[] pdf)
    { var a = await RequireAsync(user); if (!a.Print) throw new UnauthorizedAccessException(); await using var db = await contexts.CreateDbContextAsync(); if (id.HasValue && !await db.DocumentPublications.AnyAsync(p => p.Id == id)) throw new DocumentWorkflowException("No existe el expediente."); DocumentControlSupport.Audit(db, a.Actor.UserId, a.Actor.Name, "PRINT", nameof(DocumentPublication), id ?? Guid.Empty, "PDF de publicación; SHA-256 " + Convert.ToHexString(SHA256.HashData(pdf))); await db.SaveChangesAsync(); }
    public async Task<byte[]> CandidateFileAsync(ClaimsPrincipal user, Guid id)
    {
        var a = await RequireAsync(user); await using var db = await contexts.CreateDbContextAsync(); var p = await db.DocumentPublications.AsNoTracking().SingleOrDefaultAsync(p => p.Id == id) ?? throw new DocumentWorkflowException("No existe la preparación.");
        if (p.Status is not (DocumentPublicationStatus.PREPARING or DocumentPublicationStatus.APPROVED_PENDING)) throw new DocumentWorkflowException("La preparación está cerrada. Consulte la versión operativa desde el Gestor.");
        var v = await db.DocumentVersions.AsNoTracking().SingleAsync(v => v.Id == p.CandidateVersionId); if (!v.IsCandidate || v.IsCurrent) throw new DocumentWorkflowException("La versión no corresponde a una candidata no vigente.");
        using var stream = await storage.ReadFileAsync(v.LocalFilePath!); using var buffer = new MemoryStream(); await stream.CopyToAsync(buffer); var bytes = buffer.ToArray();
        if (!string.Equals(Convert.ToHexString(SHA256.HashData(bytes)), v.Sha256, StringComparison.OrdinalIgnoreCase)) throw new DocumentWorkflowException("El archivo de candidata no coincide con su huella.");
        DocumentControlSupport.Audit(db, a.Actor.UserId, a.Actor.Name, "VIEW_CANDIDATE", nameof(DocumentPublication), p.Id, "Consulta para revisión; NO VIGENTE. No confirma aprobación ni lectura nominal."); await db.SaveChangesAsync(); return await new PdfWatermarkService().AddWatermarkAsync(bytes, WatermarkType.Draft);
    }
    private static async Task PermissionsAsync(QmsDbContext db, Guid id, bool approval) { await DocumentControlSupport.PermissionAsync(db, id, "DocumentPublications", p => approval ? p.CanApprove : p.CanCreate); await DocumentControlSupport.PermissionAsync(db, id, "Documents", p => approval ? p.CanApprove : p.CanEdit); }
    private static async Task<DocumentPublication> FindAsync(QmsDbContext db, Guid id, Guid revision) { var p = await db.DocumentPublications.SingleOrDefaultAsync(p => p.Id == id) ?? throw new DocumentWorkflowException("No existe el expediente."); if (p.RevisionToken != revision) throw new DbUpdateConcurrencyException(); return p; }
    private static async Task<(Document, DocumentVersion, DocumentVersion?)> SourcesAsync(QmsDbContext db, DocumentPublication p)
    {
        var currentCount = await db.DocumentVersions.CountAsync(v => v.DocumentId == p.DocumentId && v.IsCurrent);
        var d = await db.Documents.SingleAsync(d => d.Id == p.DocumentId); var v = await db.DocumentVersions.SingleAsync(v => v.Id == p.CandidateVersionId && v.DocumentId == p.DocumentId);
        if (!p.BaseVersionId.HasValue)
        {
            if (currentCount != 0 || d.Status is not (DocumentStatus.DRAFT or DocumentStatus.REVIEW)) throw new DocumentWorkflowException("La publicación inicial no puede sustituir una versión operativa ni un documento ya vigente.");
            if (p.BaseFingerprint != DocumentReviewPolicy.Fingerprint(d, v, DocumentReviewKind.VERSION_APPROVAL)) throw new DocumentWorkflowException("La fuente inicial o sus metadatos han cambiado desde su preparación. Cancele y replantee el expediente, sin certificar otra fuente.");
            await CheckInitialHistoryAsync(db, d.Id, v.Id); return (d, v, null);
        }
        if (currentCount != 1) throw new DocumentWorkflowException("Debe existir exactamente una versión operativa antes de publicar.");
        return (d, v, await db.DocumentVersions.SingleAsync(v => v.Id == p.BaseVersionId && v.DocumentId == p.DocumentId));
    }
    private static void BaseEligible(Document d, DocumentVersion v) { if (d.Status != DocumentStatus.APPROVED || !v.IsCurrent || v.IsCandidate || v.ApprovalDate == null || v.ApprovedByUserId == null || v.EffectiveFrom == null || v.EffectiveFrom > DateTime.UtcNow || v.EffectiveFrom < v.ApprovalDate || d.NextReviewDue == null || d.NextReviewDue.Value.Date < DateTime.Today) throw new DocumentWorkflowException("La base debe ser una versión vigente, aprobada y con revisión no vencida."); }
    private static void UnchangedBase(DocumentPublication p, Document d, DocumentVersion? v)
    {
        if (v == null) return; // The full initial candidate/metadata fingerprint is checked separately.
        BaseEligible(d, v); if (p.BaseFingerprint != BaseFingerprint(d, v)) throw new DocumentWorkflowException("La base operativa o sus metadatos han cambiado. Revise y cancele/replantee la sucesora, sin sustituir otra base silenciosamente.");
    }
    private static async Task CheckInitialHistoryAsync(QmsDbContext db, Guid documentId, Guid candidateId)
    {
        if (await db.DocumentVersions.AnyAsync(v => v.DocumentId == documentId && v.EffectiveFrom != null)) throw new DocumentWorkflowException("El documento ya tuvo entrada en vigor; utilice un cambio de versión o regularización trazable, no una publicación inicial.");
        var approved = await db.DocumentVersions.Where(v => v.DocumentId == documentId && v.Id != candidateId && (v.ApprovalDate != null || v.ApprovedByUserId != null)).ToListAsync();
        foreach (var old in approved) if (!await db.DocumentPublications.AnyAsync(p => p.CandidateVersionId == old.Id && p.BaseVersionId == null && p.Status == DocumentPublicationStatus.CANCELLED && p.ApprovedAt == old.ApprovalDate && p.ApprovedByUserId == old.ApprovedByUserId)) throw new DocumentWorkflowException("Hay aprobaciones históricas no conciliadas. No se convierten silenciosamente en un alta inicial.");
    }
    private static string BaseFingerprint(Document d, DocumentVersion v) => Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new { d.Id, d.DocCode, d.Title, d.DocumentTypeId, d.Area, d.Process, d.OwnerUserId, d.ReviewIntervalMonths, VersionId = v.Id, v.VersionLabel, v.Sha256, v.FileName, v.LocalFilePath, v.ApprovedByUserId, Approval = v.ApprovalDate?.Ticks, Effective = v.EffectiveFrom?.Ticks })));
    public static List<PublicationReader> Readers(DocumentPublication p) => JsonSerializer.Deserialize<List<PublicationReader>>(p.RequiredReadersJson) ?? throw new DocumentWorkflowException("No se puede recuperar el alcance nominal aprobado.");
    private static void Required(string value, string label) => DocumentReviewPolicy.Required(value, label, 4000);
    private static void Action(QmsDbContext db, DocumentPublication p, ControlledRecordActor a, string operation, string notes) { db.DocumentPublicationActions.Add(new() { Id = Guid.NewGuid(), PublicationId = p.Id, UserId = a.UserId, UserName = a.Name, Action = operation, Notes = notes.Trim() }); DocumentControlSupport.Audit(db, a.UserId, a.Name, operation, nameof(DocumentPublication), p.Id, notes.Trim()); }
    public static string Status(DocumentPublicationStatus s) => s switch { DocumentPublicationStatus.PREPARING => "Preparación; NO VIGENTE", DocumentPublicationStatus.APPROVED_PENDING => "Aprobada pendiente de publicación; NO VIGENTE", DocumentPublicationStatus.PUBLISHED => "Publicada con efecto real registrado", _ => "Preparación cancelada" };
}

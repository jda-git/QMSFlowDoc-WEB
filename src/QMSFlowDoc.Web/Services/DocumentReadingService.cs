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
using QMSFlowDoc.Infrastructure.Persistence;
using QMSFlowDoc.Infrastructure.Services.Documents;

namespace QMSFlowDoc.Web.Services;

public sealed record DocumentReadingAccess(ControlledRecordActor Actor, bool Manage, bool Assign, bool Print);
public sealed record DocumentReaderOption(Guid Id, string Label);
public sealed record DocumentReadingView(DocumentReadingAssignment Record, string? SourceWarning, bool ReaderActive);

/// <summary>Nominal acknowledgement of an exact approved version, not a competency assessment.</summary>
public sealed class DocumentReadingService(IDbContextFactory<QmsDbContext> contexts, ControlledRecordAccessService access, UserManager<ApplicationUser> users, IDocumentStorageService storage)
{
    public async Task<DocumentReadingAccess?> AccessAsync(ClaimsPrincipal principal)
    {
        var a = await access.GetAsync(principal, "DocumentReadings"); var d = await access.GetAsync(principal, "Documents");
        if (a?.Permissions.CanRead != true || d?.Permissions.CanRead != true) return null;
        return new(a, a.Permissions.CanEdit, a.Permissions.CanCreate && a.Permissions.CanEdit, a.Permissions.CanPrint && d.Permissions.CanPrint);
    }
    private async Task<DocumentReadingAccess> RequireAsync(ClaimsPrincipal principal) => await AccessAsync(principal) ?? throw new UnauthorizedAccessException();
    public async Task<List<DocumentReadingView>> ListAsync(ClaimsPrincipal principal)
    {
        var a = await RequireAsync(principal); await using var db = await contexts.CreateDbContextAsync();
        var records = await Visible(db, a).Include(r => r.Actions).OrderByDescending(r => r.AssignedAt).ToListAsync();
        var versions = await db.DocumentVersions.AsNoTracking().Where(v => records.Select(r => r.DocumentVersionId).Contains(v.Id)).ToDictionaryAsync(v => v.Id);
        var documents = await db.Documents.AsNoTracking().Where(d => records.Select(r => r.DocumentId).Contains(d.Id)).ToDictionaryAsync(d => d.Id);
        var staffIds = await (from s in db.StaffProfiles join u in db.Users on s.UserId equals u.Id where s.IsActive && u.IsActive select new { s.Id, UserId = u.Id }).ToListAsync();
        var publicationIds = records.Where(r => r.PreparationPublicationId.HasValue).Select(r => r.PreparationPublicationId!.Value).Distinct().ToList();
        var publications = await db.DocumentPublications.AsNoTracking().Where(p => publicationIds.Contains(p.Id)).ToDictionaryAsync(p => p.Id);
        return records.Select(r => new DocumentReadingView(r, !documents.TryGetValue(r.DocumentId, out var d) || !versions.TryGetValue(r.DocumentVersionId, out var v) ? "Fuente no disponible" : Warning(r, d, v, r.PreparationPublicationId.HasValue ? publications.GetValueOrDefault(r.PreparationPublicationId.Value) : null), staffIds.Any(s => s.Id == r.StaffProfileId && s.UserId == r.ReaderUserId))).ToList();
    }
    public async Task<DocumentReadingView> GetAsync(ClaimsPrincipal principal, Guid id, bool export = false)
    {
        var a = await RequireAsync(principal); if (export && !a.Print) throw new UnauthorizedAccessException();
        return (await ListAsync(principal)).SingleOrDefault(r => r.Record.Id == id) ?? throw new UnauthorizedAccessException("Registro no accesible.");
    }
    public async Task<List<DocumentReviewOption>> SourcesAsync(ClaimsPrincipal principal)
    {
        var a = await RequireAsync(principal); if (!a.Manage) throw new UnauthorizedAccessException(); await using var db = await contexts.CreateDbContextAsync();
        var docs = await db.Documents.AsNoTracking().Where(d => d.Status == DocumentStatus.APPROVED).Include(d => d.Versions).OrderBy(d => d.DocCode).ToListAsync();
        return docs.SelectMany(d => d.Versions.Where(v => Eligibility(d, v) == null).Select(v => new DocumentReviewOption(v.Id, d.Id, Label(d, v), d.Status))).ToList();
    }
    public async Task<List<DocumentReaderOption>> ReadersAsync(ClaimsPrincipal principal)
    {
        if (!(await RequireAsync(principal)).Manage) throw new UnauthorizedAccessException(); await using var db = await contexts.CreateDbContextAsync();
        return await (from s in db.StaffProfiles.AsNoTracking() join u in db.Users on s.UserId equals u.Id where s.IsActive && u.IsActive orderby u.FullName, u.UserName select new DocumentReaderOption(s.Id, (u.FullName ?? u.UserName ?? "Usuario") + " · " + s.PositionTitle)).ToListAsync();
    }
    public async Task<IReadOnlyList<Guid>> AssignAsync(ClaimsPrincipal principal, Guid versionId, IReadOnlyList<Guid> staffIds, DateTime dueOn, string instructions)
    {
        var a = await RequireAsync(principal); if (!a.Assign) throw new UnauthorizedAccessException(); Required(instructions, "motivo, alcance e instrucciones de lectura");
        if (staffIds.Count is < 1 or > 200 || staffIds.Distinct().Count() != staffIds.Count || dueOn.Date < DateTime.Today || dueOn.Date > DateTime.Today.AddYears(5)) throw new DocumentWorkflowException("Seleccione de 1 a 200 profesionales distintos y un plazo desde hoy, no superior a cinco años.");
        await using var db = await contexts.CreateDbContextAsync(); await using var tx = await db.Database.BeginTransactionAsync();
        await DocumentControlSupport.PermissionAsync(db, a.Actor.UserId, "DocumentReadings", p => p.CanCreate && p.CanEdit); await DocumentControlSupport.PermissionAsync(db, a.Actor.UserId, "Documents", p => p.CanRead);
        var (d, v) = await SourceAsync(db, versionId); if (v.UrgentValidUntil?.Date < DateTime.Today) throw new DocumentWorkflowException("La vigencia urgente venció; no se asigna como lectura operativa."); if (Eligibility(d, v) is { } warning) throw new DocumentWorkflowException(warning); await DocumentControlSupport.VerifyFileAsync(storage, v);
        var readers = await (from s in db.StaffProfiles join u in db.Users on s.UserId equals u.Id where staffIds.Contains(s.Id) && s.IsActive && u.IsActive select new { Staff = s, User = u }).ToListAsync();
        if (readers.Count != staffIds.Count || readers.Select(r => r.User.Id).Distinct().Count() != readers.Count) throw new DocumentWorkflowException("Cada destinatario necesita un perfil activo único vinculado a una cuenta activa.");
        var userIds = readers.Select(r => r.User.Id).ToList();
        if (await db.DocumentReadingAssignments.IgnoreQueryFilters().AnyAsync(r => r.DocumentVersionId == versionId && userIds.Contains(r.ReaderUserId) && r.OpenSlot != null)) throw new DocumentWorkflowException("Algún destinatario ya tiene una lectura abierta de esa versión. No se ha creado ninguna asignación del lote.");
        var ids = new List<Guid>();
        foreach (var reader in readers)
        {
            var r = new DocumentReadingAssignment { Id = Guid.NewGuid(), DocumentId = d.Id, DocumentVersionId = v.Id, StaffProfileId = reader.Staff.Id, ReaderUserId = reader.User.Id, ReaderName = DocumentControlSupport.Name(reader.User), ReaderPosition = reader.Staff.PositionTitle ?? "", SourceLabel = Label(d, v), SourceSnapshot = Snapshot(d, v), SourceFingerprint = Fingerprint(d, v), AssignedByUserId = a.Actor.UserId, AssignedByName = a.Actor.Name, DueOn = dueOn.Date, Instructions = instructions.Trim() };
            r.RecordNumber = "LN-" + DateTime.UtcNow.ToString("yyyyMMdd") + "-" + r.Id.ToString("N")[..12].ToUpperInvariant(); db.DocumentReadingAssignments.Add(r); Action(db, r, a.Actor, "ASSIGN_READING", instructions); ids.Add(r.Id);
        }
        await db.SaveChangesAsync(); await tx.CommitAsync(); return ids;
    }
    public async Task DecideAsync(ClaimsPrincipal principal, Guid id, Guid revision, string operation, string notes, string password, bool declaration = false)
    {
        var a = await RequireAsync(principal); if (operation is not ("ACKNOWLEDGE_READING" or "ASK_CLARIFICATION" or "RESOLVE_CLARIFICATION" or "CANCEL_READING")) throw new DocumentWorkflowException("Actuación no admitida."); Required(notes, "declaración, consulta o justificación");
        await using var db = await contexts.CreateDbContextAsync(); await DocumentControlSupport.ConfirmAsync(db, users, a.Actor.UserId, password);
        await using var tx = await db.Database.BeginTransactionAsync(); await DocumentControlSupport.PermissionAsync(db, a.Actor.UserId, "DocumentReadings", p => p.CanRead); await DocumentControlSupport.PermissionAsync(db, a.Actor.UserId, "Documents", p => p.CanRead);
        var r = await Visible(db, a).AsTracking().SingleOrDefaultAsync(r => r.Id == id) ?? throw new UnauthorizedAccessException();
        if (r.RevisionToken != revision) throw new DbUpdateConcurrencyException();
        if (r.Status is DocumentReadingStatus.ACKNOWLEDGED or DocumentReadingStatus.CANCELLED) throw new DocumentWorkflowException("La lectura finalizada no se sobrescribe ni se anula retrospectivamente.");
        if (operation is "CANCEL_READING" or "RESOLVE_CLARIFICATION")
        {
            if (!a.Manage) throw new UnauthorizedAccessException(); await DocumentControlSupport.PermissionAsync(db, a.Actor.UserId, "DocumentReadings", p => p.CanEdit);
            if (operation == "RESOLVE_CLARIFICATION" && r.Status != DocumentReadingStatus.CLARIFICATION) throw new DocumentWorkflowException("No hay consulta pendiente de respuesta.");
            if (operation == "CANCEL_READING" && r.PreparationPublicationId.HasValue) throw new DocumentWorkflowException("Esta lectura forma parte del alcance congelado de una publicación. Si el alcance era erróneo, cancele y replantee el expediente completo; no excluya un lector silenciosamente.");
            r.Status = operation == "CANCEL_READING" ? DocumentReadingStatus.CANCELLED : DocumentReadingStatus.PENDING;
            if (r.Status == DocumentReadingStatus.CANCELLED) r.OpenSlot = null;
        }
        else
        {
            if (r.ReaderUserId != a.Actor.UserId) throw new UnauthorizedAccessException("Solo el destinatario puede confirmar o consultar sobre su lectura, incluso si el gestor es administrador.");
            if (!await db.StaffProfiles.AnyAsync(s => s.Id == r.StaffProfileId && s.UserId == a.Actor.UserId && s.IsActive)) throw new DocumentWorkflowException("Su perfil de Personal ya no está activo o no coincide con la asignación.");
            if (r.Status != DocumentReadingStatus.PENDING) throw new DocumentWorkflowException("La consulta debe ser respondida antes de confirmar o formular otra.");
            var (d, v) = await SourceAsync(db, r.DocumentVersionId); var publication = r.PreparationPublicationId.HasValue ? await db.DocumentPublications.AsNoTracking().SingleOrDefaultAsync(p => p.Id == r.PreparationPublicationId) : null; if (Warning(r, d, v, publication) is { } warning) throw new DocumentWorkflowException(warning); await DocumentControlSupport.VerifyFileAsync(storage, v);
            if (operation == "ACKNOWLEDGE_READING")
            {
                if (!declaration) throw new DocumentWorkflowException("Debe declarar expresamente que ha consultado y comprendido la versión indicada y que no tiene dudas pendientes.");
                r.Status = DocumentReadingStatus.ACKNOWLEDGED; r.OpenSlot = null; r.AcknowledgedAt = DateTime.UtcNow; r.Acknowledgement = notes.Trim();
            }
            else r.Status = DocumentReadingStatus.CLARIFICATION;
        }
        r.RevisionToken = Guid.NewGuid(); Action(db, r, a.Actor, operation, notes); await db.SaveChangesAsync(); await tx.CommitAsync();
    }
    public async Task<byte[]> SourceFileAsync(ClaimsPrincipal principal, Guid id)
    {
        var a = await RequireAsync(principal); await using var db = await contexts.CreateDbContextAsync();
        var r = await Visible(db, a).SingleOrDefaultAsync(r => r.Id == id) ?? throw new UnauthorizedAccessException(); var (d, v) = await SourceAsync(db, r.DocumentVersionId);
        var publication = r.PreparationPublicationId.HasValue ? await db.DocumentPublications.AsNoTracking().SingleOrDefaultAsync(p => p.Id == r.PreparationPublicationId) : null;
        if (Warning(r, d, v, publication) is { } warning) throw new DocumentWorkflowException(warning);
        using var stream = await storage.ReadFileAsync(v.LocalFilePath!); using var output = new MemoryStream(); await stream.CopyToAsync(output); var bytes = output.ToArray();
        if (!string.Equals(Convert.ToHexString(SHA256.HashData(bytes)), v.Sha256, StringComparison.OrdinalIgnoreCase)) throw new DocumentWorkflowException("El archivo no coincide con la huella de la versión asignada.");
        Audit(db, a.Actor, r.Id, "VIEW_READING_SOURCE", "Consulta de versión exacta; abrirla no confirma su lectura."); await db.SaveChangesAsync();
        return r.PreparationPublicationId.HasValue ? await new PdfWatermarkService().AddWatermarkAsync(bytes, WatermarkType.Draft) : bytes;
    }
    public async Task LogExportAsync(ClaimsPrincipal principal, Guid? id, byte[] pdf)
    {
        var a = await RequireAsync(principal); if (!a.Print) throw new UnauthorizedAccessException(); await using var db = await contexts.CreateDbContextAsync();
        if (id.HasValue && !await Visible(db, a).AnyAsync(r => r.Id == id)) throw new UnauthorizedAccessException();
        Audit(db, a.Actor, id ?? Guid.Empty, "PRINT", "PDF nominal de lectura; SHA-256 " + Convert.ToHexString(SHA256.HashData(pdf))); await db.SaveChangesAsync();
    }
    public async Task<string> LaboratoryAsync() { await using var db = await contexts.CreateDbContextAsync(); return await db.SystemSettings.Where(s => s.Key == "LaboratoryName").Select(s => s.Value).FirstOrDefaultAsync() ?? "QMSFlowDoc"; }
    private static IQueryable<DocumentReadingAssignment> Visible(QmsDbContext db, DocumentReadingAccess a) => db.DocumentReadingAssignments.IgnoreQueryFilters().AsNoTracking().Where(r => a.Manage || r.ReaderUserId == a.Actor.UserId);
    private static async Task<(Document, DocumentVersion)> SourceAsync(QmsDbContext db, Guid id)
    {
        var v = await db.DocumentVersions.AsNoTracking().SingleOrDefaultAsync(v => v.Id == id) ?? throw new DocumentWorkflowException("No existe la versión asignada."); var d = await db.Documents.AsNoTracking().SingleOrDefaultAsync(d => d.Id == v.DocumentId) ?? throw new DocumentWorkflowException("No existe el documento activo."); return (d, v);
    }
    private static string? Eligibility(Document d, DocumentVersion v) => d.IsDeleted || d.Status != DocumentStatus.APPROVED || !v.IsCurrent ? "La versión no es la actual aprobada. Cancele la asignación pendiente y valore asignar la versión nueva; no se trasladan confirmaciones." : v.ApprovalDate == null || v.ApprovedByUserId == null || v.EffectiveFrom == null || v.EffectiveFrom > DateTime.UtcNow || v.ApprovalDate > v.EffectiveFrom ? "No consta aprobación y entrada en vigor coherente." : d.NextReviewDue == null || d.NextReviewDue.Value.Date < DateTime.Today ? "La revisión documental está vencida o no está definida; regularícela antes de confirmar lectura." : v.MimeType != "application/pdf" || string.IsNullOrWhiteSpace(v.LocalFilePath) || !QMSFlowDoc.Infrastructure.Auditing.AuditEnvelopeCrypto.Hex(v.Sha256) ? "La fuente no tiene PDF y huella identificados." : null;
    private static string? Warning(DocumentReadingAssignment r, Document d, DocumentVersion v, DocumentPublication? publication = null)
    {
        if (v.UrgentValidUntil?.Date < DateTime.Today) return "NO USAR: venció la vigencia temporal urgente. No se confirma una lectura como operativa.";
        if (!r.PreparationPublicationId.HasValue) return Eligibility(d, v) ?? (r.SourceFingerprint != Fingerprint(d, v) ? "La identificación de la fuente ha cambiado. No se confirma contra otra fuente; revise la asignación." : null);
        var validDocumentState = publication != null && (publication.Status == DocumentPublicationStatus.APPROVED_PENDING && publication.BaseVersionId == null ? d.Status is DocumentStatus.DRAFT or DocumentStatus.REVIEW : d.Status == DocumentStatus.APPROVED);
        if (publication == null || publication.CandidateVersionId != v.Id || publication.DocumentId != d.Id || !validDocumentState || publication.Status is not (DocumentPublicationStatus.APPROVED_PENDING or DocumentPublicationStatus.PUBLISHED) || v.ApprovalDate != publication.ApprovedAt || v.ApprovedByUserId != publication.ApprovedByUserId || v.ApprovalDate == null || v.ApprovalDate > DateTime.UtcNow || publication.Status == DocumentPublicationStatus.APPROVED_PENDING && (!v.IsCandidate || v.IsCurrent || v.EffectiveFrom != null) || publication.Status == DocumentPublicationStatus.PUBLISHED && !v.IsCurrent)
            return "La preparación ya no está aprobada para lectura o su fuente fue sustituida/cancelada.";
        return (publication.Status == DocumentPublicationStatus.PUBLISHED ? Eligibility(d, v) : null) ?? (r.SourceFingerprint == Fingerprint(d, v, true) ? null : "La identificación de la versión preparada ha cambiado.");
    }
    private static string Label(Document d, DocumentVersion v) => d.DocCode + " · " + d.Title + " · v" + v.VersionLabel;
    private static string Snapshot(Document d, DocumentVersion v, bool preparation = false) => JsonSerializer.Serialize(new { d.Id, d.DocCode, d.Title, VersionId = v.Id, v.VersionLabel, v.FileName, v.LocalFilePath, v.Sha256, v.ApprovedByUserId, ApprovalDate = v.ApprovalDate.HasValue ? AuditLog.GetNormalizedTimestampString(v.ApprovalDate.Value) : null, EffectiveFrom = !preparation && v.EffectiveFrom.HasValue ? AuditLog.GetNormalizedTimestampString(v.EffectiveFrom.Value) : null });
    private static string Fingerprint(Document d, DocumentVersion v, bool preparation = false) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Snapshot(d, v, preparation))));
    internal static void AddPreparationReading(QmsDbContext db, DocumentPublication p, Document d, DocumentVersion v, StaffProfile staff, ApplicationUser user, ControlledRecordActor actor, string reason)
    {
        var r = new DocumentReadingAssignment { Id = Guid.NewGuid(), PreparationPublicationId = p.Id, DocumentId = d.Id, DocumentVersionId = v.Id, StaffProfileId = staff.Id, ReaderUserId = user.Id, ReaderName = DocumentControlSupport.Name(user), ReaderPosition = staff.PositionTitle ?? "", SourceLabel = "PREPUBLICACIÓN, NO VIGENTE · " + Label(d, v), SourceSnapshot = Snapshot(d, v, true), SourceFingerprint = Fingerprint(d, v, true), AssignedByUserId = actor.UserId, AssignedByName = actor.Name, DueOn = p.PlannedEffectiveOn!.Value.Date, Instructions = p.Instructions };
        r.RecordNumber = "LN-" + DateTime.UtcNow.ToString("yyyyMMdd") + "-" + r.Id.ToString("N")[..12].ToUpperInvariant(); db.DocumentReadingAssignments.Add(r); Action(db, r, actor, "ASSIGN_PREPUBLICATION_READING", reason);
    }
    private static void Required(string text, string field) { if (string.IsNullOrWhiteSpace(text) || text.Length > 4000) throw new DocumentWorkflowException("Complete " + field + " (máximo 4000 caracteres)."); }
    private static void Action(QmsDbContext db, DocumentReadingAssignment r, ControlledRecordActor a, string operation, string notes)
    {
        db.DocumentReadingActions.Add(new() { Id = Guid.NewGuid(), AssignmentId = r.Id, UserId = a.UserId, UserName = a.Name, Action = operation, Notes = notes.Trim() }); Audit(db, a, r.Id, operation, notes);
    }
    private static void Audit(QmsDbContext db, ControlledRecordActor a, Guid id, string operation, string notes) => db.AuditLogs.Add(new() { UserId = a.UserId, UserName = a.Name, Action = operation, EntityType = nameof(DocumentReadingAssignment), EntityId = id, Reason = notes.Trim(), Details = "Lectura nominal documental; no acredita competencia ni autorización técnica", Result = "Success" });
    public static string Status(DocumentReadingStatus s) => s switch { DocumentReadingStatus.PENDING => "Lectura pendiente", DocumentReadingStatus.CLARIFICATION => "Duda pendiente de resolver", DocumentReadingStatus.ACKNOWLEDGED => "Lectura confirmada personalmente", _ => "Asignación cancelada" };
}

using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using QMSFlowDoc.Domain.Entities;
using QMSFlowDoc.Domain.Identity;
using QMSFlowDoc.DocumentStorage;
using QMSFlowDoc.Infrastructure.Persistence;

namespace QMSFlowDoc.Web.Services;

public sealed record ControlledCopyOption(Guid Id, string Label);
public sealed record ControlledCopyAccess(ControlledRecordActor Actor, bool Manage, bool Create, bool Edit, bool Print, bool Annul);
public sealed class ControlledCopyService(IDbContextFactory<QmsDbContext> contexts, ControlledRecordAccessService authorization,
    UserManager<ApplicationUser> users, IDocumentStorageService storage, ControlledCopyPdfService pdf)
{
    private static readonly SemaphoreSlim IssueGate = new(1, 1);
    public async Task<ControlledCopyAccess?> AccessAsync(ClaimsPrincipal user)
    {
        var docs = await authorization.GetAsync(user, "Documents");
        var control = await authorization.GetAsync(user, "DocumentControl");
        if (docs?.Permissions.CanRead != true || control?.Permissions.CanRead != true) return null;
        return new(control, control.Permissions.CanApprove, control.Permissions.CanCreate, control.Permissions.CanEdit,
            docs.Permissions.CanPrint && control.Permissions.CanPrint, control.IsAdmin && control.Permissions.CanDelete);
    }
    private async Task<ControlledCopyAccess> RequireAsync(ClaimsPrincipal user) => await AccessAsync(user) ?? throw new UnauthorizedAccessException();
    public async Task<List<ControlledCopy>> ListAsync(ClaimsPrincipal user)
    {
        await RequireAsync(user); await using var db = await contexts.CreateDbContextAsync();
        // Register history survives source archival; source selectors and issuing still require a live document.
        return await db.ControlledCopies.IgnoreQueryFilters().AsNoTracking().Include(c => c.Reviews).OrderByDescending(c => c.RequestedAt).ToListAsync();
    }
    public async Task<List<ControlledCopyOption>> DocumentsAsync(ClaimsPrincipal user)
    {
        await RequireAsync(user); await using var db = await contexts.CreateDbContextAsync();
        return await (from v in db.DocumentVersions.AsNoTracking() join d in db.Documents on v.DocumentId equals d.Id
            where v.IsCurrent && d.Status == DocumentStatus.APPROVED && v.ApprovalDate != null && v.ApprovedByUserId != null && v.EffectiveFrom != null && v.EffectiveFrom <= DateTime.UtcNow && v.MimeType == "application/pdf"
            orderby d.DocCode select new ControlledCopyOption(v.Id, d.DocCode + " · " + d.Title + " · v" + v.VersionLabel)).ToListAsync();
    }
    public async Task<List<ControlledCopyOption>> StaffAsync(ClaimsPrincipal user)
    {
        await RequireAsync(user); await using var db = await contexts.CreateDbContextAsync();
        return await db.StaffProfiles.AsNoTracking().Where(s => s.IsActive && s.User != null && s.User.IsActive).OrderBy(s => s.User!.FullName)
            .Select(s => new ControlledCopyOption(s.Id, s.User!.FullName)).ToListAsync();
    }
    public async Task<ControlledCopy> GetAsync(ClaimsPrincipal user, Guid id, bool export = false)
    {
        var a = await RequireAsync(user); if (export && !a.Print) throw new UnauthorizedAccessException();
        await using var db = await contexts.CreateDbContextAsync();
        return await db.ControlledCopies.IgnoreQueryFilters().AsNoTracking().Include(c => c.Reviews).SingleOrDefaultAsync(c => c.Id == id) ?? throw new ControlledRecordValidationException("No se encontró la copia.");
    }
    public async Task<Dictionary<Guid, string>> WarningsAsync(ClaimsPrincipal user)
    {
        await RequireAsync(user); await using var db = await contexts.CreateDbContextAsync(); var result = new Dictionary<Guid, string>();
        var copies = await db.ControlledCopies.IgnoreQueryFilters().AsNoTracking().Where(c => c.Status == ControlledCopyStatus.AUTHORISED || c.Status == ControlledCopyStatus.AWAITING_PLACEMENT || c.Status == ControlledCopyStatus.ACTIVE || c.Status == ControlledCopyStatus.WITHDRAWAL_REQUIRED).ToListAsync();
        foreach (var c in copies)
        {
            var warning = await WarningAsync(db, c); if (warning != null) result[c.Id] = warning;
        }
        return result;
    }
    public async Task<Guid> SaveAsync(ClaimsPrincipal user, Guid id, Guid revision, ControlledCopyRequest input)
    {
        var a = await RequireAsync(user); if (!(id == Guid.Empty ? a.Create : a.Edit)) throw new UnauthorizedAccessException();
        var p = Clone<ControlledCopyRequest>(input); ValidateRequest(p); await using var db = await contexts.CreateDbContextAsync();
        var (doc, version) = await SourceAsync(db, p.DocumentVersionId); var staff = await StaffAsync(db, p.CustodianStaffId);
        if (version.UrgentValidUntil.HasValue && (p.ValidUntil == null || p.ValidUntil.Value.Date > version.UrgentValidUntil.Value.Date)) throw new ControlledRecordValidationException("La copia de una versión urgente requiere duración temporal no superior a su autorización.");
        var c = id == Guid.Empty ? new ControlledCopy { Id = Guid.NewGuid(), RequestedByUserId = a.Actor.UserId, RequestedByName = a.Actor.Name } : await FindAsync(db, id, revision);
        if (c.Status != ControlledCopyStatus.REQUESTED) throw new ControlledRecordValidationException("Solo se edita la solicitud pendiente; las copias autorizadas no se sobrescriben.");
        if (id != Guid.Empty && c.RequestedByUserId != a.Actor.UserId && !a.Manage) throw new UnauthorizedAccessException();
        if (id == Guid.Empty) { c.CopyNumber = "CC-" + DateTime.UtcNow.ToString("yyyyMMdd") + "-" + c.Id.ToString("N")[..12].ToUpperInvariant(); db.ControlledCopies.Add(c); }
        c.DocumentId = doc.Id; c.DocumentVersionId = version.Id; c.CustodianStaffId = staff.Id; c.CustodianUserId = staff.UserId!.Value; c.CustodianName = staff.User!.FullName;
        c.SourceSnapshot = SourceSnapshot(doc, version); c.SourceSha256 = version.Sha256!; c.RequestJson = JsonSerializer.Serialize(p); c.NextReviewOn = p.ReviewDueOn.Date; c.RevisionToken = Guid.NewGuid();
        Audit(db, a.Actor, id == Guid.Empty ? "CREATE" : "EDIT", c.Id, p.Reason); await db.SaveChangesAsync(); return c.Id;
    }
    public async Task AuthoriseAsync(ClaimsPrincipal user, Guid id, Guid revision, string notes, string password)
    {
        var a = await RequireAsync(user); if (!a.Manage) throw new UnauthorizedAccessException(); Required(notes, "justificación de necesidad, ubicación y mecanismo de retirada", 4000); await ConfirmAsync(a.Actor, password);
        await using var db = await contexts.CreateDbContextAsync(); var c = await FindAsync(db, id, revision); RequireStatus(c, ControlledCopyStatus.REQUESTED);
        var p = Request(c); ValidateRequest(p); var (doc, v) = await SourceAsync(db, c.DocumentVersionId); var staff = await StaffAsync(db, p.CustodianStaffId);
        if (staff.UserId != c.CustodianUserId) throw new ControlledRecordValidationException("Cambió la cuenta vinculada del custodio; actualice la solicitud.");
        c.CustodianName = staff.User!.FullName; c.SourceSnapshot = SourceSnapshot(doc, v); c.SourceSha256 = v.Sha256!;
        c.Status = ControlledCopyStatus.AUTHORISED; c.AuthorisedAt = DateTime.UtcNow; c.AuthorisedByName = a.Actor.Name; c.AuthorisationNotes = notes.Trim(); c.RevisionToken = Guid.NewGuid();
        Audit(db, a.Actor, "AUTHORISE", c.Id, notes); await db.SaveChangesAsync();
    }
    public async Task<byte[]> GenerateCopyAsync(ClaimsPrincipal user, Guid id, Guid revision, string password)
    {
        var a = await RequireAsync(user); if (!a.Print) throw new UnauthorizedAccessException(); await ConfirmAsync(a.Actor, password);
        await IssueGate.WaitAsync();
        try
        {
            await using var db = await contexts.CreateDbContextAsync(); var c = await FindAsync(db, id, revision); RequireStatus(c, ControlledCopyStatus.AUTHORISED); CheckCustody(a, c);
            await RequireCurrentAsync(db, c); await StaffAsync(db, c.CustodianStaffId);
            var (_, v) = await SourceAsync(db, c.DocumentVersionId); using var stream = await storage.ReadFileAsync(v.LocalFilePath!); using var bytes = new MemoryStream(); await stream.CopyToAsync(bytes);
            var content = bytes.ToArray(); if (!string.Equals(Convert.ToHexString(SHA256.HashData(content)), c.SourceSha256, StringComparison.OrdinalIgnoreCase)) throw new ControlledRecordValidationException("El archivo no coincide con la huella autorizada. No se ha emitido copia; investigue la integridad del original.");
            c.GeneratedAt = DateTime.UtcNow; c.GeneratedByName = a.Actor.Name; c.Status = ControlledCopyStatus.AWAITING_PLACEMENT; c.RevisionToken = Guid.NewGuid();
            var output = pdf.OperationalCopy(c, content, await LaboratoryAsync(db)); c.GeneratedPdfSha256 = Convert.ToHexString(SHA256.HashData(output));
            Audit(db, a.Actor, "ISSUE_COPY", c.Id, "PDF generado una vez; pendiente de confirmar impresión y ubicación física. SHA-256 " + c.GeneratedPdfSha256); await db.SaveChangesAsync(); return output;
        }
        finally { IssueGate.Release(); }
    }
    public async Task ConfirmPlacementAsync(ClaimsPrincipal user, Guid id, Guid revision, DateTime printedOn, string notes, string password)
    {
        var a = await RequireAsync(user); if (!a.Edit) throw new UnauthorizedAccessException(); Required(notes, "confirmación de impresión, identificación, ubicación autorizada y custodia", 4000); await ConfirmAsync(a.Actor, password);
        await using var db = await contexts.CreateDbContextAsync(); var c = await FindAsync(db, id, revision); CheckCustody(a, c); RequireStatus(c, ControlledCopyStatus.AWAITING_PLACEMENT); await RequireCurrentAsync(db, c); await StaffAsync(db, c.CustodianStaffId);
        if (printedOn.Date > DateTime.Today || printedOn.Date < c.GeneratedAt!.Value.ToLocalTime().Date) throw new ControlledRecordValidationException("La impresión no puede ser futura ni anterior a la generación del PDF.");
        c.PrintedOn = printedOn.Date; c.PlacedAt = DateTime.UtcNow; c.PlacedByName = a.Actor.Name; c.PlacementNotes = notes.Trim(); c.Status = ControlledCopyStatus.ACTIVE; c.RevisionToken = Guid.NewGuid();
        Audit(db, a.Actor, "CONFIRM_PLACEMENT", c.Id, notes); await db.SaveChangesAsync();
    }
    public async Task ReviewAsync(ClaimsPrincipal user, Guid id, Guid revision, ControlledCopyReviewData input, string password)
    {
        var a = await RequireAsync(user); if (!a.Edit) throw new UnauthorizedAccessException(); await ConfirmAsync(a.Actor, password);
        var p = Clone<ControlledCopyReviewData>(input); Required(p.Conclusion, "conclusión y acciones de revisión", 4000);
        var kinds = Enum.GetValues<ControlledCopyCheck>();
        if (p.Checks == null || p.Checks.Count != kinds.Length || p.Checks.Select(k => k.Kind).Distinct().Count() != kinds.Length || p.Checks.Any(k => !Enum.IsDefined(k.Kind) || k.Notes?.Length > 2000 || (!k.Passed && string.IsNullOrWhiteSpace(k.Notes)))) throw new ControlledRecordValidationException("Complete las siete comprobaciones y explique cada incumplimiento.");
        await using var db = await contexts.CreateDbContextAsync(); var c = await FindAsync(db, id, revision); CheckCustody(a, c);
        if (c.Status is not (ControlledCopyStatus.ACTIVE or ControlledCopyStatus.WITHDRAWAL_REQUIRED)) throw new ControlledRecordValidationException("Solo se revisa una copia puesta en uso o pendiente de retirada.");
        var previousDate = await db.ControlledCopyReviews.IgnoreQueryFilters().Where(r => r.CopyId == id).OrderByDescending(r => r.RecordedAt).Select(r => r.DataJson).FirstOrDefaultAsync();
        var minimum = previousDate == null ? c.PrintedOn!.Value.Date : Read<ControlledCopyReviewData>(previousDate).OnDate.Date;
        if (p.OnDate.Date < minimum || p.OnDate.Date > DateTime.Today || p.NextReviewOn.Date <= DateTime.Today) throw new ControlledRecordValidationException("Revise las fechas: actividad no futura ni anterior a la última revisión/impresión; próxima revisión futura.");
        if (Request(c).ValidUntil?.Date < p.NextReviewOn.Date) throw new ControlledRecordValidationException("La próxima revisión no puede superar la duración autorizada de la copia temporal.");
        var warning = await WarningAsync(db, c, true); var accepted = c.Status == ControlledCopyStatus.ACTIVE && warning == null && p.Checks.All(k => k.Passed);
        var record = new ControlledCopyReview { Id = Guid.NewGuid(), CopyId = id, RecordedByUserId = a.Actor.UserId, RecordedByName = a.Actor.Name, DataJson = JsonSerializer.Serialize(p), Accepted = accepted, SourceStateSnapshot = warning ?? "Identidad, versión aprobada y fechas de vigencia comprobadas en QMS" };
        db.ControlledCopyReviews.Add(record); if (accepted) c.NextReviewOn = p.NextReviewOn.Date; else c.Status = ControlledCopyStatus.WITHDRAWAL_REQUIRED;
        c.RevisionToken = Guid.NewGuid(); Audit(db, a.Actor, "REVIEW_COPY", id, p.Conclusion); Audit(db, a.Actor, "CREATE", record.Id, "Revisión de copia " + c.CopyNumber, nameof(ControlledCopyReview)); await db.SaveChangesAsync();
    }
    public async Task EndAsync(ClaimsPrincipal user, Guid id, Guid revision, ControlledCopyStatus status, string reason, RestrictedEvidenceReference evidence, string password)
    {
        var a = await RequireAsync(user); await ConfirmAsync(a.Actor, password); Required(reason, "motivo y actuación real", 4000);
        await using var db = await contexts.CreateDbContextAsync(); var c = await FindAsync(db, id, revision);
        if (status == ControlledCopyStatus.ANNULLED) { if (!a.Annul) throw new UnauthorizedAccessException(); RequireStatus(c, ControlledCopyStatus.REQUESTED); }
        else if (status == ControlledCopyStatus.REJECTED) { if (!a.Manage) throw new UnauthorizedAccessException(); RequireStatus(c, ControlledCopyStatus.REQUESTED); }
        else if (status == ControlledCopyStatus.WITHDRAWN)
        {
            if (!a.Edit) throw new UnauthorizedAccessException(); CheckCustody(a, c);
            if (c.Status is not (ControlledCopyStatus.AUTHORISED or ControlledCopyStatus.AWAITING_PLACEMENT or ControlledCopyStatus.ACTIVE or ControlledCopyStatus.WITHDRAWAL_REQUIRED)) throw new ControlledRecordValidationException("La copia ya está finalizada o no fue autorizada.");
            c.WithdrawalEvidenceSnapshot = RestrictedEvidenceData.Require(evidence);
        }
        else throw new ControlledRecordValidationException("Decisión final no permitida.");
        c.Status = status; c.EndedAt = DateTime.UtcNow; c.EndedByName = a.Actor.Name; c.EndReason = reason.Trim(); c.RevisionToken = Guid.NewGuid();
        Audit(db, a.Actor, status.ToString(), c.Id, reason); await db.SaveChangesAsync();
    }
    public async Task LogExportAsync(ClaimsPrincipal user, Guid id, byte[] bytes)
    {
        var a = await RequireAsync(user); if (!a.Print) throw new UnauthorizedAccessException(); await using var db = await contexts.CreateDbContextAsync();
        if (id != Guid.Empty && !await db.ControlledCopies.IgnoreQueryFilters().AnyAsync(c => c.Id == id)) throw new ControlledRecordValidationException("No existe la copia.");
        Audit(db, a.Actor, "PRINT", id, "Registro documental PDF, no es una emisión de copia operativa; SHA-256 " + Convert.ToHexString(SHA256.HashData(bytes))); await db.SaveChangesAsync();
    }
    public async Task<string> LaboratoryAsync() { await using var db = await contexts.CreateDbContextAsync(); return await LaboratoryAsync(db); }
    private static async Task<string> LaboratoryAsync(QmsDbContext db) => await db.SystemSettings.Where(s => s.Key == "LaboratoryName").Select(s => s.Value).FirstOrDefaultAsync() ?? "QMSFlowDoc";
    private static async Task<string?> WarningAsync(QmsDbContext db, ControlledCopy c, bool ignoreCopyReview = false)
    {
        var d = await db.Documents.AsNoTracking().SingleOrDefaultAsync(d => d.Id == c.DocumentId);
        var v = await db.DocumentVersions.AsNoTracking().SingleOrDefaultAsync(v => v.Id == c.DocumentVersionId);
        if (v?.UrgentValidUntil?.Date < DateTime.Today) return "RETIRAR / NO USAR: venció la vigencia temporal urgente de la fuente.";
        if (d == null || v == null || !IsApproved(d, v) || SourceSnapshot(d, v) != c.SourceSnapshot || !string.Equals(v.Sha256, c.SourceSha256, StringComparison.OrdinalIgnoreCase)) return "RETIRAR / NO USAR: el documento, versión, aprobación o identificación ya no coincide con la fuente autorizada.";
        if (Request(c).ValidUntil?.Date < DateTime.Today) return "RETIRAR / NO USAR: venció la duración autorizada de la copia.";
        if (d.NextReviewDue?.Date < DateTime.Today) return "NO USAR hasta comprobar vigencia: revisión del documento vencida.";
        if (!ignoreCopyReview && c.NextReviewOn.Date < DateTime.Today) return "NO USAR hasta revisión: revisión de la copia vencida.";
        if (!await db.StaffProfiles.AnyAsync(s => s.Id == c.CustodianStaffId && s.IsActive && s.UserId == c.CustodianUserId && s.User != null && s.User.IsActive)) return "RETIRAR / REASIGNAR: la custodia ya no corresponde a una cuenta y perfil activos.";
        return c.Status == ControlledCopyStatus.WITHDRAWAL_REQUIRED ? "RETIRAR / NO USAR: existe una revisión no conforme; no se rehabilita esta copia sobrescribiendo el fallo." : null;
    }
    private static async Task RequireCurrentAsync(QmsDbContext db, ControlledCopy c) { var warning = await WarningAsync(db, c); if (warning != null) throw new ControlledRecordValidationException(warning); }
    private static async Task<(Document, DocumentVersion)> SourceAsync(QmsDbContext db, Guid id)
    {
        var v = await db.DocumentVersions.AsNoTracking().SingleOrDefaultAsync(v => v.Id == id) ?? throw new ControlledRecordValidationException("Seleccione una versión documental.");
        var d = await db.Documents.AsNoTracking().SingleOrDefaultAsync(d => d.Id == v.DocumentId);
        if (d == null || !IsApproved(d, v) || d.NextReviewDue?.Date < DateTime.Today || string.IsNullOrWhiteSpace(v.LocalFilePath) || v.MimeType != "application/pdf" || v.Sha256?.Length != 64 || !v.Sha256.All(Uri.IsHexDigit)) throw new ControlledRecordValidationException("La fuente debe ser PDF aprobado, actual, en vigor, con revisión vigente, archivo y huella válidos.");
        if (v.UrgentValidUntil?.Date < DateTime.Today) throw new ControlledRecordValidationException("La vigencia urgente de la fuente está vencida; no se emiten copias.");
        return (d, v);
    }
    private static bool IsApproved(Document d, DocumentVersion v) => d.Status == DocumentStatus.APPROVED && v.IsCurrent && v.ApprovalDate.HasValue && v.ApprovalDate <= DateTime.UtcNow && v.ApprovedByUserId.HasValue && v.EffectiveFrom.HasValue && v.EffectiveFrom >= v.ApprovalDate && v.EffectiveFrom <= DateTime.UtcNow;
    private static string SourceSnapshot(Document d, DocumentVersion v) => $"{d.DocCode} · {d.Title} · versión {v.VersionLabel}\nDocumento {d.Id}; versión {v.Id}; archivo {v.FileName}; SHA-256 {v.Sha256}\nAprobación {v.ApprovalDate:O}; aprobador ID {v.ApprovedByUserId}; entrada en vigor {v.EffectiveFrom:O}";
    private static async Task<StaffProfile> StaffAsync(QmsDbContext db, Guid id) => await db.StaffProfiles.AsNoTracking().Include(s => s.User).SingleOrDefaultAsync(s => s.Id == id && s.IsActive && s.User != null && s.User.IsActive) ?? throw new ControlledRecordValidationException("El custodio debe tener perfil y cuenta activos en Personal.");
    private static async Task<ControlledCopy> FindAsync(QmsDbContext db, Guid id, Guid revision) { var c = await db.ControlledCopies.IgnoreQueryFilters().SingleOrDefaultAsync(c => c.Id == id) ?? throw new ControlledRecordValidationException("No existe la copia."); if (c.RevisionToken != revision) throw new DbUpdateConcurrencyException(); return c; }
    private static void CheckCustody(ControlledCopyAccess a, ControlledCopy c) { if (!a.Manage && c.CustodianUserId != a.Actor.UserId) throw new UnauthorizedAccessException(); }
    private static void RequireStatus(ControlledCopy c, ControlledCopyStatus status) { if (c.Status != status) throw new ControlledRecordValidationException("La operación no corresponde al estado actual de la copia."); }
    private static void ValidateRequest(ControlledCopyRequest p) { Required(p.Location, "ubicación autorizada", 500); Required(p.Reason, "necesidad de copia impresa", 4000); Required(p.WithdrawalProcedure, "mecanismo de revisión y retirada", 4000); if (p.ReviewDueOn.Date <= DateTime.Today || p.ValidUntil?.Date < DateTime.Today || p.ValidUntil?.Date < p.ReviewDueOn.Date) throw new ControlledRecordValidationException("La revisión debe ser futura y no posterior al fin de una copia temporal."); }
    private async Task ConfirmAsync(ControlledRecordActor a, string password)
    {
        var cached = await users.FindByIdAsync(a.UserId.ToString()); await using var db = await contexts.CreateDbContextAsync(); var current = await db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == a.UserId);
        if (cached == null || current == null || !current.IsActive || string.IsNullOrEmpty(password) || current.LockoutEnabled && current.LockoutEnd > DateTimeOffset.UtcNow) throw new ControlledRecordValidationException("Confirme con su contraseña actual; cuenta activa y no bloqueada.");
        if (cached.PasswordHash != current.PasswordHash || cached.SecurityStamp != current.SecurityStamp) throw new ControlledRecordValidationException("Las credenciales cambiaron: cierre sesión y vuelva a identificarse.");
        cached.AccessFailedCount = current.AccessFailedCount; cached.LockoutEnd = current.LockoutEnd; cached.LockoutEnabled = current.LockoutEnabled;
        if (!await users.CheckPasswordAsync(cached, password)) { await users.AccessFailedAsync(cached); throw new ControlledRecordValidationException("No se pudo confirmar la identidad."); } await users.ResetAccessFailedCountAsync(cached);
    }
    public static ControlledCopyRequest Request(ControlledCopy c) => Read<ControlledCopyRequest>(c.RequestJson);
    public static ControlledCopyReviewData Review(ControlledCopyReview r) => Read<ControlledCopyReviewData>(r.DataJson);
    private static T Clone<T>(T value) => Read<T>(JsonSerializer.Serialize(value));
    private static T Read<T>(string json) { try { return JsonSerializer.Deserialize<T>(json) ?? throw new JsonException(); } catch (JsonException) { throw new ControlledRecordValidationException("Formato de registro no válido."); } }
    private static void Required(string? s, string label, int max) { if (string.IsNullOrWhiteSpace(s) || s.Length > max) throw new ControlledRecordValidationException($"Indique {label} (máximo {max} caracteres)."); }
    private static void Audit(QmsDbContext db, ControlledRecordActor a, string action, Guid id, string reason, string type = nameof(ControlledCopy)) => db.AuditLogs.Add(new AuditLog { UserId = a.UserId, UserName = a.Name, EntityType = type, EntityId = id, Action = action, Reason = reason, Details = "Control documental: copias impresas", Result = "Success" });
    public static string Status(ControlledCopyStatus s) => s switch { ControlledCopyStatus.REQUESTED => "Solicitud pendiente", ControlledCopyStatus.AUTHORISED => "Autorizada; sin emitir", ControlledCopyStatus.AWAITING_PLACEMENT => "PDF emitido; pendiente de impresión/ubicación", ControlledCopyStatus.ACTIVE => "En uso (comprobar avisos de vigencia)", ControlledCopyStatus.WITHDRAWAL_REQUIRED => "Retirada requerida; no usar", ControlledCopyStatus.WITHDRAWN => "Retirada / emisión cancelada", ControlledCopyStatus.REJECTED => "Solicitud rechazada", _ => "Solicitud anulada" };
    public static string Check(ControlledCopyCheck k) => k switch { ControlledCopyCheck.LOCATION => "Existe en la ubicación autorizada", ControlledCopyCheck.IDENTIFICATION => "Identificada como copia controlada", ControlledCopyCheck.CURRENT_VERSION => "Versión coincide con la vigente del gestor", ControlledCopyCheck.LEGIBILITY => "Íntegra y legible", ControlledCopyCheck.NO_UNAUTHORISED_ANNOTATIONS => "Sin anotaciones no autorizadas", ControlledCopyCheck.STILL_NEEDED => "Continúa siendo necesaria", _ => "Registro de revisión actualizado" };
}

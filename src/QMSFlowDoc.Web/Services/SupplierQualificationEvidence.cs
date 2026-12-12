using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using QMSFlowDoc.Application.Services.Documents;
using QMSFlowDoc.Domain.Entities;
using QMSFlowDoc.Infrastructure.Persistence;
using QMSFlowDoc.Infrastructure.Services.Documents;

namespace QMSFlowDoc.Web.Services;

public sealed record SupplierEvidenceOption(Guid Id, string Label);
public sealed record SupplierEvidenceFile(byte[] Bytes, string Code, string Version, bool Historical);

public sealed partial class SupplierQualificationService
{
    private const int EvidenceMaxBytes = 30_000_000;

    public static IEnumerable<(string Key, string Label, SupplierDocumentEvidence? Pdf, RestrictedEvidenceReference External)>
        EvidenceSlots(SupplierQualificationData p)
    {
        yield return ("dossier", "Dossier de cualificación", p.DossierPdf, p.Dossier);
        yield return ("technical", "Valoración técnica", p.TechnicalReviewPdf, p.TechnicalReview);
        yield return ("quality", "Revisión de Calidad", p.QualityReviewPdf, p.QualityReview);
    }

    public static IReadOnlyList<string> EvidenceIssues(SupplierQualificationData p)
    {
        var issues = new List<string>();
        foreach (var slot in EvidenceSlots(p))
        {
            if (slot.Pdf is { VersionId: var id } && id != Guid.Empty)
            {
                if (string.IsNullOrWhiteSpace(slot.Pdf.Code) || string.IsNullOrWhiteSpace(slot.Pdf.Version)
                    || !ValidHash(slot.Pdf.Sha256))
                    issues.Add($"{slot.Label}: guarde la versión seleccionada antes de confirmar.");
                continue;
            }
            if (slot.External is null || string.IsNullOrWhiteSpace(slot.External.Code))
            {
                issues.Add($"{slot.Label}: seleccione un PDF del Gestor Documental o complete la referencia externa.");
                continue;
            }
            try { DocumentReviewPolicy.Evidence(slot.External, slot.Label); }
            catch (DocumentWorkflowException ex) { issues.Add($"{slot.Label}: {ex.Message}"); }
        }
        return issues;
    }

    public async Task<IReadOnlyList<SupplierEvidenceOption>> DocumentEvidenceOptionsAsync(ClaimsPrincipal user)
    {
        await RequireAsync(user);
        if ((await access.GetAsync(user, "Documents"))?.Permissions.CanRead != true) return [];
        await using var db = await contexts.CreateDbContextAsync();
        var now = DateTime.UtcNow;
        var today = DateTime.Today;
        var candidates = await (from v in db.DocumentVersions.AsNoTracking()
            join d in db.Documents.AsNoTracking() on v.DocumentId equals d.Id
            where d.Status == DocumentStatus.APPROVED && (d.NextReviewDue == null || d.NextReviewDue >= today)
                && v.IsCurrent && !v.IsCandidate && v.ApprovedByUserId != null && v.ApprovalDate <= now
                && v.EffectiveFrom <= now && v.UrgentValidUntil == null
                && v.MimeType == "application/pdf" && v.LocalFilePath != null && v.Sha256 != null
            orderby d.DocCode, v.VersionLabel
            select new { v.Id, d.DocCode, d.Title, v.VersionLabel, v.Sha256, v.LocalFilePath }).ToListAsync();
        return candidates.Where(v => ValidHash(v.Sha256) && !string.IsNullOrWhiteSpace(v.LocalFilePath))
            .Select(v => new SupplierEvidenceOption(v.Id, $"{v.DocCode} · {v.Title} · v{v.VersionLabel}")).ToList();
    }

    private static bool ValidHash(string? value) => value?.Length == 64 && value.All(Uri.IsHexDigit);

    private static bool IsEligible(Document d, DocumentVersion v)
    {
        var now = DateTime.UtcNow;
        return !d.IsDeleted && d.Status == DocumentStatus.APPROVED && v.IsCurrent && !v.IsCandidate
            && v.ApprovedByUserId.HasValue && v.ApprovalDate <= now && v.EffectiveFrom <= now
            && v.UrgentValidUntil == null && (d.NextReviewDue == null || d.NextReviewDue.Value.Date >= DateTime.Today);
    }

    private static async Task RequireDocumentsAsync(QmsDbContext db, ControlledRecordActor actor)
    {
        try { await DocumentControlSupport.PermissionAsync(db, actor.UserId, "Documents", p => p.CanRead); }
        catch (DocumentWorkflowException) { throw new UnauthorizedAccessException("Se necesita permiso de lectura del Gestor Documental."); }
    }

    private static async Task<(Document Document, DocumentVersion Version)> LoadEvidenceAsync(
        QmsDbContext db, Guid id, string label, bool forNewDecision)
    {
        var v = await db.DocumentVersions.AsNoTracking().SingleOrDefaultAsync(v => v.Id == id);
        var d = v is null ? null : await db.Documents.IgnoreQueryFilters().AsNoTracking().SingleOrDefaultAsync(d => d.Id == v.DocumentId);
        if (d is null || v is null || !string.Equals(v.MimeType, "application/pdf", StringComparison.Ordinal)
            || string.IsNullOrWhiteSpace(v.LocalFilePath) || !ValidHash(v.Sha256))
            throw new DocumentWorkflowException($"{label}: no se encuentra una versión PDF identificada con huella.");
        if (forNewDecision && !IsEligible(d, v))
            throw new DocumentWorkflowException($"{label}: seleccione una versión aprobada y vigente del Gestor Documental.");
        return (d, v);
    }

    private static async Task PinDocumentEvidenceAsync(QmsDbContext db, ControlledRecordActor actor, SupplierQualificationData p)
    {
        if (!EvidenceSlots(p).Any(s => s.Pdf is { VersionId: var id } && id != Guid.Empty)) return;
        await RequireDocumentsAsync(db, actor);
        var resolved = new Dictionary<Guid, (Document Document, DocumentVersion Version)>();
        foreach (var slot in EvidenceSlots(p))
        {
            if (slot.Pdf is not { } pdf || pdf.VersionId == Guid.Empty) continue;
            if (pdf.LocationInPdf?.Length > 300)
                throw new DocumentWorkflowException($"{slot.Label}: la página o sección admite hasta 300 caracteres.");
            if (!resolved.TryGetValue(pdf.VersionId, out var source))
                resolved[pdf.VersionId] = source = await LoadEvidenceAsync(db, pdf.VersionId, slot.Label, true);
            pdf.Code = source.Document.DocCode;
            pdf.Title = source.Document.Title;
            pdf.Version = source.Version.VersionLabel;
            pdf.Sha256 = source.Version.Sha256!;
            pdf.LocationInPdf = pdf.LocationInPdf?.Trim() ?? "";
            // Each slot uses exactly one source. Do not retain stale external metadata for it.
            switch (slot.Key)
            {
                case "dossier": p.Dossier = new(); break;
                case "technical": p.TechnicalReview = new(); break;
                case "quality": p.QualityReview = new(); break;
            }
        }
    }

    private async Task VerifyDocumentEvidenceAsync(QmsDbContext db, ControlledRecordActor actor, SupplierQualificationData p)
    {
        if (!EvidenceSlots(p).Any(s => s.Pdf is { VersionId: var id } && id != Guid.Empty)) return;
        await RequireDocumentsAsync(db, actor);
        var verified = new Dictionary<Guid, string>();
        foreach (var slot in EvidenceSlots(p))
        {
            if (slot.Pdf is not { } pdf || pdf.VersionId == Guid.Empty) continue;
            if (!verified.TryGetValue(pdf.VersionId, out var hash))
            {
                var (_, version) = await LoadEvidenceAsync(db, pdf.VersionId, slot.Label, true);
                EnsurePinnedHash(pdf, version, slot.Label);
                await ReadVerifiedPdfAsync(version, slot.Label);
                verified[pdf.VersionId] = hash = version.Sha256!;
            }
            if (!string.Equals(hash, pdf.Sha256, StringComparison.OrdinalIgnoreCase))
                throw new DocumentWorkflowException($"{slot.Label}: la huella de la versión guardada no coincide.");
        }
    }

    private static void EnsurePinnedHash(SupplierDocumentEvidence pdf, DocumentVersion version, string label)
    {
        if (!ValidHash(pdf.Sha256) || !string.Equals(pdf.Sha256, version.Sha256, StringComparison.OrdinalIgnoreCase))
            throw new DocumentWorkflowException($"{label}: la huella de la versión guardada no coincide.");
    }

    private async Task<byte[]> ReadVerifiedPdfAsync(DocumentVersion version, string label)
    {
        byte[] bytes;
        try
        {
            using var source = await storage.ReadFileAsync(version.LocalFilePath!);
            using var output = new MemoryStream();
            var buffer = new byte[81920];
            int count;
            while ((count = await source.ReadAsync(buffer.AsMemory())) != 0)
            {
                if (output.Length + count > EvidenceMaxBytes)
                    throw new DocumentWorkflowException($"{label}: el PDF supera 30 MB.");
                await output.WriteAsync(buffer.AsMemory(0, count));
            }
            bytes = output.ToArray();
        }
        catch (IOException) { throw new DocumentWorkflowException($"{label}: el PDF no está disponible en el repositorio documental."); }
        catch (UnauthorizedAccessException) { throw new DocumentWorkflowException($"{label}: el servidor no puede leer el PDF del repositorio documental."); }
        if (!bytes.AsSpan().StartsWith("%PDF-"u8) || !string.Equals(Convert.ToHexString(SHA256.HashData(bytes)), version.Sha256, StringComparison.OrdinalIgnoreCase))
            throw new DocumentWorkflowException($"{label}: el archivo no es un PDF identificado o no coincide con la huella registrada.");
        return bytes;
    }

    public async Task<SupplierEvidenceFile> OpenDocumentEvidenceAsync(ClaimsPrincipal user, Guid assessmentId, string key)
    {
        var actor = await RequireAsync(user);
        await using var db = await contexts.CreateDbContextAsync();
        await RequireDocumentsAsync(db, actor);
        var assessment = await db.SupplierQualifications.AsNoTracking().SingleOrDefaultAsync(r => r.Id == assessmentId);
        if (assessment is null) throw new DocumentWorkflowException("No existe la evaluación.");
        Integrity(assessment);
        var slot = EvidenceSlots(Data(assessment)).FirstOrDefault(s => s.Key == key);
        if (slot.Pdf is not { } pdf || pdf.VersionId == Guid.Empty)
            throw new DocumentWorkflowException("No hay un PDF del Gestor Documental vinculado en ese apartado.");
        var (document, version) = await LoadEvidenceAsync(db, pdf.VersionId, slot.Label, false);
        EnsurePinnedHash(pdf, version, slot.Label);
        var bytes = await ReadVerifiedPdfAsync(version, slot.Label);
        await RequireAsync(user);
        await RequireDocumentsAsync(db, actor);
        DocumentControlSupport.Audit(db, actor.UserId, actor.Name, "VIEW_SUPPLIER_EVIDENCE", nameof(SupplierQualification),
            assessmentId, $"{slot.Key}; versión {pdf.VersionId}; SHA-256 {pdf.Sha256}");
        await db.SaveChangesAsync();
        return new(bytes, pdf.Code, pdf.Version, !IsEligible(document, version));
    }
}

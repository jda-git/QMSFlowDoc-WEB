using Microsoft.EntityFrameworkCore;
using QMSFlowDoc.Application.Services.Documents;
using QMSFlowDoc.DocumentStorage;
using QMSFlowDoc.Domain.Entities;
using QMSFlowDoc.Domain.Identity;
using Microsoft.AspNetCore.Identity;
using QMSFlowDoc.Infrastructure.Persistence;
using QMSFlowDoc.Shared.DTOs;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace QMSFlowDoc.Infrastructure.Services.Documents;

/// <summary>
/// Implementación del servicio de gestión de documentos (ISO 15189) mediante EF Core y almacenamiento centralizado
/// </summary>
public class DocumentService : IDocumentService
{
    private readonly QmsDbContext _context;
    private readonly IDocumentStorageService _storageService;
    private readonly UserManager<ApplicationUser> _userManager;

    public DocumentService(QmsDbContext context, IDocumentStorageService storageService, UserManager<ApplicationUser> userManager)
    {
        _context = context;
        _storageService = storageService;
        _userManager = userManager;
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<DocumentDto>> GetDocumentsAsync(bool includeObsolete = false)
    {
        var query = _context.Documents.AsQueryable();
        if (!includeObsolete)
        {
            query = query.Where(d => d.Status != DocumentStatus.OBSOLETE);
        }

        var list = await query
            .Select(d => new
            {
                d.Id,
                d.DocCode,
                d.Title,
                d.FolderId,
                d.DocumentTypeId,
                TypeName = d.DocumentType != null ? d.DocumentType.Name : null,
                d.Area,
                d.Process,
                d.OwnerUserId,
                d.Status,
                ReviewIntervalMonths = d.ReviewIntervalMonths ?? 12,
                d.NextReviewDue,
                d.CreatedAt,
                d.UpdatedAt,
                CurrentVersionLabel = d.Versions.Where(v => v.IsCurrent).Select(v => v.VersionLabel).FirstOrDefault() ?? ""
            })
            .ToListAsync();

        return list.Select(x => new DocumentDto
        {
            Id = x.Id,
            DocCode = x.DocCode,
            Title = x.Title,
            FolderId = x.FolderId,
            DocumentTypeId = x.DocumentTypeId,
            TypeName = x.TypeName,
            Area = x.Area,
            Process = x.Process,
            OwnerUserId = x.OwnerUserId,
            Status = (QMSFlowDoc.Shared.Models.DocumentStatus)x.Status,
            ReviewIntervalMonths = x.ReviewIntervalMonths,
            NextReviewDue = x.NextReviewDue,
            CreatedAt = x.CreatedAt,
            UpdatedAt = x.UpdatedAt,
            CurrentVersionLabel = x.CurrentVersionLabel
        }).ToList();
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<DocumentType>> GetDocumentTypesAsync()
    {
        return await _context.DocumentTypes.ToListAsync();
    }

    /// <inheritdoc/>
    public async Task<Document?> GetDocumentByIdAsync(Guid id)
    {
        return await _context.Documents
            .AsNoTracking()
            .Include(d => d.DocumentType)
            .Include(d => d.Folder)
            .Include(d => d.Versions)
            .FirstOrDefaultAsync(d => d.Id == id);
    }

    /// <inheritdoc/>
    public async Task<Document?> CreateDocumentAsync(CreateDocumentRequest request, Guid? ownerUserId)
    {
        if (await _context.Documents.AnyAsync(d => d.DocCode == request.DocCode && !d.IsDeleted))
        {
            throw new InvalidOperationException($"Ya existe un documento activo registrado con el código '{request.DocCode}'.");
        }

        var doc = new Document
        {
            Id = Guid.NewGuid(),
            DocCode = request.DocCode,
            Title = request.Title,
            DocumentTypeId = request.DocumentTypeId,
            FolderId = request.FolderId,
            Area = request.Area,
            Process = request.Process,
            OwnerUserId = ownerUserId,
            Status = DocumentStatus.DRAFT,
            ReviewIntervalMonths = request.ReviewIntervalMonths ?? 12,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        if (doc.ReviewIntervalMonths > 0)
        {
            doc.NextReviewDue = DateTime.UtcNow.AddMonths(doc.ReviewIntervalMonths.Value);
        }

        _context.Documents.Add(doc);
        await _context.SaveChangesAsync();
        return doc;
    }

    /// <inheritdoc/>
    public async Task<Document?> CreateDocumentWithInitialFileAsync(
        CreateDocumentRequest request,
        byte[] fileData,
        string fileName,
        string contentType,
        Guid? ownerUserId,
        string username)
    {
        if (await _context.Documents.AnyAsync(d => d.DocCode == request.DocCode && !d.IsDeleted))
        {
            throw new InvalidOperationException($"Ya existe un documento activo registrado con el código '{request.DocCode}'.");
        }

        if (!Path.GetExtension(fileName).Equals(".pdf", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Solo se permiten archivos .PDF en el gestor documental.");
        }

        var doc = new Document
        {
            Id = Guid.NewGuid(),
            DocCode = request.DocCode,
            Title = request.Title,
            DocumentTypeId = request.DocumentTypeId,
            FolderId = request.FolderId,
            Area = request.Area,
            Process = request.Process,
            OwnerUserId = ownerUserId,
            Status = DocumentStatus.DRAFT,
            ReviewIntervalMonths = request.ReviewIntervalMonths ?? 12,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        if (doc.ReviewIntervalMonths > 0)
        {
            doc.NextReviewDue = DateTime.UtcNow.AddMonths(doc.ReviewIntervalMonths.Value);
        }

        var folderName = "General";
        if (request.FolderId.HasValue)
        {
            folderName = await _context.Folders
                .Where(f => f.Id == request.FolderId.Value)
                .Select(f => f.Name)
                .FirstOrDefaultAsync() ?? "General";
        }

        DocumentStorageResult? storageResult = null;
        try
        {
            using var stream = new MemoryStream(fileData);
            storageResult = await _storageService.SaveFileAsync(stream, fileName, $"Documentos\\{folderName}");

            var (major, minor, label) = ParseVersionLabel(request.VersionLabel, 1, 0);
            var initialVersion = new DocumentVersion
            {
                Id = Guid.NewGuid(),
                DocumentId = doc.Id,
                VersionMajor = major,
                VersionMinor = minor,
                VersionLabel = label,
                ChangeSummary = "Archivo de versión inicial",
                CreatedByUserId = ownerUserId,
                CreatedAt = DateTime.UtcNow,
                FileName = fileName,
                LocalFilePath = storageResult.RelativePath,
                MimeType = contentType,
                Sha256 = storageResult.Sha256Hash,
                IsCurrent = true
            };

            doc.Versions.Add(initialVersion);
            _context.Documents.Add(doc);
            await LogAuditAsync("CREATE", "Document", doc.Id, $"Registró documento con versión inicial: '{doc.Title}' ({doc.DocCode})", ownerUserId, username);
            await LogAuditAsync("UPLOAD", "Document", doc.Id, $"Cargada versión inicial {initialVersion.VersionLabel} del archivo: {fileName}", ownerUserId, username);
            await _context.SaveChangesAsync();
            return doc;
        }
        catch
        {
            if (storageResult != null)
            {
                await _storageService.ArchiveFileAsync(storageResult.RelativePath);
            }

            throw;
        }
    }

    /// <inheritdoc/>
    public async Task<bool> UpdateDocumentAsync(Guid id, CreateDocumentRequest request, Guid? userId, string username)
    {
        var doc = await _context.Documents.FindAsync(id);
        if (doc == null) return false;
        await _context.Entry(doc).ReloadAsync();
        if (await _context.DocumentPublications.AnyAsync(p => p.DocumentId == id && p.OpenSlot != null)) throw new DocumentWorkflowException("La identificación de una publicación abierta está fijada. Resuelva o cancele su preparación antes de editar metadatos.");
        if (doc.Status == DocumentStatus.APPROVED && (doc.DocCode != request.DocCode || doc.Title != request.Title || doc.DocumentTypeId != request.DocumentTypeId || doc.Area != request.Area || doc.Process != request.Process || (request.ReviewIntervalMonths.HasValue && doc.ReviewIntervalMonths != request.ReviewIntervalMonths)))
            throw new DocumentWorkflowException("Los metadatos de una versión aprobada no se sobrescriben. Cargue una nueva versión y complete su control previo; para ampliar la revisión sin cambiar contenido utilice Revisión documental sin cambios.");

        if (doc.DocCode != request.DocCode && await _context.Documents.AnyAsync(d => d.DocCode == request.DocCode && d.Id != id && !d.IsDeleted))
        {
            throw new InvalidOperationException($"Ya existe otro documento activo registrado con el código '{request.DocCode}'.");
        }

        var previousReviewInterval = doc.ReviewIntervalMonths;

        doc.DocCode = request.DocCode;
        doc.Title = request.Title;
        doc.DocumentTypeId = request.DocumentTypeId;
        doc.FolderId = request.FolderId;
        doc.Area = request.Area;
        doc.Process = request.Process;
        doc.ReviewIntervalMonths = request.ReviewIntervalMonths ?? doc.ReviewIntervalMonths;
        doc.UpdatedAt = DateTime.UtcNow;

        // El estado no se puede actualizar directamente mediante metadatos, se ignora request.Status
        
        if (doc.ReviewIntervalMonths.HasValue &&
            doc.ReviewIntervalMonths.Value > 0 &&
            doc.ReviewIntervalMonths != previousReviewInterval)
        {
            doc.NextReviewDue = DateTime.UtcNow.AddMonths(doc.ReviewIntervalMonths.Value);
        }

        await LogAuditAsync("EDIT", "Document", id, $"Editó metadatos del documento: '{doc.Title}' ({doc.DocCode})", userId, username);
        return await _context.SaveChangesAsync() > 0;
    }

    /// <inheritdoc/>
    public async Task<bool> UpdateStatusAsync(Guid id, DocumentStatus newStatus, string comments, Guid? userId, string username, string? confirmPassword = null, Guid? expectedVersionId = null, Guid? controlRevision = null)
    {
        if (!userId.HasValue) throw new DocumentWorkflowException("Usuario no identificado para la decisión documental.");
        DocumentReviewPolicy.Required(comments, "justificación de la decisión", 4000);
        var account = await DocumentControlSupport.PermissionAsync(_context, userId.Value, "Documents", p => newStatus == DocumentStatus.APPROVED ? p.CanApprove : p.CanEdit);
        if (newStatus == DocumentStatus.APPROVED)
        {
            await DocumentControlSupport.PermissionAsync(_context, userId.Value, "DocumentReviews", p => p.CanApprove);
            await DocumentControlSupport.ConfirmAsync(_context, _userManager, userId.Value, confirmPassword ?? "");
        }
        await using var transaction = await _context.Database.BeginTransactionAsync();
        try
        {
        account = await DocumentControlSupport.PermissionAsync(_context, userId.Value, "Documents", p => newStatus == DocumentStatus.APPROVED ? p.CanApprove : p.CanEdit);
        if (newStatus == DocumentStatus.APPROVED) await DocumentControlSupport.PermissionAsync(_context, userId.Value, "DocumentReviews", p => p.CanApprove);
        var doc = await _context.Documents.SingleOrDefaultAsync(d => d.Id == id);
        if (doc == null) return false;
        await _context.Entry(doc).ReloadAsync();

        var oldStatus = doc.Status;
        if (await _context.DocumentPublications.AnyAsync(p => p.DocumentId == id && p.OpenSlot != null))
            throw new DocumentWorkflowException("Existe una publicación inicial o sucesora en preparación o pendiente. Resuelva o cancele ese expediente antes de cambiar el estado del documento por el circuito ordinario.");
        
        // Validar transición usando la máquina de estados
        if (!DocumentWorkflow.CanTransition(oldStatus, newStatus))
        {
            throw new DocumentWorkflowException(DocumentWorkflow.GetTransitionError(oldStatus, newStatus));
        }

        if (newStatus == DocumentStatus.APPROVED)
        {
            if (oldStatus != DocumentStatus.REVIEW) throw new DocumentWorkflowException("Solo se aprueba una versión en revisión; una aprobación previa no se vuelve a firmar ni sobrescribir.");
            var versions = await _context.DocumentVersions.Where(v => v.DocumentId == id && v.IsCurrent).ToListAsync();
            if (versions.Count != 1) throw new DocumentWorkflowException("El documento debe tener exactamente una versión actual identificada.");
            var currentVersion = versions[0]; await _context.Entry(currentVersion).ReloadAsync();
            if (!expectedVersionId.HasValue || expectedVersionId != currentVersion.Id) throw new DocumentWorkflowException("La versión a aprobar debe estar identificada y seguir siendo la que consultó. Actualice la ficha antes de continuar.");
            if (!currentVersion.CreatedByUserId.HasValue) throw new DocumentWorkflowException("La versión no tiene autor de carga identificado; regularice la trazabilidad antes de aprobar, sin inventar autoría histórica.");
            if (currentVersion.CreatedByUserId == userId.Value) throw new DocumentWorkflowException("No se permite la autoaprobación en QMS: debe aprobar otra persona autorizada distinta de quien cargó esta versión.");
            var control = await _context.DocumentReviewRecords.SingleOrDefaultAsync(r => r.DocumentVersionId == currentVersion.Id && r.Kind == DocumentReviewKind.VERSION_APPROVAL && r.Status == DocumentReviewStatus.READY_FOR_APPROVAL);
            if (control == null) throw new DocumentWorkflowException("Complete el control previo y las revisiones técnica y de calidad en Gestor Documental → Revisión y aprobación antes de aprobar esta versión.");
            await _context.Entry(control).ReloadAsync(); DocumentReviewPolicy.Unchanged(control, doc, currentVersion); DocumentReviewPolicy.Validate(control, currentVersion);
            if (!controlRevision.HasValue || controlRevision != control.RevisionToken) throw new DocumentWorkflowException("El control previo cambió o no fue consultado. Abra de nuevo la aprobación para revisar la decisión vigente.");
            if (control.TechnicalReviewerUserId == null || control.QualityReviewerUserId == null) throw new DocumentWorkflowException("Faltan las revisiones técnica y de calidad identificadas.");
            await DocumentControlSupport.VerifyFileAsync(_storageService, currentVersion);
            var now = DateTime.UtcNow; currentVersion.ApprovedByUserId = userId; currentVersion.ApprovalDate = now; currentVersion.EffectiveFrom = now;
            doc.NextReviewDue = DocumentReviewPolicy.Form(control).NextReviewOn.Date;
            control.Status = DocumentReviewStatus.COMPLETED; control.OpenSlot = null; control.CompletedAt = now; control.CompletedByUserId = userId; control.CompletedByName = DocumentControlSupport.Name(account); control.CompletionNotes = comments.Trim(); control.RevisionToken = Guid.NewGuid();
            DocumentControlSupport.Action(_context, control, userId.Value, DocumentControlSupport.Name(account), "APPROVE_VERSION", comments.Trim());
            DocumentControlSupport.Audit(_context, userId.Value, DocumentControlSupport.Name(account), "APPROVE", nameof(DocumentVersion), currentVersion.Id, comments.Trim());
        }

        doc.Status = newStatus;
        doc.UpdatedAt = DateTime.UtcNow;

        await LogAuditAsync("STATUS_CHANGE", "Document", id, $"Estado cambiado de {oldStatus} a {newStatus}. Motivo: {comments}", userId, DocumentControlSupport.Name(account));
        var changed = await _context.SaveChangesAsync() > 0; await transaction.CommitAsync(); return changed;
        }
        catch
        {
            await transaction.RollbackAsync();
            // Do not let a later Identity save persist a failed approval from this long-lived context.
            _context.ChangeTracker.Clear();
            throw;
        }
    }

    /// <inheritdoc/>
    public async Task<bool> DeleteDocumentAsync(Guid id, Guid? userId, string username)
    {
        var doc = await _context.Documents.FindAsync(id);
        if (doc == null) return false;

        if (await _context.DocumentPublications.AnyAsync(p => p.DocumentId == id && p.OpenSlot != null)) throw new DocumentWorkflowException("Resuelva primero el expediente de publicación abierto; no se oculta su documento base.");
        if (await _context.RetentionCases.AnyAsync(c => c.Status != RetentionCaseStatus.CANCELLED && c.DocumentVersionId != null && _context.DocumentVersions.Any(v => v.Id == c.DocumentVersionId && v.DocumentId == id))) throw new DocumentWorkflowException("Hay versiones con expediente de conservación/custodia. No se ocultan mediante papelera; consulte su historial en Conservación.");

        doc.IsDeleted = true;
        doc.UpdatedAt = DateTime.UtcNow;

        await LogAuditAsync("TRASH", "Document", id, $"Envió a la papelera el documento: '{doc.Title}'", userId, username);
        return await _context.SaveChangesAsync() > 0;
    }

    /// <inheritdoc/>
    public async Task<bool> UploadFileAsync(
        Guid id, 
        byte[] fileData, 
        string fileName, 
        string contentType, 
        string versionLabel, 
        string changeSummary, 
        Guid? userId, 
        string username)
    {
        await using var uploadTransaction = await _context.Database.BeginTransactionAsync();
        var doc = await _context.Documents
            .Include(d => d.Folder)
            .Include(d => d.Versions)
            .FirstOrDefaultAsync(d => d.Id == id);
        if (doc == null) return false;
        await _context.Entry(doc).ReloadAsync();
        foreach (var loadedVersion in doc.Versions) await _context.Entry(loadedVersion).ReloadAsync();

        if (doc.Status == DocumentStatus.APPROVED || await _context.DocumentPublications.AnyAsync(p => p.DocumentId == id && p.OpenSlot != null))
            throw new DocumentWorkflowException("Para conservar la versión vigente, prepare la sucesora desde Gestor Documental → Publicación programada. No cargue sobre la versión operativa.");

        if (!Path.GetExtension(fileName).Equals(".pdf", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Solo se permiten archivos .PDF en el gestor documental.");
        }

        // Desmarcar versiones anteriores como actuales
        foreach (var v in doc.Versions)
        {
            v.IsCurrent = false;
        }

        var folderName = doc.Folder?.Name ?? "General";
        DocumentStorageResult? storageResult = null;

        try
        {
            using var stream = new MemoryStream(fileData);
            storageResult = await _storageService.SaveFileAsync(stream, fileName, $"Documentos\\{folderName}");

        int major = 1;
        int minor = 0;
        if (doc.Versions.Any())
        {
            var latest = doc.Versions.OrderByDescending(v => v.CreatedAt).First();
            major = latest.VersionMajor;
            minor = latest.VersionMinor + 1;
        }

        var parsedVersion = ParseVersionLabel(versionLabel, major, minor);
        major = parsedVersion.Major;
        minor = parsedVersion.Minor;
        if (doc.Versions.Any(v => string.Equals(v.VersionLabel, parsedVersion.Label, StringComparison.OrdinalIgnoreCase))) throw new DocumentWorkflowException("La edición ya existe, incluso si se canceló su publicación. Cargue una edición nueva e identificada.");

        var newVersion = new DocumentVersion
        {
            Id = Guid.NewGuid(),
            DocumentId = doc.Id,
            VersionMajor = major,
            VersionMinor = minor,
            VersionLabel = parsedVersion.Label,
            ChangeSummary = changeSummary ?? "Nueva versión cargada",
            CreatedByUserId = userId,
            CreatedAt = DateTime.UtcNow,
            FileName = fileName,
            LocalFilePath = storageResult.RelativePath,
            MimeType = contentType,
            Sha256 = storageResult.Sha256Hash,
            IsCurrent = true
        };

        _context.DocumentVersions.Add(newVersion);

        // Si el documento estaba vigente o en revisión, volver a Borrador (DRAFT) al subir una nueva versión (Control de cambios ISO)
        if (doc.Status == DocumentStatus.APPROVED || doc.Status == DocumentStatus.REVIEW)
        {
            var previousStatus = doc.Status;
            doc.Status = DocumentStatus.DRAFT;
            await LogAuditAsync("AUTO_STATUS_CHANGE", "Document", doc.Id, $"Estado cambiado automáticamente de {previousStatus} a DRAFT debido a la carga de una nueva versión ({newVersion.VersionLabel})", userId, username);
        }

        doc.UpdatedAt = DateTime.UtcNow;

        await LogAuditAsync("UPLOAD", "Document", doc.Id, $"Cargada versión {newVersion.VersionLabel} del archivo: {fileName}", userId, username);
            var savedChanges = await _context.SaveChangesAsync() > 0;
            await uploadTransaction.CommitAsync();
            return savedChanges;
        }
        catch
        {
            await uploadTransaction.RollbackAsync();
            _context.ChangeTracker.Clear();
            if (storageResult != null)
            {
                await _storageService.ArchiveFileAsync(storageResult.RelativePath);
            }

            throw;
        }
    }

    /// <inheritdoc/>
    public async Task<byte[]?> GetFileContentAsync(Guid id)
    {
        var doc = await _context.Documents
            .AsNoTracking()
            .Include(d => d.Versions)
            .FirstOrDefaultAsync(d => d.Id == id);
        if (doc == null) return null;

        var currentVersion = doc.Versions.OrderByDescending(v => v.CreatedAt).FirstOrDefault(v => v.IsCurrent);
        if (currentVersion == null || string.IsNullOrEmpty(currentVersion.LocalFilePath))
        {
            return null;
        }

        if (currentVersion.UrgentValidUntil?.Date < DateTime.Today) throw new DocumentWorkflowException("NO USAR: venció la vigencia temporal de la versión urgente. Tramite retirada o sustitución; no se amplía por consultar o imprimir.");
        using var stream = await _storageService.ReadFileAsync(currentVersion.LocalFilePath);
        using var ms = new MemoryStream();
        await stream.CopyToAsync(ms);
        return ms.ToArray();
    }

    /// <inheritdoc/>
    public async Task<Guid?> GetOrCreateFolderIdAsync(string folderName)
    {
        if (string.IsNullOrWhiteSpace(folderName)) return null;

        var folder = await _context.Folders.FirstOrDefaultAsync(f => f.Name == folderName);
        if (folder == null)
        {
            folder = new Folder
            {
                Id = Guid.NewGuid(),
                Name = folderName,
                CreatedAt = DateTime.UtcNow
            };
            _context.Folders.Add(folder);
            await _context.SaveChangesAsync();
        }
        return folder.Id;
    }

    private Task LogAuditAsync(string action, string entityType, Guid? entityId, string details, Guid? userId, string username)
    {
        var audit = new AuditLog
        {
            Id = Guid.NewGuid(),
            Action = action,
            EntityType = entityType,
            EntityId = entityId,
            Details = details,
            UserId = userId ?? Guid.Empty,
            UserName = username ?? "Sistema",
            Timestamp = DateTime.UtcNow,
            MachineName = Environment.MachineName,
            Result = "Success"
        };
        _context.AuditLogs.Add(audit);
        return Task.CompletedTask;
    }

    private static (int Major, int Minor, string Label) ParseVersionLabel(string? versionLabel, int defaultMajor, int defaultMinor)
    {
        var major = defaultMajor;
        var minor = defaultMinor;

        if (!string.IsNullOrWhiteSpace(versionLabel))
        {
            var parts = versionLabel.Replace("v", "").Replace("V", "").Split('.');
            if (parts.Length >= 1 && int.TryParse(parts[0], out var parsedMajor))
            {
                major = parsedMajor;
                minor = 0;
                if (parts.Length >= 2 && int.TryParse(parts[1], out var parsedMinor))
                {
                    minor = parsedMinor;
                }
            }
        }

        var label = string.IsNullOrWhiteSpace(versionLabel) ? $"{major}.{minor}" : versionLabel;
        return (major, minor, label);
    }
}

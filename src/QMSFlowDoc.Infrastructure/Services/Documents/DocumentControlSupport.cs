using System.Security.Cryptography;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using QMSFlowDoc.Application.Services.Documents;
using QMSFlowDoc.DocumentStorage;
using QMSFlowDoc.Domain.Entities;
using QMSFlowDoc.Domain.Identity;
using QMSFlowDoc.Infrastructure.Persistence;

namespace QMSFlowDoc.Infrastructure.Services.Documents;

public static class DocumentControlSupport
{
    public static async Task<ApplicationUser> PermissionAsync(QmsDbContext db, Guid id, string section, Func<RolePermission, bool> allow)
    {
        var user = await db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == id && u.IsActive) ?? throw new DocumentWorkflowException("La cuenta no está activa o no está identificada.");
        var roles = await (from m in db.UserRoles join r in db.Roles on m.RoleId equals r.Id where m.UserId == id select r).AsNoTracking().ToListAsync();
        if (roles.Any(r => r.Name == "Administrador")) return user;
        var ids = roles.Select(r => r.Id).ToList(); var permissions = await db.RolePermissions.AsNoTracking().Where(p => p.Section == section && ids.Contains(p.RoleId)).ToListAsync();
        if (!permissions.Any(p => p.CanRead) || !permissions.Any(allow)) throw new DocumentWorkflowException("No dispone del permiso vigente necesario para esta operación documental.");
        return user;
    }
    public static async Task ConfirmAsync(QmsDbContext db, UserManager<ApplicationUser> users, Guid id, string password)
    {
        var current = await db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == id); var cached = await users.FindByIdAsync(id.ToString());
        if (current == null || cached == null || !current.IsActive || string.IsNullOrWhiteSpace(password) || current.LockoutEnabled && current.LockoutEnd > DateTimeOffset.UtcNow)
            throw new DocumentWorkflowException("Introduzca su contraseña actual; la cuenta debe estar activa y no bloqueada.");
        if (current.PasswordHash != cached.PasswordHash || current.SecurityStamp != cached.SecurityStamp) throw new DocumentWorkflowException("Su credencial ha cambiado. Cierre sesión y vuelva a identificarse.");
        cached.AccessFailedCount = current.AccessFailedCount; cached.LockoutEnabled = current.LockoutEnabled; cached.LockoutEnd = current.LockoutEnd;
        if (!await users.CheckPasswordAsync(cached, password)) { await users.AccessFailedAsync(cached); throw new DocumentWorkflowException("No se pudo confirmar la identidad con la contraseña de su usuario actual."); }
        await users.ResetAccessFailedCountAsync(cached);
    }
    public static async Task VerifyFileAsync(IDocumentStorageService storage, DocumentVersion version)
    {
        if (string.IsNullOrWhiteSpace(version.LocalFilePath)) throw new DocumentWorkflowException("La versión no tiene un archivo identificado.");
        using var stream = await storage.ReadFileAsync(version.LocalFilePath);
        var hash = Convert.ToHexString(await SHA256.HashDataAsync(stream));
        if (!string.Equals(hash, version.Sha256, StringComparison.OrdinalIgnoreCase)) throw new DocumentWorkflowException("El archivo no coincide con su huella registrada. Investigue la integridad antes de continuar; no se ha aprobado la versión.");
    }
    public static string Name(ApplicationUser user) => string.IsNullOrWhiteSpace(user.FullName) ? user.UserName ?? "Usuario" : user.FullName;
    public static void Action(QmsDbContext db, DocumentReviewRecord r, Guid userId, string name, string action, string notes)
    {
        var item = new DocumentReviewAction { Id = Guid.NewGuid(), RecordId = r.Id, UserId = userId, UserName = name, Action = action, Notes = notes, FormSnapshot = r.FormJson };
        db.DocumentReviewActions.Add(item);
        Audit(db, userId, name, action, nameof(DocumentReviewRecord), r.Id, notes);
        Audit(db, userId, name, "CREATE", nameof(DocumentReviewAction), item.Id, action);
    }
    public static void Audit(QmsDbContext db, Guid id, string name, string action, string type, Guid entityId, string notes) => db.AuditLogs.Add(new AuditLog { UserId = id, UserName = name, Action = action, EntityType = type, EntityId = entityId, Reason = notes, Details = "Control previo y revisión documental", Result = "Success" });
}

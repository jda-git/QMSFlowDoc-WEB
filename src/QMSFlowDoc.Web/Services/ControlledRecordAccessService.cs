using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using QMSFlowDoc.Application.Services.Identity;
using QMSFlowDoc.Infrastructure.Persistence;

namespace QMSFlowDoc.Web.Services;

public sealed record ControlledRecordActor(Guid UserId, string Name, bool IsAdmin, PermissionSettingDto Permissions);
public sealed class ControlledRecordValidationException(string message) : Exception(message);

/// <summary>Resuelve cuenta activa y roles actuales; no confía en roles conservados en un circuito Blazor.</summary>
public sealed class ControlledRecordAccessService(IDbContextFactory<QmsDbContext> contexts, IPermissionService permissions)
{
    public async Task<ControlledRecordActor?> GetAsync(ClaimsPrincipal principal, string section)
    {
        if (principal.Identity?.IsAuthenticated != true || !Guid.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var id)) return null;
        await using var db = await contexts.CreateDbContextAsync();
        var account = await db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == id && u.IsActive);
        if (account is null) return null;
        var roles = await (from membership in db.UserRoles join role in db.Roles on membership.RoleId equals role.Id
                           where membership.UserId == id select role.Name).ToListAsync();
        var claims = principal.Claims.Where(c => c.Type != ClaimTypes.Role).ToList();
        claims.AddRange(roles.Where(r => r is not null).Select(r => new Claim(ClaimTypes.Role, r!)));
        var current = new ClaimsPrincipal(new ClaimsIdentity(claims, "QMS-verified-user"));
        var access = await permissions.GetPermissionsForUserAsync(current, section);
        return new(id, string.IsNullOrWhiteSpace(account.FullName) ? account.UserName ?? "Usuario" : account.FullName,
            roles.Contains("Administrador"), access);
    }

    public async Task<ControlledRecordActor> RequireAsync(ClaimsPrincipal principal, string section, Func<PermissionSettingDto, bool> allow)
    {
        var actor = await GetAsync(principal, section);
        if (actor is null || !actor.Permissions.CanRead || !allow(actor.Permissions))
            throw new UnauthorizedAccessException("No tiene permisos para realizar esta operación.");
        return actor;
    }
}

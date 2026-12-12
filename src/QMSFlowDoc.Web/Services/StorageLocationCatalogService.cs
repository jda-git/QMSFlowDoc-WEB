using System.Security.Claims;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using QMSFlowDoc.Domain.Entities;
using QMSFlowDoc.Infrastructure.Persistence;

namespace QMSFlowDoc.Web.Services;

public sealed class StorageLocationCatalogService(
    IDbContextFactory<QmsDbContext> contexts, ControlledRecordAccessService access)
{
    public const int MaxNameLength = 120;
    public const int MaxDescriptionLength = 500;

    public async Task<StorageLocation> SaveAsync(ClaimsPrincipal principal, Guid? id, string name, string? description)
    {
        var actor = await access.RequireAsync(principal, "Inventory", p => id.HasValue ? p.CanEdit : p.CanCreate);
        name = name.Trim();
        description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        if (name.Length is 0 or > MaxNameLength || description?.Length > MaxDescriptionLength)
            throw new ControlledRecordValidationException("Indique un nombre de hasta 120 caracteres y una descripción de hasta 500.");

        await using var db = await contexts.CreateDbContextAsync();
        // SQLite serializes the check and write, including simultaneous creations from different circuits.
        await using var tx = await db.Database.BeginTransactionAsync();
        var location = id.HasValue
            ? await db.StorageLocations.SingleOrDefaultAsync(l => l.Id == id.Value)
                ?? throw new ControlledRecordValidationException("La ubicación ya no existe. Actualice Inventario.")
            : new StorageLocation { Id = Guid.NewGuid() };
        var otherNames = await db.StorageLocations.AsNoTracking()
            .Where(l => l.Id != location.Id).Select(l => l.Name).ToListAsync();
        if (otherNames.Any(n => string.Equals(n.Trim(), name, StringComparison.OrdinalIgnoreCase)))
            throw new ControlledRecordValidationException("Ya existe una ubicación con ese nombre.");

        var before = id.HasValue ? JsonSerializer.Serialize(new { location.Name, location.Description }) : null;
        location.Name = name;
        location.Description = description;
        if (!id.HasValue) db.StorageLocations.Add(location);
        db.AuditLogs.Add(new AuditLog
        {
            UserId = actor.UserId,
            UserName = actor.Name,
            Action = id.HasValue ? "EDIT_STORAGE_LOCATION" : "CREATE_STORAGE_LOCATION",
            EntityType = nameof(StorageLocation),
            EntityId = location.Id,
            Details = id.HasValue ? "Ubicación de inventario editada." : "Ubicación de inventario creada.",
            BeforeSnapshot = before,
            AfterSnapshot = JsonSerializer.Serialize(new { location.Name, location.Description }),
            Result = "Success"
        });
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return location;
    }
}

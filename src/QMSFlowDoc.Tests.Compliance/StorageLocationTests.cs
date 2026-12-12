using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using QMSFlowDoc.Application.Services.Inventory;
using QMSFlowDoc.Domain.Entities;
using QMSFlowDoc.Infrastructure.Auditing;
using QMSFlowDoc.Infrastructure.Persistence;
using QMSFlowDoc.Infrastructure.Services.Identity;
using QMSFlowDoc.Infrastructure.Services.Inventory;
using QMSFlowDoc.Shared.DTOs;
using QMSFlowDoc.Web.Services;

namespace QMSFlowDoc.Tests.Compliance;

public sealed class StorageLocationTests : IDisposable
{
    private readonly SqliteConnection connection = new("Data Source=:memory:;Foreign Keys=True");
    private readonly DbContextOptions<QmsDbContext> options;
    private readonly Keys keys = new();
    private readonly QmsDbContext identity;
    private readonly Guid actor = Guid.NewGuid(), role = Guid.NewGuid(), reagent = Guid.NewGuid(), shelf = Guid.NewGuid(), alternate = Guid.NewGuid();
    private readonly ClaimsPrincipal principal;
    private readonly StorageLocationCatalogService catalog;

    public StorageLocationTests()
    {
        connection.Open();
        options = new DbContextOptionsBuilder<QmsDbContext>().UseSqlite(connection).Options;
        identity = new(options, keys);
        identity.Database.EnsureCreated();
        identity.Users.Add(new() { Id = actor, UserName = "ubicaciones-qa", FullName = "Inventario QA" });
        identity.Roles.Add(new() { Id = role, Name = "Inventario QA", NormalizedName = "INVENTARIO QA" });
        identity.UserRoles.Add(new() { UserId = actor, RoleId = role });
        identity.RolePermissions.Add(new() { RoleId = role, Section = "Inventory", CanRead = true, CanCreate = true, CanEdit = true });
        identity.StorageLocations.AddRange(new() { Id = shelf, Name = "Nevera QA" }, new() { Id = alternate, Name = "Armario QA" });
        identity.Reagents.Add(new() { Id = reagent, Name = "Reactivo ficticio", DefaultLocationId = shelf });
        identity.SaveChanges();
        // El rol del circuito no concede privilegios: se consultan las pertenencias vigentes.
        principal = new(new ClaimsIdentity([new(ClaimTypes.NameIdentifier, actor.ToString()), new(ClaimTypes.Role, "Administrador")], "QA"));
        var factory = new Factory(options, keys);
        catalog = new(factory, new(factory, new PermissionService(identity, null!, null!)));
    }

    [Fact]
    public async Task CatalogCreatesAndRenamesWithoutLosingReferencesAndAuditsBoth()
    {
        var created = await catalog.SaveAsync(principal, null, "  Nevera 2 · balda 3  ", "  Estante superior  ");
        Assert.Equal("Nevera 2 · balda 3", created.Name);
        Assert.Equal("Estante superior", created.Description);
        await using (var db = Db())
        {
            var inventory = new InventoryService(db);
            var entity = await db.Reagents.SingleAsync();
            entity.DefaultLocationId = created.Id;
            await db.SaveChangesAsync();
            var lots = await inventory.RegisterLotAsync(Request("QA-1"));
            Assert.Equal(created.Id, Assert.Single(lots!).LocationId);
        }

        var renamed = await catalog.SaveAsync(principal, created.Id, "Nevera 2 · estante 3", null);
        Assert.Equal(created.Id, renamed.Id);
        await using var check = Db();
        Assert.Equal(renamed.Id, (await check.Reagents.SingleAsync()).DefaultLocationId);
        Assert.Equal(renamed.Id, (await check.ReagentLots.SingleAsync()).LocationId);
        var audit = await check.AuditLogs.SingleAsync(a => a.Action == "EDIT_STORAGE_LOCATION");
        Assert.Equal(actor, audit.UserId);
        Assert.Equal(created.Name, JsonDocument.Parse(audit.BeforeSnapshot!).RootElement.GetProperty("Name").GetString());
        Assert.Equal(renamed.Name, JsonDocument.Parse(audit.AfterSnapshot!).RootElement.GetProperty("Name").GetString());
        Assert.True(await check.AuditLogs.AnyAsync(a => a.Action == "CREATE_STORAGE_LOCATION" && a.EntityId == renamed.Id));
        Assert.True((await AuditChainIntegrityService.VerifyAsync(check, keys)).IsValid);
    }

    [Fact]
    public async Task CatalogRejectsDuplicatesAndChecksCurrentCreateAndEditPermissions()
    {
        await Assert.ThrowsAsync<ControlledRecordValidationException>(() => catalog.SaveAsync(principal, null, " nevera qa ", null));
        await Assert.ThrowsAsync<ControlledRecordValidationException>(() => catalog.SaveAsync(principal, alternate, "NEVERA QA", null));
        await Assert.ThrowsAsync<ControlledRecordValidationException>(() => catalog.SaveAsync(principal, null, " ", null));
        await using var db = Db();
        var permission = await db.RolePermissions.SingleAsync();
        permission.CanCreate = permission.CanEdit = false;
        await db.SaveChangesAsync();
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => catalog.SaveAsync(principal, null, "Balda nueva", null));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => catalog.SaveAsync(principal, shelf, "Otra nevera", null));
        Assert.Equal(2, await db.StorageLocations.CountAsync());
        Assert.Empty(await db.AuditLogs.ToListAsync());
    }

    [Fact]
    public async Task CatalogRollsBackIfAuditCannotBeSigned()
    {
        keys.Fail = true;
        await Assert.ThrowsAsync<InvalidOperationException>(() => catalog.SaveAsync(principal, null, "Balda no guardada", null));
        keys.Fail = false;
        await using var db = Db();
        Assert.Equal(2, await db.StorageLocations.CountAsync());
        Assert.Empty(await db.AuditLogs.ToListAsync());
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public async Task LotUsesDefaultUnlessAnotherLocationIsExplicit(bool hasDefault, bool explicitLocation)
    {
        await using var db = Db();
        if (!hasDefault)
        {
            (await db.Reagents.SingleAsync()).DefaultLocationId = null;
            await db.SaveChangesAsync();
        }
        var inventory = new InventoryService(db);
        Assert.Equal(hasDefault ? shelf : (Guid?)null, Assert.Single(await inventory.GetReagentsAsync()).DefaultLocationId);
        var created = Assert.Single((await inventory.RegisterLotAsync(Request("QA-2", explicitLocation ? alternate : null)))!);
        Assert.Equal(explicitLocation ? alternate : hasDefault ? shelf : (Guid?)null, created.LocationId);
        Assert.Equal(LotStatus.QUARANTINE, created.Status);
    }

    [Fact]
    public async Task RepeatedReceiptDoesNotMoveExistingStockAndInvalidLocationWritesNothing()
    {
        await using var db = Db();
        var inventory = new InventoryService(db);
        await Assert.ThrowsAsync<InventoryValidationException>(() => inventory.RegisterLotAsync(Request("QA-3", Guid.NewGuid())));
        Assert.Empty(await db.ReagentLots.ToListAsync());
        Assert.Empty(await db.InventoryMovements.ToListAsync());
        Assert.Empty(await db.AuditLogs.ToListAsync());
        var request = Request("QA-3");
        await inventory.RegisterLotAsync(request with { LocationId = alternate });
        var same = Assert.Single((await inventory.RegisterLotAsync(request))!);
        Assert.Equal(alternate, same.LocationId);
        Assert.Equal(4, same.AvailableQty);
        await Assert.ThrowsAsync<InventoryValidationException>(() => inventory.RegisterLotAsync(request with { LocationId = shelf }));
        Assert.Equal(4, (await db.ReagentLots.SingleAsync()).AvailableQty);
        Assert.Equal(2, await db.InventoryMovements.CountAsync());
    }

    [Fact]
    public async Task EveryInventoryWriteStoresTheMovementAuthorAndAuditsTheSameActor()
    {
        await using var db = Db();
        var inventory = new InventoryService(db);
        var request = Request("QA-TRAZABILIDAD");
        var lot = Assert.Single((await inventory.RegisterLotAsync(request))!);
        await inventory.RegisterLotAsync(request);
        Assert.True(await inventory.ReleaseLotAsync(new(lot.Id, actor, "Inventario QA", "Conforme")));
        Assert.True(await inventory.AdjustStockAsync(new(reagent, lot.Id, QMSFlowDoc.Shared.Models.InventoryMovementType.OUT, -1, "Consumo QA", UserId: actor)));
        Assert.True(await inventory.UpdateLotStatusAsync(lot.Id, LotStatus.BLOCKED, actor, "Inventario QA"));

        await using var check = Db();
        var movements = await check.InventoryMovements.Where(m => m.ReagentLotId == lot.Id).ToListAsync();
        Assert.Equal(5, movements.Count);
        Assert.All(movements, m => Assert.Equal(actor, m.UserId));
        var events = await check.AuditLogs.Where(a => a.EntityId == lot.Id).ToListAsync();
        Assert.Equal(5, events.Count);
        Assert.All(events, a => Assert.Equal(actor, a.UserId));
        Assert.True((await AuditChainIntegrityService.VerifyAsync(check, keys)).IsValid);
    }

    [Fact]
    public async Task InventoryWritesRejectMissingOrEmptyMovementActor()
    {
        await using var db = Db();
        var inventory = new InventoryService(db);
        var request = Request("QA-SIN-AUTOR") with { UserId = null };
        await Assert.ThrowsAsync<InventoryValidationException>(() => inventory.RegisterLotAsync(request));
        await Assert.ThrowsAsync<InventoryValidationException>(() => inventory.ReleaseLotAsync(new(Guid.NewGuid(), Guid.Empty, "", "Conforme")));
        await Assert.ThrowsAsync<InventoryValidationException>(() => inventory.AdjustStockAsync(new(reagent, Guid.NewGuid(), QMSFlowDoc.Shared.Models.InventoryMovementType.OUT, -1, "Consumo QA")));
        await Assert.ThrowsAsync<InventoryValidationException>(() => inventory.UpdateLotStatusAsync(Guid.NewGuid(), LotStatus.BLOCKED, null, ""));
        Assert.Empty(await db.InventoryMovements.ToListAsync());
        Assert.Empty(await db.AuditLogs.ToListAsync());
    }

    private RegisterLotRequest Request(string number, Guid? location = null) =>
        new(reagent, number, new DateTime(2030, 12, 31), new DateTime(2030, 1, 1), 2, location, null, actor);

    private QmsDbContext Db() => new(options, keys);
    public void Dispose() { identity.Dispose(); connection.Dispose(); }

    private sealed class Factory(DbContextOptions<QmsDbContext> options, Keys keys) : IDbContextFactory<QmsDbContext>
    {
        public QmsDbContext CreateDbContext() => new(options, keys);
    }

    private sealed class Keys : IAuditIntegrityKeyProvider
    {
        private readonly byte[] key = RandomNumberGenerator.GetBytes(32);
        public bool Fail { get; set; }
        public byte[] PrimaryKey => Fail ? throw new InvalidOperationException("Fallo de firma QA") : key;
        public IReadOnlyList<byte[]> VerificationKeys => [key];
    }
}

using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using QMSFlowDoc.Domain.Entities;
using QMSFlowDoc.Infrastructure.Auditing;
using QMSFlowDoc.Infrastructure.Persistence;
using QMSFlowDoc.Infrastructure.Services.EQA;
using QMSFlowDoc.Infrastructure.Services.Inventory;
using QMSFlowDoc.Infrastructure.Services.Staff;
using QMSFlowDoc.Shared.DTOs;

namespace QMSFlowDoc.Tests.Compliance;

// All data and keys in this fixture are fictitious and remain in an in-memory database.
public sealed class InheritedWarningRegressionTests : IDisposable
{
    private readonly SqliteConnection connection = new("Data Source=:memory:");
    private readonly DbContextOptions<QmsDbContext> options;
    private readonly Keys keys = new();
    public InheritedWarningRegressionTests()
    {
        connection.Open();
        options = new DbContextOptionsBuilder<QmsDbContext>().UseSqlite(connection)
            .ConfigureWarnings(w => w.Throw(CoreEventId.PossibleIncorrectRequiredNavigationWithQueryFilterInteractionWarning)).Options;
        using var db = Db(); db.Database.EnsureCreated();
    }
    private QmsDbContext Db() => new(options, keys);

    [Fact]
    public void RequiredFilteredParentsAndNavigationsHaveMatchingOperationalFilters()
    {
        using var db = Db();
        var unsafeNavigations = db.Model.GetEntityTypes().SelectMany(e => e.GetForeignKeys()
            .Where(f => f.IsRequired && f.DependentToPrincipal != null && f.PrincipalEntityType.GetQueryFilter() != null && e.GetQueryFilter() == null));
        Assert.Empty(unsafeNavigations);
        foreach (var type in new[] { typeof(Document), typeof(Equipment), typeof(Reagent), typeof(Supplier) })
            Assert.NotNull(db.Model.FindEntityType(type)!.GetQueryFilter());
    }

    [Theory]
    [InlineData(0, true)] [InlineData(1, true)] [InlineData(2, true)] [InlineData(3, true)]
    [InlineData(0, false)] [InlineData(1, false)] [InlineData(2, false)] [InlineData(3, false)]
    public async Task AuditedCreationIsAtomicEvenWhenSigningFails(int kind, bool fail)
    {
        var program = Guid.NewGuid(); var staff = Guid.NewGuid(); var evidence = Guid.NewGuid();
        using (var seed = Db())
        {
            seed.EQAPrograms.Add(new() { Id = program, InternalCode = "QA-PARENT", Name = "Programa ficticio" });
            seed.StaffProfiles.Add(new() { Id = staff, PositionTitle = "Profesional ficticio" });
            seed.AuthorizationCatalogs.Add(new() { Name = "Tarea QA", Code = "QA-TASK", RequiresCompetency = false });
            seed.Documents.Add(new() { Id = evidence, DocCode = "QA-EVIDENCE", Title = "Evidencia ficticia" });
            await seed.SaveChangesAsync();
        }
        keys.FailSigning = fail;
        using (var operation = Db())
        {
            var eqa = new EQAService(operation);
            Task Create() => kind switch
            {
                0 => eqa.CreateProgramAsync(new() { InternalCode = "QA-NEW", Name = "Alta QA" }),
                1 => eqa.CreateEnrollmentAsync(new() { ProgramId = program, Year = 2026 }),
                2 => eqa.CreateRoundAsync(new() { ProgramId = program, Year = 2026, RoundNumber = 1,
                    Samples = [new() { InternalCode = "QA-SAMPLE-1" }, new() { InternalCode = "QA-SAMPLE-2" }] }),
                _ => new StaffService(operation).GrantAuthorizationAsync(new GrantAuthorizationRequest(staff, "Tarea QA", null,
                    new(2026, 1, 1), null, AssessmentMethod: "Evaluación QA", EvidenceDocId: evidence))
            };
            if (fail) await Assert.ThrowsAsync<InvalidOperationException>(Create);
            else await Create();
        }
        keys.FailSigning = false;
        using var check = Db();
        Assert.Equal(fail ? 1 : kind == 0 ? 2 : 1, await check.EQAPrograms.CountAsync());
        Assert.Equal(!fail && kind == 1 ? 1 : 0, await check.EQAEnrollments.CountAsync());
        Assert.Equal(!fail && kind == 2 ? 1 : 0, await check.EQARounds.CountAsync());
        Assert.Equal(!fail && kind == 2 ? 2 : 0, await check.EQASamples.CountAsync());
        Assert.Equal(!fail && kind == 3 ? 1 : 0, await check.StaffAuthorizations.CountAsync());
        Assert.Equal(fail ? 0 : 1, await check.AuditLogs.CountAsync());
        Assert.True((await AuditChainIntegrityService.VerifyAsync(check, keys)).IsValid);
    }

    [Theory] [InlineData(false)] [InlineData(true)]
    public async Task SupplierOperationalQueriesAgreeAndExplicitHistoryPreservesArchivedParent(bool archived)
    {
        using var db = Db();
        var supplier = new Supplier { Id = Guid.NewGuid(), Name = "Proveedor ficticio", IsDeleted = archived };
        db.Suppliers.Add(supplier);
        db.SupplierEvaluations.Add(new() { Id = Guid.NewGuid(), SupplierId = supplier.Id, EvaluationDate = new(2026, 1, 1) });
        await db.SaveChangesAsync(); db.ChangeTracker.Clear();
        Assert.Equal(archived ? 0 : 1, await db.SupplierEvaluations.CountAsync());
        Assert.Equal(archived ? 0 : 1, (await db.SupplierEvaluations.Include(x => x.Supplier).ToListAsync()).Count);
        var history = Assert.Single(await db.SupplierEvaluations.IgnoreQueryFilters().Include(x => x.Supplier).ToListAsync());
        Assert.Equal(supplier.Name, history.Supplier!.Name);
        Assert.Equal(archived, history.Supplier.IsDeleted);
    }

    [Fact]
    public async Task InventoryHistoryRetainsArchivedReagentButOperationalCatalogDoesNot()
    {
        using var db = Db();
        var reagent = new Reagent { Id = Guid.NewGuid(), Name = "Reactivo ficticio", IsDeleted = true };
        db.Reagents.Add(reagent);
        db.InventoryMovements.Add(new() { Id = Guid.NewGuid(), ReagentId = reagent.Id, MovementType = InventoryMovementType.IN,
            Qty = 1, MovedAt = new(2026, 1, 1), Reason = "Movimiento QA" });
        await db.SaveChangesAsync(); db.ChangeTracker.Clear();
        Assert.Empty(await db.Reagents.ToListAsync());
        Assert.Empty(await db.InventoryMovements.ToListAsync());
        Assert.Empty(await db.InventoryMovements.Include(x => x.Reagent).ToListAsync());
        Assert.Single(await new InventoryService(db).GetMovementsAsync(null, null, null, null));
        Assert.Single(await db.InventoryMovements.IgnoreQueryFilters().ToListAsync());
    }

    private sealed class Keys : IAuditIntegrityKeyProvider
    {
        public bool FailSigning;
        public byte[] PrimaryKey => FailSigning ? throw new InvalidOperationException("QA signing failure") : Enumerable.Repeat((byte)95, 32).ToArray();
        public IReadOnlyList<byte[]> VerificationKeys => [Enumerable.Repeat((byte)95, 32).ToArray()];
    }
    public void Dispose() => connection.Dispose();
}

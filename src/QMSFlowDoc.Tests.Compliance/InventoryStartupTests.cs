using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using QMSFlowDoc.Domain.Entities;
using QMSFlowDoc.Domain.Identity;
using QMSFlowDoc.Infrastructure.Auditing;
using QMSFlowDoc.Infrastructure.Persistence;
using QMSFlowDoc.Infrastructure.Seed;

namespace QMSFlowDoc.Tests.Compliance;

public sealed class InventoryStartupTests
{
    [Fact]
    public async Task RestartPreservesEveryLotStatusAndReleaseEvidence()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:;Foreign Keys=True");
        await connection.OpenAsync();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        services.AddSingleton<IAuditIntegrityKeyProvider, TestKeys>();
        services.AddDbContext<QmsDbContext>(options => options.UseSqlite(connection));
        services.AddIdentityCore<ApplicationUser>().AddRoles<ApplicationRole>().AddEntityFrameworkStores<QmsDbContext>();
        await using var provider = services.BuildServiceProvider();

        var releaseBy = Guid.NewGuid();
        var releaseAt = new DateTime(2030, 6, 10, 9, 15, 0, DateTimeKind.Utc);
        var expected = Enum.GetValues<LotStatus>().ToDictionary(status => Guid.NewGuid(), status => status);
        await using (var scope = provider.CreateAsyncScope())
        {
            await DbInitializer.SeedIdentityAsync(scope.ServiceProvider, managedInstallation: true);
            var db = scope.ServiceProvider.GetRequiredService<QmsDbContext>();
            db.Users.Add(new() { Id = releaseBy, UserName = "lot-startup-qa" });
            var reagent = new Reagent { Id = Guid.NewGuid(), Name = "Reactivo ficticio" };
            db.Reagents.Add(reagent);
            foreach (var (id, status) in expected)
            {
                db.ReagentLots.Add(new()
                {
                    Id = id, ReagentId = reagent.Id, LotNumber = $"QA-{status}", Status = status,
                    ReceivedQty = 5, AvailableQty = status == LotStatus.CONSUMED ? 0 : 3,
                    ReceivedDate = releaseAt.Date, ExpiryDate = releaseAt.Date.AddYears(1),
                    ReleaseAt = status == LotStatus.QUARANTINE ? null : releaseAt,
                    ReleaseByUserId = status == LotStatus.QUARANTINE ? null : releaseBy
                });
            }
            await db.SaveChangesAsync();
        }

        // Exercise the same initializer used in both local and installed startup.
        foreach (var managed in new[] { false, true })
        {
            await using var restart = provider.CreateAsyncScope();
            await DbInitializer.SeedIdentityAsync(restart.ServiceProvider, managedInstallation: managed);
            var db = restart.ServiceProvider.GetRequiredService<QmsDbContext>();
            var lots = await db.ReagentLots.AsNoTracking().ToListAsync();
            Assert.Equal(expected.Count, lots.Count);
            foreach (var lot in lots)
            {
                var status = expected[lot.Id];
                Assert.Equal(status, lot.Status);
                Assert.Equal(status == LotStatus.QUARANTINE ? (Guid?)null : releaseBy, lot.ReleaseByUserId);
                Assert.Equal(status == LotStatus.QUARANTINE ? (DateTime?)null : releaseAt, lot.ReleaseAt);
                Assert.Equal(status == LotStatus.CONSUMED ? 0 : 3, lot.AvailableQty);
            }
        }
    }

    private sealed class TestKeys : IAuditIntegrityKeyProvider
    {
        public byte[] PrimaryKey { get; } = Enumerable.Repeat((byte)37, 32).ToArray();
        public IReadOnlyList<byte[]> VerificationKeys => [PrimaryKey];
    }
}

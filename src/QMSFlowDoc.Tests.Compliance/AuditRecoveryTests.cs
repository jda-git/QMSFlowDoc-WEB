using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using QMSFlowDoc.Domain.Entities;
using QMSFlowDoc.Infrastructure.Auditing;
using QMSFlowDoc.Infrastructure.Persistence;

namespace QMSFlowDoc.Tests.Compliance;

public sealed class AuditRecoveryTests : IDisposable
{
    private readonly string directory = Path.Combine(Path.GetTempPath(), "qms-audit-repair-" + Guid.NewGuid().ToString("N"));
    private readonly byte[] primary = Enumerable.Repeat((byte)7, 32).ToArray();
    private string DatabasePath => Path.Combine(directory, "audit.db");
    private string BackupPath => Path.Combine(directory, "original.db");
    private string KeyPath => Path.Combine(directory, "audit-hmac.key");
    private string AnchorPath => Path.Combine(directory, "audit-recovery-anchor.json");
    private DbContextOptions<QmsDbContext> Options(bool readOnly = false) => new DbContextOptionsBuilder<QmsDbContext>().UseSqlite(new SqliteConnectionStringBuilder { DataSource = DatabasePath, Mode = readOnly ? SqliteOpenMode.ReadOnly : SqliteOpenMode.ReadWriteCreate, DefaultTimeout = 30 }.ToString()).Options;
    public AuditRecoveryTests()
    {
        Directory.CreateDirectory(directory); File.WriteAllText(KeyPath, Convert.ToBase64String(primary));
        using var db = new QmsDbContext(Options()); db.Database.EnsureCreated();
    }
    private AuditIntegrityKeyProvider Keys() => new(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["AuditIntegrity:KeyPath"] = KeyPath, ["AuditIntegrity:RecoveryAnchorPath"] = AnchorPath }).Build());
    private QmsDbContext Context(bool readOnly = false) => new(Options(readOnly), Keys());

    [Fact]
    public async Task BackdatedEventsAndSyncWritesUsePersistenceOrderWithoutChangingTimestamps()
    {
        var first = NewLog("FIRST", new DateTime(2026, 1, 2, 0, 0, 0, DateTimeKind.Utc)); var older = NewLog("OLDER_EVENT", first.Timestamp.AddDays(-1));
        await using (var db = Context()) { db.AuditLogs.Add(first); await db.SaveChangesAsync(); }
        using (var db = Context()) { db.AuditLogs.Add(older); db.SaveChanges(); }
        await using var check = Context(); var links = await check.AuditChainLinks.OrderBy(l => l.Sequence).ToListAsync();
        Assert.Equal(new[] { first.Id, older.Id }, links.Select(l => l.AuditLogId)); Assert.Equal(older.Timestamp.Ticks, (await check.AuditLogs.SingleAsync(l => l.Id == older.Id)).Timestamp.Ticks);
        Assert.True((await AuditChainIntegrityService.VerifyAsync(check, Keys())).IsValid);
    }
    [Fact]
    public async Task IndependentConnectionsSerializeConcurrentBatches()
    {
        await Task.WhenAll(Enumerable.Range(0, 8).Select(i => Task.Run(async () => {
            await using var db = Context(); db.AuditLogs.Add(NewLog("PARALLEL-" + i, DateTime.UtcNow.AddMinutes(-i))); db.AuditLogs.Add(NewLog("BATCH-" + i, DateTime.UtcNow.AddMinutes(-i))); await db.SaveChangesAsync();
        })));
        await using var check = Context(); var links = await check.AuditChainLinks.OrderBy(l => l.Sequence).ToListAsync();
        Assert.Equal(Enumerable.Range(1, 16).Select(i => (long)i), links.Select(l => l.Sequence)); Assert.True((await AuditChainIntegrityService.VerifyAsync(check, Keys())).IsValid);
    }
    [Fact]
    public async Task ExistingLinearHmacHistoryIsBootstrappedWithoutRehashing()
    {
        var root = NewLog("ROOT", DateTime.UtcNow.AddDays(-1)); Sign(root, ""); await InsertLegacyAsync(root);
        await using (var db = Context()) { db.AuditLogs.Add(NewLog("APPEND")); await db.SaveChangesAsync(); }
        await using var check = Context(); Assert.Equal(root.IntegrityHash, (await check.AuditLogs.SingleAsync(l => l.Id == root.Id)).IntegrityHash); Assert.True((await AuditChainIntegrityService.VerifyAsync(check, Keys())).IsValid);
    }
    [Fact]
    public async Task BrokenHistoricalGraphIsNeverRecoveredAutomatically()
    {
        await SeedForkAsync(); await using var db = Context();
        Assert.False((await AuditChainIntegrityService.VerifyAsync(db, Keys())).IsValid);
        db.AuditLogs.Add(NewLog("MUST_NOT_APPEND")); await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
        await using var check = Context(); Assert.Equal(4, await check.AuditLogs.CountAsync()); Assert.Empty(await check.AuditChainLinks.ToListAsync()); Assert.False(File.Exists(AnchorPath));
    }
    [Fact]
    public async Task RecoveryPreservesEveryOriginalFieldAndHashAndDocumentsTheHistoricalFork()
    {
        await SeedForkAsync(); var before = await DigestsAsync(); Backup();
        var anchor = await RecoverAsync(); Assert.Equal(4, anchor.OriginalRecordCount); Assert.Equal(1, anchor.OriginalForkCount); Assert.Equal(before, await DigestsAsync());
        await using var check = Context(true); var verified = await AuditChainIntegrityService.VerifyAsync(check, Keys());
        Assert.True(verified.IsValid, verified.Error); Assert.Equal(4, verified.RecoveredHistoricalEntries); Assert.Equal(anchor.RecoveryId, verified.RecoveryId); Assert.Equal(4, verified.VerifiedEntries);
    }
    [Fact]
    public async Task RecoveredHistoryCanAppendAndRestartWithExternalEvidence()
    {
        await SeedForkAsync(); Backup(); await RecoverAsync();
        await using (var db = Context()) { db.AuditLogs.Add(NewLog("AUDIT_CHAIN_RECOVERY", DateTime.UtcNow.AddYears(-1))); await db.SaveChangesAsync(); }
        await using var restarted = Context(true); var result = await AuditChainIntegrityService.VerifyAsync(restarted, Keys()); Assert.True(result.IsValid, result.Error); Assert.Equal(5, result.VerifiedEntries); Assert.Equal(4, result.RecoveredHistoricalEntries);
    }
    [Fact]
    public async Task RecoveryCannotRunTwiceOrOverwriteItsCertificate()
    {
        await SeedForkAsync(); Backup(); await RecoverAsync(); var certificate = await File.ReadAllBytesAsync(AnchorPath);
        await Assert.ThrowsAsync<InvalidOperationException>(() => RecoverAsync()); Assert.Equal(certificate, await File.ReadAllBytesAsync(AnchorPath));
    }
    [Fact]
    public async Task MissingOrTamperedOriginalEventPreventsRecovery()
    {
        await SeedForkAsync(); Backup();
        await using (var db = new QmsDbContext(Options())) { await db.Database.ExecuteSqlRawAsync("UPDATE AuditLogs SET Details = 'tampered' WHERE Action = 'OLDER_VIEW'"); }
        await Assert.ThrowsAsync<InvalidOperationException>(() => RecoverAsync()); Assert.False(File.Exists(AnchorPath));
        await using var check = new QmsDbContext(Options()); Assert.Empty(await check.AuditChainLinks.ToListAsync());
    }
    [Fact]
    public async Task AllMacsMustValidateEvenWhenBackupMatchesTamperedHistory()
    {
        await SeedForkAsync(); await using (var db = new QmsDbContext(Options())) { await db.Database.ExecuteSqlRawAsync("UPDATE AuditLogs SET Details = 'tampered' WHERE Action = 'OLDER_VIEW'"); } Backup();
        await Assert.ThrowsAsync<InvalidOperationException>(() => RecoverAsync()); Assert.False(File.Exists(AnchorPath));
    }
    [Fact]
    public async Task WrongExpectedCountOrWrongKeyCannotCertifyRecovery()
    {
        await SeedForkAsync(); Backup(); await using var db = Context();
        await Assert.ThrowsAsync<InvalidOperationException>(() => AuditChainRecoveryService.RecoverAsync(db, Keys(), AnchorPath, BackupPath, 5, "QA authorised", "QA reason"));
        await File.WriteAllTextAsync(KeyPath, Convert.ToBase64String(Enumerable.Repeat((byte)9, 32).ToArray()));
        await Assert.ThrowsAsync<InvalidOperationException>(() => RecoverAsync()); Assert.False(File.Exists(AnchorPath));
    }
    [Theory]
    [InlineData("Details")]
    [InlineData("BeforeSnapshot")]
    [InlineData("IntegrityHash")]
    [InlineData("Timestamp")]
    [InlineData("IntegrityVersion")]
    public async Task AlteringRecoveredOriginalFieldsIsDetected(string column)
    {
        await SeedForkAsync(); Backup(); await RecoverAsync();
        var sql=column switch
        {
            "Details"=>"UPDATE AuditLogs SET Details = {0} WHERE Action = 'OLDER_VIEW'",
            "BeforeSnapshot"=>"UPDATE AuditLogs SET BeforeSnapshot = {0} WHERE Action = 'OLDER_VIEW'",
            "IntegrityHash"=>"UPDATE AuditLogs SET IntegrityHash = {0} WHERE Action = 'OLDER_VIEW'",
            "Timestamp"=>"UPDATE AuditLogs SET Timestamp = {0} WHERE Action = 'OLDER_VIEW'",
            "IntegrityVersion"=>"UPDATE AuditLogs SET IntegrityVersion = {0} WHERE Action = 'OLDER_VIEW'",
            _=>throw new ArgumentOutOfRangeException(nameof(column))
        };
        await using (var db = new QmsDbContext(Options())) { await db.Database.ExecuteSqlRawAsync(sql, column == "IntegrityVersion" ? 2 : column == "Timestamp" ? "2025-01-01 00:00:00" : column == "IntegrityHash" ? new string('a', 64) : "tampered"); }
        await using var check = Context(); Assert.False((await AuditChainIntegrityService.VerifyAsync(check, Keys())).IsValid);
    }
    [Theory]
    [InlineData("PreviousLinkHash")]
    [InlineData("PreviousEventHash")]
    [InlineData("EventDigest")]
    [InlineData("RecoveryId")]
    public async Task AlteringTheAuthenticatedEnvelopeIsDetected(string column)
    {
        await SeedForkAsync(); Backup(); await RecoverAsync();
        var sql=column switch
        {
            "PreviousLinkHash"=>"UPDATE AuditChainLinks SET PreviousLinkHash = {0} WHERE Sequence = 2",
            "PreviousEventHash"=>"UPDATE AuditChainLinks SET PreviousEventHash = {0} WHERE Sequence = 2",
            "EventDigest"=>"UPDATE AuditChainLinks SET EventDigest = {0} WHERE Sequence = 2",
            "RecoveryId"=>"UPDATE AuditChainLinks SET RecoveryId = {0} WHERE Sequence = 2",
            _=>throw new ArgumentOutOfRangeException(nameof(column))
        };
        await using (var db = new QmsDbContext(Options())) { await db.Database.ExecuteSqlRawAsync(sql, column == "RecoveryId" ? Guid.NewGuid().ToString() : new string('a', 64)); }
        await using var check = Context(); Assert.False((await AuditChainIntegrityService.VerifyAsync(check, Keys())).IsValid);
    }
    [Fact]
    public async Task MissingCertificateOrRestoredEmptyDatabaseCannotHideTheRecovery()
    {
        await SeedForkAsync(); Backup(); await RecoverAsync(); var originalKeys = Keys(); var certificate = await File.ReadAllTextAsync(AnchorPath);
        File.Delete(AnchorPath); await using (var noCertificate = Context()) Assert.False((await AuditChainIntegrityService.VerifyAsync(noCertificate, Keys())).IsValid);
        await File.WriteAllTextAsync(AnchorPath, certificate);
        var emptyPath = Path.Combine(directory, "empty.db"); await using var empty = new QmsDbContext(new DbContextOptionsBuilder<QmsDbContext>().UseSqlite("Data Source=" + emptyPath).Options); await empty.Database.EnsureCreatedAsync();
        Assert.False((await AuditChainIntegrityService.VerifyAsync(empty, originalKeys)).IsValid);
    }
    [Fact]
    public async Task ChangingOrForgingTheExternalCertificateIsDetected()
    {
        await SeedForkAsync(); Backup(); await RecoverAsync(); var anchor = JsonSerializer.Deserialize<AuditRecoveryAnchor>(await File.ReadAllTextAsync(AnchorPath))!;
        anchor.Reason = "Undocumented replacement"; await File.WriteAllTextAsync(AnchorPath, JsonSerializer.Serialize(anchor));
        Assert.Throws<InvalidOperationException>(() => Keys());
    }
    [Fact]
    public async Task RemovingAnOriginalRecoveredEventAndLinkIsDetected()
    {
        await SeedForkAsync(); Backup(); await RecoverAsync();
        await using (var db = new QmsDbContext(Options())) { await db.Database.ExecuteSqlRawAsync("DELETE FROM AuditChainLinks WHERE AuditLogId IN (SELECT Id FROM AuditLogs WHERE Action = 'OLDER_VIEW')"); await db.Database.ExecuteSqlRawAsync("DELETE FROM AuditLogs WHERE Action = 'OLDER_VIEW'"); }
        await using var check = Context(); Assert.False((await AuditChainIntegrityService.VerifyAsync(check, Keys())).IsValid);
    }
    [Fact]
    public async Task StructuredDigestDetectsDelimiterAmbiguityInOldPayloads()
    {
        var log = NewLog("PIPE"); log.Details = "alpha|beta"; log.Reason = "gamma";
        await using (var db = Context()) { db.AuditLogs.Add(log); await db.SaveChangesAsync(); }
        var hash = log.IntegrityHash;
        await using (var db = new QmsDbContext(Options())) { await db.Database.ExecuteSqlRawAsync("UPDATE AuditLogs SET Details = 'alpha', Reason = 'beta|gamma' WHERE Action = 'PIPE'"); }
        await using var check = Context(); var changed = await check.AuditLogs.SingleAsync(); Assert.True(AuditEnvelopeCrypto.VerifyEvent(changed, "", Keys())); Assert.Equal(hash, changed.IntegrityHash);
        Assert.False((await AuditChainIntegrityService.VerifyAsync(check, Keys())).IsValid);
    }
    [Fact]
    public async Task KeyRotationWorksOnlyWhileTheVerificationKeyIsRetained()
    {
        await SeedForkAsync(); Backup(); await RecoverAsync();
        await File.WriteAllTextAsync(KeyPath, Convert.ToBase64String(Enumerable.Repeat((byte)8, 32).ToArray()) + Environment.NewLine + Convert.ToBase64String(primary));
        await using (var db = Context()) { db.AuditLogs.Add(NewLog("AFTER_ROTATION")); await db.SaveChangesAsync(); }
        await using (var db = Context()) Assert.True((await AuditChainIntegrityService.VerifyAsync(db, Keys())).IsValid);
        await File.WriteAllTextAsync(KeyPath, Convert.ToBase64String(Enumerable.Repeat((byte)8, 32).ToArray())); Assert.Throws<InvalidOperationException>(() => Keys());
    }
    [Fact]
    public async Task ApplicationCannotRewriteEventsOrWriteProtectedDatabaseWithoutKey()
    {
        await using (var db = Context()) { db.AuditLogs.Add(NewLog("IMMUTABLE")); await db.SaveChangesAsync(); (await db.AuditLogs.SingleAsync()).Details = "replacement"; await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync()); }
        await using var unkeyed = new QmsDbContext(Options()); unkeyed.AuditLogs.Add(NewLog("UNKEYED")); await Assert.ThrowsAsync<InvalidOperationException>(() => unkeyed.SaveChangesAsync());
    }
    [Fact]
    public async Task FailedRecoveryWriteRollsBackAndDoesNotPublishACertificate()
    {
        await SeedForkAsync(); Backup(); var before = await DigestsAsync();
        await using (var db = new QmsDbContext(Options())) await db.Database.ExecuteSqlRawAsync("CREATE TRIGGER QA_StopRecovery BEFORE INSERT ON AuditChainLinks WHEN NEW.Sequence = 2 BEGIN SELECT RAISE(ABORT, 'QA failure'); END;");
        await Assert.ThrowsAsync<SqliteException>(() => RecoverAsync()); Assert.False(File.Exists(AnchorPath)); Assert.Equal(before, await DigestsAsync());
        await using var check = new QmsDbContext(Options()); Assert.Empty(await check.AuditChainLinks.ToListAsync());
    }
    [Fact]
    public async Task FailedCertificatePublicationRollsBackLinksWithoutTouchingEvents()
    {
        await SeedForkAsync(); Backup(); var before = await DigestsAsync(); var occupied = Path.Combine(directory, "not-a-directory"); await File.WriteAllTextAsync(occupied, "QA");
        await using var db = new QmsDbContext(Options());
        var fake = new TestKeys(primary); await Assert.ThrowsAsync<IOException>(() => AuditChainRecoveryService.RecoverAsync(db, fake, Path.Combine(occupied, "anchor.json"), BackupPath, 4, "QA authorised", "QA reason"));
        Assert.Equal(before, await DigestsAsync()); Assert.Empty(await db.AuditChainLinks.ToListAsync());
    }

    private async Task<AuditRecoveryAnchor> RecoverAsync() { await using var db = Context(); return await AuditChainRecoveryService.RecoverAsync(db, Keys(), AnchorPath, BackupPath, 4, "QA: explicit authorisation", "QA: preserve the original branch and certify its recovery"); }
    private async Task<string[]> DigestsAsync() { await using var db = new QmsDbContext(Options()); return (await db.AuditLogs.AsNoTracking().OrderBy(l => l.Id).ToListAsync()).Select(AuditEnvelopeCrypto.EventDigest).ToArray(); }
    private void Backup()
    {
        using var source = new SqliteConnection("Data Source=" + DatabasePath); using var target = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = BackupPath, Pooling = false }.ToString()); source.Open(); target.Open(); source.BackupDatabase(target);
    }
    private async Task SeedForkAsync()
    {
        var time = DateTime.UtcNow.AddHours(-1); var root = NewLog("ROOT", time); Sign(root, "");
        var newer = NewLog("NEWER_VIEW", time.AddSeconds(2)); Sign(newer, root.IntegrityHash!);
        var older = NewLog("OLDER_VIEW", time.AddSeconds(1)); Sign(older, newer.IntegrityHash!);
        var tail = NewLog("TAIL", time.AddSeconds(3)); Sign(tail, newer.IntegrityHash!);
        foreach (var log in new[] { root, newer, older, tail }) await InsertLegacyAsync(log);
    }
    private void Sign(AuditLog log, string previous) { log.IntegrityVersion = 3; log.IntegrityHash = AuditEnvelopeCrypto.ComputeEventMac(log, previous, primary); }
    private async Task InsertLegacyAsync(AuditLog l)
    {
        await using var db = new QmsDbContext(Options());
        await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO AuditLogs (Id, Timestamp, UserId, UserName, Action, EntityType, EntityId, Details, Reason, BeforeSnapshot, AfterSnapshot, IntegrityHash, IntegrityVersion, Result, MachineName) VALUES ({l.Id.ToString()}, {l.Timestamp}, {l.UserId?.ToString()}, {l.UserName}, {l.Action}, {l.EntityType}, {l.EntityId?.ToString()}, {l.Details}, {l.Reason}, {l.BeforeSnapshot}, {l.AfterSnapshot}, {l.IntegrityHash}, {l.IntegrityVersion}, {l.Result}, {l.MachineName})");
    }
    private static AuditLog NewLog(string action, DateTime? timestamp = null) => new() { Action = action, Timestamp = timestamp ?? DateTime.UtcNow, EntityType = "QA", UserName = "SIMULACRO", Details = "Fictitious audit event", Result = "Success" };
    private sealed class TestKeys(byte[] key) : IAuditIntegrityKeyProvider { public byte[] PrimaryKey => key; public IReadOnlyList<byte[]> VerificationKeys => new[] { key }; }
    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        var resolved = Path.GetFullPath(directory); var parent = Path.GetFullPath(Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar);
        if (Path.GetDirectoryName(resolved) == parent && Path.GetFileName(resolved).StartsWith("qms-audit-repair-", StringComparison.Ordinal)) Directory.Delete(resolved, true);
    }
}

using System.Text.Json;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using QMSFlowDoc.Domain.Entities;
using QMSFlowDoc.Infrastructure.Auditing;
using QMSFlowDoc.Infrastructure.Persistence;

try
{
    if (args.Length < 3 || args[0] is not ("verify" or "recover") || (args.Length - 1) % 2 != 0) throw new ArgumentException("Uso: verify|recover --database RUTA [--anchor RUTA] [--backup RUTA --expected-count N --authorised-by TEXTO --reason TEXTO]");
    var options = new Dictionary<string, string>();
    for (var i = 1; i < args.Length; i += 2)
    {
        if (args[i] is not ("--database" or "--anchor" or "--backup" or "--expected-count" or "--authorised-by" or "--reason") || !options.TryAdd(args[i], args[i + 1])) throw new ArgumentException("Opción desconocida o duplicada.");
    }
    var database = Path.GetFullPath(Required("--database")); if (!File.Exists(database)) throw new FileNotFoundException("No existe la base indicada; no se crea otra.");
    var configValues = new Dictionary<string, string?> { ["AuditIntegrity:KeyPath"] = Environment.GetEnvironmentVariable("AuditIntegrity__KeyPath") ?? Environment.GetEnvironmentVariable("AuditIntegrity__KeyPath", EnvironmentVariableTarget.User) };
    if (options.TryGetValue("--anchor", out var anchorPath)) configValues["AuditIntegrity:RecoveryAnchorPath"] = Path.GetFullPath(anchorPath);
    var config = new ConfigurationBuilder().AddInMemoryCollection(configValues).Build();
    var keys = new AuditIntegrityKeyProvider(config);
    var connection = new SqliteConnectionStringBuilder { DataSource = database, Mode = args[0] == "verify" ? SqliteOpenMode.ReadOnly : SqliteOpenMode.ReadWrite, DefaultTimeout = 30 };
    var dbOptions = new DbContextOptionsBuilder<QmsDbContext>().UseSqlite(connection.ToString()).Options;
    if (args[0] == "recover")
    {
        if (System.Diagnostics.Process.GetProcessesByName("QMSFlowDoc.Web").Length > 0) throw new InvalidOperationException("Detenga el servidor web antes de recuperar la auditoría.");
        await using var recovery = new QmsDbContext(dbOptions, keys);
        var count = int.Parse(Required("--expected-count"), System.Globalization.CultureInfo.InvariantCulture);
        var anchor = await AuditChainRecoveryService.RecoverAsync(recovery, keys, keys.RecoveryAnchorPath, Required("--backup"), count, Required("--authorised-by"), Required("--reason"));
        Console.WriteLine($"Recuperación certificada: {anchor.RecoveryId}; eventos originales: {anchor.OriginalRecordCount}; bifurcaciones históricas: {anchor.OriginalForkCount}.");
        keys = new AuditIntegrityKeyProvider(config);
        await using var recording = new QmsDbContext(dbOptions, keys);
        recording.AuditLogs.Add(new AuditLog { Action = "AUDIT_CHAIN_RECOVERY", EntityType = "AuditIntegrityRecovery", EntityId = anchor.RecoveryId,
            UserName = "Mantenimiento técnico autorizado", Reason = anchor.Reason,
            Details = $"Se conservan {anchor.OriginalRecordCount} eventos, timestamps y HMAC originales. Orden de persistencia autenticado; incidencia histórica no ocultada. Autorización: {anchor.AuthorisedBy}.",
            BeforeSnapshot = JsonSerializer.Serialize(new { anchor.OriginalBackupSha256, anchor.OriginalRecordCount, anchor.OriginalForkCount }),
            AfterSnapshot = JsonSerializer.Serialize(new { anchor.RecoveryId, anchor.ManifestHash, anchor.LastRecoveredLinkHash }), Result = "Success" });
        await recording.SaveChangesAsync();
    }
    await using var verification = new QmsDbContext(dbOptions, keys);
    var result = await AuditChainIntegrityService.VerifyAsync(verification, keys);
    Console.WriteLine($"Verificación: {result.IsValid}; eventos: {result.VerifiedEntries}; históricos recuperados: {result.RecoveredHistoricalEntries}; recuperación: {result.RecoveryId}");
    if (!result.IsValid) { Console.Error.WriteLine(result.Error); Environment.ExitCode = 2; }
    string Required(string name) => options.TryGetValue(name, out var value) && !string.IsNullOrWhiteSpace(value) ? value : throw new ArgumentException("Falta " + name);
}
catch (Exception ex) { Console.Error.WriteLine("Mantenimiento detenido: " + ex.Message); Environment.ExitCode = 1; }

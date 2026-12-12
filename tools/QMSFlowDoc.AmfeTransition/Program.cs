using System.Text.Json;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using QMSFlowDoc.Domain.Entities;
using QMSFlowDoc.Infrastructure.Auditing;
using QMSFlowDoc.Infrastructure.Persistence;
using QMSFlowDoc.Web.Services;

try
{
    if (args.Length != 8 || args[0] != "--database" || args[2] != "--expected-pxi-count" ||
        args[4] != "--confirm-test-data-removal" || args[5] != "yes" || args[6] != "--reason" ||
        !int.TryParse(args[3], out int expected) || expected < 0 || string.IsNullOrWhiteSpace(args[7]))
        throw new ArgumentException("Uso explícito: --database RUTA --expected-pxi-count N --confirm-test-data-removal yes --reason TEXTO");
    var file = Path.GetFullPath(args[1]);
    if (!File.Exists(file) || !string.Equals(Path.GetFileName(file), "qmsflowdoc_web.db", StringComparison.OrdinalIgnoreCase))
        throw new ArgumentException("Indique una base QMS existente. No se crea una nueva ni se acepta otra aplicación.");
    if (System.Diagnostics.Process.GetProcessesByName("QMSFlowDoc.Web").Length > 0)
        throw new InvalidOperationException("Detenga QMS antes de aplicar esta transición de prueba.");
    var keyPath = Environment.GetEnvironmentVariable("AuditIntegrity__KeyPath") ??
        Environment.GetEnvironmentVariable("AuditIntegrity__KeyPath", EnvironmentVariableTarget.User);
    var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["AuditIntegrity:KeyPath"] = keyPath }).Build();
    var keys = new AuditIntegrityKeyProvider(config);
    var options = new DbContextOptionsBuilder<QmsDbContext>().UseSqlite(new SqliteConnectionStringBuilder
        { DataSource=file, Mode=SqliteOpenMode.ReadWrite, ForeignKeys=true, DefaultTimeout=30 }.ToString()).Options;
    await using var db = new QmsDbContext(options, keys);
    var integrity = await AuditChainIntegrityService.VerifyAsync(db, keys);
    if (!integrity.IsValid || !integrity.UsesAuthenticatedSequence) throw new InvalidOperationException("Auditoría no autenticable; no se realiza ninguna retirada.");
    if (await db.Risks.CountAsync() != expected) throw new InvalidOperationException("El recuento P×I ha cambiado; repita la comprobación de alcance.");
    // The generated migration is additive only: AmfeRecords and AmfeRevisions.
    await db.Database.MigrateAsync();
    await using var tx = await db.Database.BeginTransactionAsync();
    var risks = await db.Risks.OrderBy(r => r.Id).ToListAsync();
    if (risks.Count != expected || await db.AmfeRecords.AnyAsync(r => r.LegacyRiskId != null))
        throw new InvalidOperationException("Hay nuevas referencias o registros; no se retiran riesgos vinculados.");
    var name = "Mantenimiento local autorizado · " + Environment.UserDomainName + "\\" + Environment.UserName;
    var now = DateTime.UtcNow;
    var marker = await db.SystemSettings.SingleOrDefaultAsync(s => s.Key == "AMFE.TrialPxiRemoved");
    if (marker == null)
    {
        db.AuditLogs.Add(new AuditLog { Action="DELETE_TRIAL_PXI_RISKS", EntityType="TrialRiskTransition", UserId=Guid.Empty,
            UserName=name, Timestamp=now, Details="Retirada EXCLUSIVA de riesgos P×I de una base de prueba autorizada. No modifica NC, CAPA, documentos ni auditoría previa.",
            Reason=args[7], BeforeSnapshot=JsonSerializer.Serialize(risks), AfterSnapshot=JsonSerializer.Serialize(new { Removed=risks.Count }), Result="Success" });
        db.Risks.RemoveRange(risks);
        db.SystemSettings.Add(new() { Key="AMFE.TrialPxiRemoved", Value=now.ToString("O") });
    }
    else if (risks.Count != 0) throw new InvalidOperationException("La transición ya consta; investigue la reaparición de riesgos antes de retirarlos.");
    var codes = (await db.AmfeRecords.Select(r => r.Code).ToListAsync()).ToHashSet(StringComparer.OrdinalIgnoreCase);
    int added = 0;
    void Prepare(string code, AmfeRecordKind kind, AmfeSnapshot form)
    {
        if (!codes.Add(code)) return;
        var root = new AmfeRecord { Id=Guid.NewGuid(), Code=code, Kind=kind, CreatedUtc=now, CreatedByUserId=Guid.Empty };
        var entry = new AmfeRevision { Id=Guid.NewGuid(), RecordId=root.Id, Sequence=1, Action="PREPARE_TEMPLATE",
            SnapshotJson=JsonSerializer.Serialize(form), Reason=AmfeTemplates.Source, RecordedUtc=now, RecordedByUserId=Guid.Empty, RecordedByName=name };
        root.RevisionToken=entry.Id; db.AmfeRecords.Add(root); db.AmfeRevisions.Add(entry);
        db.AuditLogs.Add(new AuditLog { Action="AMFE_CREATE", EntityType=nameof(AmfeRecord), EntityId=root.Id, UserId=Guid.Empty, UserName=name, Timestamp=now, Reason=AmfeAuditStamp.Root(root), Result="Success" });
        db.AuditLogs.Add(new AuditLog { Action="AMFE_APPEND", EntityType=nameof(AmfeRevision), EntityId=entry.Id, UserId=Guid.Empty, UserName=name, Timestamp=now, Reason=AmfeAuditStamp.Revision(entry), Result="Success" });
        added++;
    }
    Prepare("AMFE-METODO-01", AmfeRecordKind.Method, new() { Method=new() });
    int i=0; foreach (var risk in AmfeTemplates.Risks()) Prepare("AMFE-"+(++i).ToString("D2"),AmfeRecordKind.Risk,new() { Risk=risk });
    i=0; foreach (var opportunity in AmfeTemplates.Opportunities()) Prepare("OPP-"+(++i).ToString("D2"),AmfeRecordKind.Opportunity,new() { Opportunity=opportunity });
    await db.SaveChangesAsync();
    if (!(await AuditChainIntegrityService.VerifyAsync(db,keys)).IsValid) throw new InvalidOperationException("Verificación posterior fallida; se revierte la retirada de datos.");
    await tx.CommitAsync();
    Console.WriteLine($"Transición de prueba registrada. Riesgos P×I retirados: {risks.Count}; borradores preparados: {added}. Sin aprobaciones, aceptaciones ni residuales observados automáticos.");
}
catch (Exception ex) { Console.Error.WriteLine("Transición AMFE detenida: " + ex.Message); Environment.ExitCode=1; }

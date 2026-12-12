using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using PdfSharp.Pdf.IO;
using QMSFlowDoc.Application.Services.Documents;
using QMSFlowDoc.Domain.Entities;
using QMSFlowDoc.Domain.Identity;
using QMSFlowDoc.Infrastructure.Auditing;
using QMSFlowDoc.Infrastructure.Persistence;
using QMSFlowDoc.Infrastructure.Services.Identity;
using QMSFlowDoc.Web.Services;

namespace QMSFlowDoc.Tests.Compliance;

public sealed class RiskPdfExportTests : IDisposable
{
    private readonly SqliteConnection connection = new("Data Source=:memory:");
    private readonly DbContextOptions<QmsDbContext> options;
    private readonly QmsDbContext identity;
    private readonly UserManager<ApplicationUser> users;
    private readonly Keys keys = new(); private readonly Renderer renderer = new();
    private readonly Guid actor = Guid.NewGuid(), reader = Guid.NewGuid(), role = Guid.NewGuid(), risk = Guid.NewGuid(), other = Guid.NewGuid(), partial = Guid.NewGuid(), document = Guid.NewGuid();
    private readonly ClaimsPrincipal principal, readPrincipal;
    private readonly RiskPdfExportService service;
    public RiskPdfExportTests()
    {
        connection.Open(); options = new DbContextOptionsBuilder<QmsDbContext>().UseSqlite(connection).Options; identity = new(options, keys); identity.Database.EnsureCreated();
        users = new(new UserStore<ApplicationUser, ApplicationRole, QmsDbContext, Guid>(identity), Options.Create(new IdentityOptions()), new PasswordHasher<ApplicationUser>(), [], [], new UpperInvariantLookupNormalizer(), new IdentityErrorDescriber(), null!, NullLogger<UserManager<ApplicationUser>>.Instance);
        foreach (var id in new[] { actor, reader }) Assert.True(users.CreateAsync(new() { Id = id, UserName = "qa-" + id, FullName = "Emisor actual SIMULACRO", IsActive = true }, "Only-QA-NotReal123!").GetAwaiter().GetResult().Succeeded);
        var rr = Guid.NewGuid(); identity.Roles.AddRange(new() { Id = role, Name = "Calidad QA", NormalizedName = "CALIDAD QA" }, new() { Id = rr, Name = "Lector QA", NormalizedName = "LECTOR QA" });
        identity.UserRoles.AddRange(new() { UserId = actor, RoleId = role }, new() { UserId = reader, RoleId = rr });
        identity.RolePermissions.AddRange(new() { RoleId = role, Section = "Quality", CanRead = true, CanPrint = true }, new() { RoleId = rr, Section = "Quality", CanRead = true });
        identity.SystemSettings.AddRange(new() { Key = "Laboratory.OrganizationName", Value = "LABORATORIO QA - SIMULACRO" }, new() { Key = "Improvement.RiskMatrix.LowMax", Value = "4" }, new() { Key = "Improvement.RiskMatrix.MediumMax", Value = "9" }, new() { Key = "Improvement.RiskMatrix.HighMax", Value = "16" }, new() { Key = "Improvement.RiskMatrix.AcceptanceCriteria", Value = "ACEPTACION-CONFIGURADA-QA (no aceptación individual)" });
        identity.Documents.Add(new() { Id = document, DocCode = "REG-RIESGO-QA", Title = "DOCUMENTO-REFERENCIADO-QA", IsDeleted = true, Status = DocumentStatus.OBSOLETE });
        identity.Risks.AddRange(
            new() { Id = risk, Title = "Riesgo citometría SIMULACRO", Description = "DESCRIPCION-RIESGO-QA", Category = "ANALITICO-QA", Likelihood = RiskLikelihood.LIKELY, Impact = RiskImpact.CATASTROPHIC, MitigationPlan = "MITIGACION-QA", Opportunity = "OPORTUNIDAD-QA", ActionPlan = "PLAN-ACCION-QA", Responsible = "RESPONSABLE-TEXTO-QA", DueDate = new(2026, 10, 20), ResidualLikelihood = RiskLikelihood.UNLIKELY, ResidualImpact = RiskImpact.MINOR, EffectivenessReview = "EFICACIA-QA", EffectivenessReviewDate = new(2026, 10, 21), EvidenceDocumentId = document, ApprovedByName = "APROBADOR-DECLARADO-QA", ApprovedAt = new(2026, 10, 22), ApprovalNotes = "NOTAS-APROBACION-QA", OwnerUserId = actor, OwnerName = "PROPIETARIO-NOMINAL-QA", Status = RiskStatus.ACCEPTED, CreatedAt = new(2026, 10, 1), UpdatedAt = new(2026, 10, 22) },
            new() { Id = other, Title = "RIESGO-RETIRADO-QA", Description = "DESCRIPCION-OTRA-QA", Likelihood = RiskLikelihood.UNLIKELY, Impact = RiskImpact.MINOR, Status = RiskStatus.RETIRED },
            new() { Id = partial, Title = "RIESGO-PARCIAL-QA", Likelihood = (RiskLikelihood)0, Impact = RiskImpact.MINOR, ResidualLikelihood = RiskLikelihood.RARE, Status = RiskStatus.ACTIVE });
        identity.SaveChanges(); principal = Principal(actor); readPrincipal = Principal(reader);
        var factory = new Factory(options, keys); service = new(factory, new(factory, new PermissionService(identity, null!, users)), renderer);
    }
    [Theory][InlineData(false)][InlineData(true)] public async Task RequiresReadPrintAndRejectsForgedAdmin(bool single)
    {
        var forged = new ClaimsPrincipal(new ClaimsIdentity(readPrincipal.Claims.Append(new Claim(ClaimTypes.Role, "Administrador")), "QA"));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ExportAsync(forged, single ? risk : null));
        await Change(async db => (await db.RolePermissions.SingleAsync(x => x.RoleId == role)).CanRead = false);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ExportAsync(principal, single ? risk : null)); Assert.Equal(0, renderer.Calls);
    }
    [Theory][InlineData(false)][InlineData(true)] public async Task RevocationDuringRenderingPreventsDelivery(bool single)
    {
        renderer.Before = () => Change(async db => (await db.RolePermissions.SingleAsync(x => x.RoleId == role)).CanPrint = false).GetAwaiter().GetResult();
        await Assert.ThrowsAsync<DocumentWorkflowException>(() => service.ExportAsync(principal, single ? risk : null)); Assert.Equal(0, Count());
    }
    [Theory][InlineData(false)][InlineData(true)] public async Task InactiveAndLockedAccountsBlocked(bool single)
    {
        await Change(async db => (await db.Users.SingleAsync(x => x.Id == actor)).IsActive = false); await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ExportAsync(principal, single ? risk : null));
        await Change(async db => { var u = await db.Users.SingleAsync(x => x.Id == actor); u.IsActive = true; u.LockoutEnabled = true; u.LockoutEnd = DateTimeOffset.UtcNow.AddHours(1); }); await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ExportAsync(principal, single ? risk : null));
    }
    [Theory][InlineData(false)][InlineData(true)] public async Task AuditFailurePreventsDeliveryWithoutSourceChanges(bool single)
    {
        var before = BusinessHash(); keys.Fail = true; await Assert.ThrowsAnyAsync<Exception>(() => service.ExportAsync(principal, single ? risk : null)); keys.Fail = false; Assert.Equal(before, BusinessHash()); Assert.Equal(0, Count());
    }
    [Theory][InlineData(false)][InlineData(true)] public async Task ExportIsReadOnlyAuditedAndRenders(bool single)
    {
        await AllowDocuments(); var before = BusinessHash(); var r = await service.ExportAsync(principal, single ? risk : null); Assert.Equal(before, BusinessHash());
        using var stream = new MemoryStream(r.Bytes); using var pdf = PdfReader.Open(stream, PdfDocumentOpenMode.Import); Assert.True(pdf.PageCount >= 2);
        await using var db = Db(); var a = await db.AuditLogs.SingleAsync(); Assert.Equal("EXPORT_RISK_PDF", a.Action); Assert.Equal(single ? risk : Guid.Empty, a.EntityId); Assert.Contains(r.SnapshotHash, a.Reason); Assert.Contains(Convert.ToHexString(SHA256.HashData(r.Bytes)), a.Reason); Assert.True((await AuditChainIntegrityService.VerifyAsync(db, keys)).IsValid);
        if (Environment.GetEnvironmentVariable("QMS_RISK_PDF_QA_DIR") is { } dir) { Directory.CreateDirectory(dir); await File.WriteAllBytesAsync(Path.Combine(dir, single ? "riesgo-ficha.pdf" : "riesgos-matriz.pdf"), r.Bytes); }
    }
    [Fact] public async Task IndividualPreservesAllFieldsAndSeparateNamesAndPlans()
    {
        var t = Text(await service.ExportAsync(principal, risk));
        foreach (var s in new[] { "DESCRIPCION-RIESGO-QA", "ANALITICO-QA", "MITIGACION-QA", "OPORTUNIDAD-QA", "PLAN-ACCION-QA", "RESPONSABLE-TEXTO-QA", "PROPIETARIO-NOMINAL-QA", actor.ToString(), "EFICACIA-QA", "APROBADOR-DECLARADO-QA", "NOTAS-APROBACION-QA", "20/10/2026", "21/10/2026", "22/10/2026", "P x I: 20", "P x I: 4", "criterios actuales: Crítico", "no es cero ni aceptación" }) Assert.Contains(s, t);
        foreach (var s in new[] { "DESCRIPCION-OTRA-QA", "RIESGO-RETIRADO-QA", "RowVersion", "PasswordHash", "SecurityStamp", "DOCUMENTO-REFERENCIADO-QA" }) Assert.DoesNotContain(s, t);
    }
    [Fact] public async Task MatrixKeepsRetiredAndInvalidValuesAndMissingResidualNotZero()
    {
        var t = Text(await service.ExportAsync(principal)); Assert.Contains("RIESGO-RETIRADO-QA", t); Assert.Contains("RETIRED", t); Assert.Contains("RIESGO-PARCIAL-QA", t); Assert.Contains("No evaluable (componentes ausentes o inválidos)", t); Assert.Contains("Puntuación residual informativa P x I: No consta", t); Assert.DoesNotContain("01/01/0001", t);
    }
    [Theory][InlineData(1,1,1)][InlineData(5,5,25)][InlineData(2,3,6)][InlineData(0,3,null)][InlineData(6,3,null)][InlineData(2,0,null)][InlineData(2,6,null)][InlineData(int.MaxValue,5,null)]
    public void ScoresRequireTwoDefinedScaleValues(int p, int i, int? expected) => Assert.Equal(expected, RiskPdfExportService.Score((RiskLikelihood)p, (RiskImpact)i));
    [Fact] public void PartialResidualIsNotCalculated() { Assert.Null(RiskPdfExportService.Score(RiskLikelihood.RARE, null)); Assert.Null(RiskPdfExportService.Score(null, RiskImpact.MINOR)); }
    [Theory][InlineData(5,"Bajo")][InlineData(6,"Medio")][InlineData(11,"Medio")][InlineData(12,"Alto")][InlineData(15,"Alto")][InlineData(16,"Crítico")]
    public void DefaultThresholdBoundariesAreInclusive(int score, string expected) => Assert.Equal(expected, RiskPdfExportService.Criteria.From(new Dictionary<string,string>()).Level(score));
    [Fact] public void MissingMalformedAndNormalizedSettingsHaveExplicitOrigins()
    {
        var c = RiskPdfExportService.Criteria.From(new Dictionary<string,string> { ["Improvement.RiskMatrix.LowMax"] = "bad", ["Improvement.RiskMatrix.MediumMax"] = "2", ["Improvement.RiskMatrix.HighMax"] = "1", ["Improvement.RiskMatrix.ImpactCriteria"] = "" });
        Assert.Equal((5,6,7), (c.Low,c.Medium,c.High)); Assert.Contains("bad (no interpretable)", c.ThresholdSource); Assert.Contains("defecto 5", c.ThresholdSource); Assert.Contains("MediumMax guardado: 2", c.ThresholdSource); Assert.Equal("", c.Impact); Assert.Contains("Valor por defecto, no texto guardado", c.TextSources);
    }
    [Fact] public async Task IncoherentEffectiveThresholdsDoNotProduceFakeCategoryOrMutateSettings()
    {
        await Change(async db => { foreach (var s in await db.SystemSettings.Where(s => s.Key.EndsWith("Max")).ToListAsync()) s.Value = "99"; });
        var before = BusinessHash(); var t = Text(await service.ExportAsync(principal, risk)); Assert.Contains("no estrictamente crecientes", t); Assert.Contains("Orden efectivo estrictamente creciente: No", t); Assert.Contains("guardado: 99", t); Assert.Equal(before, BusinessHash());
    }
    [Fact] public async Task ConfiguredCriteriaAreCurrentNotHistoricalAndDoNotAutoAccept()
    {
        var t = Text(await service.ExportAsync(principal, risk)); Assert.Contains("ACEPTACION-CONFIGURADA-QA", t); Assert.Contains("LowMax guardado: 4", t); Assert.Contains("no necesariamente los usados al valorar o aprobar", t); Assert.Contains("no aceptación automática", t); Assert.Contains("no fija una versión inmutable", t);
    }
    [Fact] public async Task DocumentMetadataNeedsReadAndPrintAndKeepsObsoletePaperbinReference()
    {
        Assert.Contains("Metadatos omitidos", Text(await service.ExportAsync(principal, risk))); await AllowDocuments(false); Assert.DoesNotContain("REG-RIESGO-QA", Text(await service.ExportAsync(principal, risk)));
        await Change(async db => (await db.RolePermissions.SingleAsync(x => x.Section == "Documents")).CanPrint = true);
        var t = Text(await service.ExportAsync(principal, risk)); Assert.Contains("REG-RIESGO-QA", t); Assert.Contains("DOCUMENTO-REFERENCIADO-QA", t); Assert.Contains("papelera: Sí", t); Assert.Contains("OBSOLETE", t);
    }
    [Fact] public async Task DocumentPermissionRevokedDuringRenderBlocksDelivery()
    {
        await AllowDocuments(); renderer.Before = () => Change(async db => (await db.RolePermissions.SingleAsync(x => x.Section == "Documents")).CanRead = false).GetAwaiter().GetResult(); await Assert.ThrowsAsync<DocumentWorkflowException>(() => service.ExportAsync(principal, risk)); Assert.Equal(0, Count());
    }
    [Fact] public async Task EmptyMatrixAndAbsentApprovalAreExplicit()
    {
        var t = Text(await service.ExportAsync(principal, other)); Assert.Contains("Nombre de aprobación declarado: No consta", t); Assert.Contains("No consta referencia documental", t);
        await Change(async db => db.Risks.RemoveRange(await db.Risks.ToListAsync())); Assert.Contains("No constan riesgos almacenados", Text(await service.ExportAsync(principal)));
    }
    [Fact] public async Task InvalidAndMissingIdsAreRejected() { await Assert.ThrowsAsync<DocumentWorkflowException>(() => service.ExportAsync(principal, Guid.Empty)); await Assert.ThrowsAsync<DocumentWorkflowException>(() => service.ExportAsync(principal, Guid.NewGuid())); Assert.Equal(0, renderer.Calls); }
    [Fact] public async Task MoreThanFiveHundredRisksAreNotOmitted()
    {
        await Change(db => { for (var i = 0; i < 502; i++) db.Risks.Add(new() { Id = Guid.NewGuid(), Title = "RIESGO-FILA-QA-" + i, Likelihood = RiskLikelihood.RARE, Impact = RiskImpact.MINOR }); return Task.CompletedTask; });
        var t = Text(await service.ExportAsync(principal)); Assert.Contains("registros: 505", t); Assert.Contains("RIESGO-FILA-QA-501", t);
    }
    [Fact] public async Task SnapshotDoesNotChangeWithLaterRiskOrCriteriaEdits()
    {
        renderer.Before = () => Change(async db => { (await db.Risks.SingleAsync(r => r.Id == risk)).Title = "CAMBIO-POSTERIOR-QA"; (await db.SystemSettings.SingleAsync(s => s.Key == "Improvement.RiskMatrix.LowMax")).Value = "22"; }).GetAwaiter().GetResult();
        var t = Text(await service.ExportAsync(principal, risk)); Assert.Contains("Riesgo citometría SIMULACRO", t); Assert.DoesNotContain("CAMBIO-POSTERIOR-QA", t); Assert.Contains("LowMax guardado: 4", t);
    }
    private async Task AllowDocuments(bool print = true) => await Change(db => { db.RolePermissions.Add(new() { RoleId = role, Section = "Documents", CanRead = true, CanPrint = print }); return Task.CompletedTask; });
    private static ClaimsPrincipal Principal(Guid id) => new(new ClaimsIdentity(new[] { new Claim(ClaimTypes.NameIdentifier, id.ToString()), new Claim(ClaimTypes.Name, "QA") }, "QA"));
    private static string Text(RiskPdfResult r) => string.Join("\n", r.Report.Sections.SelectMany(s => s.Fields).Select(f => f.Label + "\n" + f.Value));
    private QmsDbContext Db() => new(options, keys);
    private int Count() { using var db = Db(); return db.AuditLogs.Count(); }
    private async Task Change(Func<QmsDbContext, Task> f) { await using var db = Db(); await f(db); await db.SaveChangesAsync(); }
    private string BusinessHash()
    {
        using var cmd = connection.CreateCommand(); cmd.CommandText = "SELECT name FROM sqlite_master WHERE type='table' AND name NOT LIKE 'sqlite_%' AND name NOT IN ('AuditLogs','AuditChainLinks') ORDER BY name"; var names = new List<string>(); using (var r = cmd.ExecuteReader()) while (r.Read()) names.Add(r.GetString(0)); var b = new StringBuilder();
        foreach (var n in names) { cmd.CommandText = "SELECT * FROM \"" + n.Replace("\"", "\"\"") + "\""; var rows = new List<string>(); using var r = cmd.ExecuteReader(); while (r.Read()) { var v = new object[r.FieldCount]; r.GetValues(v); rows.Add(JsonSerializer.Serialize(v)); } b.Append(n).AppendJoin("\n", rows.OrderBy(x => x, StringComparer.Ordinal)); } return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(b.ToString())));
    }
    private sealed class Keys : IAuditIntegrityKeyProvider { public bool Fail; public byte[] PrimaryKey => Fail ? throw new InvalidOperationException("QA audit failure") : Enumerable.Repeat((byte)74, 32).ToArray(); public IReadOnlyList<byte[]> VerificationKeys => new[] { PrimaryKey }; }
    private sealed class Factory(DbContextOptions<QmsDbContext> options, Keys keys) : IDbContextFactory<QmsDbContext> { public QmsDbContext CreateDbContext() => new(options, keys); }
    private sealed class Renderer : IRiskPdfRenderer { public Action? Before; public int Calls; public byte[] Render(ControlledRecordReport r) { Calls++; Before?.Invoke(); return new ControlledRecordPdfService().Create(r); } }
    public void Dispose() { users.Dispose(); identity.Dispose(); connection.Dispose(); }
}

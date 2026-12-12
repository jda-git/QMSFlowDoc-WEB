using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.JSInterop;
using PdfSharp.Pdf.IO;
using QMSFlowDoc.Application.Services.Documents;
using QMSFlowDoc.Domain.Entities;
using QMSFlowDoc.Domain.Identity;
using QMSFlowDoc.Infrastructure.Auditing;
using QMSFlowDoc.Infrastructure.Persistence;
using QMSFlowDoc.Infrastructure.Services.Identity;
using QMSFlowDoc.Web.Services;

namespace QMSFlowDoc.Tests.Compliance;

public sealed class IqcSessionTests : IDisposable
{
    private readonly SqliteConnection connection = new("Data Source=:memory:");
    private readonly DbContextOptions<QmsDbContext> options;
    private readonly QmsDbContext identity;
    private readonly UserManager<ApplicationUser> users;
    private readonly Keys keys = new(); private readonly Renderer renderer = new();
    private readonly Guid actor = Guid.NewGuid(), reader = Guid.NewGuid(), role = Guid.NewGuid(), cytometer = Guid.NewGuid();
    private readonly ClaimsPrincipal principal, readPrincipal;
    private readonly IqcSessionService service;
    private readonly FixedClock clock = new();
    private const string Password = "Only-QA-NotReal123!";
    private static readonly DateTime Day = new(2026, 10, 20);
    public IqcSessionTests()
    {
        connection.Open(); options = new DbContextOptionsBuilder<QmsDbContext>().UseSqlite(connection).Options; identity = new(options, keys); identity.Database.EnsureCreated();
        users = new(new UserStore<ApplicationUser, ApplicationRole, QmsDbContext, Guid>(identity), Options.Create(new IdentityOptions()), new PasswordHasher<ApplicationUser>(), [], [], new UpperInvariantLookupNormalizer(), new IdentityErrorDescriber(), null!, NullLogger<UserManager<ApplicationUser>>.Instance);
        foreach (var id in new[] { actor, reader }) Assert.True(users.CreateAsync(new() { Id = id, UserName = "qa-" + id, FullName = "Revisor IQC - SIMULACRO", IsActive = true }, Password).GetAwaiter().GetResult().Succeeded);
        var rr = Guid.NewGuid(); identity.Roles.AddRange(new() { Id = role, Name = "IQC QA", NormalizedName = "IQC QA" }, new() { Id = rr, Name = "Lector QA", NormalizedName = "LECTOR QA" });
        identity.UserRoles.AddRange(new() { UserId = actor, RoleId = role }, new() { UserId = reader, RoleId = rr });
        foreach (var section in new[] { "Quality", "Equipment" }) identity.RolePermissions.AddRange(new() { RoleId = role, Section = section, CanRead = true, CanPrint = true, CanCreate = true, CanApprove = true, CanEdit = true }, new() { RoleId = rr, Section = section, CanRead = true });
        identity.Equipments.Add(new() { Id = cytometer, Name = "CANTO II - SIMULACRO", InternalId = "CIT-QA", Status = EquipmentStatus.OUT_OF_SERVICE, Aptitude = EquipmentAptitude.NO_APTO });
        identity.SystemSettings.Add(new() { Key = "Laboratory.OrganizationName", Value = "LABORATORIO IQC - SIMULACRO" }); identity.SaveChanges();
        principal = Principal(actor); readPrincipal = Principal(reader); var factory = new Factory(options, keys);
        service = new(factory, new(factory, new PermissionService(identity, null!, users)), users, clock, renderer,keys);
    }
    private Task<Guid> Plan(DateTime? day = null) => service.PlanAsync(principal, new(cytometer, (day ?? Day).AddHours(8), "PNT-QA versión 1 - SIMULACRO", ["Microesferas instrumentales QA", "Control celular QA"], "AGENDA-QA-001", "Simulacro retrospectivo, no datos reales"));
    private async Task<IqcScheduledSession> Get(Guid id) { await using var db = Db(); return await db.IqcScheduledSessions.AsNoTracking().Include(s => s.Facts).Include(s=>s.Revisions).AsSplitQuery().SingleAsync(s => s.Id == id); }
    private async Task Append(Guid id, IqcFactRequest r) => await service.AppendAsync(principal, id, (await Get(id)).RevisionToken, r);
    private async Task Control(Guid id, Guid control, double hour, IqcSessionOutcome outcome = IqcSessionOutcome.CONFORMING, string note = "Gestión QA") => await Append(id, new(IqcSessionFactKind.CONTROL, Day.AddHours(hour), control, outcome, outcome == IqcSessionOutcome.CONFORMING ? Day.AddHours(20) : null, null, "REG-QC-QA-" + hour, note));
    private async Task Window(Guid id, double start = 9, double end = 15) => await Append(id, new(IqcSessionFactKind.USE_INTERVAL, Day.AddHours(start), null, null, null, Day.AddHours(end), "ACTIVIDAD-QA-001", "Sin datos de pacientes"));
    private async Task Review(Guid id, string password = Password) => await service.ReviewAsync(principal, id, (await Get(id)).RevisionToken, true, "REVISIÓN-QA-001", "Revisado programa completo, intervalos, fallos e impacto - SIMULACRO", password);
    private Task<IqcSessionMonth> Month() => service.ReadAsync(principal, 2026, 10);
    private async Task<Guid> Conforming()
    {
        var id = await Plan(); foreach (var c in IqcSessionService.Controls(await Get(id))) await Control(id, c.Id, 8); await Window(id); return id;
    }

    [Fact] public async Task ScheduledDayWithoutAnyQcStaysInDenominatorAndReadDoesNotWrite()
    {
        var id = await Plan(); using var before = Db(); var audits = before.AuditLogs.Count();
        var m = await Month(); Assert.Equal(1, m.Due); Assert.Equal(1, m.Denominator); Assert.Equal(0, m.Conforming); Assert.Equal(1, m.PendingReview); Assert.Equal(0m, m.Percentage); Assert.True(Assert.Single(m.Sessions).RetrospectivePlan);
        using var db = Db(); Assert.Equal(audits, db.AuditLogs.Count()); Assert.Empty(db.IQCResults); Assert.Empty(db.QualityIndicators);
        await Review(id); m = await Month(); Assert.Equal(1, m.Denominator); Assert.Equal(0, m.Conforming); Assert.Equal(0, m.PendingReview); Assert.Equal(IqcSessionOutcome.NOT_EVALUABLE, Assert.Single(m.Sessions).Assessment.Outcome);
    }
    [Fact] public async Task ConformityRequiresAuthenticatedReviewAndDoesNotChangeEquipmentAptness()
    {
        var id = await Conforming(); var m = await Month(); Assert.Equal(0, m.Conforming); Assert.Equal(IqcSessionOutcome.CONFORMING, Assert.Single(m.Sessions).Assessment.Outcome);
        await Review(id); m = await Month(); Assert.Equal(1, m.Conforming); Assert.Equal(100m, m.Percentage); Assert.True(Assert.Single(m.Sessions).Reviewed);
        using var db = Db(); Assert.Equal(EquipmentStatus.OUT_OF_SERVICE, db.Equipments.Single().Status); Assert.Equal(EquipmentAptitude.NO_APTO, db.Equipments.Single().Aptitude); Assert.Empty(db.IQCResults); Assert.Empty(db.QualityIndicators); Assert.True((await AuditChainIntegrityService.VerifyAsync(db, keys)).IsValid);
        await Assert.ThrowsAsync<DocumentWorkflowException>(() => Window(id));
    }
    [Fact] public async Task DuplicateDayForSameCytometerRejectedButDifferentDayOrCytometerAccepted()
    {
        await Plan(); await Assert.ThrowsAsync<DocumentWorkflowException>(() => Plan()); await Plan(Day.AddDays(1));
        var other = Guid.NewGuid(); await Change(db => { db.Equipments.Add(new() { Id = other, Name = "LYRIC - SIMULACRO" }); return Task.CompletedTask; });
        await service.PlanAsync(principal, new(other, Day.AddHours(8), "PNT-QA", ["QC-QA"], "AGENDA-QA", "")); Assert.Equal(3, (await Month()).Sessions.Count);
    }
    [Fact] public async Task FailedAttemptAndRecoveryAreBothPreservedAndRecoveryBeforeUseCanConform()
    {
        var id = await Plan(); var controls = IqcSessionService.Controls(await Get(id));
        await Control(id, controls[0].Id, 7, IqcSessionOutcome.FAILED); await Control(id, controls[0].Id, 8); await Control(id, controls[1].Id, 8); await Window(id); await Review(id);
        Assert.Equal(1, (await Month()).Conforming); var s = await Get(id); Assert.Equal(3, s.Facts.Count(f => f.Kind == IqcSessionFactKind.CONTROL)); Assert.Contains(s.Facts, f => f.Outcome == IqcSessionOutcome.FAILED); Assert.Contains(s.Facts, f => f.Notes.Contains("Gestión QA"));
    }
    [Fact] public async Task RecoveryAfterClinicalUseDoesNotRetroactivelyFixFailure()
    {
        var id = await Plan(); var controls = IqcSessionService.Controls(await Get(id));
        await Control(id, controls[0].Id, 7, IqcSessionOutcome.FAILED); await Control(id, controls[0].Id, 10); await Control(id, controls[1].Id, 8); await Window(id); await Review(id);
        Assert.Equal(0, (await Month()).Conforming); Assert.Equal(IqcSessionOutcome.FAILED, IqcSessionService.Assess(await Get(id)).Outcome);
    }
    [Fact] public async Task FailureInsideUseWindowBlocksConformityEvenWhenFirstQcPassed()
    {
        var id = await Conforming(); var c = IqcSessionService.Controls(await Get(id))[0]; await Control(id, c.Id, 11, IqcSessionOutcome.FAILED); await Control(id, c.Id, 12); await Review(id);
        Assert.Equal(0, (await Month()).Conforming); Assert.Equal(IqcSessionOutcome.FAILED, IqcSessionService.Assess(await Get(id)).Outcome);
    }
    [Fact] public async Task RecoveryDuringDeclaredPauseMayCoverSecondWindowButOriginalFailureRemains()
    {
        var id = await Plan(); var cs = IqcSessionService.Controls(await Get(id)); foreach (var c in cs) await Control(id, c.Id, 8);
        await Window(id, 9, 10); await Control(id, cs[0].Id, 11, IqcSessionOutcome.FAILED); await Control(id, cs[0].Id, 12); await Window(id, 13, 15); await Review(id);
        Assert.Equal(1, (await Month()).Conforming); Assert.Contains((await Get(id)).Facts, f => f.Outcome == IqcSessionOutcome.FAILED);
    }
    [Fact] public async Task ExpiryMissingControlAndMissingIntervalCannotBeGreen()
    {
        var id = await Plan(); var cs = IqcSessionService.Controls(await Get(id)); await Control(id, cs[0].Id, 8); await Window(id);
        Assert.Equal(IqcSessionOutcome.NOT_EVALUABLE, IqcSessionService.Assess(await Get(id)).Outcome);
        await Append(id, new(IqcSessionFactKind.CONTROL, Day.AddHours(8), cs[1].Id, IqcSessionOutcome.CONFORMING, Day.AddHours(10), null, "QC-QA", "")); await Review(id);
        Assert.Equal(IqcSessionOutcome.FAILED, IqcSessionService.Assess(await Get(id)).Outcome); Assert.Equal(0, (await Month()).Conforming);
    }
    [Fact] public async Task CancellationNeedsPriorNeedJustificationNoQcAndAuthenticatedReviewToExclude()
    {
        var id = await Plan(); await Append(id, new(IqcSessionFactKind.CANCELLATION, Day.AddHours(7), null, null, null, null, "AGENDA-CANCELADA-QA", "Actividad suspendida antes de necesidad QC - SIMULACRO"));
        Assert.Equal(1, (await Month()).Denominator); await Review(id); var m = await Month(); Assert.Equal(1, m.Excluded); Assert.Equal(0, m.Denominator); Assert.Null(m.Percentage);
    }
    [Fact] public async Task FailedOrAlreadyUsedSessionCannotBeExcludedByCancelling()
    {
        var id = await Plan(); await Control(id, IqcSessionService.Controls(await Get(id))[0].Id, 6, IqcSessionOutcome.FAILED);
        await Assert.ThrowsAsync<DocumentWorkflowException>(() => Append(id, new(IqcSessionFactKind.CANCELLATION, Day.AddHours(7), null, null, null, null, "QA", "No cancelar un fallo"))); Assert.Equal(1, (await Month()).Denominator);
    }
    [Fact] public async Task FutureSessionsShownSeparatelyAndZeroDenominatorIsNotCalculable()
    {
        await Plan(new(2026, 10, 30)); var m = await Month(); Assert.Equal(1, m.Future); Assert.Equal(0, m.Due); Assert.Null(m.Percentage);
        Assert.Null((await service.ReadAsync(principal, 2026, 11)).Percentage);
    }
    [Fact] public async Task CannotReviewBeforeDayEndedOrWithMissingAttestationOrWrongPassword()
    {
        var id = await Conforming(); await Assert.ThrowsAsync<DocumentWorkflowException>(() => Review(id, "Wrong-QA-123!")); using (var db = Db()) Assert.Equal(1, db.Users.Single(u => u.Id == actor).AccessFailedCount);
        await Assert.ThrowsAsync<DocumentWorkflowException>(() => service.ReviewAsync(principal, id, (Get(id).GetAwaiter().GetResult()).RevisionToken, false, "QA", "QA", Password));
        clock.Value = new(2026, 10, 20, 16, 0, 0, TimeSpan.Zero); await Assert.ThrowsAsync<DocumentWorkflowException>(() => Review(id)); Assert.DoesNotContain((await Get(id)).Facts, f => f.Kind == IqcSessionFactKind.REVIEW);
    }
    [Fact] public async Task CannotAddOutOfOrderFutureOrOverlappingFactsOrUnjustifiedRecovery()
    {
        var id = await Plan(); var c = IqcSessionService.Controls(await Get(id))[0]; await Control(id, c.Id, 8, IqcSessionOutcome.FAILED);
        await Assert.ThrowsAsync<DocumentWorkflowException>(() => Control(id, c.Id, 7)); await Assert.ThrowsAsync<DocumentWorkflowException>(() => Control(id, c.Id, 8)); await Assert.ThrowsAsync<DocumentWorkflowException>(() => Control(id, c.Id, 9, note: ""));
        await Window(id); await Assert.ThrowsAsync<DocumentWorkflowException>(() => Window(id, 10, 16));
        await Assert.ThrowsAsync<DocumentWorkflowException>(() => Append(id, new(IqcSessionFactKind.CONTROL, new(2026, 10, 30), c.Id, IqcSessionOutcome.FAILED, null, null, "QA", "QA")));
        await Assert.ThrowsAsync<DocumentWorkflowException>(() => Append(id, new(IqcSessionFactKind.REVIEW, Day, null, null, null, null, "QA", "QA")));
    }
    [Fact] public async Task StaleRevisionAndDirectHistoryChangesAreRejectedSyncAndAsync()
    {
        var id = await Plan(); var old = await Get(id); await Window(id); await Assert.ThrowsAsync<DocumentWorkflowException>(() => service.AppendAsync(principal, id, old.RevisionToken, new(IqcSessionFactKind.CONTROL, Day.AddHours(8), IqcSessionService.Controls(old)[0].Id, IqcSessionOutcome.FAILED, null, null, "QA", "QA")));
        using (var db = Db()) { var s = db.IqcScheduledSessions.Single(); s.ProcedureReference = "ALTERED"; Assert.Throws<InvalidOperationException>(() => db.SaveChanges()); }
        using (var db = Db()) { db.IqcSessionFacts.Single().Notes = "ALTERED"; await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync()); }
        using (var db = Db()) { db.IqcSessionFacts.Remove(db.IqcSessionFacts.Single()); Assert.Throws<InvalidOperationException>(() => db.SaveChanges()); }
        using (var db = Db()) { db.IqcScheduledSessions.Remove(db.IqcScheduledSessions.Single()); await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync()); }
    }
    [Fact] public async Task ReaderAndForgedAdministratorCannotWriteApproveOrPrint()
    {
        Assert.False((await service.ReadAsync(readPrincipal, 2026, 10)).CanCreate); var id = await Plan(); var s = await Get(id);
        var forged = new ClaimsPrincipal(new ClaimsIdentity(readPrincipal.Claims.Append(new Claim(ClaimTypes.Role, "Administrador")), "QA"));
        await Assert.ThrowsAsync<DocumentWorkflowException>(() => service.PlanAsync(forged, new(cytometer, Day, "QA", ["QA"], "QA", "")));
        await Assert.ThrowsAsync<DocumentWorkflowException>(() => service.ReviewAsync(forged, id, s.RevisionToken, true, "QA", "QA", Password)); await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ExportAsync(forged, 2026, 10));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ReadAsync(new(), 2026, 10)); Assert.Equal(0, renderer.Calls);
    }
    [Theory][InlineData("Quality")][InlineData("Equipment")]
    public async Task RevokedReadBlocksBusinessDataAndRevokedPrintDuringRenderBlocksBytes(string section)
    {
        var id = await Plan(); await Change(async db => (await db.RolePermissions.SingleAsync(p => p.RoleId == role && p.Section == section)).CanRead = false);
        await Assert.ThrowsAnyAsync<Exception>(() => Month());
        await Change(async db => (await db.RolePermissions.SingleAsync(p => p.RoleId == role && p.Section == section)).CanRead = true);
        renderer.Before = () => Change(async db => (await db.RolePermissions.SingleAsync(p => p.RoleId == role && p.Section == section)).CanPrint = false).GetAwaiter().GetResult();
        await Assert.ThrowsAsync<DocumentWorkflowException>(() => service.ExportAsync(principal, 2026, 10, id)); using var check = Db(); Assert.DoesNotContain(check.AuditLogs, a => a.Action == "EXPORT_IQC_SESSION_PDF");
    }
    [Fact] public async Task LockedOrInactiveUserCannotReadOrWriteAndLockedDuringRenderCannotPrint()
    {
        var id = await Plan(); await Change(async db => (await db.Users.SingleAsync(u => u.Id == actor)).IsActive = false); await Assert.ThrowsAnyAsync<Exception>(() => Month());
        await Change(async db => (await db.Users.SingleAsync(u => u.Id == actor)).IsActive = true);
        renderer.Before = () => Change(async db => { var u = await db.Users.SingleAsync(u => u.Id == actor); u.LockoutEnabled = true; u.LockoutEnd = DateTimeOffset.UtcNow.AddHours(1); }).GetAwaiter().GetResult();
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ExportAsync(principal, 2026, 10, id));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => Month()); await Assert.ThrowsAsync<UnauthorizedAccessException>(() => Plan(Day.AddDays(1)));
    }
    [Fact] public async Task AuditFailureRollsBackPlanAndBlocksPdfDelivery()
    {
        keys.Fail = true; await Assert.ThrowsAnyAsync<Exception>(() => Plan()); keys.Fail = false; using (var db = Db()) { Assert.Empty(db.IqcScheduledSessions); Assert.Empty(db.AuditLogs); }
        var id = await Plan(); keys.Fail = true; await Assert.ThrowsAnyAsync<Exception>(() => service.ExportAsync(principal, 2026, 10, id)); keys.Fail = false; using var check = Db(); Assert.DoesNotContain(check.AuditLogs, a => a.Action == "EXPORT_IQC_SESSION_PDF");
    }
    [Theory][InlineData(false)][InlineData(true)]
    public async Task PdfIncludesAllFactsAndExactHashesBeforeReturning(bool monthly)
    {
        var id = await Plan(); var cs = IqcSessionService.Controls(await Get(id)); await Control(id, cs[0].Id, 7, IqcSessionOutcome.FAILED); await Control(id, cs[0].Id, 8); await Control(id, cs[1].Id, 8); await Window(id); await Review(id);
        var pdf = await service.ExportAsync(principal, 2026, 10, monthly ? null : id);
        var text = string.Join("\n", pdf.Report.Sections.SelectMany(s => s.Fields).Select(f => f.Label + "\n" + f.Value));
        foreach (var f in (await Get(id)).Facts) { Assert.Contains(f.Id.ToString(), text); Assert.Contains(f.EvidenceReference, text); Assert.Contains(f.Notes, text); }
        Assert.Contains("No conforme", text); Assert.Contains("una jornada por citómetro", text); Assert.Contains("pendiente", text); Assert.DoesNotContain("PasswordHash", text); Assert.DoesNotContain(Password, text);
        Assert.True(text.IndexOf("REG-QC-QA-7", StringComparison.Ordinal) < text.IndexOf("REG-QC-QA-8", StringComparison.Ordinal));
        using var db = Db(); var a = Assert.Single(db.AuditLogs, a => a.Action == "EXPORT_IQC_SESSION_PDF"); Assert.Contains(pdf.SnapshotHash, a.Reason); Assert.Contains(Convert.ToHexString(SHA256.HashData(pdf.Bytes)), a.Reason); Assert.True((await AuditChainIntegrityService.VerifyAsync(db, keys)).IsValid);
        using var stream = new MemoryStream(pdf.Bytes); using var doc = PdfReader.Open(stream, PdfDocumentOpenMode.Import); Assert.True(doc.PageCount >= 2);
        if (Environment.GetEnvironmentVariable("QMS_IQC_SESSION_QA_DIR") is { } dir) { Directory.CreateDirectory(dir); await File.WriteAllBytesAsync(Path.Combine(dir, monthly ? "jornadas-mes.pdf" : "jornada.pdf"), pdf.Bytes); }
    }
    [Theory][InlineData(2026,3,29,2,30)][InlineData(2026,10,25,2,30)]
    public void DstAmbiguousAndNonexistentTimesAreNotGuessed(int y,int m,int d,int h,int min) => Assert.Throws<DocumentWorkflowException>(() => IqcSessionService.Utc(new(y,m,d,h,min,0)));
    [Fact] public void NormalMadridTimeUsesRealUtcOffset() => Assert.Equal(new DateTime(2026,10,20,6,0,0,DateTimeKind.Utc), IqcSessionService.Utc(Day.AddHours(8)));
    [Fact] public void ReviewedOutcomeIsPreservedRatherThanRecomputedOnEveryRead()
    {
        var s = new IqcScheduledSession { ScheduledDate = Day, QcRequiredBeforeLocal = Day.AddHours(8), CreatedAtUtc = Day };
        Assert.Equal(IqcSessionOutcome.NOT_EVALUABLE, IqcSessionService.Assess(s).Outcome);
        s.Facts.Add(new() { Kind = IqcSessionFactKind.REVIEW, Outcome = IqcSessionOutcome.FAILED, Notes = "Versión histórica QA" });
        var card = IqcSessionService.Card(s); Assert.True(card.Reviewed); Assert.Equal(IqcSessionOutcome.FAILED, card.Assessment.Outcome); Assert.Contains("conservado", card.Assessment.Explanation);
    }
    [Fact] public async Task SameTimestampDoesNotProveQcBeforeFirstClinicalUse()
    {
        var id = await Plan(); foreach(var c in IqcSessionService.Controls(await Get(id))) await Control(id,c.Id,8); await Window(id,8,15); await Review(id);
        Assert.Equal(0,(await Month()).Conforming); Assert.Equal(IqcSessionOutcome.NOT_EVALUABLE,IqcSessionService.Assess(await Get(id)).Outcome);
    }
    [Theory][InlineData(false)][InlineData(true)]
    public async Task ScreenRendersReadableRegisterAndOnlyPermittedActions(bool readOnly)
    {
        var services=new ServiceCollection(); services.AddLogging(); services.AddSingleton(service); services.AddSingleton<AuthenticationStateProvider>(new Authentication(readOnly?readPrincipal:principal)); services.AddSingleton<IJSRuntime>(new Js());
        await using var provider=services.BuildServiceProvider(); await using var htmlRenderer=new HtmlRenderer(provider,provider.GetRequiredService<ILoggerFactory>());
        var html=await htmlRenderer.Dispatcher.InvokeAsync(async()=>(await htmlRenderer.RenderComponentAsync<QMSFlowDoc.Web.Components.Pages.IqcSessionsContent>()).ToHtmlString());
        Assert.Contains("Jornadas IQC programadas",html); Assert.Contains("No calculable",html); Assert.Equal(!readOnly,html.Contains("Guardar programación original")); Assert.Equal(!readOnly,html.Contains("PDF del mes consultado"));
    }
    private sealed class Authentication(ClaimsPrincipal p):AuthenticationStateProvider { public override Task<AuthenticationState> GetAuthenticationStateAsync()=>Task.FromResult(new AuthenticationState(p)); }
    private sealed class Js:IJSRuntime { public ValueTask<TValue> InvokeAsync<TValue>(string identifier,object?[]? args)=>ValueTask.FromResult(default(TValue)!); public ValueTask<TValue> InvokeAsync<TValue>(string identifier,CancellationToken cancellationToken,object?[]? args)=>ValueTask.FromResult(default(TValue)!); }
    private static ClaimsPrincipal Principal(Guid id) => new(new ClaimsIdentity(new[] { new Claim(ClaimTypes.NameIdentifier, id.ToString()), new Claim(ClaimTypes.Name, "QA") }, "QA"));
    private async Task Amend(Guid id,IqcRevisionKind kind,Guid? target=null,IqcFactRequest? replacement=null,IqcProgramCorrection? program=null,string password=Password)
        =>await service.AmendAsync(principal,id,(await Get(id)).RevisionToken,new(kind,target,replacement,program,true,"Error factual contrastado - SIMULACRO","EVIDENCIA-ENMIENDA-QA"),password);
    private static IqcFactRequest Replacement(IqcSessionFact f,string? notes=null)=>new(f.Kind,f.OccurredAtLocal,f.ControlId,f.Outcome,f.ValidUntilLocal,f.EndAtLocal,f.EvidenceReference,notes??f.Notes);
    private async Task<IqcScheduledSession> Current(Guid id)=>IqcSessionRevisionHistory.Effective(await Get(id));
    [Fact] public async Task CorrectionPreservesOriginalAndInvalidatesReviewUntilAuthenticatedNewReview()
    {
        var id=await Conforming();await Review(id);var original=await Get(id);var source=System.Text.Json.JsonSerializer.Serialize(original.Facts);var f=original.Facts.First(f=>f.Kind==IqcSessionFactKind.CONTROL);
        await Amend(id,IqcRevisionKind.AMEND_FACT,f.Id,Replacement(f,"Gestión QA corregida con evidencia"));
        var m=await Month();Assert.Equal(0,m.Conforming);Assert.False(Assert.Single(m.Sessions).Reviewed);Assert.Equal(1,m.Denominator);Assert.Equal(source,System.Text.Json.JsonSerializer.Serialize((await Get(id)).Facts));
        await Review(id);m=await Month();Assert.Equal(1,m.Conforming);Assert.Equal(100m,m.Percentage);Assert.Equal(2,(await Get(id)).Revisions.Count);Assert.Single((await Current(id)).Facts,f=>f.Kind==IqcSessionFactKind.REVIEW);
        using var db=Db();Assert.True((await AuditChainIntegrityService.VerifyAsync(db,keys)).IsValid);Assert.Equal(4,db.IqcSessionFacts.Count());
    }
    [Fact] public async Task ReopeningAllowsOmittedHistoricalEvidenceButCannotReuseOldGreenReview()
    {
        var id=await Conforming();await Review(id);await Amend(id,IqcRevisionKind.REOPEN);Assert.Equal(0,(await Month()).Conforming);
        await Control(id,IqcSessionService.Controls(await Current(id))[0].Id,7,IqcSessionOutcome.FAILED);await Review(id);
        var root=await Get(id);Assert.Equal(3,root.Revisions.Count);Assert.Contains(root.Facts,f=>f.Kind==IqcSessionFactKind.REVIEW);Assert.Contains((await Current(id)).Facts,f=>f.Outcome==IqcSessionOutcome.FAILED);
        Assert.Equal(IqcSessionOutcome.CONFORMING,IqcSessionService.Card(root).Assessment.Outcome); // Recovery at 08:00, with documented management, covers use at 09:00.
        await Amend(id,IqcRevisionKind.REOPEN);await Control(id,IqcSessionService.Controls(await Current(id))[0].Id,11,IqcSessionOutcome.FAILED);await Review(id);Assert.Equal(0,(await Month()).Conforming);
    }
    [Fact] public async Task BackfilledFailureCannotHideMissingRecoveryManagementBehindLaterPasses()
    {
        var id=await Plan();foreach(var c in IqcSessionService.Controls(await Get(id)))await Control(id,c.Id,8,note:"");await Window(id);await Review(id);await Amend(id,IqcRevisionKind.REOPEN);
        await Control(id,IqcSessionService.Controls(await Current(id))[0].Id,7,IqcSessionOutcome.FAILED);await Review(id);Assert.Equal(0,(await Month()).Conforming);Assert.Equal(IqcSessionOutcome.NOT_EVALUABLE,IqcSessionService.Card(await Get(id)).Assessment.Outcome);
    }
    [Fact] public async Task WithdrawalRequiresActualAdministratorAndNeverDeletesFailedOriginal()
    {
        var id=await Plan();var c=IqcSessionService.Controls(await Get(id))[0];await Control(id,c.Id,7,IqcSessionOutcome.FAILED);var f=(await Get(id)).Facts.Single();
        await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>Amend(id,IqcRevisionKind.WITHDRAW_FACT,f.Id));Assert.Empty((await Get(id)).Revisions);
        await MakeAdmin();await Amend(id,IqcRevisionKind.WITHDRAW_FACT,f.Id);Assert.Empty((await Current(id)).Facts);Assert.Equal(IqcSessionOutcome.FAILED,(await Get(id)).Facts.Single().Outcome);Assert.Equal(1,(await Month()).Denominator);Assert.Equal(0,(await Month()).Conforming);
    }
    [Fact] public async Task WithdrawingCancellationRestoresDenominatorUntilNewEvidenceReviewed()
    {
        var id=await Plan();await Append(id,new(IqcSessionFactKind.CANCELLATION,Day.AddHours(7),null,null,null,null,"QA","Cancelación QA"));await Review(id);Assert.Equal(0,(await Month()).Denominator);
        await MakeAdmin();var f=(await Current(id)).Facts.Single(f=>f.Kind==IqcSessionFactKind.CANCELLATION);await Amend(id,IqcRevisionKind.WITHDRAW_FACT,f.Id);
        Assert.Equal(1,(await Month()).Denominator);Assert.Equal(0,(await Month()).Conforming);Assert.Contains((await Get(id)).Facts,f=>f.Kind==IqcSessionFactKind.CANCELLATION);
    }
    [Fact] public async Task CorrectedProgramKeepsIdentityAndMissingNewRequirementIsNotAutomaticallyGreen()
    {
        var id=await Conforming();await Review(id);var s=await Current(id);var controls=IqcSessionService.Controls(s).Append(new(Guid.NewGuid(),"Control omitido QA")).ToArray();
        await Amend(id,IqcRevisionKind.AMEND_PROGRAM,program:new("PNT-QA versión CORREGIDA","AGENDA-QA-CORREGIDA","Motivo QA",controls));
        var now=await Current(id);Assert.Equal(s.EquipmentId,now.EquipmentId);Assert.Equal(s.ScheduledDate,now.ScheduledDate);Assert.Equal(s.QcRequiredBeforeLocal,now.QcRequiredBeforeLocal);Assert.Equal(2,IqcSessionService.Controls(await Get(id)).Count);Assert.Equal(3,IqcSessionService.Controls(now).Count);
        await Review(id);Assert.Equal(0,(await Month()).Conforming);Assert.Equal(1,(await Month()).Denominator);
        await Assert.ThrowsAsync<DocumentWorkflowException>(()=>Amend(id,IqcRevisionKind.AMEND_PROGRAM,program:new("PNT-QA","AGENDA-QA","",[controls[2]])));
    }
    [Fact] public async Task AmendmentNeedsFactualConfirmationReasonEvidencePasswordAndCurrentRevision()
    {
        var id=await Conforming();var s=await Get(id);var fact=s.Facts.First();var r=new IqcAmendmentRequest(IqcRevisionKind.AMEND_FACT,fact.Id,Replacement(fact),null,true,"Motivo QA","Evidencia QA");
        await Assert.ThrowsAsync<DocumentWorkflowException>(()=>service.AmendAsync(principal,id,s.RevisionToken,r with{FactualErrorConfirmed=false},Password));
        await Assert.ThrowsAsync<DocumentWorkflowException>(()=>service.AmendAsync(principal,id,s.RevisionToken,r with{Reason=""},Password));
        await Assert.ThrowsAsync<DocumentWorkflowException>(()=>service.AmendAsync(principal,id,s.RevisionToken,r with{EvidenceReference=""},Password));
        await Assert.ThrowsAsync<DocumentWorkflowException>(()=>service.AmendAsync(principal,id,s.RevisionToken,r,"Wrong-QA-123!"));using(var db=Db())Assert.Equal(1,db.Users.Single(u=>u.Id==actor).AccessFailedCount);
        await Amend(id,IqcRevisionKind.AMEND_FACT,fact.Id,Replacement(fact));
        await Assert.ThrowsAsync<DocumentWorkflowException>(()=>service.AmendAsync(principal,id,s.RevisionToken,r,Password));Assert.Single((await Get(id)).Revisions);
    }
    [Theory][InlineData(true)][InlineData(false)] public async Task AmendmentRequiresBothEditAndApproveFromCurrentRoles(bool edit)
    {
        var id=await Conforming();var s=await Get(id);var f=s.Facts.First();await Change(async db=>{var p=await db.RolePermissions.SingleAsync(p=>p.RoleId==role&&p.Section=="Quality");if(edit)p.CanEdit=false;else p.CanApprove=false;});
        Assert.False((await Month()).CanAmend);await Assert.ThrowsAsync<DocumentWorkflowException>(()=>Amend(id,IqcRevisionKind.AMEND_FACT,f.Id,Replacement(f)));
        var forged=new ClaimsPrincipal(new ClaimsIdentity(readPrincipal.Claims.Append(new Claim(ClaimTypes.Role,"Administrador")),"QA"));await Assert.ThrowsAsync<DocumentWorkflowException>(()=>service.AmendAsync(forged,id,s.RevisionToken,new(IqcRevisionKind.WITHDRAW_FACT,f.Id,null,null,true,"QA","QA"),Password));Assert.Empty((await Get(id)).Revisions);
    }
    [Fact] public async Task RevisionsAreImmutableAndBaseFactsCannotBeAppendedAfterAmendment()
    {
        var id=await Conforming();var f=(await Get(id)).Facts.First();await Amend(id,IqcRevisionKind.AMEND_FACT,f.Id,Replacement(f));
        using(var db=Db()){db.IqcSessionRevisions.Single().Reason="ALTERED";Assert.Throws<InvalidOperationException>(()=>db.SaveChanges());}
        using(var db=Db()){db.IqcSessionRevisions.Remove(db.IqcSessionRevisions.Single());await Assert.ThrowsAsync<InvalidOperationException>(()=>db.SaveChangesAsync());}
        using(var db=Db()){db.IqcSessionFacts.Add(new(){Id=Guid.NewGuid(),SessionId=id});Assert.Throws<InvalidOperationException>(()=>db.SaveChanges());}
    }
    [Theory][InlineData(false)][InlineData(true)] public async Task RecomputedUnkeyedHashesOrMetadataDoNotBypassAuthenticatedAuditBinding(bool state)
    {
        var id=await Conforming();var f=(await Get(id)).Facts.First();await Amend(id,IqcRevisionKind.AMEND_FACT,f.Id,Replacement(f));var r=(await Get(id)).Revisions.Single();
        using(var cmd=connection.CreateCommand())
        {
            if(state){var json=System.Text.Json.Nodes.JsonNode.Parse(r.StateJson)!;json["PlanningNotes"]="FORGED-STATE";var payload=json.ToJsonString(new System.Text.Json.JsonSerializerOptions{WriteIndented=false});cmd.CommandText="UPDATE IqcSessionRevisions SET StateJson=$payload, AfterHash=$hash";cmd.Parameters.AddWithValue("$payload",payload);cmd.Parameters.AddWithValue("$hash",Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(payload))));}
            else{cmd.CommandText="UPDATE IqcSessionRevisions SET Reason=$reason";cmd.Parameters.AddWithValue("$reason","FORGED-REASON");}cmd.ExecuteNonQuery();
        }
        using(var db=Db())Assert.True((await AuditChainIntegrityService.VerifyAsync(db,keys)).IsValid);
        await Assert.ThrowsAsync<DocumentWorkflowException>(()=>Month());await Assert.ThrowsAsync<DocumentWorkflowException>(()=>service.ExportAsync(principal,2026,10,id));
    }
    [Fact] public async Task ChangedOriginalIdentityOrBrokenAuthenticatedAuditBlocksRead()
    {
        var id=await Conforming();var f=(await Get(id)).Facts.First();await Amend(id,IqcRevisionKind.AMEND_FACT,f.Id,Replacement(f));
        using(var cmd=connection.CreateCommand()){cmd.CommandText="UPDATE IqcScheduledSessions SET EquipmentLabel='FORGED-IDENTITY'";cmd.ExecuteNonQuery();}
        await Assert.ThrowsAsync<DocumentWorkflowException>(()=>Month());
        using(var cmd=connection.CreateCommand()){cmd.CommandText="UPDATE AuditLogs SET Reason='FORGED-AUDIT' WHERE Action='APPEND_IQC_SESSION_REVISION'";cmd.ExecuteNonQuery();}
        await Assert.ThrowsAsync<DocumentWorkflowException>(()=>Month());
    }
    [Fact] public async Task UnavailableKeyRollsBackAmendmentAndNoUnprotectedReadFallbackExists()
    {
        var id=await Conforming();var f=(await Get(id)).Facts.First();keys.Fail=true;await Assert.ThrowsAnyAsync<Exception>(()=>Amend(id,IqcRevisionKind.AMEND_FACT,f.Id,Replacement(f)));keys.Fail=false;Assert.Empty((await Get(id)).Revisions);
        await Amend(id,IqcRevisionKind.AMEND_FACT,f.Id,Replacement(f));keys.Fail=true;await Assert.ThrowsAnyAsync<Exception>(()=>Month());keys.Fail=false;Assert.False(Assert.Single((await Month()).Sessions).Reviewed);
    }
    [Theory][InlineData(false)][InlineData(true)] public async Task AmendedPdfIncludesCurrentOriginalAndBeforeAfterWithAuthenticatedExport(bool monthly)
    {
        var id=await Conforming();await Review(id);var f=(await Get(id)).Facts.First(f=>f.Kind==IqcSessionFactKind.CONTROL);await Amend(id,IqcRevisionKind.AMEND_FACT,f.Id,Replacement(f,"Gestión CORREGIDA-QA"));await Review(id);
        var pdf=await service.ExportAsync(principal,2026,10,monthly?null:id);var text=string.Join("\n",pdf.Report.Sections.SelectMany(s=>s.Fields).Select(f=>f.Label+"\n"+f.Value));
        Assert.Contains("ANTES:",text);Assert.Contains("DESPUÉS:",text);Assert.Contains("Gestión CORREGIDA-QA",text);Assert.Contains("Hecho ORIGINAL",text);Assert.Contains("Error factual contrastado",text);Assert.Contains("Nueva revisión autenticada",text);Assert.DoesNotContain(Password,text);
        foreach(var r in (await Get(id)).Revisions)Assert.Contains(r.Id.ToString(),text);
        using(var db=Db()){Assert.True((await AuditChainIntegrityService.VerifyAsync(db,keys)).IsValid);var a=Assert.Single(db.AuditLogs,a=>a.Action=="EXPORT_IQC_SESSION_PDF");Assert.Contains(pdf.SnapshotHash,a.Reason);Assert.Contains(Convert.ToHexString(SHA256.HashData(pdf.Bytes)),a.Reason);}
        if(Environment.GetEnvironmentVariable("QMS_IQC_AMEND_QA_DIR")is{}dir){Directory.CreateDirectory(dir);await File.WriteAllBytesAsync(Path.Combine(dir,monthly?"enmienda-mes.pdf":"enmienda-jornada.pdf"),pdf.Bytes);}
    }
    [Theory][InlineData(IqcRevisionKind.AMEND_FACT)][InlineData(IqcRevisionKind.WITHDRAW_FACT)][InlineData(IqcRevisionKind.AMEND_PROGRAM)][InlineData(IqcRevisionKind.REOPEN)]
    public async Task AmendmentFormRendersBeforeSavingWithoutChangingData(IqcRevisionKind kind)
    {
        var id=await Conforming();var card=Assert.Single((await Month()).Sessions);var services=new ServiceCollection();services.AddLogging();services.AddSingleton(service);services.AddSingleton<AuthenticationStateProvider>(new Authentication(principal));services.AddSingleton<IJSRuntime>(new Js());
        await using var provider=services.BuildServiceProvider();await using var htmlRenderer=new HtmlRenderer(provider,provider.GetRequiredService<ILoggerFactory>());
        var parameters=Microsoft.AspNetCore.Components.ParameterView.FromDictionary(new Dictionary<string,object?>{{"Session",card},{"Kind",kind},{"Target",card.Plan.Facts.First(f=>f.Kind==IqcSessionFactKind.CONTROL)}});
        var html=await htmlRenderer.Dispatcher.InvokeAsync(async()=>(await htmlRenderer.RenderComponentAsync<QMSFlowDoc.Web.Components.Pages.IqcAmendmentForm>(parameters)).ToHtmlString());Assert.Contains("Conservar enmienda",html);Assert.Empty((await Get(id)).Revisions);
    }
    private async Task MakeAdmin()=>await Change(db=>{var id=Guid.NewGuid();db.Roles.Add(new(){Id=id,Name="Administrador",NormalizedName="ADMINISTRADOR"});db.UserRoles.Add(new(){UserId=actor,RoleId=id});return Task.CompletedTask;});
    private QmsDbContext Db() => new(options, keys);
    private async Task Change(Func<QmsDbContext, Task> f) { await using var db = Db(); await f(db); await db.SaveChangesAsync(); }
    private sealed class FixedClock : TimeProvider { public DateTimeOffset Value = new(2026,10,29,12,0,0,TimeSpan.Zero); public override DateTimeOffset GetUtcNow() => Value; }
    private sealed class Keys : IAuditIntegrityKeyProvider { public bool Fail; public byte[] PrimaryKey => Fail ? throw new InvalidOperationException("QA audit failure") : Enumerable.Repeat((byte)88,32).ToArray(); public IReadOnlyList<byte[]> VerificationKeys => new[] { PrimaryKey }; }
    private sealed class Factory(DbContextOptions<QmsDbContext> options, Keys keys) : IDbContextFactory<QmsDbContext> { public QmsDbContext CreateDbContext() => new(options, keys); }
    private sealed class Renderer : IIqcSessionRenderer { public Action? Before; public int Calls; public byte[] Render(ControlledRecordReport r) { Calls++; Before?.Invoke(); return new ControlledRecordPdfService().Create(r); } }
    public void Dispose() { users.Dispose(); identity.Dispose(); connection.Dispose(); }
}

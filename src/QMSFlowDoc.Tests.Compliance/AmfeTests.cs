using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using QMSFlowDoc.Application.Services.Documents;
using QMSFlowDoc.DocumentStorage;
using QMSFlowDoc.Domain.Entities;
using QMSFlowDoc.Domain.Identity;
using QMSFlowDoc.Infrastructure.Auditing;
using QMSFlowDoc.Infrastructure.Persistence;
using QMSFlowDoc.Web.Services;

namespace QMSFlowDoc.Tests.Compliance;

public sealed class AmfeCalculatorTests
{
    [Fact]
    public void All125CombinationsUseProductAndMandatorySeverityOverride()
    {
        var method = new AmfeMethod();
        for (int p = 1; p <= 5; p++)
        for (int s = 1; s <= 5; s++)
        for (int d = 1; d <= 5; d++)
        {
            var rating = AmfeCalculator.Rate(method, new() { Probability = p, Severity = s, Detection = d }, AmfeStage.Initial);
            Assert.Equal(p * s * d, rating.Npr);
            Assert.Equal(s == 5 && p * d >= 8, rating.QuantitativeOverride);
            Assert.Equal(s == 5 && p * d >= 8 || p * s * d >= 60 ? AmfeLevel.Critical :
                p * s * d <= 14 ? AmfeLevel.Low : p * s * d <= 35 ? AmfeLevel.Moderate : AmfeLevel.High, rating.Level);
        }
    }

    [Theory]
    [InlineData(AmfeClinicalTrigger.PatientIdentity)]
    [InlineData(AmfeClinicalTrigger.CriticalDataIntegrity)]
    [InlineData(AmfeClinicalTrigger.VitalFinding)]
    public void QualitativeOverrideIsCriticalEvenWithLowOrIncompleteNpr(AmfeClinicalTrigger trigger)
    {
        var risk = new AmfeRisk { Probability = 1, Severity = 5, Detection = 1, ClinicalTriggers = trigger };
        Assert.Equal(AmfeLevel.Critical, AmfeCalculator.Rate(new(), risk, AmfeStage.Initial).Level);
        risk.Probability = null;
        var result = AmfeCalculator.Rate(new(), risk, AmfeStage.Initial);
        Assert.Null(result.Npr); Assert.Equal(AmfeLevel.Critical, result.Level);
    }

    [Fact]
    public void ClearanceOnlyAffectsObservedQualitativeNotInitialPlannedOrQuantitative()
    {
        var risk = new AmfeRisk { Probability = 2, Severity = 5, Detection = 4, PlannedProbability = 1, PlannedDetection = 1,
            ObservedProbability = 1, ObservedDetection = 1, ClinicalTriggers = AmfeClinicalTrigger.PatientIdentity };
        Assert.Equal(AmfeLevel.Critical, AmfeCalculator.Rate(new(), risk, AmfeStage.Initial, true).Level);
        Assert.Equal(AmfeLevel.Critical, AmfeCalculator.Rate(new(), risk, AmfeStage.PlannedResidual, true).Level);
        Assert.Equal(AmfeLevel.Low, AmfeCalculator.Rate(new(), risk, AmfeStage.ObservedResidual, true).Level);
        risk.ObservedProbability = 2; risk.ObservedDetection = 4;
        Assert.Equal(AmfeLevel.Critical, AmfeCalculator.Rate(new(), risk, AmfeStage.ObservedResidual, true).Level);
    }

    [Fact]
    public void ResidualsKeepInitialSeverityAndMissingDataIsNotZero()
    {
        var risk = new AmfeRisk { Probability = 3, Severity = 5, Detection = 3, PlannedProbability = 1, PlannedDetection = 2 };
        Assert.Equal(45, AmfeCalculator.Rate(new(), risk, AmfeStage.Initial).Npr);
        Assert.Equal(10, AmfeCalculator.Rate(new(), risk, AmfeStage.PlannedResidual).Npr);
        var observed = AmfeCalculator.Rate(new(), risk, AmfeStage.ObservedResidual);
        Assert.Null(observed.Npr); Assert.True(observed.EffectivenessMissing); Assert.Equal(AmfeLevel.NotEvaluated, observed.Level);
    }

    [Theory]
    [InlineData(0)][InlineData(6)][InlineData(-1)]
    public void InvalidComponentsAreRejectedRatherThanNormalized(int value) =>
        Assert.Throws<ArgumentException>(() => AmfeCalculator.Rate(new(), new() { Probability = value, Severity = 2, Detection = 3 }, AmfeStage.Initial));

    [Fact]
    public void InvalidThresholdsDoNotSilentlyChangeConfiguration()
    {
        var method = new AmfeMethod { LowMax = 35, ModerateMax = 14 };
        Assert.Throws<ArgumentException>(() => AmfeCalculator.Validate(method));
        Assert.Equal(35, method.LowMax);
    }

    [Fact]
    public void ObservedResidualRequiresObservationPeriodOrExplicitTracerTest()
    {
        var risk = new AmfeRisk { Severity=4, ObservedProbability=1, ObservedDetection=1,
            ControlsImplementedOn=new(2026,12,1), EffectivenessVerifiedOn=new(2026,12,5),
            VerifiedByUserId=Guid.NewGuid(), EvidenceDocumentVersionId=Guid.NewGuid(), EffectivenessEvidence="Prueba QA",
            VerificationBasis=AmfeVerificationBasis.ObservationPeriod };
        Assert.True(AmfeCalculator.Rate(new(),risk,AmfeStage.ObservedResidual).EffectivenessMissing);
        risk.VerificationBasis=AmfeVerificationBasis.TracerTest;
        Assert.False(AmfeCalculator.Rate(new(),risk,AmfeStage.ObservedResidual).EffectivenessMissing);
    }

    [Fact]
    public void CriticalNcCannotCloseUntilApprovedLinkedRiskHasBeenReassessed()
    {
        var now=new DateTime(2026,12,12,12,0,0);
        var nc=new Nonconformity { Id=Guid.NewGuid(), Severity=NCSeverity.CRITICAL, DetectedAt=now, UpdatedAt=now };
        var method=new AmfeRecord { Kind=AmfeRecordKind.Method, Revisions=[new() { Action="APPROVE_METHOD" }] };
        var records=new List<AmfeRecord> { method };
        Assert.Throws<AmfeIntegrityException>(()=>AmfeHistoryGuard.RequireNcReassessment(records,nc,[],false));
        var snapshot=new AmfeSnapshot { State=AmfeState.Approved, Risk=new() { Links=[new("NC",nc.Id)] } };
        var risk=new AmfeRecord { Kind=AmfeRecordKind.Risk, Revisions=[new() { Sequence=1, RecordedUtc=now.AddMinutes(1), SnapshotJson=JsonSerializer.Serialize(snapshot) }] };
        records.Add(risk);
        AmfeHistoryGuard.RequireNcReassessment(records,nc,[],false);
        nc.UpdatedAt=now.AddMinutes(2);
        Assert.Throws<AmfeIntegrityException>(()=>AmfeHistoryGuard.RequireNcReassessment(records,nc,[],false));
    }
}

public sealed class AmfeWorkflowTests : IDisposable
{
    private const string Password = "Only-QA-Amfe-845!";
    private readonly SqliteConnection connection = new("Data Source=:memory:;Foreign Keys=True");
    private readonly DbContextOptions<QmsDbContext> options;
    private readonly Keys keys = new();
    private readonly QmsDbContext identity;
    private readonly UserManager<ApplicationUser> users;
    private readonly Storage storage = new();
    private readonly Renderer renderer = new();
    private readonly Guid quality = Guid.NewGuid(), director = Guid.NewGuid(), admin = Guid.NewGuid(), reader = Guid.NewGuid();
    private readonly Guid version = Guid.NewGuid();
    private readonly AmfeService service;

    public AmfeWorkflowTests()
    {
        connection.Open(); options = new DbContextOptionsBuilder<QmsDbContext>().UseSqlite(connection).Options;
        identity = new(options, keys); identity.Database.EnsureCreated();
        users = new(new UserStore<ApplicationUser, ApplicationRole, QmsDbContext, Guid>(identity), Options.Create(new IdentityOptions()),
            new PasswordHasher<ApplicationUser>(), [], [], new UpperInvariantLookupNormalizer(), new IdentityErrorDescriber(), null!, NullLogger<UserManager<ApplicationUser>>.Instance);
        foreach (var (id, name) in new[] { (quality,"Responsable calidad"), (director,"Director"), (admin,"Administrador"), (reader,"Auditor") })
        {
            Assert.True(users.CreateAsync(new() { Id=id, UserName="amfe-qa-"+id, FullName=name+" SIMULACRO", IsActive=true }, Password).GetAwaiter().GetResult().Succeeded);
            var role = Guid.NewGuid();
            identity.Roles.Add(new() { Id=role, Name=name, NormalizedName=name.ToUpperInvariant() });
            identity.UserRoles.Add(new() { UserId=id, RoleId=role });
            foreach (var section in new[] { "Quality", "Documents" })
                identity.RolePermissions.Add(new() { RoleId=role, Section=section, CanRead=true, CanCreate=id!=reader, CanEdit=id!=reader, CanApprove=id!=reader, CanPrint=id!=reader });
        }
        var document = Guid.NewGuid();
        identity.Documents.Add(new() { Id=document, DocCode="AMFE-QA", Title="Escalas y evidencia ficticias", Status=DocumentStatus.APPROVED });
        identity.DocumentVersions.Add(new() { Id=version, DocumentId=document, VersionLabel="1.0", IsCurrent=true, ApprovedByUserId=director,
            ApprovalDate=new(2026,1,1), LocalFilePath="QA-only", FileName="amfe.pdf", Sha256=Convert.ToHexString(SHA256.HashData(storage.Bytes)) });
        identity.SystemSettings.Add(new() { Key="Laboratory.OrganizationName", Value="LABORATORIO AMFE - SIMULACRO" });
        identity.SaveChanges();
        service = new(new Factory(options,keys), users, storage, new Clock(), keys, renderer);
    }
    private static ClaimsPrincipal Principal(Guid id) => new(new ClaimsIdentity([new(ClaimTypes.NameIdentifier,id.ToString())],"QA"));
    private QmsDbContext Db() => new(options, keys);
    private async Task<AmfeCard> Card(Guid id) => (await service.ReadAsync(Principal(quality))).Cases.Single(c => c.Record.Id==id);
    private async Task Decide(Guid id, string action, Guid? actor = null, string reason = "Decisión QA con condiciones y evidencia")
    {
        var card=await Card(id); await service.DecideAsync(Principal(actor??quality),id,card.Record.RevisionToken,action,reason,Password);
    }
    private async Task<Guid> Method()
    {
        var id=await service.SaveAsync(Principal(quality),AmfeRecordKind.Method,null,Guid.Empty,new() { Method=new() { SourceDocumentVersionId=version } },"Propuesta QA");
        await Decide(id,"REVIEW"); await Decide(id,"APPROVE");
        return (await Card(id)).Revision.Id;
    }
    private AmfeRisk Risk(Guid method, bool observed = true) => new()
    {
        Title="Identidad SIMULACRO", Phase="Preanalítica", FailureMode="Cruce de tubo QA", Causes="Causa QA",
        ClinicalHarm="Daño potencial QA", CurrentControls="Controles reales declarados QA", InformationSource="Ensayo QA",
        Probability=2, Severity=5, Detection=4, ClinicalTriggers=AmfeClinicalTrigger.PatientIdentity,
        PlannedProbability=1, PlannedDetection=2, ObservedProbability=observed?1:null, ObservedDetection=observed?2:null,
        MethodRevisionId=method, MitigationPlan="Barrera QA", Resources="Recurso QA", Responsible="Responsable SIMULACRO",
        DueDate=new(2026,12,20), NextReviewDate=new(2027,3,1), ControlsImplementedOn=observed?new(2026,9,1):null,
        EffectivenessVerifiedOn=observed?new(2026,12,1):null, VerifiedByUserId=observed?quality:null,
        EffectivenessEvidence=observed?"Evidencia trazadora QA":"", EvidenceDocumentVersionId=observed?version:null,
        VerificationBasis=observed?AmfeVerificationBasis.ObservationPeriod:AmfeVerificationBasis.NotSpecified,
        ResidualCommunication="Circuito clínico de comunicación QA; sin pacientes"
    };
    private Task<Guid> SaveRisk(AmfeRisk risk) => service.SaveAsync(Principal(quality),AmfeRecordKind.Risk,null,Guid.Empty,new() { Risk=risk },"Alta QA");

    [Fact]
    public async Task TemplatePreparationIsIdempotentAndDoesNotApproveOrCreateObservedResiduals()
    {
        Assert.Equal(27,await service.PrepareTemplatesAsync(Principal(quality)));
        Assert.Equal(0,await service.PrepareTemplatesAsync(Principal(quality)));
        var view=await service.ReadAsync(Principal(quality));
        Assert.Equal(20,view.Cases.Count(c=>c.Record.Kind==AmfeRecordKind.Risk));
        Assert.Equal(6,view.Cases.Count(c=>c.Record.Kind==AmfeRecordKind.Opportunity));
        Assert.Empty(view.Methods); Assert.All(view.Cases,c=>Assert.Equal(AmfeState.Draft,c.Form.State));
        Assert.All(view.Cases.Where(c=>c.Form.Risk!=null),c=> { Assert.Null(c.Form.Risk!.ObservedProbability); Assert.Null(c.Form.Risk!.MethodRevisionId); });
        Assert.Equal(AmfeClinicalTrigger.VitalFinding,view.Cases.Single(c=>c.Record.Code=="AMFE-16").Form.Risk!.ClinicalTriggers);
        await using var db=Db(); Assert.Empty(db.Risks); Assert.Empty(db.QualityIndicators);
        Assert.True((await AuditChainIntegrityService.VerifyAsync(db,keys)).IsValid);
    }

    [Fact]
    public async Task DirectorateClearancePreservesInitialCriticalAndQualityCanAcceptLowObserved()
    {
        var method=await Method(); var id=await SaveRisk(Risk(method));
        await Decide(id,"REVIEW"); await Decide(id,"APPROVE");
        await Assert.ThrowsAsync<DocumentWorkflowException>(()=>Decide(id,"CLEAR_OVERRIDE"));
        await Assert.ThrowsAsync<DocumentWorkflowException>(()=>Decide(id,"ACCEPT"));
        await Decide(id,"CLEAR_OVERRIDE",director);
        await Decide(id,"ACCEPT");
        var card=await Card(id); Assert.Equal(AmfeState.Accepted,card.Form.State);
        var rules=(await service.ReadAsync(Principal(quality))).Methods.Single(m=>m.Id==method).Rules;
        Assert.Equal(AmfeLevel.Critical,AmfeCalculator.Rate(rules,card.Form.Risk!,AmfeStage.Initial,true).Level);
        Assert.Equal(AmfeLevel.Low,AmfeCalculator.Rate(rules,card.Form.Risk!,AmfeStage.ObservedResidual,true).Level);
        Assert.Contains(card.Record.Revisions,e=>e.Action=="CLEAR_OVERRIDE" && e.RecordedByUserId==director);
    }

    [Fact]
    public async Task ExceptionalAcceptanceNeedsDirectorAndNeverChangesSeverity()
    {
        var id=await SaveRisk(Risk(await Method())); await Decide(id,"REVIEW"); await Decide(id,"APPROVE");
        await Assert.ThrowsAsync<DocumentWorkflowException>(()=>Decide(id,"ACCEPT"));
        await Decide(id,"ACCEPT",director,"Aceptación excepcional QA: condiciones, contención y revisión programada");
        Assert.Equal(5,(await Card(id)).Form.Risk!.Severity);
    }

    [Fact]
    public async Task PlannedResidualCannotBeAcceptedOrClearAnOverride()
    {
        var id=await SaveRisk(Risk(await Method(),false)); await Decide(id,"REVIEW"); await Decide(id,"APPROVE");
        await Assert.ThrowsAsync<DocumentWorkflowException>(()=>Decide(id,"CLEAR_OVERRIDE",director));
        await Assert.ThrowsAsync<DocumentWorkflowException>(()=>Decide(id,"ACCEPT",director));
    }

    [Fact]
    public async Task DraftEmergencyCanBeIncompleteButCannotBeApproved()
    {
        var id=await SaveRisk(new() { Title="Riesgo emergente QA", MitigationPlan="Contención inmediata" });
        Assert.Equal(AmfeState.Draft,(await Card(id)).Form.State);
        await Assert.ThrowsAsync<DocumentWorkflowException>(()=>Decide(id,"REVIEW"));
        await Assert.ThrowsAsync<DocumentWorkflowException>(()=>Decide(id,"APPROVE"));
    }

    [Fact]
    public async Task AdminOrForgedRoleDoesNotConferClinicalAuthority()
    {
        var id=await service.SaveAsync(Principal(admin),AmfeRecordKind.Method,null,Guid.Empty,new() { Method=new() { SourceDocumentVersionId=version } },"Alta QA");
        await Decide(id,"REVIEW");
        var forged=new ClaimsPrincipal(new ClaimsIdentity(Principal(admin).Claims.Append(new Claim(ClaimTypes.Role,"Director")),"QA"));
        await Assert.ThrowsAsync<DocumentWorkflowException>(async ()=>await service.DecideAsync(forged,id,(await Card(id)).Record.RevisionToken,"APPROVE","Decisión QA",Password));
    }

    [Fact]
    public async Task NewEditInvalidatesAcceptanceButKeepsOriginalSnapshotsAndConcurrencyToken()
    {
        var id=await SaveRisk(Risk(await Method())); await Decide(id,"REVIEW"); await Decide(id,"APPROVE"); await Decide(id,"CLEAR_OVERRIDE",director); await Decide(id,"ACCEPT");
        var old=await Card(id); var original=old.Revision.SnapshotJson;
        var input=JsonSerializer.Deserialize<AmfeSnapshot>(original)!; input.Risk!.Title="Título actualizado";
        await service.SaveAsync(Principal(quality),AmfeRecordKind.Risk,id,old.Record.RevisionToken,input,"Corrección QA");
        var updated=await Card(id); Assert.Equal(AmfeState.Draft,updated.Form.State); Assert.False(updated.Form.ResidualClinicalOverrideCleared);
        Assert.Equal(original,updated.Record.Revisions.Single(e=>e.Id==old.Revision.Id).SnapshotJson);
        await Assert.ThrowsAsync<DocumentWorkflowException>(()=>service.SaveAsync(Principal(quality),AmfeRecordKind.Risk,id,old.Record.RevisionToken,input,"Cambio simultáneo QA"));
    }

    [Fact]
    public async Task FutureEfficacyAndAlteredEvidenceCannotApproveObservedResidual()
    {
        var risk=Risk(await Method()); risk.EffectivenessVerifiedOn=new(2027,1,1);
        var id=await SaveRisk(risk); await Assert.ThrowsAsync<DocumentWorkflowException>(()=>Decide(id,"REVIEW"));
        risk.EffectivenessVerifiedOn=new(2026,12,1);
        var second=await SaveRisk(risk); storage.Bytes=Encoding.UTF8.GetBytes("ALTERADO QA");
        await Assert.ThrowsAsync<DocumentWorkflowException>(()=>Decide(second,"REVIEW"));
    }

    [Fact]
    public async Task ApprovedMethodVersionRemainsPinnedAfterNewMethodAndSameEditionCannotBeReused()
    {
        var first=await Method(); var id=await SaveRisk(Risk(first));
        var next=await service.SaveAsync(Principal(quality),AmfeRecordKind.Method,null,Guid.Empty,new() { Method=new() { Edition="2.0", LowMax=12, SourceDocumentVersionId=version } },"Nueva metodología QA");
        await Decide(next,"REVIEW"); await Decide(next,"APPROVE");
        Assert.Equal(first,(await Card(id)).Form.Risk!.MethodRevisionId);
        await Assert.ThrowsAsync<DocumentWorkflowException>(()=>service.SaveAsync(Principal(quality),AmfeRecordKind.Method,null,Guid.Empty,new() { Method=new() { SourceDocumentVersionId=version } },"No reusar edición QA"));
    }

    [Fact]
    public async Task HistoricalRowsCannotBeEditedDeletedOrSilentlyTampered()
    {
        var id=await SaveRisk(new() { Title="QA" });
        await using (var db=Db()) { var entry=await db.AmfeRevisions.SingleAsync(); entry.Reason="Alteración"; await Assert.ThrowsAsync<InvalidOperationException>(()=>db.SaveChangesAsync()); }
        using(var cmd=connection.CreateCommand()) { cmd.CommandText="UPDATE AmfeRevisions SET SnapshotJson='{}'"; cmd.ExecuteNonQuery(); }
        await Assert.ThrowsAsync<DocumentWorkflowException>(()=>service.ReadAsync(Principal(quality)));
    }

    [Fact]
    public async Task ReadOnlyUserAndUnauthenticatedUserCannotWriteOrExport()
    {
        await service.ReadAsync(Principal(reader));
        await Assert.ThrowsAsync<DocumentWorkflowException>(()=>service.PrepareTemplatesAsync(Principal(reader)));
        await Assert.ThrowsAsync<DocumentWorkflowException>(()=>service.ExportAsync(Principal(reader)));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>service.ReadAsync(new()));
    }

    [Fact]
    public async Task PdfAndCsvPreserveMasterAndContainDistinctResidualsAndOpportunities()
    {
        var id=await SaveRisk(Risk(await Method())); await Decide(id,"REVIEW"); await Decide(id,"APPROVE"); await Decide(id,"CLEAR_OVERRIDE",director);
        var before=(await Card(id)).Revision.Id;
        var pdf=await service.ExportAsync(Principal(quality),recordId:id);
        Assert.StartsWith("%PDF-",Encoding.ASCII.GetString(pdf.Bytes[..5]));
        var csv=Encoding.UTF8.GetString((await service.ExportAsync(Principal(quality),true)).Bytes);
        Assert.Contains("Residual previsto",csv); Assert.Contains("Residual observado",csv); Assert.Contains("Inicial",csv);
        Assert.Equal(before,(await Card(id)).Revision.Id);
        var dir=Environment.GetEnvironmentVariable("QMS_AMFE_QA_DIR");
        if(dir!=null) { Directory.CreateDirectory(dir); await File.WriteAllBytesAsync(Path.Combine(dir,"amfe-simulacro.pdf"),pdf.Bytes); }
    }

    [Fact]
    public async Task SigningFailureDoesNotLeavePartialMaster()
    {
        keys.Fail=true;
        await Assert.ThrowsAnyAsync<Exception>(()=>SaveRisk(new() { Title="QA" }));
        keys.Fail=false;
        await using var db=Db(); Assert.Empty(db.AmfeRecords); Assert.Empty(db.AmfeRevisions);
    }

    [Fact]
    public async Task NonexistentReferenceDoesNotCreateDraft()
    {
        await Assert.ThrowsAsync<DocumentWorkflowException>(()=>SaveRisk(new() { Title="QA", Links=[new("NC",Guid.NewGuid())] }));
        await using var db=Db(); Assert.Empty(db.AmfeRecords);
    }

    [Fact]
    public async Task ForwardMigrationPreservesLegacyRecordsAndCanPrepareATransitionFixture()
    {
        await using var oldConnection = new SqliteConnection("Data Source=:memory:;Foreign Keys=True");
        await oldConnection.OpenAsync();
        var oldOptions = new DbContextOptionsBuilder<QmsDbContext>().UseSqlite(oldConnection).Options;
        await using var db = new QmsDbContext(oldOptions,keys);
        // Build the known pre-AMFE schema without replaying unrelated historical SQL Server DDL on SQLite.
        await db.Database.EnsureCreatedAsync();
        await db.Database.ExecuteSqlRawAsync("DROP TABLE AmfeRevisions");
        await db.Database.ExecuteSqlRawAsync("DROP TABLE AmfeRecords");
        await db.Database.ExecuteSqlRawAsync("CREATE TABLE __EFMigrationsHistory (MigrationId TEXT NOT NULL PRIMARY KEY, ProductVersion TEXT NOT NULL)");
        foreach (var migration in db.Database.GetMigrations().Where(m => !m.EndsWith("_AddAmfeMaster",StringComparison.Ordinal)))
            await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO __EFMigrationsHistory (MigrationId,ProductVersion) VALUES ({migration},{"9.0.0"})");
        var legacy = new Risk { Id=Guid.NewGuid(), Title="P×I SIMULACRO", Description="Prueba de conservación",
            Likelihood=RiskLikelihood.POSSIBLE, Impact=RiskImpact.MAJOR, CreatedAt=new(2026,1,1), UpdatedAt=new(2026,1,1) };
        db.Risks.Add(legacy);
        db.Reagents.Add(new() { Id=Guid.NewGuid(), Name="Reactivo ajeno a la transición QA" });
        db.AuditLogs.Add(new() { Action="QA_FIXTURE", EntityType="Simulation", Details="Solo pruebas", Result="Success" });
        await db.SaveChangesAsync();
        var before=JsonSerializer.Serialize(await db.Risks.AsNoTracking().ToListAsync());
        if(Environment.GetEnvironmentVariable("QMS_AMFE_QA_DIR") is {} dir)
        {
            var fixture=Path.Combine(dir,"transition-fixture");
            Directory.CreateDirectory(fixture);
            var target=Path.Combine(fixture,"qmsflowdoc_web.db");
            if(!File.Exists(target))
            {
                await using var destination=new SqliteConnection("Data Source="+target);
                await destination.OpenAsync(); oldConnection.BackupDatabase(destination);
                await File.WriteAllTextAsync(Path.Combine(fixture,"qa-only.key"),Convert.ToBase64String(keys.PrimaryKey));
            }
        }
        await db.Database.MigrateAsync();
        Assert.Equal(before,JsonSerializer.Serialize(await db.Risks.AsNoTracking().ToListAsync()));
        Assert.Single(await db.Reagents.ToListAsync());
        Assert.Empty(await db.AmfeRecords.ToListAsync());
        Assert.True((await AuditChainIntegrityService.VerifyAsync(db,keys)).IsValid);
        Assert.False(db.Database.HasPendingModelChanges());
    }

    [Fact]
    public async Task OpportunityIsUnscoredAndNeedsEvidenceOfBenefitToClose()
    {
        var opp=new AmfeOpportunity { Title="Mejora QA", Scope="Proceso QA", Origin="Auditoría QA", ExpectedBenefit="Menos errores",
            Feasibility="Alta", Resources="Recurso QA", NewRisksAndControls="Riesgo nuevo y control QA", Responsible="Responsable QA",
            DueDate=new(2027,1,1) };
        var id=await service.SaveAsync(Principal(quality),AmfeRecordKind.Opportunity,null,Guid.Empty,new() { Opportunity=opp },"Propuesta QA");
        await Decide(id,"REVIEW"); await Decide(id,"APPROVE");
        await Assert.ThrowsAsync<DocumentWorkflowException>(()=>Decide(id,"ACCEPT"));
        var card=await Card(id); opp.BenefitEvidence="Beneficio demostrado mediante prueba trazadora QA"; opp.EvidenceDocumentVersionId=version;
        await service.SaveAsync(Principal(quality),AmfeRecordKind.Opportunity,id,card.Record.RevisionToken,new() { Opportunity=opp },"Evidencia QA");
        await Decide(id,"REVIEW"); await Decide(id,"APPROVE"); await Decide(id,"ACCEPT");
        Assert.Null((await Card(id)).Form.Risk);
        var csv=Encoding.UTF8.GetString((await service.ExportAsync(Principal(quality),true)).Bytes);
        using var parser=new Microsoft.VisualBasic.FileIO.TextFieldParser(new StringReader(csv));
        parser.SetDelimiters(";"); parser.HasFieldsEnclosedInQuotes=true;
        var headers=parser.ReadFields()!; var row=parser.ReadFields()!;
        Assert.Equal(headers.Length,row.Length);
        Assert.Equal("",row[Array.IndexOf(headers,"NPR")]);
        Assert.Equal("Alta",row[Array.IndexOf(headers,"Factibilidad")]);
        Assert.Equal("Menos errores",row[Array.IndexOf(headers,"BeneficioEsperado")]);
    }

    [Fact]
    public async Task RouteRequiresAuthenticationAndRendersPreparedMatrix()
    {
        await service.PrepareTemplatesAsync(Principal(quality));
        var services=new ServiceCollection();
        services.AddLogging(); services.AddSingleton(service);
        services.AddSingleton<AuthenticationStateProvider>(new Authentication(Principal(quality)));
        services.AddSingleton<IJSRuntime>(new Js()); services.AddCascadingAuthenticationState();
        await using var provider=services.BuildServiceProvider();
        await using var renderer=new HtmlRenderer(provider,provider.GetRequiredService<ILoggerFactory>());
        var html=await renderer.Dispatcher.InvokeAsync(async()=> (await renderer.RenderComponentAsync<QMSFlowDoc.Web.Components.Pages.AmfeContent>()).ToHtmlString());
        var text=System.Net.WebUtility.HtmlDecode(html);
        Assert.Contains("AMFE-16",text); Assert.Contains("Demora en comunicar hallazgo vital",text);
        Assert.Contains("Residual observado",text); Assert.DoesNotContain("Incidencia:",text);
        Assert.Single(typeof(QMSFlowDoc.Web.Components.Pages.Amfe).GetCustomAttributes(typeof(Microsoft.AspNetCore.Authorization.AuthorizeAttribute),true));
    }

    private sealed class Factory(DbContextOptions<QmsDbContext> o, Keys k) : IDbContextFactory<QmsDbContext> { public QmsDbContext CreateDbContext()=>new(o,k); }
    private sealed class Keys : IAuditIntegrityKeyProvider { public bool Fail; public byte[] PrimaryKey=>Fail?throw new InvalidOperationException("QA signing failure"):Enumerable.Repeat((byte)103,32).ToArray(); public IReadOnlyList<byte[]> VerificationKeys=>[PrimaryKey]; }
    private sealed class Clock : TimeProvider { public override DateTimeOffset GetUtcNow()=>new(2026,12,12,12,0,0,TimeSpan.Zero); }
    private sealed class Authentication(ClaimsPrincipal p) : AuthenticationStateProvider { public override Task<AuthenticationState> GetAuthenticationStateAsync()=>Task.FromResult(new AuthenticationState(p)); }
    private sealed class Js : IJSRuntime
    {
        public ValueTask<T> InvokeAsync<T>(string id,object?[]? args)=>ValueTask.FromResult(default(T)!);
        public ValueTask<T> InvokeAsync<T>(string id,CancellationToken ct,object?[]? args)=>ValueTask.FromResult(default(T)!);
    }
    private sealed class Renderer : IQualityPdfRenderer { public byte[] Render(ControlledRecordReport r)=>new ControlledRecordPdfService().Create(r); }
    private sealed class Storage : IDocumentStorageService
    {
        public byte[] Bytes=Encoding.UTF8.GetBytes("AMFE evidencia ficticia");
        public Task<Stream> ReadFileAsync(string p,CancellationToken ct=default)=>Task.FromResult<Stream>(new MemoryStream(Bytes));
        public Task<DocumentStorageResult> SaveFileAsync(Stream s,string f,string sub,CancellationToken ct=default)=>throw new NotSupportedException();
        public Task<bool> ArchiveFileAsync(string p,CancellationToken ct=default)=>throw new NotSupportedException();
        public Task<bool> FileExistsAsync(string p,CancellationToken ct=default)=>Task.FromResult(true);
        public Task<string> CalculateHashAsync(string p,CancellationToken ct=default)=>Task.FromResult(Convert.ToHexString(SHA256.HashData(Bytes)));
        public Task<string> CopyToLocalTempAsync(string p,CancellationToken ct=default)=>throw new NotSupportedException();
        public Task<FileMetadata?> GetMetadataAsync(string p,CancellationToken ct=default)=>Task.FromResult<FileMetadata?>(null);
        public Task CreateFolderStructureAsync(CancellationToken ct=default)=>Task.CompletedTask;
    }
    public void Dispose() { users.Dispose(); identity.Dispose(); connection.Dispose(); }
}

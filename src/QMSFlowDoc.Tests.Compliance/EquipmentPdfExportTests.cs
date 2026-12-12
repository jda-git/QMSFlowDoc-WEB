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

public sealed partial class EquipmentPdfExportTests:IDisposable
{
    private readonly SqliteConnection connection=new("Data Source=:memory:");
    private readonly DbContextOptions<QmsDbContext> options;
    private readonly QmsDbContext identity;
    private readonly UserManager<ApplicationUser> users;
    private readonly Keys keys=new();private readonly Renderer renderer=new();
    private readonly Guid actor=Guid.NewGuid(),reader=Guid.NewGuid(),role=Guid.NewGuid(),equipment=Guid.NewGuid(),other=Guid.NewGuid();
    private readonly ClaimsPrincipal principal,readPrincipal;
    private readonly EquipmentPdfExportService service;
    public EquipmentPdfExportTests()
    {
        connection.Open();options=new DbContextOptionsBuilder<QmsDbContext>().UseSqlite(connection).Options;identity=new(options,keys);identity.Database.EnsureCreated();
        users=new(new UserStore<ApplicationUser,ApplicationRole,QmsDbContext,Guid>(identity),Options.Create(new IdentityOptions()),new PasswordHasher<ApplicationUser>(),[],[],new UpperInvariantLookupNormalizer(),new IdentityErrorDescriber(),null!,NullLogger<UserManager<ApplicationUser>>.Instance);
        foreach(var id in new[]{actor,reader})Assert.True(users.CreateAsync(new(){Id=id,UserName="eq-qa-"+id,FullName="Emisor EQ SIMULACRO",IsActive=true},"Only-QA-NotReal123!").GetAwaiter().GetResult().Succeeded);
        var rr=Guid.NewGuid();identity.Roles.AddRange(new(){Id=role,Name="Calidad QA",NormalizedName="CALIDAD QA"},new(){Id=rr,Name="Lector QA",NormalizedName="LECTOR QA"});
        identity.UserRoles.AddRange(new(){UserId=actor,RoleId=role},new(){UserId=reader,RoleId=rr});
        identity.RolePermissions.AddRange(new(){RoleId=role,Section="Equipment",CanRead=true,CanPrint=true},new(){RoleId=rr,Section="Equipment",CanRead=true});
        identity.SystemSettings.Add(new(){Key="Laboratory.OrganizationName",Value="LABORATORIO QA - SIMULACRO"});
        identity.Equipments.AddRange(new(){Id=equipment,InternalId="EQ-QA",Name="Citómetro QA",Model="Modelo de simulacro",SerialNumber="QA-SERIE",Status=EquipmentStatus.IN_SERVICE_WITH_RESTRICTIONS,Aptitude=EquipmentAptitude.CON_RESTRICCIONES,Criticidad=EquipmentCriticidad.CRITICAL,Restrictions="Solo ensayo QA",CytoType="Espectral",CytoLasersCount=3,CytoQcConfig="Config QA sin validez clínica",CytoNotes="NOTA-CITO-QA",SoftwareVersion="vQA",SoftLicense="LICENSE-SECRET-DO-NOT-EXPORT",Notes="Definición QA conservada"},new(){Id=other,InternalId="EQ-OTRO",Name="Pipeta QA",PipetteType="Monocanal",PipetteNominalVolume=100,Criticidad=EquipmentCriticidad.AUXILIARY,Status=EquipmentStatus.IN_SERVICE,Aptitude=EquipmentAptitude.NO_APTO});
        identity.EquipmentAcceptances.Add(new(){Id=Guid.NewGuid(),EquipmentId=equipment,ReceptionNotes="Recepción QA",AcceptanceNotes="Aceptación pendiente QA",AcceptanceOutcome="Pendiente"});
        var plan=new MaintenancePlan{Id=Guid.NewGuid(),EquipmentId=equipment,PlanName="Plan inactivo QA",FrequencyDays=30,IsActive=false,ChecklistJson="{\"qa\":\"CHECKLIST-QA\"}",RequiresVerification=true};identity.MaintenancePlans.Add(plan);
        identity.MaintenanceEvents.Add(new(){Id=Guid.NewGuid(),EquipmentId=equipment,PlanId=plan.Id,PlanName="Nombre histórico de plan QA",EventType=MaintenanceEventType.PREVENTIVE,ActivitiesPerformed="MANTENIMIENTO-QA",Outcome="No conforme QA",RequiresVerification=true,VerificationPerformed=false,PerformedByUserId=actor,PerformedByUserName="NOMBRE-HISTORICO-QA",EvidenceDocId=Guid.NewGuid(),Notes="NOTA-MANT-QA"});
        var cal=new EquipmentCalibrationPlan{Id=Guid.NewGuid(),EquipmentId=equipment,ControlledMagnitude="Volumen QA",FrequencyMonths=12,IsActive=false,Notes="PLAN-CAL-QA"};identity.EquipmentCalibrationPlans.Add(cal);
        identity.EquipmentCalibrationRecords.Add(new(){Id=Guid.NewGuid(),EquipmentId=equipment,PlanId=cal.Id,PerformedByUserId=actor,PerformedByUserName="NOMBRE-CAL-HISTORICO",Magnitude="Volumen QA",Outcome=CalibrationOutcome.NO_APTO,Uncertainty="INCERTIDUMBRE-QA",PointsResultsJson="{\"punto\":\"PUNTO-FINAL-QA\"}",ImpactAssessmentRequired=true,Notes="NOTA-CAL-QA"});
        identity.EquipmentFunctionalQC.Add(new(){Id=Guid.NewGuid(),EquipmentId=equipment,PerformedByUserId=actor,PerformedByUserName="NOMBRE-QC-HISTORICO",Outcome=QCOutcome.NO_CONFORME,IsPass=true,ObtainedValues="VALORES-QC-QA",IsDeleted=true,VoidReason="ANULACION-QA",DeletedByUserId=reader});
        var repair=new EquipmentRepairRecord{Id=Guid.NewGuid(),EquipmentId=equipment,ProblemDescription="REPARACION-QA",VerificationRequired=true,VerificationPerformed=false,PerformedBy="Servicio QA",Notes="NOTA-REPARACION-QA"};identity.EquipmentRepairRecords.Add(repair);
        var incident=new EquipmentIncident{Id=Guid.NewGuid(),EquipmentId=equipment,Description="INCIDENCIA-QA",IncidentType="Fallo QA",RequiresImpactAssessment=true};identity.EquipmentIncidents.Add(incident);
        identity.EquipmentImpactAssessments.Add(new(){Id=Guid.NewGuid(),EquipmentId=equipment,IncidentId=incident.Id,RepairId=repair.Id,ExternalNCId=Guid.NewGuid(),Justification="IMPACTO-QA",Decision="Pendiente QA"});
        identity.EquipmentDecommissions.Add(new(){Id=Guid.NewGuid(),EquipmentId=equipment,Reason="RETIRADA-QA",Type="Cuarentena QA",RequiresDecontamination=true,DecontaminationPerformed=false,ValidatedByUserId=actor,ValidatedByUserName="NOMBRE-BAJA-HISTORICO"});
        identity.EquipmentStatusHistories.Add(new(){Id=Guid.NewGuid(),EquipmentId=equipment,Reason="ESTADO-QA",UserId=actor,UserName="NOMBRE-ESTADO-HISTORICO",OldStatus=EquipmentStatus.IN_REPAIR,NewStatus=EquipmentStatus.PENDING_QC_VERIFICATION});
        identity.EquipmentHistory.Add(new(){Id=Guid.NewGuid(),EquipmentId=equipment,UserId=actor,UserName="NOMBRE-HISTORIA-REGISTRADO",ActionType="EDIT",Description="HISTORIA-QA",OldValue="Antes QA",NewValue="Después QA"});
        identity.EquipmentAlerts.AddRange(new(){Id=Guid.NewGuid(),EquipmentId=equipment,Type="QC_FAIL",Message="ALERTA-ACTIVA-QA",IsActive=true},new(){Id=Guid.NewGuid(),EquipmentId=equipment,Type="RESTRICTED",Message="ALERTA-INACTIVA-QA",IsActive=false});
        identity.EquipmentIndicatorSnapshots.Add(new(){Id=Guid.NewGuid(),SnapshotDate=DateTime.UtcNow,IndicatorKey="GLOBAL-NOT-EQUIPMENT-QA",Value=12});identity.SaveChanges();
        principal=Principal(actor);readPrincipal=Principal(reader);var factory=new Factory(options,keys);
        service=new(factory,new(factory,new PermissionService(identity,null!,users)),renderer);
    }
    private EquipmentPdfRequest Request(bool dossier)=>new(dossier?equipment:null);
    [Theory][InlineData(false)][InlineData(true)]public async Task RequiresCurrentReadAndPrint(bool dossier)
    {
        await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>service.ExportAsync(readPrincipal,Request(dossier)));
        await ChangeAsync(async db=>(await db.RolePermissions.SingleAsync(p=>p.RoleId==role)).CanRead=false);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>service.ExportAsync(principal,Request(dossier)));Assert.Equal(0,renderer.Calls);
    }
    [Theory][InlineData(false)][InlineData(true)]public async Task RevocationDuringRenderingBlocksDeliveryAndAudit(bool dossier)
    {
        renderer.Before=()=>ChangeAsync(async db=>(await db.RolePermissions.SingleAsync(p=>p.RoleId==role)).CanPrint=false).GetAwaiter().GetResult();
        await Assert.ThrowsAsync<DocumentWorkflowException>(()=>service.ExportAsync(principal,Request(dossier)));await using var db=Db();Assert.Empty(await db.AuditLogs.ToListAsync());
    }
    [Theory][InlineData(false)][InlineData(true)]public async Task InactiveAndLockedAccountsAreBlocked(bool dossier)
    {
        await ChangeAsync(async db=>(await db.Users.SingleAsync(u=>u.Id==actor)).IsActive=false);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>service.ExportAsync(principal,Request(dossier)));
        await ChangeAsync(async db=>{var u=await db.Users.SingleAsync(u=>u.Id==actor);u.IsActive=true;u.LockoutEnabled=true;u.LockoutEnd=DateTimeOffset.UtcNow.AddHours(1);});
        await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>service.ExportAsync(principal,Request(dossier)));
    }
    [Theory][InlineData(false)][InlineData(true)]public async Task AuditFailureDoesNotReturnPdfOrChangeSource(bool dossier)
    {
        var before=BusinessHash();keys.Fail=true;await Assert.ThrowsAnyAsync<Exception>(()=>service.ExportAsync(principal,Request(dossier)));keys.Fail=false;
        Assert.Equal(before,BusinessHash());await using var db=Db();Assert.Empty(await db.AuditLogs.ToListAsync());
    }
    [Theory][InlineData(false)][InlineData(true)]public async Task PdfIsReadOnlyAuditedAndRenders(bool dossier)
    {
        var before=BusinessHash();var r=await service.ExportAsync(principal,Request(dossier));Assert.Equal(before,BusinessHash());
        using var stream=new MemoryStream(r.Bytes);using var pdf=PdfReader.Open(stream,PdfDocumentOpenMode.Import);Assert.True(pdf.PageCount>0);
        await using var db=Db();var a=await db.AuditLogs.SingleAsync();Assert.Equal("EXPORT_EQUIPMENT_PDF",a.Action);Assert.Equal(actor,a.UserId);Assert.Equal(dossier?equipment:Guid.Empty,a.EntityId);
        Assert.Contains(r.SnapshotHash,a.Reason);Assert.Contains(Convert.ToHexString(SHA256.HashData(r.Bytes)),a.Reason);Assert.Single(await db.AuditChainLinks.ToListAsync());
        if(Environment.GetEnvironmentVariable("QMS_EQUIPMENT_PDF_QA_DIR") is {} dir){Directory.CreateDirectory(dir);await File.WriteAllBytesAsync(Path.Combine(dir,dossier?"equipamiento-expediente.pdf":"equipamiento-listado.pdf"),r.Bytes);}
    }
    [Fact]public async Task DossierContainsAllFamiliesIncludingVoidedQCAndInactivePlansAndAlerts()
    {
        var r=await service.ExportAsync(principal,Request(true));var t=Text(r);
        foreach(var marker in new[]{"Recepción QA","Aceptación pendiente QA","CHECKLIST-QA","MANTENIMIENTO-QA","NOTA-MANT-QA","PLAN-CAL-QA","INCERTIDUMBRE-QA","PUNTO-FINAL-QA","VALORES-QC-QA","ANULACION-QA","REPARACION-QA","INCIDENCIA-QA","IMPACTO-QA","RETIRADA-QA","ESTADO-QA","HISTORIA-QA","ALERTA-INACTIVA-QA","ALERTA-ACTIVA-QA","NOTA-CITO-QA"})Assert.Contains(marker,t);
        Assert.Contains("Registro anulado (histórico): Sí",t);Assert.Contains("Indicador pass almacenado: Sí",t);Assert.Contains("Resultado registrado: NO_CONFORME",t);
        Assert.DoesNotContain("LICENSE-SECRET-DO-NOT-EXPORT",t);Assert.DoesNotContain("GLOBAL-NOT-EQUIPMENT-QA",t);Assert.DoesNotContain("RowVersion",t);
        Assert.Contains("NOMBRE-HISTORICO-QA",t);Assert.Contains("NOMBRE-ESTADO-HISTORICO",t);
    }
    [Fact]public async Task ExportDoesNotNeedDocumentsQualityOrGlobalAuditPermissions()
    {
        var r=await service.ExportAsync(principal,Request(true));Assert.Contains("Documento referenciado ID",Text(r));Assert.Contains("NC referenciada ID",Text(r));
        Assert.DoesNotContain("BeforeSnapshot",Text(r));
    }
    [Fact]public async Task InvalidFiltersAndMixedIdentityAreRejectedInsteadOfIgnored()
    {
        foreach(var q in new[]{new EquipmentPdfRequest(Guid.Empty),new(equipment,Search:"ignored"),new(Status:"undefined"),new(Criticality:"invalid"),new(Category:"Unknown"),new(Aptitude:"bad"),new(Search:new string('x',501)),new(equipment,OnlyAlerts:true)})
            await Assert.ThrowsAsync<DocumentWorkflowException>(()=>service.ExportAsync(principal,q));Assert.Equal(0,renderer.Calls);
        await Assert.ThrowsAsync<DocumentWorkflowException>(()=>service.ExportAsync(principal,new(Guid.NewGuid())));
    }
    [Fact]public async Task ListFiltersMatchSearchCategoryStatusAptitudeAndStoredAlerts()
    {
        var r=await service.ExportAsync(principal,new(Search:"qa-serie",Criticality:"CRITICAL",Category:"Citómetro",Status:"IN_SERVICE_WITH_RESTRICTIONS",Aptitude:"CON_RESTRICCIONES",OnlyAlerts:true));
        Assert.Contains("EQ-QA",Text(r));Assert.DoesNotContain("EQ-OTRO",Text(r));
        r=await service.ExportAsync(principal,new(Category:"Pipeta",Status:"ACTIVE"));Assert.Contains("EQ-OTRO",Text(r));Assert.DoesNotContain("EQ-QA\n",Text(r));
        r=await service.ExportAsync(principal,new(Search:"nothing"));Assert.Contains("No hay equipos",Text(r));
    }
    [Fact]public async Task ListExcludesPaperBinButDossierPreservesItsHistory()
    {
        await ChangeAsync(async db=>(await db.Equipments.SingleAsync(e=>e.Id==equipment)).IsDeleted=true);
        var r=await service.ExportAsync(principal,new());Assert.DoesNotContain("EQ-QA",Text(r));
        r=await service.ExportAsync(principal,Request(true));Assert.Contains("En papelera: Sí",Text(r));Assert.Contains("HISTORIA-QA",Text(r));
        foreach(var historical in new[]{"Recepción QA","PLAN-CAL-QA","NOTA-CAL-QA","REPARACION-QA","INCIDENCIA-QA","IMPACTO-QA","RETIRADA-QA","ESTADO-QA","ALERTA-ACTIVA-QA"}) Assert.Contains(historical,Text(r));
    }
    [Fact]public async Task MissingDatesNeverBecomeTodayAndDefaultBooleansAreNotNewApprovals()
    {
        var t=Text(await service.ExportAsync(principal,Request(true)));Assert.Contains("Aceptación: No consta",t);Assert.Contains("Realización: No consta",t);Assert.DoesNotContain("01/01/0001",t);
        Assert.Contains("pueden proceder de valores por defecto",t);Assert.Contains("no acepta, verifica",t);Assert.Contains("Aceptación pendiente QA",t);
    }
    [Fact]public async Task SourceSnapshotDoesNotChangeDuringRendering()
    {
        renderer.Before=()=>ChangeAsync(async db=>(await db.Equipments.SingleAsync(e=>e.Id==equipment)).Name="LATER-CHANGE-QA").GetAwaiter().GetResult();
        var r=await service.ExportAsync(principal,Request(true));Assert.Contains("Citómetro QA",Text(r));Assert.DoesNotContain("LATER-CHANGE-QA",Text(r));
    }
    [Fact]public async Task MoreThanFiveMaintenanceAndCalibrationRowsAreNotSilentlyOmitted()
    {
        await ChangeAsync(db=>{for(var i=0;i<8;i++){db.MaintenanceEvents.Add(new(){Id=Guid.NewGuid(),EquipmentId=equipment,Notes="MANT-FILA-"+i});db.EquipmentCalibrationRecords.Add(new(){Id=Guid.NewGuid(),EquipmentId=equipment,Notes="CAL-FILA-"+i});}return Task.CompletedTask;});
        var t=Text(await service.ExportAsync(principal,Request(true)));Assert.Contains("MANT-FILA-7",t);Assert.Contains("CAL-FILA-7",t);Assert.Contains("Registros: 9",t);
    }
    [Fact]public async Task EmptyFamiliesAreExplicitWithoutOneBlankPagePerFamily()
    {
        var r=await service.ExportAsync(principal,new(other));Assert.Contains("Secciones sin registros almacenados",Text(r));Assert.Contains("Controles funcionales, incluidos anulados: 0",Text(r));Assert.DoesNotContain("HISTORIA-QA",Text(r));Assert.Equal(2,r.Report.Sections.Count);
    }
    [Fact]public async Task ForgedAdministratorClaimDoesNotGivePrintingPermission()
    {
        var forged=new ClaimsPrincipal(new ClaimsIdentity(readPrincipal.Claims.Append(new Claim(ClaimTypes.Role,"Administrador")),"QA"));await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>service.ExportAsync(forged,Request(true)));
    }
    private static ClaimsPrincipal Principal(Guid id)=>new(new ClaimsIdentity(new[]{new Claim(ClaimTypes.NameIdentifier,id.ToString()),new Claim(ClaimTypes.Name,"QA")},"QA"));
    private static string Text(EquipmentPdfResult r)=>string.Join("\n",r.Report.Sections.SelectMany(s=>s.Fields).Select(f=>f.Label+"\n"+f.Value));
    private QmsDbContext Db()=>new(options,keys);
    private async Task ChangeAsync(Func<QmsDbContext,Task> f){await using var db=Db();await f(db);await db.SaveChangesAsync();}
    private string BusinessHash()
    {
        using var cmd=connection.CreateCommand();cmd.CommandText="SELECT name FROM sqlite_master WHERE type='table' AND name NOT LIKE 'sqlite_%' AND name NOT IN ('AuditLogs','AuditChainLinks') ORDER BY name";
        var names=new List<string>();using(var r=cmd.ExecuteReader())while(r.Read())names.Add(r.GetString(0));var b=new StringBuilder();
        foreach(var n in names){cmd.CommandText="SELECT * FROM \""+n.Replace("\"","\"\"")+"\"";var rows=new List<string>();using var r=cmd.ExecuteReader();while(r.Read()){var v=new object[r.FieldCount];r.GetValues(v);rows.Add(JsonSerializer.Serialize(v));}b.Append(n).AppendJoin("\n",rows.OrderBy(x=>x,StringComparer.Ordinal));}return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(b.ToString())));
    }
    private sealed class Keys:IAuditIntegrityKeyProvider{public bool Fail;public byte[] PrimaryKey=>Fail?throw new InvalidOperationException("QA audit failure"):Enumerable.Repeat((byte)69,32).ToArray();public IReadOnlyList<byte[]> VerificationKeys=>new[]{PrimaryKey};}
    private sealed class Factory(DbContextOptions<QmsDbContext> options,Keys keys):IDbContextFactory<QmsDbContext>{public QmsDbContext CreateDbContext()=>new(options,keys);}
    private sealed class Renderer:IEquipmentPdfRenderer{public Action? Before;public int Calls;public byte[] Render(ControlledRecordReport r){Calls++;Before?.Invoke();return new ControlledRecordPdfService().Create(r);}}
    public void Dispose(){users.Dispose();identity.Dispose();connection.Dispose();}
}

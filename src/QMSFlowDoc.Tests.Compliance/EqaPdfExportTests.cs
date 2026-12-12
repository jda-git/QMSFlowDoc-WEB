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

public sealed class EqaPdfExportTests:IDisposable
{
    private readonly SqliteConnection connection=new("Data Source=:memory:");
    private readonly DbContextOptions<QmsDbContext> options; private readonly QmsDbContext identity; private readonly UserManager<ApplicationUser> users;
    private readonly Keys keys=new();private readonly Renderer renderer=new();
    private readonly Guid actor=Guid.NewGuid(),reader=Guid.NewGuid(),role=Guid.NewGuid(),program=Guid.NewGuid(),other=Guid.NewGuid(),archivedProgram=Guid.NewGuid();
    private readonly Guid enrollment=Guid.NewGuid(),mapping=Guid.NewGuid(),round=Guid.NewGuid(),previous=Guid.NewGuid(),otherRound=Guid.NewGuid(),deletedRound=Guid.NewGuid(),hiddenParentRound=Guid.NewGuid();
    private readonly Guid sample=Guid.NewGuid(),sibling=Guid.NewGuid(),otherSample=Guid.NewGuid(),archivedSample=Guid.NewGuid(),hiddenParentSample=Guid.NewGuid(),deviation=Guid.NewGuid(),deletedDeviation=Guid.NewGuid(),otherDeviation=Guid.NewGuid();
    private readonly ClaimsPrincipal principal,readPrincipal;private readonly EqaPdfExportService service;
    public EqaPdfExportTests()
    {
        connection.Open();options=new DbContextOptionsBuilder<QmsDbContext>().UseSqlite(connection).Options;identity=new(options,keys);identity.Database.EnsureCreated();
        users=new(new UserStore<ApplicationUser,ApplicationRole,QmsDbContext,Guid>(identity),Options.Create(new IdentityOptions()),new PasswordHasher<ApplicationUser>(),[],[],new UpperInvariantLookupNormalizer(),new IdentityErrorDescriber(),null!,NullLogger<UserManager<ApplicationUser>>.Instance);
        foreach(var id in new[]{actor,reader})Assert.True(users.CreateAsync(new(){Id=id,UserName="qa-"+id,FullName="Emisor EQA - SIMULACRO",IsActive=true},"Only-QA-NotReal123!").GetAwaiter().GetResult().Succeeded);
        var rr=Guid.NewGuid();identity.Roles.AddRange(new(){Id=role,Name="EQA QA",NormalizedName="EQA QA"},new(){Id=rr,Name="Lector QA",NormalizedName="LECTOR QA"});identity.UserRoles.AddRange(new(){UserId=actor,RoleId=role},new(){UserId=reader,RoleId=rr});identity.RolePermissions.AddRange(new(){RoleId=role,Section="EQA",CanRead=true,CanPrint=true},new(){RoleId=rr,Section="EQA",CanRead=true});identity.SystemSettings.Add(new(){Key="Laboratory.OrganizationName",Value="LABORATORIO QA - SIMULACRO"});
        identity.EQAPrograms.AddRange(new(){Id=program,InternalCode="EQA-CITO-QA",Name="Citometría SIMULACRO",Provider="PROVEEDOR-QA",CoordinatorEntity="COORDINADOR-QA",Area="AREA-QA",SubArea=EQASubArea.LYMPHOCYTE_POPULATIONS,SampleType=EQASampleType.Mixed,Periodicity="PERIODICIDAD-QA",ExpectedRoundsPerYear=3,ExpectedSamplesPerRound=2,CoveredTests="PRUEBAS-CUBIERTAS-QA",EvaluatedParameters="PARAMETROS-PROGRAMA-QA",TargetResult="DIANA-PROGRAMA-QA",GeneralAcceptanceCriteria="CRITERIOS-PROGRAMA-QA",ResponsibleUserId=actor,Status=EQAStatus.ACTIVE,Notes="NOTAS-PROGRAMA-QA"},new(){Id=other,InternalCode="OTRO-PROGRAMA-QA",Name="OTRO-NOMBRE-PRIVADO-QA",Status=EQAStatus.HISTORICAL},new(){Id=archivedProgram,InternalCode="PROGRAMA-PAPELERA-QA",Name="PAPELERA-NOMBRE-QA",IsDeleted=true,DeletedAt=new(2026,9,1),DeletedByUserId=actor});
        identity.EQAEnrollments.AddRange(new(){Id=enrollment,ProgramId=program,Year=2026,Status=EQAEnrollmentStatus.CONFIRMED,RequestDate=new(2026,1,2),ConfirmationDate=new(2026,1,3),ParticipantCode="PARTICIPANTE-QA",ResponsibleUserId=actor,Cost=123.45m,IsCritical=true,ExternalUser="USUARIO-PLATAFORMA-SECRETO",ExternalPlatformUrl="https://invalid.test/?token=SECRETO-URL",EvidenceFileName="FICHERO-INSCRIPCION-PRIVADO",EvidenceFilePath="RUTA-INSCRIPCION-PRIVADA",Notes="NOTAS-INSCRIPCION-QA"},new(){Id=Guid.NewGuid(),ProgramId=program,Year=2025,Status=EQAEnrollmentStatus.CANCELLED,IsDeleted=true,Notes="INSCRIPCION-ARCHIVADA-QA"});
        identity.EQAMappings.AddRange(new(){Id=mapping,ProgramId=program,MethodId=Guid.NewGuid(),InternalTestName="PRUEBA-INTERNA-QA",Panel="PANEL-QA",ResultType=EQAResultType.MIXED,CoverageLevel="PARCIAL-QA",Criticidad="CRITICIDAD-QA",AlcanceAcreditado=true,Notes="NOTAS-COBERTURA-QA"},new(){Id=Guid.NewGuid(),ProgramId=program,InternalTestName="COBERTURA-ARCHIVADA-QA",IsDeleted=true});
        identity.EQARounds.AddRange(new(){Id=round,ProgramId=program,Year=2026,RoundNumber=1,ExternalCode="RONDA-PRINCIPAL-QA",ExpectedReceiptDate=new(2025,12,15),RealReceiptDate=new(2026,2,1),SubmissionDeadline=new(2026,2,15),RealSubmissionDate=new(2026,2,14),ExpectedReportDate=new(2026,3,1),RealReportDate=new(2026,3,2),Status=EQARoundStatus.CLOSED_WITH_ACTIONS,RoundType=EQASampleType.FCS,Notes="NOTAS-RONDA-QA",ReportFileName="INFORME-NOMBRE-PRIVADO",ReportFilePath="INFORME-RUTA-PRIVADA",CertificateFileName="CERTIFICADO-NOMBRE-PRIVADO",CertificateFilePath="CERTIFICADO-RUTA-PRIVADA",GlobalOutcome=EQAPerformance.UNSATISFACTORY,GlobalScore=84.25m,AssessorComments="EVALUADOR-EXTERNO-QA",InternalNotes="NOTAS-EVALUACION-QA",RequiresAction=true,InternalEvaluationDate=new(2026,3,3),EvaluatedByUserId=actor},new(){Id=previous,ProgramId=program,Year=2025,RoundNumber=2,ExternalCode="RONDA-CANCELADA-QA",Status=EQARoundStatus.CANCELLED},new(){Id=otherRound,ProgramId=other,Year=2026,RoundNumber=1,ExternalCode="RONDA-AJENA-QA"},new(){Id=deletedRound,ProgramId=program,Year=2026,RoundNumber=2,ExternalCode="RONDA-PAPELERA-QA",IsDeleted=true},new(){Id=hiddenParentRound,ProgramId=archivedProgram,Year=2026,RoundNumber=1,ExternalCode="RONDA-PADRE-ARCHIVADO-QA"});
        identity.EQASamples.AddRange(new(){Id=sample,RoundId=round,InternalCode="MUESTRA-PRINCIPAL-QA",ExternalCode="CODIGO-EXTERNO-QA",SampleType="FCS-SIMULACRO",ReceiptDate=new(2026,2,1),ReceiptStatus=EQASampleStatus.CORRECT,Integrity=EQAIntegrity.DOUBTFUL,TempAtReceipt=5.25m,TransportConditions="TRANSPORTE-QA",ReceivedVolume=0.1234m,Anticoagulant="ANTICOAGULANTE-QA",DownloadDate=new(2026,2,2),FileName="FCS-NOMBRE-PRIVADO",FileFormat="FCS 3.1",FileSize=1234567,IntegrityChecksum="CHECKSUM-GUARDADO-QA",AnalysisSoftware="SOFTWARE-QA",SoftwareVersion="VERSION-SOFTWARE-QA",ProcessingStart=new(2026,2,3,9,0,0),ProcessingEnd=new(2026,2,3,10,0,0),ProcessDescription="PROCESAMIENTO-QA",EquipmentId=Guid.NewGuid(),FollowedRoutineProcedure=false,DeviationsJustification="JUSTIFICACION-RUTINA-QA",ProcessingEvidencePath="RUTA-PROCESAMIENTO-PRIVADA",SubmittedResultsJson="CD4 = 10.25\nInterpretación: <script>no ejecutar</script>\nRESULTADOS-MUESTRA-QA",SubmittedEvidencePath="RUTA-ENVIO-PRIVADA",SubmittedByUserId=reader,SubmissionDate=new(2026,2,14),Notes="NOTAS-MUESTRA-QA"},new(){Id=sibling,RoundId=round,InternalCode="MUESTRA-HERMANA-QA",SubmittedResultsJson="RESULTADOS-HERMANA-PRIVADOS-QA"},new(){Id=otherSample,RoundId=otherRound,InternalCode="MUESTRA-AJENA-QA",SubmittedResultsJson="RESULTADOS-AJENOS-PRIVADOS-QA"},new(){Id=archivedSample,RoundId=deletedRound,InternalCode="MUESTRA-RONDA-PAPELERA-QA"},new(){Id=hiddenParentSample,RoundId=hiddenParentRound,InternalCode="MUESTRA-PADRE-ARCHIVADO-QA"});
        identity.EQADeviations.AddRange(new(){Id=deviation,RoundId=round,DeviationType="DESVIACION-PRINCIPAL-QA",Severity=EQADeviationSeverity.HIGH,ProbableCause="CAUSA-QA",ClinicalImpact="IMPACTO-QA",ActionTaken="ACTUACION-QA",LinkedCapaId=Guid.NewGuid(),Status="Cerrada",EvidenceFileName="DESVIACION-NOMBRE-PRIVADO",EvidenceFilePath="DESVIACION-RUTA-PRIVADA",EffectivenessMethod="METODO-EFICACIA-QA",EffectivenessOutcome="No eficaz",EffectivenessEvaluationDate=new(2026,4,1),EffectivenessEvidencePath="EFICACIA-RUTA-PRIVADA"},new(){Id=deletedDeviation,RoundId=round,DeviationType="DESVIACION-ARCHIVADA-QA",IsDeleted=true,DeletedAt=new(2026,4,2),DeletedByUserId=actor},new(){Id=otherDeviation,RoundId=otherRound,DeviationType="DESVIACION-AJENA-PRIVADA-QA"});
        identity.SaveChanges();principal=Principal(actor);readPrincipal=Principal(reader);var factory=new Factory(options,keys);service=new(factory,new(factory,new PermissionService(identity,null!,users)),renderer);
    }
    public static TheoryData<EqaPdfKind> Kinds=>new(){EqaPdfKind.CATALOG,EqaPdfKind.PROGRAM,EqaPdfKind.ENROLLMENT,EqaPdfKind.MAPPING,EqaPdfKind.ROUNDS,EqaPdfKind.ROUND,EqaPdfKind.SAMPLE,EqaPdfKind.DEVIATION};
    [Theory][MemberData(nameof(Kinds))] public async Task CurrentReadPrintRequiredAndForgedAdminRejected(EqaPdfKind kind)
    {
        var forged=new ClaimsPrincipal(new ClaimsIdentity(readPrincipal.Claims.Append(new Claim(ClaimTypes.Role,"Administrador")),"QA"));await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>service.ExportAsync(forged,Request(kind)));await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>service.ExportAsync(new ClaimsPrincipal(),Request(kind)));await Change(async db=>(await db.RolePermissions.SingleAsync(p=>p.RoleId==role)).CanRead=false);await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>service.ExportAsync(principal,Request(kind)));Assert.Equal(0,renderer.Calls);
    }
    [Theory][MemberData(nameof(Kinds))] public async Task RevokedPrintDuringRenderBlocksDelivery(EqaPdfKind kind)
    {
        renderer.Before=()=>Change(async db=>(await db.RolePermissions.SingleAsync(p=>p.RoleId==role)).CanPrint=false).GetAwaiter().GetResult();await Assert.ThrowsAsync<DocumentWorkflowException>(()=>service.ExportAsync(principal,Request(kind)));Assert.Equal(0,Count());
    }
    [Theory][MemberData(nameof(Kinds))] public async Task AuditFailureDoesNotDeliverOrChangeSource(EqaPdfKind kind)
    {
        var before=BusinessHash();keys.Fail=true;await Assert.ThrowsAnyAsync<Exception>(()=>service.ExportAsync(principal,Request(kind)));keys.Fail=false;Assert.Equal(before,BusinessHash());Assert.Equal(0,Count());
    }
    [Theory][MemberData(nameof(Kinds))] public async Task ReadOnlyExportRendersAndAuditsExactHashes(EqaPdfKind kind)
    {
        var before=BusinessHash();var r=await service.ExportAsync(principal,Request(kind));Assert.Equal(before,BusinessHash());using var stream=new MemoryStream(r.Bytes);using var pdf=PdfReader.Open(stream,PdfDocumentOpenMode.Import);Assert.True(pdf.PageCount>0);
        await using var db=Db();var a=await db.AuditLogs.SingleAsync();Assert.Equal("EXPORT_EQA_PDF",a.Action);Assert.Equal(Request(kind).RecordId??Request(kind).RoundId??(kind==EqaPdfKind.PROGRAM?program:Guid.Empty),a.EntityId);Assert.Contains(r.SnapshotHash,a.Reason);Assert.Contains(Convert.ToHexString(SHA256.HashData(r.Bytes)),a.Reason);Assert.True((await AuditChainIntegrityService.VerifyAsync(db,keys)).IsValid);
        if(Environment.GetEnvironmentVariable("QMS_EQA_PDF_QA_DIR")is{} dir){Directory.CreateDirectory(dir);await File.WriteAllBytesAsync(Path.Combine(dir,"eqa-"+kind.ToString().ToLowerInvariant()+".pdf"),r.Bytes);}
    }
    [Fact] public async Task ChoicesAreReadPrintRestrictedAndRespectAllAncestorVisibility()
    {
        await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>service.GetChoicesAsync(readPrincipal));var before=BusinessHash();var c=await service.GetChoicesAsync(principal);Assert.DoesNotContain(c.Programs,x=>x.Id==archivedProgram);Assert.DoesNotContain(c.Rounds,x=>x.Id==deletedRound||x.Id==hiddenParentRound);Assert.DoesNotContain(c.Samples,x=>x.Id==archivedSample||x.Id==hiddenParentSample);Assert.DoesNotContain(c.Deviations,x=>x.Id==deletedDeviation);
        c=await service.GetChoicesAsync(principal,true);Assert.Contains(c.Programs,x=>x.Id==archivedProgram&&x.Label.Contains("PAPELERA"));Assert.Contains(c.Samples,x=>x.Id==archivedSample&&x.ParentId==deletedRound);Assert.Contains(c.Samples,x=>x.Id==hiddenParentSample);Assert.Equal(before,BusinessHash());Assert.Equal(0,Count());
    }
    [Fact] public async Task InactiveLockedAndLockDuringRenderAreRejected()
    {
        await Change(async db=>(await db.Users.SingleAsync(u=>u.Id==actor)).IsActive=false);await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>service.GetChoicesAsync(principal));await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>service.ExportAsync(principal,Request(EqaPdfKind.ROUND)));
        await Change(async db=>{var u=await db.Users.SingleAsync(u=>u.Id==actor);u.IsActive=true;u.LockoutEnabled=true;u.LockoutEnd=DateTimeOffset.UtcNow.AddHours(1);});await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>service.GetChoicesAsync(principal));await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>service.ExportAsync(principal,Request(EqaPdfKind.ROUND)));
        await Change(async db=>(await db.Users.SingleAsync(u=>u.Id==actor)).LockoutEnd=null);renderer.Before=()=>Change(async db=>(await db.Users.SingleAsync(u=>u.Id==actor)).LockoutEnd=DateTimeOffset.UtcNow.AddHours(1)).GetAwaiter().GetResult();await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>service.ExportAsync(principal,Request(EqaPdfKind.SAMPLE)));Assert.Equal(0,Count());
    }
    [Fact] public async Task ProgramAndChildrenRetainTheirFunctionalFieldsWithoutClaimingAccreditation()
    {
        var t=Text(await service.ExportAsync(principal,Request(EqaPdfKind.PROGRAM)));
        foreach(var v in new[]{"EQA-CITO-QA","Citometría SIMULACRO","PROVEEDOR-QA","COORDINADOR-QA","AREA-QA","LYMPHOCYTE_POPULATIONS","Mixed","PERIODICIDAD-QA","rondas/año previstas: 3","muestras/ronda previstas: 2","PRUEBAS-CUBIERTAS-QA","PARAMETROS-PROGRAMA-QA","DIANA-PROGRAMA-QA","CRITERIOS-PROGRAMA-QA","NOTAS-PROGRAMA-QA","PARTICIPANTE-QA","CONFIRMED","02/01/2026","03/01/2026","123.45","NOTAS-INSCRIPCION-QA","PRUEBA-INTERNA-QA","PANEL-QA","PARCIAL-QA","CRITICIDAD-QA","Alcance acreditado, marca guardada: Sí","NOTAS-COBERTURA-QA","RONDA-CANCELADA-QA"})Assert.Contains(v,t);
        Assert.DoesNotContain("RESULTADOS-MUESTRA-QA",t);Assert.DoesNotContain("DESVIACION-PRINCIPAL-QA",t);Assert.DoesNotContain("OTRO-NOMBRE-PRIVADO-QA",t);Assert.DoesNotContain("COBERTURA-ARCHIVADA-QA",t);
    }
    [Fact] public async Task RoundPreservesEvaluationAllSamplesAndDeviationsButNotOthers()
    {
        var t=Text(await service.ExportAsync(principal,Request(EqaPdfKind.ROUND)));
        foreach(var v in new[]{"15/12/2025","01/02/2026","15/02/2026","14/02/2026","01/03/2026","02/03/2026","NOTAS-RONDA-QA","UNSATISFACTORY","84.25","EVALUADOR-EXTERNO-QA","NOTAS-EVALUACION-QA","03/03/2026","CLOSED_WITH_ACTIONS","RESULTADOS-MUESTRA-QA","RESULTADOS-HERMANA-PRIVADOS-QA","DESVIACION-PRINCIPAL-QA","Muestras: 2; desviaciones: 1"})Assert.Contains(v,t);
        foreach(var v in new[]{"CRITERIOS-PROGRAMA-QA","NOTAS-INSCRIPCION-QA","RESULTADOS-AJENOS-PRIVADOS-QA","DESVIACION-AJENA-PRIVADA-QA","DESVIACION-ARCHIVADA-QA"})Assert.DoesNotContain(v,t);
    }
    [Fact] public async Task SampleKeepsAllReceiptProcessingAndLiteralSubmittedDataWithoutSiblingOrParentEvaluation()
    {
        var t=Text(await service.ExportAsync(principal,Request(EqaPdfKind.SAMPLE)));
        foreach(var v in new[]{"MUESTRA-PRINCIPAL-QA","CODIGO-EXTERNO-QA","FCS-SIMULACRO","DOUBTFUL","5.25","0.1234","TRANSPORTE-QA","ANTICOAGULANTE-QA","02/02/2026","FCS 3.1","1234567 bytes","CHECKSUM-GUARDADO-QA","SOFTWARE-QA","VERSION-SOFTWARE-QA","03/02/2026 09:00:00","03/02/2026 10:00:00","PROCESAMIENTO-QA","Procedimiento rutinario, declaración: No","JUSTIFICACION-RUTINA-QA","NOTAS-MUESTRA-QA","<script>no ejecutar</script>","RESULTADOS-MUESTRA-QA",reader.ToString()})Assert.Contains(v,t);
        foreach(var v in new[]{"RESULTADOS-HERMANA-PRIVADOS-QA","EVALUADOR-EXTERNO-QA","NOTAS-EVALUACION-QA","UNSATISFACTORY","DESVIACION-PRINCIPAL-QA","CRITERIOS-PROGRAMA-QA"})Assert.DoesNotContain(v,t);
    }
    [Fact] public async Task DeviationPreservesContradictoryClosureAndEfficacyWithoutCreatingOrReadingCapa()
    {
        var before=BusinessHash();var t=Text(await service.ExportAsync(principal,Request(EqaPdfKind.DEVIATION)));foreach(var v in new[]{"DESVIACION-PRINCIPAL-QA","HIGH","CAUSA-QA","IMPACTO-QA","ACTUACION-QA","Estado guardado: Cerrada","METODO-EFICACIA-QA","No eficaz","01/04/2026","El modelo no guarda fecha/actor de cierre"})Assert.Contains(v,t);Assert.Equal(before,BusinessHash());Assert.DoesNotContain("RESULTADOS-MUESTRA-QA",t);Assert.DoesNotContain("NOTAS-EVALUACION-QA",t);
    }
    [Theory][InlineData(EqaPdfKind.ENROLLMENT)][InlineData(EqaPdfKind.MAPPING)] public async Task IndividualProgramChildDoesNotIncludeParentCriteriaSiblingsOrRounds(EqaPdfKind kind)
    {
        var t=Text(await service.ExportAsync(principal,Request(kind)));Assert.DoesNotContain("CRITERIOS-PROGRAMA-QA",t);Assert.DoesNotContain("NOTAS-PROGRAMA-QA",t);Assert.DoesNotContain("RONDA-PRINCIPAL-QA",t);Assert.DoesNotContain(kind==EqaPdfKind.ENROLLMENT?"NOTAS-COBERTURA-QA":"NOTAS-INSCRIPCION-QA",t);
    }
    [Fact] public async Task SecretStorageNamesAndExternalPlatformCredentialsAreNeverExportedOrInChoices()
    {
        var all=new StringBuilder();foreach(var kind in Enum.GetValues<EqaPdfKind>())all.Append(Text(await service.ExportAsync(principal,Request(kind))));all.Append(JsonSerializer.Serialize(await service.GetChoicesAsync(principal,true)));
        foreach(var secret in new[]{"USUARIO-PLATAFORMA-SECRETO","SECRETO-URL","invalid.test","FICHERO-INSCRIPCION-PRIVADO","RUTA-INSCRIPCION-PRIVADA","INFORME-NOMBRE-PRIVADO","INFORME-RUTA-PRIVADA","CERTIFICADO-NOMBRE-PRIVADO","CERTIFICADO-RUTA-PRIVADA","FCS-NOMBRE-PRIVADO","RUTA-PROCESAMIENTO-PRIVADA","RUTA-ENVIO-PRIVADA","DESVIACION-NOMBRE-PRIVADO","DESVIACION-RUTA-PRIVADA","EFICACIA-RUTA-PRIVADA","PasswordHash","SecurityStamp"})Assert.DoesNotContain(secret,all.ToString());
    }
    [Fact] public async Task YearFilterUsesStoredYearIncludesCancelledAndCanSelectAllYears()
    {
        var t=Text(await service.ExportAsync(principal,new(EqaPdfKind.ROUNDS,Year:2026)));Assert.Contains("RONDA-PRINCIPAL-QA",t);Assert.Contains("15/12/2025",t);Assert.DoesNotContain("RONDA-CANCELADA-QA",t);Assert.DoesNotContain("RONDA-PAPELERA-QA",t);
        t=Text(await service.ExportAsync(principal,new(EqaPdfKind.ROUNDS,program,Year:2025)));Assert.Contains("RONDA-CANCELADA-QA",t);Assert.DoesNotContain("RONDA-PRINCIPAL-QA",t);
        Assert.Contains("RONDA-CANCELADA-QA",Text(await service.ExportAsync(principal,new(EqaPdfKind.ROUNDS))));
    }
    [Fact] public async Task ArchivedParentsAndChildrenRequireExplicitScopeAndAreNeverRestored()
    {
        var q=new EqaPdfRequest(EqaPdfKind.SAMPLE,program,deletedRound,archivedSample);await Assert.ThrowsAsync<DocumentWorkflowException>(()=>service.ExportAsync(principal,q));var before=BusinessHash();var t=Text(await service.ExportAsync(principal,q with{IncludeDeleted=true}));Assert.Contains("MUESTRA-RONDA-PAPELERA-QA",t);Assert.Contains("Papelera: Sí",t);Assert.Equal(before,BusinessHash());
        q=new(EqaPdfKind.SAMPLE,archivedProgram,hiddenParentRound,hiddenParentSample);await Assert.ThrowsAsync<DocumentWorkflowException>(()=>service.ExportAsync(principal,q));Assert.Contains("programa en papelera: Sí",Text(await service.ExportAsync(principal,q with{IncludeDeleted=true})));
        t=Text(await service.ExportAsync(principal,Request(EqaPdfKind.ROUND) with{IncludeDeleted=true}));Assert.Contains("DESVIACION-ARCHIVADA-QA",t);Assert.Equal(before,BusinessHash());
    }
    [Fact] public async Task CrossProgramRoundAndRecordIdsRejected()
    {
        foreach(var q in new[]{new EqaPdfRequest(EqaPdfKind.ROUND,other,round),new(EqaPdfKind.SAMPLE,program,round,otherSample),new(EqaPdfKind.SAMPLE,program,previous,sample),new(EqaPdfKind.DEVIATION,program,round,otherDeviation),new(EqaPdfKind.ENROLLMENT,other,RecordId:enrollment),new(EqaPdfKind.MAPPING,other,RecordId:mapping)})await Assert.ThrowsAsync<DocumentWorkflowException>(()=>service.ExportAsync(principal,q));Assert.Equal(0,renderer.Calls);
    }
    [Fact] public async Task InvalidOrMissingScopesDoNotRender()
    {
        foreach(var q in new[]{new EqaPdfRequest((EqaPdfKind)99),new(EqaPdfKind.CATALOG,program),new(EqaPdfKind.PROGRAM),new(EqaPdfKind.PROGRAM,program,Year:2026),new(EqaPdfKind.ROUNDS,RoundId:round),new(EqaPdfKind.ROUNDS,Year:0),new(EqaPdfKind.ROUNDS,Year:10000),new(EqaPdfKind.ROUND,program),new(EqaPdfKind.ROUND,program,round,sample),new(EqaPdfKind.SAMPLE,program,round),new(EqaPdfKind.ENROLLMENT,program,round,enrollment),new(EqaPdfKind.MAPPING,Guid.Empty,RecordId:mapping),new(EqaPdfKind.PROGRAM,Guid.NewGuid())})await Assert.ThrowsAsync<DocumentWorkflowException>(()=>service.ExportAsync(principal,q));Assert.Equal(0,renderer.Calls);
    }
    [Fact] public async Task MissingDatesUnknownStatesAndEmptyListsAreExplicit()
    {
        await Change(async db=>{var r=await db.EQARounds.SingleAsync(r=>r.Id==round);r.InternalEvaluationDate=null;r.GlobalOutcome=(EQAPerformance)77;});var t=Text(await service.ExportAsync(principal,Request(EqaPdfKind.ROUND)));Assert.Contains("Resultado global: 77",t);Assert.Contains("Fecha evaluación: No consta",t);
        t=Text(await service.ExportAsync(principal,new(EqaPdfKind.ROUNDS,Year:2024)));Assert.Contains("Rondas: 0",t);Assert.Contains("No constan rondas",t);Assert.DoesNotContain("01/01/0001",t);
        await Change(async db=>{foreach(var p in await db.EQAPrograms.ToListAsync())p.IsDeleted=true;});Assert.Contains("No constan programas",Text(await service.ExportAsync(principal,Request(EqaPdfKind.CATALOG))));
    }
    [Fact] public async Task MoreThanFiveHundredSamplesAndProgramsAreNotTruncated()
    {
        await Change(db=>{for(var i=0;i<502;i++){db.EQAPrograms.Add(new(){Id=Guid.NewGuid(),InternalCode="FILA-PROGRAMA-QA-"+i,Name="Simulacro"});db.EQASamples.Add(new(){Id=Guid.NewGuid(),RoundId=round,InternalCode="FILA-MUESTRA-QA-"+i});}return Task.CompletedTask;});var t=Text(await service.ExportAsync(principal,Request(EqaPdfKind.CATALOG)));Assert.Contains("Registros: 504",t);Assert.Contains("FILA-PROGRAMA-QA-501",t);t=Text(await service.ExportAsync(principal,Request(EqaPdfKind.ROUND)));Assert.Contains("Muestras: 504",t);Assert.Contains("FILA-MUESTRA-QA-501",t);
    }
    [Fact] public async Task LongUnicodeLiteralResultsAndLaterEditsPreserveSnapshot()
    {
        await Change(async db=>(await db.EQASamples.SingleAsync(s=>s.Id==sample)).SubmittedResultsJson=string.Join("\n",Enumerable.Repeat("Citometría, interpretación y revisión del simulacro: <xml>literal</xml>.",70))+"\nFIN-RESULTADOS-EQA-QA");renderer.Before=()=>Change(async db=>(await db.EQASamples.SingleAsync(s=>s.Id==sample)).SubmittedResultsJson="DATOS-POSTERIORES-QA").GetAwaiter().GetResult();var r=await service.ExportAsync(principal,Request(EqaPdfKind.SAMPLE));Assert.Contains("FIN-RESULTADOS-EQA-QA",Text(r));Assert.DoesNotContain("DATOS-POSTERIORES-QA",Text(r));using var stream=new MemoryStream(r.Bytes);using var pdf=PdfReader.Open(stream,PdfDocumentOpenMode.Import);Assert.True(pdf.PageCount>2);
    }
    private EqaPdfRequest Request(EqaPdfKind k)=>k switch{EqaPdfKind.CATALOG=>new(k),EqaPdfKind.PROGRAM=>new(k,program),EqaPdfKind.ENROLLMENT=>new(k,program,RecordId:enrollment),EqaPdfKind.MAPPING=>new(k,program,RecordId:mapping),EqaPdfKind.ROUNDS=>new(k,Year:2026),EqaPdfKind.ROUND=>new(k,program,round),EqaPdfKind.SAMPLE=>new(k,program,round,sample),_=>new(k,program,round,deviation)};
    private static ClaimsPrincipal Principal(Guid id)=>new(new ClaimsIdentity(new[]{new Claim(ClaimTypes.NameIdentifier,id.ToString()),new Claim(ClaimTypes.Name,"QA")},"QA"));
    private static string Text(EqaPdfResult r)=>string.Join("\n",r.Report.Sections.SelectMany(s=>s.Fields).Select(f=>f.Label+"\n"+f.Value));
    private QmsDbContext Db()=>new(options,keys);private int Count(){using var db=Db();return db.AuditLogs.Count();}
    private async Task Change(Func<QmsDbContext,Task> f){await using var db=Db();await f(db);await db.SaveChangesAsync();}
    private string BusinessHash(){using var cmd=connection.CreateCommand();cmd.CommandText="SELECT name FROM sqlite_master WHERE type='table' AND name NOT LIKE 'sqlite_%' AND name NOT IN ('AuditLogs','AuditChainLinks') ORDER BY name";var names=new List<string>();using(var r=cmd.ExecuteReader())while(r.Read())names.Add(r.GetString(0));var b=new StringBuilder();foreach(var n in names){cmd.CommandText="SELECT * FROM \""+n.Replace("\"","\"\"")+"\"";var rows=new List<string>();using var r=cmd.ExecuteReader();while(r.Read()){var v=new object[r.FieldCount];r.GetValues(v);rows.Add(JsonSerializer.Serialize(v));}b.Append(n).AppendJoin("\n",rows.OrderBy(x=>x,StringComparer.Ordinal));}return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(b.ToString())));}
    private sealed class Keys:IAuditIntegrityKeyProvider{public bool Fail;public byte[] PrimaryKey=>Fail?throw new InvalidOperationException("QA audit failure"):Enumerable.Repeat((byte)80,32).ToArray();public IReadOnlyList<byte[]> VerificationKeys=>new[]{PrimaryKey};}
    private sealed class Factory(DbContextOptions<QmsDbContext> options,Keys keys):IDbContextFactory<QmsDbContext>{public QmsDbContext CreateDbContext()=>new(options,keys);}
    private sealed class Renderer:IEqaPdfRenderer{public Action? Before;public int Calls;public byte[] Render(ControlledRecordReport report){Calls++;Before?.Invoke();return new ControlledRecordPdfService().Create(report);}}
    public void Dispose(){users.Dispose();identity.Dispose();connection.Dispose();}
}

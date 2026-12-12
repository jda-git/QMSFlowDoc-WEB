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

public sealed class IqcPdfExportTests : IDisposable
{
    private readonly SqliteConnection connection=new("Data Source=:memory:");
    private readonly DbContextOptions<QmsDbContext> options;
    private readonly QmsDbContext identity;
    private readonly UserManager<ApplicationUser> users;
    private readonly Keys keys=new(); private readonly Renderer renderer=new();
    private readonly Guid actor=Guid.NewGuid(),reader=Guid.NewGuid(),role=Guid.NewGuid(),result=Guid.NewGuid(),second=Guid.NewGuid(),third=Guid.NewGuid(),other=Guid.NewGuid();
    private readonly ClaimsPrincipal principal,readPrincipal;
    private readonly IqcPdfExportService service;
    public IqcPdfExportTests()
    {
        connection.Open(); options=new DbContextOptionsBuilder<QmsDbContext>().UseSqlite(connection).Options; identity=new(options,keys); identity.Database.EnsureCreated();
        users=new(new UserStore<ApplicationUser,ApplicationRole,QmsDbContext,Guid>(identity),Options.Create(new IdentityOptions()),new PasswordHasher<ApplicationUser>(),[],[],new UpperInvariantLookupNormalizer(),new IdentityErrorDescriber(),null!,NullLogger<UserManager<ApplicationUser>>.Instance);
        foreach(var id in new[]{actor,reader}) Assert.True(users.CreateAsync(new(){Id=id,UserName="qa-"+id,FullName="Emisor QA - SIMULACRO",IsActive=true},"Only-QA-NotReal123!").GetAwaiter().GetResult().Succeeded);
        var rr=Guid.NewGuid(); identity.Roles.AddRange(new(){Id=role,Name="Calidad IQC QA",NormalizedName="CALIDAD IQC QA"},new(){Id=rr,Name="Lector IQC QA",NormalizedName="LECTOR IQC QA"});
        identity.UserRoles.AddRange(new(){UserId=actor,RoleId=role},new(){UserId=reader,RoleId=rr});
        identity.RolePermissions.AddRange(new(){RoleId=role,Section="Quality",CanRead=true,CanPrint=true},new(){RoleId=rr,Section="Quality",CanRead=true});
        identity.SystemSettings.Add(new(){Key="Laboratory.OrganizationName",Value="LABORATORIO QA - SIMULACRO"});
        identity.IQCResults.AddRange(
            Row(result,new(2026,10,1,9,0,0),"RESULTADO-PRINCIPAL-QA",10.123456789012346,10,1,IQCStatus.REJECTED,"REGLA-GUARDADA-QA"),
            Row(second,new(2026,10,2,9,0,0),"SEGUNDO-QA",12,11,0,IQCStatus.WARNING),
            Row(third,new(2026,10,3,9,0,0),"TERCERO-QA",9,10,-2,IQCStatus.OK),
            new(){Id=other,EquipmentName="OTRO-EQUIPO-QA",AnalyteName="CD4",Level="Nivel 1",Comments="OTRO-RESULTADO-PRIVADO-QA"},
            new(){Id=Guid.NewGuid(),EquipmentName="FACS CANTO II QA",AnalyteName="CD8",Level="Nivel 1",Comments="OTRO-ANALITO-PRIVADO-QA"},
            new(){Id=Guid.NewGuid(),EquipmentName="FACS CANTO II QA",AnalyteName="CD4",Level="Nivel 2",Comments="OTRO-NIVEL-PRIVADO-QA"},
            new(){Id=Guid.NewGuid(),EquipmentName="facs canto ii qa",AnalyteName="CD4",Level="Nivel 1",Comments="OTRA-CAPITALIZACION-QA"});
        identity.SaveChanges(); principal=Principal(actor); readPrincipal=Principal(reader);
        var factory=new Factory(options,keys); service=new(factory,new(factory,new PermissionService(identity,null!,users)),renderer);
    }
    private static IQCResult Row(Guid id,DateTime date,string comments,double value,double mean,double sd,IQCStatus status,string? rule=null)=>new(){Id=id,EquipmentName="FACS CANTO II QA",AnalyteName="CD4",Level="Nivel 1",Date=date,Comments=comments,Value=value,Mean=mean,SD=sd,Status=status,WestgardRule=rule};
    public static TheoryData<IqcPdfKind> Kinds=>new(){IqcPdfKind.HISTORY,IqcPdfKind.SERIES,IqcPdfKind.RESULT};
    [Theory][MemberData(nameof(Kinds))] public async Task RequiresCurrentReadPrintAndRejectsForgedAdmin(IqcPdfKind kind)
    {
        var forged=new ClaimsPrincipal(new ClaimsIdentity(readPrincipal.Claims.Append(new Claim(ClaimTypes.Role,"Administrador")),"QA"));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>service.ExportAsync(forged,Request(kind))); await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>service.ExportAsync(new ClaimsPrincipal(),Request(kind)));
        await Change(async db=>(await db.RolePermissions.SingleAsync(p=>p.RoleId==role)).CanRead=false); await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>service.ExportAsync(principal,Request(kind))); Assert.Equal(0,renderer.Calls);
    }
    [Theory][MemberData(nameof(Kinds))] public async Task RevocationDuringRenderBlocksDelivery(IqcPdfKind kind)
    {
        renderer.Before=()=>Change(async db=>(await db.RolePermissions.SingleAsync(p=>p.RoleId==role)).CanPrint=false).GetAwaiter().GetResult(); await Assert.ThrowsAsync<DocumentWorkflowException>(()=>service.ExportAsync(principal,Request(kind))); Assert.Equal(0,Count());
    }
    [Theory][MemberData(nameof(Kinds))] public async Task AuditFailureDoesNotDeliverOrChangeSource(IqcPdfKind kind)
    {
        var before=BusinessHash(); keys.Fail=true; await Assert.ThrowsAnyAsync<Exception>(()=>service.ExportAsync(principal,Request(kind))); keys.Fail=false; Assert.Equal(before,BusinessHash()); Assert.Equal(0,Count());
    }
    [Theory][MemberData(nameof(Kinds))] public async Task ExportIsReadOnlyAuditedAndRenders(IqcPdfKind kind)
    {
        var before=BusinessHash(); var r=await service.ExportAsync(principal,Request(kind)); Assert.Equal(before,BusinessHash());
        using var stream=new MemoryStream(r.Bytes); using var pdf=PdfReader.Open(stream,PdfDocumentOpenMode.Import); Assert.True(pdf.PageCount>0);
        await using var db=Db(); var a=await db.AuditLogs.SingleAsync(); Assert.Equal("EXPORT_IQC_PDF",a.Action); Assert.Equal(kind==IqcPdfKind.RESULT?result:Guid.Empty,a.EntityId); Assert.Contains(r.SnapshotHash,a.Reason); Assert.Contains(Convert.ToHexString(SHA256.HashData(r.Bytes)),a.Reason); Assert.True((await AuditChainIntegrityService.VerifyAsync(db,keys)).IsValid);
        if(Environment.GetEnvironmentVariable("QMS_IQC_PDF_QA_DIR") is{} dir){Directory.CreateDirectory(dir); await File.WriteAllBytesAsync(Path.Combine(dir,"iqc-"+kind.ToString().ToLowerInvariant()+".pdf"),r.Bytes);}
    }
    [Theory][MemberData(nameof(Kinds))] public async Task InactiveAndLockedAccountsCannotExport(IqcPdfKind kind)
    {
        await Change(async db=>(await db.Users.SingleAsync(u=>u.Id==actor)).IsActive=false); await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>service.ExportAsync(principal,Request(kind)));
        await Change(async db=>{var u=await db.Users.SingleAsync(u=>u.Id==actor);u.IsActive=true;u.LockoutEnabled=true;u.LockoutEnd=DateTimeOffset.UtcNow.AddHours(1);}); await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>service.ExportAsync(principal,Request(kind))); Assert.Equal(0,renderer.Calls);
    }
    [Fact] public async Task BlockAfterCaptureAlsoPreventsDelivery()
    {
        renderer.Before=()=>Change(async db=>{var u=await db.Users.SingleAsync(u=>u.Id==actor);u.LockoutEnabled=true;u.LockoutEnd=DateTimeOffset.UtcNow.AddHours(1);}).GetAwaiter().GetResult(); await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>service.ExportAsync(principal,Request(IqcPdfKind.RESULT))); Assert.Equal(0,Count());
    }
    [Fact] public async Task EveryStoredFieldIsPreservedWithoutRecalculatingRejectedState()
    {
        var t=Text(await service.ExportAsync(principal,Request(IqcPdfKind.RESULT)));
        foreach(var s in new[]{result.ToString(),"01/10/2026 09:00:00","FACS CANTO II QA","CD4","Nivel 1","10.123456789012346","Media diana guardada: 10; DE diana guardada: 1","Estado guardado: REJECTED","REGLA-GUARDADA-QA","RESULTADO-PRINCIPAL-QA","Z-score no almacenado y no calculado","Unidad no guardada"}) Assert.Contains(s,t);
        Assert.DoesNotContain("SEGUNDO-QA",t); Assert.DoesNotContain("OTRO-RESULTADO-PRIVADO-QA",t); Assert.DoesNotContain("CONFORME",t);
    }
    [Fact] public async Task ExactSeriesDoesNotMixOtherLevelsAnalytesEquipmentOrCase()
    {
        var t=Text(await service.ExportAsync(principal,Request(IqcPdfKind.SERIES))); Assert.Contains("Registros: 3",t);
        foreach(var s in new[]{"RESULTADO-PRINCIPAL-QA","SEGUNDO-QA","TERCERO-QA"}) Assert.Contains(s,t);
        foreach(var s in new[]{"OTRO-RESULTADO-PRIVADO-QA","OTRO-ANALITO-PRIVADO-QA","OTRO-NIVEL-PRIVADO-QA","OTRA-CAPITALIZACION-QA"}) Assert.DoesNotContain(s,t);
        t=Text(await service.ExportAsync(principal,new(IqcPdfKind.SERIES,Equipment:"FACS CANTO II QA ",Analyte:"CD4",Level:"Nivel 1"))); Assert.Contains("Registros: 0",t);
    }
    [Fact] public async Task DifferentTargetsAreKeptPerRowNeverReplacedByLatest()
    {
        var t=Text(await service.ExportAsync(principal,Request(IqcPdfKind.SERIES))); Assert.Contains("Dianas diferentes",t); Assert.Contains("Media diana guardada: 10; DE diana guardada: 1",t); Assert.Contains("Media diana guardada: 11; DE diana guardada: 0",t); Assert.Contains("Media diana guardada: 10; DE diana guardada: -2",t);
    }
    [Fact] public async Task InvalidSdAndUnknownStatusAreNotTurnedIntoConformingZeroZ()
    {
        await Change(async db=>(await db.IQCResults.SingleAsync(r=>r.Id==second)).Status=(IQCStatus)79);
        var t=Text(await service.ExportAsync(principal,new(IqcPdfKind.RESULT,second))); Assert.Contains("Estado guardado: 79",t); Assert.Contains("DE no positiva o no finita",t); Assert.Contains("no se inventa Z-score cero",t); Assert.DoesNotContain("Estado guardado: OK",t);
    }
    [Fact] public async Task HistoryIncludesAllSeriesButNoOtherModuleOrIdentityContent()
    {
        var t=Text(await service.ExportAsync(principal,Request(IqcPdfKind.HISTORY))); Assert.Contains("Registros: 7",t); Assert.Contains("OTRO-RESULTADO-PRIVADO-QA",t); Assert.Contains("OTRA-CAPITALIZACION-QA",t); Assert.Contains("El modelo IQC no guarda unidad",t); Assert.Contains("no se reconstruyen",t,StringComparison.OrdinalIgnoreCase); Assert.DoesNotContain("PasswordHash",t);
    }
    [Fact] public async Task EmptySeriesAndHistoryAndMissingDatesAreExplicit()
    {
        var t=Text(await service.ExportAsync(principal,new(IqcPdfKind.RESULT,other))); Assert.Contains("No consta (fecha sin informar)",t); Assert.Contains("Regla guardada: No consta",t); Assert.DoesNotContain("01/01/0001",t);
        t=Text(await service.ExportAsync(principal,new(IqcPdfKind.SERIES,Equipment:"No existe",Analyte:"CD4",Level:"Nivel 1"))); Assert.Contains("Registros: 0",t); Assert.Contains("No constan resultados IQC",t);
        await Change(async db=>db.IQCResults.RemoveRange(await db.IQCResults.ToListAsync())); Assert.Contains("No constan resultados IQC",Text(await service.ExportAsync(principal,Request(IqcPdfKind.HISTORY))));
    }
    [Fact] public async Task InvalidScopesAndDeletedOrMissingIdsDoNotRender()
    {
        foreach(var q in new[]{new IqcPdfRequest((IqcPdfKind)99),new(IqcPdfKind.RESULT),new(IqcPdfKind.RESULT,Guid.Empty),new(IqcPdfKind.RESULT,result,Equipment:"ignored"),new(IqcPdfKind.HISTORY,result),new(IqcPdfKind.HISTORY,Equipment:"ignored"),new(IqcPdfKind.SERIES,Equipment:"QA",Analyte:"CD4"),new(IqcPdfKind.SERIES,result,"QA","CD4","N"),new(IqcPdfKind.SERIES,Equipment:new string('a',301),Analyte:"CD4",Level:"N"),new(IqcPdfKind.RESULT,Guid.NewGuid())}) await Assert.ThrowsAsync<DocumentWorkflowException>(()=>service.ExportAsync(principal,q));
        await Change(async db=>db.IQCResults.Remove(await db.IQCResults.SingleAsync(r=>r.Id==result))); await Assert.ThrowsAsync<DocumentWorkflowException>(()=>service.ExportAsync(principal,Request(IqcPdfKind.RESULT))); Assert.Equal(0,renderer.Calls);
    }
    [Fact] public async Task OrderingIsStableForEqualTimestampsAndHistoryDiffersFromSeries()
    {
        await Change(async db=>{foreach(var r in await db.IQCResults.Where(r=>r.Id==result||r.Id==second||r.Id==third).ToListAsync())r.Date=new(2026,10,1,9,0,0);});
        var r=await service.ExportAsync(principal,Request(IqcPdfKind.SERIES)); var labels=r.Report.Sections[0].Fields.Where(f=>f.Label.StartsWith("Resultado IQC ·")).Select(f=>f.Label).ToList(); Assert.Equal(new[]{result,second,third}.OrderBy(x=>x).Select(id=>"Resultado IQC · "+id),labels);
    }
    [Fact] public async Task MoreThanFiveHundredControlsAreNotTruncated()
    {
        await Change(db=>{for(var i=0;i<502;i++)db.IQCResults.Add(Row(Guid.NewGuid(),new(2026,10,1),"FILA-IQC-QA-"+i,10,10,1,IQCStatus.OK));return Task.CompletedTask;});
        var t=Text(await service.ExportAsync(principal,Request(IqcPdfKind.SERIES))); Assert.Contains("Registros: 505",t); Assert.Contains("FILA-IQC-QA-501",t);
    }
    [Fact] public async Task LongUnicodeCommentsArePreservedAndPaginate()
    {
        await Change(async db=>(await db.IQCResults.SingleAsync(r=>r.Id==result)).Comments=string.Join("\n",Enumerable.Repeat("Verificación del control citométrico, lectura y revisión del simulacro.",70))+"\nFIN-COMENTARIO-IQC-QA");
        var r=await service.ExportAsync(principal,Request(IqcPdfKind.RESULT)); Assert.Contains("FIN-COMENTARIO-IQC-QA",Text(r)); using var stream=new MemoryStream(r.Bytes); using var pdf=PdfReader.Open(stream,PdfDocumentOpenMode.Import); Assert.True(pdf.PageCount>2);
    }
    [Fact] public async Task LaterEditDoesNotReplaceCapturedStoredState()
    {
        renderer.Before=()=>Change(async db=>{var r=await db.IQCResults.SingleAsync(r=>r.Id==result);r.Status=IQCStatus.OK;r.Comments="CAMBIO-POSTERIOR-QA";}).GetAwaiter().GetResult(); var t=Text(await service.ExportAsync(principal,Request(IqcPdfKind.RESULT))); Assert.Contains("Estado guardado: REJECTED",t); Assert.Contains("RESULTADO-PRINCIPAL-QA",t); Assert.DoesNotContain("CAMBIO-POSTERIOR-QA",t);
    }
    [Fact] public async Task VisualRecalculationOnReaderCopiesCannotBeSavedWithNewControl()
    {
        await using(var db=Db())
        {
            var loaded=await IqcStoredResultReader.LoadAsync(db); Assert.Empty(db.ChangeTracker.Entries<IQCResult>());
            foreach(var r in loaded){r.Status=IQCStatus.OK;r.WestgardRule=null;}
            db.IQCResults.Add(Row(Guid.NewGuid(),new(2026,10,4),"NUEVO-CONTROL-QA",10,10,1,IQCStatus.OK)); await db.SaveChangesAsync();
            var reloaded=await IqcStoredResultReader.LoadAsync(db); Assert.NotSame(loaded.Single(r=>r.Id==result),reloaded.Single(r=>r.Id==result));
        }
        await using var checkDb=Db(); var stored=await checkDb.IQCResults.AsNoTracking().SingleAsync(r=>r.Id==result); Assert.Equal(IQCStatus.REJECTED,stored.Status); Assert.Equal("REGLA-GUARDADA-QA",stored.WestgardRule);
    }
    private IqcPdfRequest Request(IqcPdfKind kind)=>kind switch{IqcPdfKind.HISTORY=>new(kind),IqcPdfKind.SERIES=>new(kind,Equipment:"FACS CANTO II QA",Analyte:"CD4",Level:"Nivel 1"),_=>new(kind,result)};
    private static ClaimsPrincipal Principal(Guid id)=>new(new ClaimsIdentity(new[]{new Claim(ClaimTypes.NameIdentifier,id.ToString()),new Claim(ClaimTypes.Name,"QA")},"QA"));
    private static string Text(IqcPdfResult r)=>string.Join("\n",r.Report.Sections.SelectMany(s=>s.Fields).Select(f=>f.Label+"\n"+f.Value));
    private QmsDbContext Db()=>new(options,keys);
    private int Count(){using var db=Db();return db.AuditLogs.Count();}
    private async Task Change(Func<QmsDbContext,Task> f){await using var db=Db();await f(db);await db.SaveChangesAsync();}
    private string BusinessHash()
    {
        using var cmd=connection.CreateCommand();cmd.CommandText="SELECT name FROM sqlite_master WHERE type='table' AND name NOT LIKE 'sqlite_%' AND name NOT IN ('AuditLogs','AuditChainLinks') ORDER BY name";var names=new List<string>();using(var r=cmd.ExecuteReader())while(r.Read())names.Add(r.GetString(0));var b=new StringBuilder();
        foreach(var n in names){cmd.CommandText="SELECT * FROM \""+n.Replace("\"","\"\"")+"\"";var rows=new List<string>();using var r=cmd.ExecuteReader();while(r.Read()){var v=new object[r.FieldCount];r.GetValues(v);rows.Add(JsonSerializer.Serialize(v));}b.Append(n).AppendJoin("\n",rows.OrderBy(x=>x,StringComparer.Ordinal));}return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(b.ToString())));
    }
    private sealed class Keys:IAuditIntegrityKeyProvider{public bool Fail;public byte[] PrimaryKey=>Fail?throw new InvalidOperationException("QA audit failure"):Enumerable.Repeat((byte)79,32).ToArray();public IReadOnlyList<byte[]> VerificationKeys=>new[]{PrimaryKey};}
    private sealed class Factory(DbContextOptions<QmsDbContext> options,Keys keys):IDbContextFactory<QmsDbContext>{public QmsDbContext CreateDbContext()=>new(options,keys);}
    private sealed class Renderer:IIqcPdfRenderer{public Action? Before;public int Calls;public byte[] Render(ControlledRecordReport report){Calls++;Before?.Invoke();return new ControlledRecordPdfService().Create(report);}}
    public void Dispose(){users.Dispose();identity.Dispose();connection.Dispose();}
}

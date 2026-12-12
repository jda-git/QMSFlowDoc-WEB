using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using PdfSharp.Drawing;
using QMSFlowDoc.Application.Services.Documents;
using QMSFlowDoc.Domain.Entities;
using QMSFlowDoc.Domain.Identity;
using QMSFlowDoc.Web.Services;

namespace QMSFlowDoc.Tests.Compliance;

internal static class MiniLisFixture
{
    internal sealed class TextReader : IMiniLisPdfTextReader { public string Read(byte[] bytes)=>Encoding.UTF8.GetString(bytes); }
    public const string SampleSecret="SOURCE-SECRET-SAMPLE";
    public const string ActorSecret="source-secret-actor@invalid.test";
    public const string ContextSecret="NHC SOURCE-SECRET-CLINICAL";
    public static string Summary=>"""
        TAT-TOTAL — TAT total
        Sin casos completados · 2 casos abiertos
        TAT-ADQ — TAT adquisición
        Mediana 1 h · P90 1 h (1 completados) · 1 casos abiertos
        TAT-ANA — TAT analítico
        Sin casos completados · 1 casos abiertos
        PCT-RECHAZO — rechazos
        0% (0/2)
        PCT-SALVEDAD — salvedades
        50% (1/2)
        PCT-INCIDENCIA — incidencia
        50% (1/2)
        PCT-FUERA-PLAZO — fuera plazo
        Sin datos
        ACT-PANEL — paneles
        Total: 3
        ACT-MUESTRA — muestras
        Total: 2
        ACT-PETICIONARIO — servicios
        Total: 2
        PCT-REAPERTURA — reaperturas
        Sin datos
        """;
    public static MiniLisUpload[] Make(Action<Dictionary<string,string>>? edit=null,bool realPdf=false,string period="01/10/2026 — 15/10/2026")
    {
        var contents=MiniLisPackageParser.ExpectedFiles.Where(n=>n!="00_INDICE.pdf").ToDictionary(n=>n,n=>"Periodo: "+period+"\nDocumento de prueba sin datos asistenciales");
        contents["02_INDICADORES.pdf"]="Periodo: "+period+"\n"+Summary;
        contents["09_USUARIOS.pdf"]="Estado actual: "+ActorSecret;
        contents["03_RECEPCION.pdf"]+="\n"+SampleSecret;
        contents["06_PANELES.pdf"]+="\nPanel de prueba — Borrador";
        contents["04_TRAZABILIDAD.csv"]="NMuestra;RecibidaUtc;RegistradaUtc;AdquiridaUtc;ValidadaUtc;Paneles;RegistradoPor;AdquiridoPor;ValidadoPor;Diferido\n"+
            $"{SampleSecret}-1;2026-10-05T08:00:00.0000000;2026-10-05T08:00:00.0000000;2026-10-05T09:00:00.0000000;;Panel1|Panel2;{ActorSecret};{ActorSecret};;NO\n"+
            $"{SampleSecret}-2;2026-10-05T08:00:00Z;2026-10-05T08:00:00Z;;;Panel1;{ActorSecret};;;NO\n";
        contents["07_ACCESOS.csv"]=$"TimestampUtc;Usuario;Entidad;EntidadId;Accion;Contexto\n2026-10-05T08:00:00Z;{ActorSecret};Patient;17;Search;\"{ContextSecret}; datos\nsegunda línea con \"\"comillas\"\"\"\n";
        edit?.Invoke(contents);
        byte[] Encode(string name,string text)
        {
            if(!realPdf||!name.EndsWith(".pdf"))return Encoding.UTF8.GetBytes(text);
            using var doc=new PdfSharp.Pdf.PdfDocument();var page=doc.AddPage();using(var g=XGraphics.FromPdfPage(page)){var font=new XFont("Arial",9);var y=35d;foreach(var line in text.Split('\n')){g.DrawString(line.TrimEnd('\r'),font,XBrushes.Black,35,y);y+=13;}}
            using var ms=new MemoryStream();doc.Save(ms);return ms.ToArray();
        }
        var files=contents.ToDictionary(k=>k.Key,k=>Encode(k.Key,k.Value));
        var index="PAQUETE DE EVIDENCIAS\nPeriodo: "+period+"\nGenerado: 30/10/2026 13:00 hora local · 30/10/2026 12:00 UTC\nVersión de la aplicación: 4.9.1.0\nIdentificadores incluidos: No\n"+
            string.Join("\n",files.OrderBy(k=>k.Key).Select(k=>k.Key+" "+Convert.ToHexString(SHA256.HashData(k.Value))));
        files["00_INDICE.pdf"]=Encode("00_INDICE.pdf",index);
        return MiniLisPackageParser.ExpectedFiles.Select(n=>new MiniLisUpload(n,files[n])).ToArray();
    }
    public static MiniLisPackageParser Parser()=>new(new TextReader());
}

public sealed class MiniLisParserTests
{
    [Fact]public void ArbitraryIntervalMetricsAndAggregatesNeverExposeSourceIdentities()
    {
        var result=MiniLisFixture.Parser().Inspect(MiniLisFixture.Make(period:"30/09/2026 — 31/10/2026"));
        Assert.Equal(new DateTime(2026,9,30),result.From);Assert.Equal(new DateTime(2026,10,31),result.To);Assert.Equal(11,result.Files.Count);Assert.Equal(10,result.Files.Count(f=>f.ListedHashMatches));Assert.Equal(11,result.Metrics.Count);
        Assert.Equal(2,result.Trace.Rows);Assert.Equal(2,result.Trace.UniqueSamples);Assert.Equal(1,result.Trace.Acquired);Assert.Equal(0,result.Trace.Validated);Assert.Equal(3,result.Trace.PanelLinks);Assert.Equal(1,result.Access.Rows);Assert.Equal(1,result.Access.ClinicalMarkerContexts);
        var rate=result.Metrics.Single(m=>m.Code=="PCT-SALVEDAD");Assert.Equal(50m,rate.Value);Assert.Equal(1,rate.Numerator);Assert.Equal(2,rate.Denominator);
        Assert.Contains(result.Issues,i=>i.Code=="NO_RAW_CUSTODY");Assert.Contains(result.Issues,i=>i.Code=="CLINICAL_MARKERS");Assert.Contains(result.Issues,i=>i.Code=="UTC_HEADING_ONLY");
        var json=JsonSerializer.Serialize(result);foreach(var secret in new[]{MiniLisFixture.SampleSecret,MiniLisFixture.ActorSecret,MiniLisFixture.ContextSecret,"Patient","segunda línea"})Assert.DoesNotContain(secret,json);
    }
    [Fact]public void PdfPigReadsGeneratedPdfRatherThanDependingOnPlainTextFixture()
    {
        var result=new MiniLisPackageParser(new MiniLisPdfTextReader()).Inspect(MiniLisFixture.Make(realPdf:true));Assert.Equal(2,result.Trace.Rows);Assert.Equal(11,result.Metrics.Count);Assert.Equal(1m,result.Metrics.Single(m=>m.Code=="TAT-ADQ").MedianHours);
    }
    [Theory][InlineData("../00_INDICE.pdf")][InlineData("C:\\00_INDICE.pdf")][InlineData("00_INDICE.pdf.exe")][InlineData("README.pdf")][InlineData("00_INDICE (1).pdf/other")]
    public void UnknownOrPathNamesRejected(string name)=>Assert.Throws<DocumentWorkflowException>(()=>MiniLisPackageParser.CanonicalName(name));
    [Fact]public void LocalDownloadSuffixDoesNotChangeCanonicalIdentityOrFingerprint()
    {
        var files=MiniLisFixture.Make();var first=MiniLisFixture.Parser().Inspect(files);var renamed=files.Select(f=>f with{Name=f.Name.Replace(".pdf"," (1).pdf").Replace(".csv"," (2).csv")}).ToArray();Assert.Equal(first.PackageFingerprint,MiniLisFixture.Parser().Inspect(renamed).PackageFingerprint);
    }
    [Theory][InlineData(0)][InlineData(1)][InlineData(2)][InlineData(3)]
    public void CountDuplicatesEmptyAndOversizeRejected(int issue)
    {
        var files=MiniLisFixture.Make();files=issue switch{0=>files[..^1],1=>files.Select((f,i)=>i==1?f with{Name="00_INDICE (1).pdf"}:f).ToArray(),2=>files.Select((f,i)=>i==1?f with{Bytes=Array.Empty<byte>()}:f).ToArray(),_=>files.Select((f,i)=>i==1?f with{Bytes=new byte[MiniLisPackageParser.MaxFileBytes+1]}:f).ToArray()};Assert.Throws<DocumentWorkflowException>(()=>MiniLisFixture.Parser().Inspect(files));
    }
    [Fact]public void MixedPackageHashesRejectWithoutEchoingCsvContent()
    {
        var files=MiniLisFixture.Make();files[4]=files[4] with{Bytes=Encoding.UTF8.GetBytes(MiniLisFixture.ContextSecret)};var ex=Assert.Throws<DocumentWorkflowException>(()=>MiniLisFixture.Parser().Inspect(files));Assert.Contains("huella",ex.Message);Assert.DoesNotContain("SECRET",ex.Message);
    }
    [Theory][InlineData(0)][InlineData(1)][InlineData(2)]
    public void WrongVersionManifestOrPeriodRejected(int issue)
    {
        var files=MiniLisFixture.Make();var text=Encoding.UTF8.GetString(files[0].Bytes);text=issue switch{0=>text.Replace("4.9.1.0","4.9.2.0"),1=>text.Replace("01_ACTIVIDAD.pdf","99_OTRO.pdf"),_=>text.Replace("01/10/2026 — 15/10/2026","15/10/2026 — 01/10/2026")};files[0]=files[0] with{Bytes=Encoding.UTF8.GetBytes(text)};Assert.Throws<DocumentWorkflowException>(()=>MiniLisFixture.Parser().Inspect(files));
    }
    [Theory][InlineData(false)][InlineData(true)]public void VersionMustBeExactAndUnambiguous(bool duplicate)
    {
        var files=MiniLisFixture.Make();var index=Encoding.UTF8.GetString(files[0].Bytes);index=duplicate?index+"\nVersión de la aplicación: 4.9.2.0":index.Replace("4.9.1.0","4.9.1.0.1");files[0]=files[0] with{Bytes=Encoding.UTF8.GetBytes(index)};Assert.Throws<DocumentWorkflowException>(()=>MiniLisFixture.Parser().Inspect(files));
    }
    [Fact]public void ContradictoryFilePeriodRejectedEvenWhenManifestMatches()
    {
        var files=MiniLisFixture.Make(f=>f["01_ACTIVIDAD.pdf"]=f["01_ACTIVIDAD.pdf"].Replace("15/10/2026","16/10/2026"));Assert.Throws<DocumentWorkflowException>(()=>MiniLisFixture.Parser().Inspect(files));
    }
    [Theory][InlineData(0)][InlineData(1)][InlineData(2)][InlineData(3)][InlineData(4)]
    public void InvalidMetricPopulationOrRoundingCannotLookValid(int issue)
    {
        var files=MiniLisFixture.Make(f=>f["02_INDICADORES.pdf"]=issue switch{0=>f["02_INDICADORES.pdf"].Replace("50% (1/2)","50% (3/2)"),1=>f["02_INDICADORES.pdf"].Replace("50% (1/2)","10% (1/2)"),2=>f["02_INDICADORES.pdf"].Replace("Mediana 1 h · P90 1 h","Mediana 2 h · P90 1 h"),3=>f["02_INDICADORES.pdf"]+"\nPCT-RECHAZO 0% (0/2)",_=>f["02_INDICADORES.pdf"].Replace("PCT-RECHAZO","DESCONOCIDO")});Assert.Throws<DocumentWorkflowException>(()=>MiniLisFixture.Parser().Inspect(files));
    }
    [Fact]public void MissingDataZeroAndNoDenominatorAreDifferentStates()
    {
        var result=MiniLisFixture.Parser().Inspect(MiniLisFixture.Make(f=>f["02_INDICADORES.pdf"]=f["02_INDICADORES.pdf"].Replace("50% (1/2)","0% (0/0)")));
        Assert.Equal(MiniLisValueState.NO_DATA,result.Metrics.Single(m=>m.Code=="PCT-FUERA-PLAZO").State);Assert.Equal(MiniLisValueState.NO_COMPLETED,result.Metrics[0].State);Assert.Null(result.Metrics[0].MedianHours);
        Assert.Equal(0m,result.Metrics.Single(m=>m.Code=="PCT-RECHAZO").Value);var empty=result.Metrics.Single(m=>m.Code=="PCT-SALVEDAD");Assert.Null(empty.Value);Assert.Equal(MiniLisValueState.ZERO_DENOMINATOR,empty.State);
    }
    [Theory][InlineData(false)][InlineData(true)]public void FractionalActivityAndNonzeroRateWithoutDenominatorRejected(bool rate)
    {
        var files=MiniLisFixture.Make(f=>f["02_INDICADORES.pdf"]=rate?f["02_INDICADORES.pdf"].Replace("50% (1/2)","99% (0/0)"):f["02_INDICADORES.pdf"].Replace("Total: 3","Total: 3.5"));Assert.Throws<DocumentWorkflowException>(()=>MiniLisFixture.Parser().Inspect(files));
    }
    [Theory][InlineData(0)][InlineData(1)][InlineData(2)][InlineData(3)]
    public void CsvHeaderDuplicateKeyMalformedOrInvalidDateRejectedWithoutSourceLeaks(int issue)
    {
        var files=MiniLisFixture.Make(f=>{if(issue==0)f["04_TRAZABILIDAD.csv"]=f["04_TRAZABILIDAD.csv"].Replace("NMuestra;","Nombre;");if(issue==1)f["04_TRAZABILIDAD.csv"]=f["04_TRAZABILIDAD.csv"].Replace(MiniLisFixture.SampleSecret+"-2",MiniLisFixture.SampleSecret+"-1");if(issue==2)f["07_ACCESOS.csv"]+="\n\"SOURCE-SECRET-ERROR";if(issue==3)f["04_TRAZABILIDAD.csv"]=f["04_TRAZABILIDAD.csv"].Replace("2026-10-05T09:00:00.0000000","not-a-date");});
        var ex=Assert.Throws<DocumentWorkflowException>(()=>MiniLisFixture.Parser().Inspect(files));Assert.DoesNotContain("SOURCE-SECRET",ex.Message);
    }
    [Fact]public void LowercaseClinicalMarkersAndBlankContextsDoNotCertifyAnonymity()
    {
        var result=MiniLisFixture.Parser().Inspect(MiniLisFixture.Make(f=>f["07_ACCESOS.csv"]=f["07_ACCESOS.csv"].Replace("NHC","nhc")));Assert.Equal(1,result.Access.ClinicalMarkerContexts);
        result=MiniLisFixture.Parser().Inspect(MiniLisFixture.Make(f=>f["07_ACCESOS.csv"]="TimestampUtc;Usuario;Entidad;EntidadId;Accion;Contexto\n2026-10-05T08:00:00Z;;;;;\n"));Assert.Equal(0,result.Access.NonemptyContexts);Assert.Contains(result.Issues,i=>i.Code=="NO_RAW_CUSTODY");
    }
    [Fact]public void TemporalAndCountDifferencesRemainVisibleWithoutRewritingNumbers()
    {
        var result=MiniLisFixture.Parser().Inspect(MiniLisFixture.Make(f=>{f["04_TRAZABILIDAD.csv"]=f["04_TRAZABILIDAD.csv"].Replace("2026-10-05T09:00:00.0000000","2026-10-05T07:00:00.0000000");f["02_INDICADORES.pdf"]=f["02_INDICADORES.pdf"].Replace("Total: 3","Total: 4");}));Assert.Equal(1,result.Trace.TemporalOrderIssues);Assert.Contains(result.Issues,i=>i.Code=="OBSERVED_COUNTS_DIFFER");Assert.Equal(4m,result.Metrics.Single(m=>m.Code=="ACT-PANEL").Value);
    }
    [Fact]public void InvalidPdfRejectedWithoutTechnicalDetails()=>Assert.Throws<DocumentWorkflowException>(()=>new MiniLisPdfTextReader().Read("not a PDF"u8.ToArray()));
}

public sealed partial class CapaPlanTests
{
    private MiniLisPackageService MiniLis(TimeProvider? time=null)=>new(new Factory(options,keys),users,MiniLisFixture.Parser(),time??new Clock(),keys,renderer);
    private async Task<MiniLisPreview> MiniPreview(MiniLisPackageService s,MiniLisUpload[]? files=null)=>await s.InspectAsync(principal,files??MiniLisFixture.Make());
    private async Task MiniSave(MiniLisPackageService s,MiniLisPreview p)=>await s.SaveAsync(principal,p.TicketId,p.ViewFingerprint,Password,"Recibo agregado QA; sin custodia ni importación de originales");
    [Fact]public async Task MiniLisEmptyReadHasNoBusinessOrAuditSideEffects(){var v=await MiniLis().ReadAsync(principal);Assert.Empty(v.Receipts);using var db=Db();Assert.Empty(db.AuditLogs);Assert.Empty(db.MiniLisPackageReceipts);}
    [Fact]public async Task MiniLisPrivatePreviewNeverStoresUploadRowsAndReceiptIsImmutable()
    {
        var s=MiniLis();var p=await MiniPreview(s);using(var db=Db())Assert.Empty(db.MiniLisPackageReceipts);await MiniSave(s,p);var e=Assert.Single((await s.ReadAsync(principal)).Receipts);
        Assert.Equal(p.Package.PackageFingerprint,e.PackageFingerprint);Assert.Equal(new DateTime(2026,10,1),e.From);Assert.Equal(new DateTime(2026,10,15),e.To);
        using var after=Db();Assert.Empty(after.QualityIndicators);Assert.Empty(after.CapaPlanEntries);Assert.Equal(CAPAStatus.OPEN,(await after.CapaActions.SingleAsync()).Status);
        foreach(var secret in new[]{MiniLisFixture.SampleSecret,MiniLisFixture.ActorSecret,MiniLisFixture.ContextSecret}){Assert.DoesNotContain(secret,e.PackageJson);Assert.DoesNotContain(secret,string.Join("\n",after.AuditLogs.Select(a=>a.Reason)));}
    }
    [Fact]public async Task MiniLisCallerCannotReplaceServerSidePreviewWithForgedMetrics()
    {
        var s=MiniLis();var p=await MiniPreview(s);((IList<MiniLisMetric>)p.Package.Metrics)[0]=p.Package.Metrics[0] with{Value=999,MedianHours=999};await MiniSave(s,p);var data=MiniLisPackageService.Package((await s.ReadAsync(principal)).Receipts[0]);Assert.Null(data.Metrics[0].Value);Assert.Equal(MiniLisValueState.NO_COMPLETED,data.Metrics[0].State);
    }
    [Fact]public async Task MiniLisDuplicateCannotBeSavedTwiceButOverlappingDifferentExportsStaySeparate()
    {
        var s=MiniLis();var first=await MiniPreview(s);await MiniSave(s,first);var duplicate=await MiniPreview(s);Assert.True(duplicate.DuplicateKnown);await Assert.ThrowsAsync<DocumentWorkflowException>(()=>MiniSave(s,duplicate));
        var other=await MiniPreview(s,MiniLisFixture.Make(f=>f["09_USUARIOS.pdf"]+="\nOtro instante de exportación de prueba"));Assert.Single(other.OverlappingReceipts);await MiniSave(s,other);Assert.Equal(2,(await s.ReadAsync(principal)).Receipts.Count);
    }
    private sealed class MiniLisClock : TimeProvider { public DateTimeOffset Current=new(2026,10,30,12,0,0,TimeSpan.Zero);public override DateTimeOffset GetUtcNow()=>Current; }
    [Fact]public async Task MiniLisExpiredClearedAndReplacedTicketsCannotBeUsed()
    {
        var time=new MiniLisClock();var s=MiniLis(time);var p=await MiniPreview(s);time.Current=time.Current.AddMinutes(15);await Assert.ThrowsAsync<DocumentWorkflowException>(()=>MiniSave(s,p));
        p=await MiniPreview(s);s.ClearPreview();await Assert.ThrowsAsync<DocumentWorkflowException>(()=>MiniSave(s,p));p=await MiniPreview(s);await MiniPreview(s);await Assert.ThrowsAsync<DocumentWorkflowException>(()=>MiniSave(s,p));
    }
    [Fact]public async Task MiniLisTicketExpiresDuringPdfAndCannotBeDelivered()
    {
        var time=new MiniLisClock();var s=MiniLis(time);var p=await MiniPreview(s);renderer.Before=()=>time.Current=time.Current.AddMinutes(15);await Assert.ThrowsAsync<DocumentWorkflowException>(()=>s.ExportAsync(principal,p.ViewFingerprint,ticketId:p.TicketId));using var db=Db();Assert.Empty(db.AuditLogs.Where(a=>a.Action=="EXPORT_MINILIS_TECHNICAL_RECEIPT_PDF"));
    }
    [Fact]public async Task MiniLisClearOrFailedInspectionRemovesOldPreview()
    {
        var s=MiniLis();var p=await MiniPreview(s);await Assert.ThrowsAsync<DocumentWorkflowException>(()=>s.InspectAsync(principal,MiniLisFixture.Make()[..^1]));await Assert.ThrowsAsync<DocumentWorkflowException>(()=>MiniSave(s,p));
    }
    [Fact]public async Task MiniLisTicketCannotCrossActiveUserAccounts()
    {
        var s=MiniLis();var p=await MiniPreview(s);var other=Guid.NewGuid();Assert.True((await users.CreateAsync(new ApplicationUser{Id=other,UserName="qa-"+other,IsActive=true},Password)).Succeeded);
        await Change(db=>{db.UserRoles.Add(new(){UserId=other,RoleId=role});return Task.CompletedTask;});var q=new ClaimsPrincipal(new ClaimsIdentity(new[]{new Claim(ClaimTypes.NameIdentifier,other.ToString())},"QA"));
        await Assert.ThrowsAsync<DocumentWorkflowException>(()=>s.SaveAsync(q,p.TicketId,p.ViewFingerprint,Password,"QA"));
    }
    [Fact]public async Task MiniLisWrongPasswordAndAuditFailureCannotLeaveReceipt()
    {
        var s=MiniLis();var p=await MiniPreview(s);await Assert.ThrowsAsync<DocumentWorkflowException>(()=>s.SaveAsync(principal,p.TicketId,p.ViewFingerprint,"wrong","QA"));keys.FailSigning=true;await Assert.ThrowsAnyAsync<Exception>(()=>MiniSave(s,p));keys.FailSigning=false;using var db=Db();Assert.Empty(db.MiniLisPackageReceipts);
    }
    [Theory][InlineData("Quality")][InlineData("Documents")]
    public async Task MiniLisRequiresCurrentReadPermissionsAndAuthentication(string section)
    {
        await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>MiniLis().ReadAsync(new ClaimsPrincipal()));await Change(async db=>(await db.RolePermissions.SingleAsync(p=>p.Section==section)).CanRead=false);await Assert.ThrowsAsync<DocumentWorkflowException>(()=>MiniLis().ReadAsync(principal));
    }
    [Fact]public async Task MiniLisReadOnlyCanSeeHistoryButCannotProcessOrSave()
    {
        var s=MiniLis();var p=await MiniPreview(s);await Change(async db=>(await db.RolePermissions.SingleAsync(p=>p.Section=="Quality")).CanEdit=false);Assert.False((await s.ReadAsync(principal)).CanInspect);await Assert.ThrowsAsync<DocumentWorkflowException>(()=>s.InspectAsync(principal,MiniLisFixture.Make()));await Assert.ThrowsAsync<DocumentWorkflowException>(()=>MiniSave(s,p));
    }
    [Theory][InlineData(false)][InlineData(true)]public async Task MiniLisOrmReceiptCannotModifyOrDelete(bool delete)
    {
        var s=MiniLis();await MiniSave(s,await MiniPreview(s));using var db=Db();var e=await db.MiniLisPackageReceipts.SingleAsync();if(delete)db.Remove(e);else e.Reason="altered";await Assert.ThrowsAsync<InvalidOperationException>(()=>db.SaveChangesAsync());
    }
    [Theory][InlineData(0)][InlineData(1)][InlineData(2)]public async Task MiniLisSqlTamperOrDeletionDetected(int issue)
    {
        var s=MiniLis();await MiniSave(s,await MiniPreview(s));using(var cmd=connection.CreateCommand()){cmd.CommandText=issue switch{0=>"UPDATE MiniLisPackageReceipts SET PackageJson='{}'",1=>"UPDATE MiniLisPackageReceipts SET PackageFingerprint='changed'",_=>"DELETE FROM MiniLisPackageReceipts"};cmd.ExecuteNonQuery();}await Assert.ThrowsAnyAsync<Exception>(()=>s.ReadAsync(principal));
    }
    [Fact]public async Task MiniLisNewReceiptInvalidatesOldViewBeforeSave()
    {
        var first=MiniLis();var p=await MiniPreview(first);var second=MiniLis();await MiniSave(second,await MiniPreview(second,MiniLisFixture.Make(f=>f["09_USUARIOS.pdf"]+="\nDifferent export")));await Assert.ThrowsAsync<DbUpdateConcurrencyException>(()=>MiniSave(first,p));
    }
    [Theory][InlineData("Quality")][InlineData("Documents")]
    public async Task MiniLisPrintRevocationDuringRenderBlocksDelivery(string section)
    {
        var s=MiniLis();var p=await MiniPreview(s);renderer.Before=()=>Change(async db=>(await db.RolePermissions.SingleAsync(p=>p.Section==section)).CanPrint=false).GetAwaiter().GetResult();await Assert.ThrowsAsync<DocumentWorkflowException>(()=>s.ExportAsync(principal,p.ViewFingerprint,ticketId:p.TicketId));
    }
    [Fact]public async Task MiniLisHistoryOrTicketChangeDuringRenderBlocksDelivery()
    {
        var s=MiniLis();var p=await MiniPreview(s);renderer.Before=s.ClearPreview;await Assert.ThrowsAsync<DocumentWorkflowException>(()=>s.ExportAsync(principal,p.ViewFingerprint,ticketId:p.TicketId));
        renderer.Before=null;p=await MiniPreview(s);
        // Independent service must own its own ticket, as in another circuit.
        var other=MiniLis();renderer.Before=()=>MiniSave(other,MiniPreview(other).GetAwaiter().GetResult()).GetAwaiter().GetResult();await Assert.ThrowsAsync<DbUpdateConcurrencyException>(()=>s.ExportAsync(principal,p.ViewFingerprint,ticketId:p.TicketId));
    }
    [Fact]public async Task MiniLisAuditFailurePreventsPdfDelivery()
    {
        var s=MiniLis();var p=await MiniPreview(s);keys.FailSigning=true;await Assert.ThrowsAnyAsync<Exception>(()=>s.ExportAsync(principal,p.ViewFingerprint,ticketId:p.TicketId));keys.FailSigning=false;using var db=Db();Assert.Empty(db.AuditLogs.Where(a=>a.Action=="EXPORT_MINILIS_TECHNICAL_RECEIPT_PDF"));
    }
    [Fact]public async Task MiniLisPdfAndHtmlShowTypedAggregatesAndNeverSourceIdentities()
    {
        var s=MiniLis();var p=await MiniPreview(s);var preview=await s.ExportAsync(principal,p.ViewFingerprint,ticketId:p.TicketId);await MiniSave(s,p);var v=await s.ReadAsync(principal);var e=Assert.Single(v.Receipts);var pdf=await s.ExportAsync(principal,v.Fingerprint,savedId:e.Id);
        var text=string.Join("\n",pdf.Report.Sections.SelectMany(x=>x.Fields).Select(x=>x.Label+x.Value));foreach(var expected in new[]{"MLIS-REC-1.0","FIJADO","BLOQUEADA","Sin datos","sin completados","SHA-256","01/10/2026","15/10/2026"})Assert.Contains(expected,text,StringComparison.OrdinalIgnoreCase);
        foreach(var secret in new[]{Password,MiniLisFixture.SampleSecret,MiniLisFixture.ActorSecret,MiniLisFixture.ContextSecret})Assert.DoesNotContain(secret,text);Assert.DoesNotContain("\\u00",text);
        using(var db=Db())Assert.Contains(db.AuditLogs,a=>a.Action=="EXPORT_MINILIS_TECHNICAL_RECEIPT_PDF"&&a.Reason!.Contains(Convert.ToHexString(SHA256.HashData(pdf.Bytes))));
        var dir=Environment.GetEnvironmentVariable("QMS_MINILIS_QA_DIR");if(!string.IsNullOrWhiteSpace(dir)){Directory.CreateDirectory(dir);await File.WriteAllBytesAsync(Path.Combine(dir,"minilis-recibo-guardado-qa.pdf"),pdf.Bytes);await File.WriteAllBytesAsync(Path.Combine(dir,"minilis-vista-previa-qa.pdf"),preview.Bytes);}
        var registrations=new ServiceCollection();registrations.AddLogging();registrations.AddSingleton(s);registrations.AddSingleton<AuthenticationStateProvider>(new Authentication(principal));registrations.AddSingleton<IJSRuntime>(new Js());await using var provider=registrations.BuildServiceProvider();await using var html=new HtmlRenderer(provider,provider.GetRequiredService<ILoggerFactory>());
        var body=System.Net.WebUtility.HtmlDecode(await html.Dispatcher.InvokeAsync(async()=>(await html.RenderComponentAsync<QMSFlowDoc.Web.Components.Pages.MiniLisPackagesContent>()).ToHtmlString()));Assert.Contains("recibos",body,StringComparison.OrdinalIgnoreCase);Assert.DoesNotContain("Incidencia:",body);Assert.DoesNotContain(MiniLisFixture.SampleSecret,body);Assert.Single(typeof(QMSFlowDoc.Web.Components.Pages.MiniLisPackages).GetCustomAttributes(typeof(Microsoft.AspNetCore.Authorization.AuthorizeAttribute),true));
    }
}

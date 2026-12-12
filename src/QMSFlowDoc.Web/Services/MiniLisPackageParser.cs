using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.VisualBasic.FileIO;
using QMSFlowDoc.Application.Services.Documents;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace QMSFlowDoc.Web.Services;

public sealed record MiniLisUpload(string Name, byte[] Bytes);
public sealed record MiniLisFile(string Name, int Bytes, string Sha256, bool ListedHashMatches);
public enum MiniLisValueState { DECLARED, NO_DATA, NO_COMPLETED, ZERO_DENOMINATOR }
public sealed record MiniLisMetric(string Code, string Name, string Unit, MiniLisValueState State, decimal? Value=null, int? Numerator=null, int? Denominator=null, decimal? MedianHours=null, decimal? P90Hours=null, int? Completed=null, int? Open=null);
public sealed record MiniLisTraceSummary(int Rows, int UniqueSamples, int Acquired, int Validated, int PanelLinks, int Deferred, int UnzonedTimestamps, int TemporalOrderIssues);
public sealed record MiniLisAccessSummary(int Rows, int NonemptyContexts, int ClinicalMarkerContexts);
public sealed record MiniLisIssue(string Code, string Message);
public sealed record MiniLisPackage(string ParserVersion, string SourceScope, string SourceVersion, DateTime From, DateTime To, DateTime GeneratedUtc, string PackageFingerprint, IReadOnlyList<MiniLisFile> Files, IReadOnlyList<MiniLisMetric> Metrics, MiniLisTraceSummary Trace, MiniLisAccessSummary Access, IReadOnlyList<MiniLisIssue> Issues);

public interface IMiniLisPdfTextReader { string Read(byte[] bytes); }
public sealed class MiniLisPdfTextReader : IMiniLisPdfTextReader
{
    public string Read(byte[] bytes)
    {
        try
        {
            if(!bytes.AsSpan().StartsWith("%PDF-"u8)) throw new DocumentWorkflowException("Fichero PDF no reconocido.");
            using var pdf=PdfDocument.Open(bytes,new ParsingOptions {UseLenientParsing=false,SkipMissingFonts=false,MaxStackDepth=128});
            if(pdf.NumberOfPages is <1 or >20) throw new DocumentWorkflowException("PDF fuera del límite de 1 a 20 páginas por fichero.");
            var text=new StringBuilder();
            foreach(var page in pdf.GetPages())
            {
                text.AppendLine(ContentOrderTextExtractor.GetText(page));
                if(text.Length>300_000) throw new DocumentWorkflowException("Texto PDF superior al límite admitido.");
            }
            if(string.IsNullOrWhiteSpace(text.ToString())) throw new DocumentWorkflowException("PDF sin texto reconocible; no se aplica OCR ni se inventan datos.");
            return text.ToString();
        }
        catch(DocumentWorkflowException){throw;}
        catch(Exception){throw new DocumentWorkflowException("No se pudo leer un PDF del paquete. Use el formato MiniLIS admitido, sin cifrado ni archivos dañados.");}
    }
}

/// <summary>Bounded, non-executing inspection. Only whitelisted aggregates and digests escape this parser.</summary>
public sealed class MiniLisPackageParser(IMiniLisPdfTextReader pdf)
{
    public const string Version="MLIS-REC-1.0";
    public const int MaxFileBytes=4*1024*1024, MaxTotalBytes=20*1024*1024, MaxRows=50_000;
    public const string Scope="RECIBO TÉCNICO MiniLIS 4.9.1.0 por intervalo desde-hasta, no mes obligatorio. Verifica coherencia con el manifiesto, no autoría/aprobación ni firma externa. No guarda originales, filas, claves de muestra, actores o textos libres: solo huellas, cifras agregadas y brechas tipadas. La custodia del paquete bruto queda BLOQUEADA/no habilitada por este circuito, incluso si el índice declara ausencia de identificadores. Sin datos no es cero; no sumar periodos solapados, porcentajes, medianas o P90. No activa indicadores ni sincroniza métodos, roles, competencias o continuidad. Requiere conciliación institucional de población, reglas/objetivos, reloj, privacidad y evidencia original custodiada por el laboratorio.";
    public static IReadOnlyList<string> ExpectedFiles {get;}=Array.AsReadOnly(new[]{"00_INDICE.pdf","01_ACTIVIDAD.pdf","02_INDICADORES.pdf","03_RECEPCION.pdf","04_TRAZABILIDAD.csv","05_VALIDACIONES.pdf","06_PANELES.pdf","07_ACCESOS.csv","08_COPIAS.pdf","09_USUARIOS.pdf","10_CONTINGENCIA.pdf"});
    private static readonly (string Code,string Name)[] Codes={
        ("TAT-TOTAL","TAT recepción-validación"),("TAT-ADQ","TAT registro-adquisición"),("TAT-ANA","TAT adquisición-validación"),
        ("PCT-RECHAZO","Muestras rechazadas"),("PCT-SALVEDAD","Aceptadas con salvedad"),("PCT-INCIDENCIA","Incidencia preanalítica"),("PCT-FUERA-PLAZO","Informes fuera de objetivo"),
        ("ACT-PANEL","Actividad por panel/versión"),("ACT-MUESTRA","Actividad por tipo de muestra"),("ACT-PETICIONARIO","Actividad por servicio"),("PCT-REAPERTURA","Informes reabiertos tras validar")};
    private static Regex Rx(string pattern)=>new(pattern,RegexOptions.CultureInvariant,TimeSpan.FromSeconds(1));
    private static string Flat(string value)=>Rx(@"\s+").Replace(value," ").Trim();
    public static string CanonicalName(string name)
    {
        if(name.Length>100 || name.IndexOfAny(new[]{'/','\\',':','\0'})>=0) throw new DocumentWorkflowException("Nombre de fichero no admitido; no se aceptan rutas.");
        var m=Rx(@"^(\d{2}_[A-Z]+)(?: \([0-9]{1,3}\))?\.(pdf|csv)$").Match(name);
        var canonical=m.Success?m.Groups[1].Value+"."+m.Groups[2].Value:"";
        if(!ExpectedFiles.Contains(canonical)) throw new DocumentWorkflowException("Seleccione únicamente los once ficheros del paquete MiniLIS admitido.");
        return canonical;
    }
    private static DateTime Civil(string text)
    {
        if(!DateTime.TryParseExact(text,"dd/MM/yyyy",CultureInfo.InvariantCulture,DateTimeStyles.None,out var day)) throw new DocumentWorkflowException("Fecha del paquete no reconocible.");
        return DateTime.SpecifyKind(day.Date,DateTimeKind.Unspecified);
    }
    private static (DateTime From,DateTime To)? Period(string text)
    {
        var matches=Rx(@"Periodo:\s*(\d{2}/\d{2}/\d{4})\s*[—–-]\s*(\d{2}/\d{2}/\d{4})").Matches(text);
        if(matches.Count==0)return null;
        var pairs=matches.Select(m=>(From:Civil(m.Groups[1].Value),To:Civil(m.Groups[2].Value))).Distinct().ToArray();
        if(pairs.Length!=1 || pairs[0].From>pairs[0].To) throw new DocumentWorkflowException("Periodos contradictorios o invertidos dentro del paquete.");
        return pairs[0];
    }
    private static int Integer(string value)
    {
        if(!int.TryParse(value,NumberStyles.None,CultureInfo.InvariantCulture,out var n) || n<0 || n>10_000_000) throw new DocumentWorkflowException("Recuento fuera del formato admitido.");
        return n;
    }
    private static decimal Number(string value)
    {
        if(!decimal.TryParse(value.Replace(',','.'),NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out var n) || n<0 || n>10_000_000) throw new DocumentWorkflowException("Valor fuera del formato admitido.");
        return n;
    }
    private static MiniLisMetric[] Metrics(string text)
    {
        var matches=Rx(@"\b(?:TAT-TOTAL|TAT-ADQ|TAT-ANA|PCT-RECHAZO|PCT-SALVEDAD|PCT-INCIDENCIA|PCT-FUERA-PLAZO|ACT-PANEL|ACT-MUESTRA|ACT-PETICIONARIO|PCT-REAPERTURA)\b").Matches(text);
        if(matches.Count!=Codes.Length || matches.Select(m=>m.Value).Distinct().Count()!=Codes.Length) throw new DocumentWorkflowException("Resumen de indicadores incompleto, duplicado o formato distinto del admitido.");
        var result=new List<MiniLisMetric>();
        for(var i=0;i<matches.Count;i++)
        {
            var code=matches[i].Value;var name=Codes.Single(c=>c.Code==code).Name;
            var block=text[matches[i].Index..(i+1<matches.Count?matches[i+1].Index:text.Length)];
            if(block.Contains("Sin datos",StringComparison.Ordinal)){result.Add(new(code,name,code.StartsWith("TAT-")?"h":code.StartsWith("ACT-")?"recuento":"%",MiniLisValueState.NO_DATA));continue;}
            if(code.StartsWith("TAT-"))
            {
                var empty=Rx(@"Sin casos completados\s*[·•]\s*(\d+)\s+casos abiertos").Match(block);
                if(empty.Success){result.Add(new(code,name,"h",MiniLisValueState.NO_COMPLETED,Completed:0,Open:Integer(empty.Groups[1].Value)));continue;}
                var m=Rx(@"Mediana\s+([0-9]+(?:[.,][0-9]{1,3})?)\s+h\s*[·•]\s*P90\s+([0-9]+(?:[.,][0-9]{1,3})?)\s+h\s*\((\d+)\s+completados\)\s*[·•]\s*(\d+)\s+casos abiertos").Match(block);
                if(!m.Success || Integer(m.Groups[3].Value)==0) throw new DocumentWorkflowException("Estadística TAT no reconocible o sin completados.");
                var median=Number(m.Groups[1].Value);var p90=Number(m.Groups[2].Value);if(p90<median)throw new DocumentWorkflowException("P90 inferior a mediana en la fuente.");
                result.Add(new(code,name,"h",MiniLisValueState.DECLARED,MedianHours:median,P90Hours:p90,Completed:Integer(m.Groups[3].Value),Open:Integer(m.Groups[4].Value)));
            }
            else if(code.StartsWith("ACT-"))
            {
                var m=Rx(@"Total:\s*(\d+)(?![\d.,])\b").Match(block);if(!m.Success)throw new DocumentWorkflowException("Recuento de actividad no reconocible.");
                result.Add(new(code,name,"recuento",MiniLisValueState.DECLARED,Value:Integer(m.Groups[1].Value)));
            }
            else
            {
                var m=Rx(@"([0-9]+(?:[.,][0-9]{1,3})?)\s*%\s*\((\d+)\s*/\s*(\d+)\)").Match(block);
                if(!m.Success)throw new DocumentWorkflowException("Proporción sin numerador/denominador reconocibles.");
                var value=Number(m.Groups[1].Value);var n=Integer(m.Groups[2].Value);var d=Integer(m.Groups[3].Value);
                if(value>100 || n>d || d==0&&value!=0)throw new DocumentWorkflowException("Proporción incoherente en la fuente.");
                var digits=m.Groups[1].Value.Split('.',',').Skip(1).FirstOrDefault()?.Length??0;
                var tolerance=0.5m;for(var k=0;k<digits;k++)tolerance/=10;
                if(d>0 && Math.Abs(value-n*100m/d)>tolerance+0.000001m)throw new DocumentWorkflowException("Proporción no coherente con sus recuentos y redondeo.");
                result.Add(new(code,name,"%",d==0?MiniLisValueState.ZERO_DENOMINATOR:MiniLisValueState.DECLARED,Value:d==0?null:value,Numerator:n,Denominator:d));
            }
        }
        return result.ToArray();
    }
    private static List<string[]> Csv(byte[] bytes,string[] expected)
    {
        string text;try{text=new UTF8Encoding(false,true).GetString(bytes).TrimStart('\uFEFF');}catch(DecoderFallbackException){throw new DocumentWorkflowException("CSV no codificado como UTF-8 válido.");}
        if(text.Contains('\0'))throw new DocumentWorkflowException("CSV con carácter nulo no admitido.");
        using var parser=new TextFieldParser(new StringReader(text)){TextFieldType=FieldType.Delimited,HasFieldsEnclosedInQuotes=true,TrimWhiteSpace=false};parser.SetDelimiters(";");
        try
        {
            if(parser.EndOfData || !(parser.ReadFields()??Array.Empty<string>()).SequenceEqual(expected))throw new DocumentWorkflowException("Cabeceras CSV distintas del formato MiniLIS 4.9.1.0 admitido.");
            var rows=new List<string[]>();while(!parser.EndOfData)
            {
                var row=parser.ReadFields()??Array.Empty<string>();
                if(row.Length!=expected.Length || row.Any(x=>x.Length>8192) || rows.Count>=MaxRows)throw new DocumentWorkflowException("CSV con estructura o tamaño de filas no admitidos.");
                rows.Add(row);
            }
            return rows;
        }
        catch(MalformedLineException){throw new DocumentWorkflowException("CSV con comillas o delimitadores no válidos; no se retienen líneas del error.");}
    }
    private static MiniLisTraceSummary Trace(byte[] bytes)
    {
        var rows=Csv(bytes,new[]{"NMuestra","RecibidaUtc","RegistradaUtc","AdquiridaUtc","ValidadaUtc","Paneles","RegistradoPor","AdquiridoPor","ValidadoPor","Diferido"});
        var keys=new HashSet<string>(StringComparer.Ordinal);var acquired=0;var validated=0;var panels=0;var deferred=0;var unzoned=0;var order=0;
        foreach(var row in rows)
        {
            if(string.IsNullOrWhiteSpace(row[0]) || row[0].Length>80 || !keys.Add(row[0]))throw new DocumentWorkflowException("Clave de muestra vacía/duplicada/no admitida; no se muestran identificadores.");
            DateTime? Date(string value,bool required=false)
            {
                if(value.Length==0&&!required)return null;
                if(!Rx(@"^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}(?:\.\d{1,7})?(?:Z|[+-]\d{2}:\d{2})?$").IsMatch(value) || !DateTimeOffset.TryParse(value,CultureInfo.InvariantCulture,DateTimeStyles.AssumeUniversal|DateTimeStyles.AdjustToUniversal,out var parsed))throw new DocumentWorkflowException("Fecha de trazabilidad no reconocible; no se muestran filas del CSV.");
                if(!value.EndsWith('Z')&&!Rx(@"[+-]\d{2}:\d{2}$").IsMatch(value))unzoned++;
                return parsed.UtcDateTime;
            }
            var received=Date(row[1],true);var registered=Date(row[2],true);var acquisition=Date(row[3]);var validation=Date(row[4]);
            if(acquisition.HasValue)acquired++;if(validation.HasValue)validated++;
            if(received>registered || acquisition<registered || validation<acquisition || validation.HasValue&&!acquisition.HasValue)order++;
            var links=row[5].Length==0?Array.Empty<string>():row[5].Split('|');if(links.Any(string.IsNullOrWhiteSpace))throw new DocumentWorkflowException("Vínculos de panel vacíos en CSV.");panels=checked(panels+links.Length);
            if(row[9] is "SI" or "SÍ")deferred++;else if(row[9]!="NO")throw new DocumentWorkflowException("Valor de diferido no reconocido.");
        }
        return new(rows.Count,keys.Count,acquired,validated,panels,deferred,unzoned,order);
    }
    public MiniLisPackage Inspect(IReadOnlyList<MiniLisUpload> uploads)
    {
        if(uploads.Count!=ExpectedFiles.Count)throw new DocumentWorkflowException("Seleccione el índice y sus diez ficheros del mismo paquete completo (once en total).");
        var files=new Dictionary<string,byte[]>(StringComparer.Ordinal);long total=0;
        foreach(var u in uploads)
        {
            var name=CanonicalName(u.Name);if(u.Bytes.Length is <=0 or >MaxFileBytes || (total+=u.Bytes.Length)>MaxTotalBytes || !files.TryAdd(name,u.Bytes.ToArray()))throw new DocumentWorkflowException("Ficheros vacíos, duplicados o límite de tamaño superado.");
        }
        var index=Flat(pdf.Read(files["00_INDICE.pdf"]));var period=Period(index)??throw new DocumentWorkflowException("Índice sin periodo reconocible.");
        var versions=Rx(@"Versión de la aplicación:\s*([0-9]+(?:\.[0-9]+)+)(?=\s|$)").Matches(index);
        if(versions.Count!=1||versions[0].Groups[1].Value!="4.9.1.0")throw new DocumentWorkflowException("Versión MiniLIS no admitida: este lector está validado técnicamente para 4.9.1.0.");
        var generation=Rx(@"(\d{2}/\d{2}/\d{4}\s+\d{2}:\d{2})\s+UTC\b").Matches(index);
        if(generation.Count!=1 || !DateTime.TryParseExact(generation[0].Groups[1].Value,"dd/MM/yyyy HH:mm",CultureInfo.InvariantCulture,DateTimeStyles.None,out var generated))throw new DocumentWorkflowException("Generación UTC ausente o ambigua.");
        generated=DateTime.SpecifyKind(generated,DateTimeKind.Utc);
        var manifests=Rx(@"\b(\d{2}_[A-Z]+\.(?:pdf|csv))\s*([A-Fa-f0-9]{64})\b").Matches(index);
        if(manifests.Count!=10 || manifests.Select(m=>m.Groups[1].Value).Distinct().Count()!=10 || manifests.Any(m=>!ExpectedFiles.Contains(m.Groups[1].Value)||m.Groups[1].Value=="00_INDICE.pdf"))throw new DocumentWorkflowException("Manifiesto incompleto, duplicado o con nombres no admitidos.");
        var safeFiles=new List<MiniLisFile>();
        foreach(var name in ExpectedFiles)
        {
            var hash=Convert.ToHexString(SHA256.HashData(files[name]));
            if(name!="00_INDICE.pdf" && !string.Equals(hash,manifests.Single(m=>m.Groups[1].Value==name).Groups[2].Value,StringComparison.OrdinalIgnoreCase))throw new DocumentWorkflowException("Una huella no coincide con el índice. No mezcle descargas de paquetes distintos ni modifique los originales.");
            safeFiles.Add(new(name,files[name].Length,hash,name!="00_INDICE.pdf"));
        }
        var texts=new Dictionary<string,string>();
        foreach(var name in ExpectedFiles.Where(n=>n.EndsWith(".pdf")&&n!="00_INDICE.pdf"))
        {
            var text=Flat(pdf.Read(files[name]));var p=Period(text);
            if(name=="09_USUARIOS.pdf") {if(p.HasValue&&p.Value!=period)throw new DocumentWorkflowException("Periodo de usuarios contradictorio.");}
            else if(!p.HasValue||p.Value!=period)throw new DocumentWorkflowException("Periodos distintos o ausentes en documentos del mismo paquete.");
            texts[name]=text;
        }
        var metrics=Metrics(texts["02_INDICADORES.pdf"]);var trace=Trace(files["04_TRAZABILIDAD.csv"]);
        var accessRows=Csv(files["07_ACCESOS.csv"],new[]{"TimestampUtc","Usuario","Entidad","EntidadId","Accion","Contexto"});
        var access=new MiniLisAccessSummary(accessRows.Count,accessRows.Count(r=>!string.IsNullOrWhiteSpace(r[5])),accessRows.Count(r=>Rx(@"\b(?:NHC|DNI|NIF|PACIENTE|HISTORIA\s+CL[IÍ]NICA)\b").IsMatch(r[5].ToUpperInvariant())));
        var issues=new List<MiniLisIssue>{new("INSTITUTIONAL_MAPPING_PENDING","Pendiente conciliación institucional de población/cohorte, reglas, objetivos TAT, corte y privacidad. No se activan indicadores."),new("NO_RAW_CUSTODY","No se guardan originales ni filas. Custodia del paquete bruto BLOQUEADA/no habilitada; no se certifica anonimización aunque el índice la declare."),new("USER_SNAPSHOT_ONLY","El listado de usuarios es una captura actual, no historial de permisos o competencias."),new("COMPONENTS_NOT_ADDITIVE","No sumar salvedades e incidencias ni usar paneles como muestras/estudios o reaperturas como rectificaciones con impacto.")};
        if(access.NonemptyContexts>0)issues.Add(new("FREE_CONTEXT_PRIVACY","El CSV de accesos contiene textos libres. Se descartan, junto con actores/entidades/identificadores; no se muestran ni almacenan."));
        if(access.ClinicalMarkerContexts>0)issues.Add(new("CLINICAL_MARKERS","Se detectaron marcas identificativas clínicas en contextos. Requiere minimización previa a cualquier custodia del original."));
        if(trace.UnzonedTimestamps>0)issues.Add(new("UTC_HEADING_ONLY","Hay fechas sin sufijo de zona. La cabecera declara UTC; su interpretación y el corte requieren conciliación, no se calcula TAT desde esas filas."));
        if(trace.TemporalOrderIssues>0)issues.Add(new("TEMPORAL_ORDER","Se observan filas con hitos ausentes/invertidos. No se corrigen ni se ocultan automáticamente."));
        if(metrics.Single(m=>m.Code=="ACT-MUESTRA").Value is{} samples&&samples!=trace.Rows || metrics.Single(m=>m.Code=="ACT-PANEL").Value is{} panels&&panels!=trace.PanelLinks)issues.Add(new("OBSERVED_COUNTS_DIFFER","La actividad resumida difiere de filas/vínculos observados. Revisar unidades/población; no sustituir denominadores."));
        if(texts["06_PANELES.pdf"].Contains("Borrador",StringComparison.OrdinalIgnoreCase))issues.Add(new("DRAFT_PANEL","El listado de paneles incluye borradores. No se consideran automáticamente vigentes ni se crean/aprueban métodos."));
        var fingerprint=Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(safeFiles)));
        return new(Version,Scope,"4.9.1.0",period.From,period.To,generated,fingerprint,safeFiles.ToArray(),metrics,trace,access,issues.ToArray());
    }
    public static string MetricText(MiniLisMetric m)=>m.State switch
    {
        MiniLisValueState.NO_DATA=>"Sin datos; no cero",
        MiniLisValueState.NO_COMPLETED=>$"Sin completados; abiertos {m.Open}; duración no calculable",
        MiniLisValueState.ZERO_DENOMINATOR=>$"Sin denominador: {m.Numerator}/{m.Denominator}; porcentaje no calculable",
        _=>m.Unit=="h"?$"Mediana {m.MedianHours} h; P90 {m.P90Hours} h; completados {m.Completed}; abiertos {m.Open} (declarados por MiniLIS)":m.Unit=="%"?$"{m.Value} % ({m.Numerator}/{m.Denominator}), declarado por MiniLIS":$"{m.Value} {m.Unit}, declarado por MiniLIS"
    };
}

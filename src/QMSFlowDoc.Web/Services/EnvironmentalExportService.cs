using System.Globalization;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using QMSFlowDoc.Application.Services.Environmental;
using QMSFlowDoc.Domain.Entities;
using QMSFlowDoc.Domain.Identity;
using QMSFlowDoc.Infrastructure.Persistence;
using QMSFlowDoc.Infrastructure.Services.Documents;
using QMSFlowDoc.Infrastructure.Services.Environmental;

namespace QMSFlowDoc.Web.Services;

public enum EnvironmentalExportFormat { PDF, CSV }
public sealed record EnvironmentalExportResult(byte[] Bytes, string FileName, string ContentType, string SnapshotHash, ControlledRecordReport Document);
public interface IEnvironmentalExportRenderer
{
    byte[] Pdf(ControlledRecordReport document, EnvironmentalMonthlyReport report, EnvironmentalRanges ranges);
    byte[] Csv(ControlledRecordReport document, EnvironmentalMonthlyReport report, EnvironmentalRanges ranges);
}
public sealed class EnvironmentalExportRenderer : IEnvironmentalExportRenderer
{
    public byte[] Pdf(ControlledRecordReport document, EnvironmentalMonthlyReport report, EnvironmentalRanges ranges) => new EnvironmentalPdfReportService().CreateControlled(document, report, ranges);
    public byte[] Csv(ControlledRecordReport document, EnvironmentalMonthlyReport report, EnvironmentalRanges ranges)
    {
        var csv = new StringBuilder();
        void Row(params string?[] cells) => csv.AppendJoin(';', cells.Select(Text)).Append("\r\n");
        Row("Sección", "Campo", "Valor");
        foreach (var field in document.Sections[0].Fields) Row("METADATOS", field.Label, field.Value);
        Row();
        Row("Parámetro", "Unidad", "Lecturas", "Mínimo", "Máximo", "Media", "Tiempo_fuera_rango", "Episodios", "MKT_C", "Sondas_NC");
        foreach (var s in report.Statistics)
            csv.AppendJoin(';', Text(s.Parameter), Text(s.Unit), s.Readings.ToString(CultureInfo.InvariantCulture), Number(s.Minimum), Number(s.Maximum), Number(s.Average), s.TotalOutOfRange.ToString("c"), s.OutOfRangeEpisodes.ToString(CultureInfo.InvariantCulture), Number(s.MeanKineticTemperature), s.DisconnectedSensors.ToString(CultureInfo.InvariantCulture)).Append("\r\n");
        Row();
        Row("ID", "Lote", "Fecha", "Hora", "Origen", "Temperatura_C", "Humedad_pct", "NC", "Fuera_rango_guardado", "Evaluación_límites_actuales", "Evento", "Importado_UTC", "Importado_por");
        foreach (var r in report.Readings)
            csv.AppendJoin(';', Text(r.Id.ToString()), Text(r.ImportBatchId), r.RecordedAt.ToString("dd/MM/yyyy"), r.RecordedAt.ToString("HH:mm:ss"), Text(r.Source.ToString()), r.SensorNotConnected ? "NC" : Number(r.TemperatureCelsius), Number(r.HumidityPercent), r.SensorNotConnected ? "Sí" : "No", r.IsOutOfRange ? "Sí" : "No", Text(EnvironmentalExportService.State(r, ranges)), Text(r.Event), Text(r.ImportedAt.ToString("O")), Text(r.ImportedByName)).Append("\r\n");
        // UTF-8 BOM makes Spanish labels and units portable to desktop Excel.
        return Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(csv.ToString())).ToArray();
    }
    private static string Number(decimal? value) => value?.ToString(CultureInfo.InvariantCulture) ?? "";
    internal static string Text(string? value)
    {
        value ??= "";
        var trimmed = value.TrimStart();
        if (value.StartsWith('\t') || value.StartsWith('\r') || value.StartsWith('\n') || trimmed.Length > 0 && "=+-@".Contains(trimmed[0])) value = "'" + value;
        return "\"" + value.Replace("\"", "\"\"") + "\"";
    }
}

/// <summary>Fresh, read-only snapshot of one complete import batch. Equipment permissions apply.</summary>
public sealed class EnvironmentalExportService(IDbContextFactory<QmsDbContext> contexts, ControlledRecordAccessService access, IEnvironmentalExportRenderer renderer)
{
    public const string Limitations = "Copia de consulta, no aprobación, firma digital, certificado ISO ni decisión de aptitud de productos. No envía correos/Telegram ni prueba su entrega: solo reproduce los eventos declarados por la centralita. NC no es temperatura fuera de rango. Límites actuales capturados, no reconstrucción de los vigentes al importar; el modelo no guarda una versión histórica de los límites. La bandera fuera de rango guardada se conserva separada de la evaluación actual. Estadísticas derivadas con el algoritmo existente: duración estimada por intervalos entre lecturas (último intervalo típico, por defecto 1 h) y unión de excursiones breves declaradas; no demuestra exposición continua medida. MKT ponderada por tiempo, Ea 83,144 kJ/mol; no acredita estabilidad ni aplicabilidad a congelados/productos concretos. NC excluidas; los intervalos entre medidas numéricas pueden abarcar lagunas. Gráficas unen lecturas disponibles y se interrumpen en NC/nulos; no reconstruyen horas sin registro. Fechas del registrador sin conversión ni zona inferida; emisión UTC. No incluye línea TXT bruta, anexos, identificación de sonda/calibración, firma de revisión o valoración del impacto: no constan en este registro. PDF/CSV no cifrados ni custodiados automáticamente; controle destinatarios.";

    public async Task<ControlledRecordActor> RequirePageAsync(ClaimsPrincipal principal, bool importing = false)
    {
        var actor = await access.RequireAsync(principal, "Equipment", p => importing ? p.CanCreate : p.CanRead);
        await using var db = await contexts.CreateDbContextAsync();
        await Require(db, actor.UserId, importing ? 1 : 0);
        return actor;
    }

    public async Task<EnvironmentalExportResult> ExportAsync(ClaimsPrincipal principal, string? batchId, EnvironmentalExportFormat format)
    {
        if (string.IsNullOrWhiteSpace(batchId) || batchId.Length > 128 || !Enum.IsDefined(format)) throw new ControlledRecordValidationException("Seleccione un lote y formato válidos.");
        var actor = await access.RequireAsync(principal, "Equipment", p => p.CanPrint);
        var captured = DateTime.UtcNow; var emission = Guid.NewGuid();
        EnvironmentalMonthlyReport report; EnvironmentalRanges ranges; string laboratory;
        await using (var db = await contexts.CreateDbContextAsync())
        {
            await using var tx = await db.Database.BeginTransactionAsync();
            await Require(db, actor.UserId, 2);
            var readings = await db.EnvironmentalReadings.AsNoTracking().Where(r => r.ImportBatchId == batchId).OrderBy(r => r.RecordedAt).ThenBy(r => r.Source).ThenBy(r => r.Id)
                .Select(r => new EnvironmentalReading { Id = r.Id, ImportBatchId = r.ImportBatchId, RecordedAt = r.RecordedAt, Source = r.Source, TemperatureCelsius = r.TemperatureCelsius, HumidityPercent = r.HumidityPercent, SensorNotConnected = r.SensorNotConnected, IsOutOfRange = r.IsOutOfRange, Event = r.Event, ImportedAt = r.ImportedAt, ImportedByName = r.ImportedByName }).ToListAsync();
            if (readings.Count == 0) throw new ControlledRecordValidationException("El lote solicitado no está disponible.");
            ranges = await new EnvironmentalImportService(db).GetRangesAsync();
            laboratory = await db.SystemSettings.AsNoTracking().Where(s => s.Key == "Laboratory.OrganizationName").Select(s => s.Value).FirstOrDefaultAsync() ?? "QMSFlowDoc";
            report = EnvironmentalMonthlyReportBuilder.Build(readings, ranges);
            await tx.CommitAsync();
        }
        var snapshot = new { Schema = 1, batchId, captured, ranges, report.Statistics, Readings = report.Readings.Select(r => new { r.Id, r.ImportBatchId, r.RecordedAt, r.Source, r.TemperatureCelsius, r.HumidityPercent, r.SensorNotConnected, r.IsOutOfRange, r.Event, r.ImportedAt, r.ImportedByName }) };
        var hash = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(snapshot)));
        var fields = new List<ControlledRecordField>
        {
            new("Emisión y origen", $"Centro: {laboratory}\nLote: {batchId}\nPeriodo real: {report.PeriodStart:dd/MM/yyyy HH:mm:ss} - {report.PeriodEnd:dd/MM/yyyy HH:mm:ss}\nTotal de filas: {report.Readings.Count}; eventos CENTRAL: {report.CentralEvents.Count}\nÁmbito: lote importado completo, independientemente de la semana visible. No se agrupan otros lotes del mismo mes ni se supone un mes completo cuando faltan días.\nCaptura: {captured:dd/MM/yyyy HH:mm:ss} UTC; emisión: {emission}\nEmisor: {actor.Name}; cuenta: {actor.UserId}\nHuella de instantánea SHA-256: {hash}"),
            new("Límites configurados capturados", $"Nevera: {ranges.RefrigeratorMin} a {ranges.RefrigeratorMax} °C\nCongelador: {ranges.FreezerMin} a {ranges.FreezerMax} °C\nTemperatura ambiente: {ranges.RoomTemperatureMin} a {ranges.RoomTemperatureMax} °C\nHumedad ambiente: {ranges.RoomHumidityMin} a {ranges.RoomHumidityMax} %\nSi una opción no consta o no es numérica, se utiliza el valor predeterminado de la aplicación."),
            new("Alcance y limitaciones", Limitations)
        };
        var metadata = new ControlledRecordSection("QMS-AMB", "Identificación del lote y criterios", fields);
        var statistics = report.Statistics.Select(s => new ControlledRecordField(s.Parameter, $"Unidad: {s.Unit}; lecturas numéricas: {s.Readings}\nMínima: {N(s.Minimum)}; máxima: {N(s.Maximum)}; media: {N(s.Average)}\nTiempo estimado fuera de rango: {(int)s.TotalOutOfRange.TotalDays} d {s.TotalOutOfRange.Hours} h {s.TotalOutOfRange.Minutes} min {s.TotalOutOfRange.Seconds} s; episodios: {s.OutOfRangeEpisodes}\nMKT: {Mkt(s)}; sondas NC: {s.DisconnectedSensors}", true)).ToList();
        var incidents = report.Readings.Where(r => r.Source != EnvironmentalSource.CENTRAL && (r.SensorNotConnected || r.IsOutOfRange || EnvironmentalRangeEvaluator.IsOutOfRange(r, ranges))).ToList();
        var detail = new List<ControlledRecordField> { new("Recuento", $"Filas con NC o incidencias guardadas/actuales: {incidents.Count}. Listado completo, sin límite de filas. No son episodios; una fila puede reflejar humedad, temperatura, ausencia de dato o ambas. El CSV incluye además todas las lecturas normales.") };
        foreach (var r in incidents) detail.Add(new("Lectura · " + r.Id, Reading(r, ranges), true));
        var events = new List<ControlledRecordField> { new("Recuento", $"Eventos CENTRAL: {report.CentralEvents.Count}. Transcripción literal, sin ejecutar enlaces/comandos ni inferir entrega de notificaciones.") };
        foreach (var r in report.CentralEvents) events.Add(new($"CENTRAL · {r.RecordedAt:dd/MM/yyyy HH:mm:ss}", $"ID: {r.Id}\nEvento: {r.Event ?? "No consta"}\nImportado: {r.ImportedAt:O}; por: {r.ImportedByName}"));
        var document = new ControlledRecordReport("QMSFlowDoc", "QMS-AMB / " + emission.ToString("N")[..12], "Monitorización ambiental", "Copia de consulta", "1.0", emission.ToString("N"), new[] { metadata, new("EST", "Estadísticas derivadas del lote", statistics), new("INC", "Incidencias y sondas desconectadas", detail), new("CENTRAL", "Eventos de la centralita", events) });
        var bytes = format == EnvironmentalExportFormat.PDF ? renderer.Pdf(document, report, ranges) : renderer.Csv(document, report, ranges);
        await using (var db = await contexts.CreateDbContextAsync())
        {
            await using var tx = await db.Database.BeginTransactionAsync();
            var user = await Require(db, actor.UserId, 2);
            DocumentControlSupport.Audit(db, actor.UserId, DocumentControlSupport.Name(user), "EXPORT_ENVIRONMENTAL_" + format, "EnvironmentalBatch", Guid.Empty, $"Emisión {emission}; lote {batchId}; filas {report.Readings.Count}; captura {captured:O}; instantánea SHA-256 {hash}; {format} SHA-256 {Convert.ToHexString(SHA256.HashData(bytes))}");
            await db.SaveChangesAsync(); await tx.CommitAsync();
        }
        var suffix = emission.ToString("N")[..8];
        return new(bytes, $"Ambiental_{report.PeriodStart:yyyy_MM}_{suffix}.{format.ToString().ToLowerInvariant()}", format == EnvironmentalExportFormat.PDF ? "application/pdf" : "text/csv;charset=utf-8", hash, document);
    }

    private static async Task<ApplicationUser> Require(QmsDbContext db, Guid userId, int operation)
    {
        var user = await DocumentControlSupport.PermissionAsync(db, userId, "Equipment", p => operation == 2 ? p.CanPrint : operation == 1 ? p.CanCreate : p.CanRead);
        if (user.LockoutEnabled && user.LockoutEnd > DateTimeOffset.UtcNow) throw new UnauthorizedAccessException("Cuenta bloqueada.");
        return user;
    }
    private static string N(decimal? value) => value?.ToString("0.##", CultureInfo.InvariantCulture) ?? "No consta/no aplicable";
    private static string Mkt(EnvironmentalSourceStatistics s) => s.Source is not (EnvironmentalSource.REFRIGERATOR or EnvironmentalSource.FREEZER) ? "No aplicable" : s.MeanKineticTemperature.HasValue ? N(s.MeanKineticTemperature) + " °C" : "No calculable con los datos disponibles";
    public static string State(EnvironmentalReading r, EnvironmentalRanges ranges) => r.Source == EnvironmentalSource.CENTRAL ? "Evento CENTRAL" : r.SensorNotConnected ? "Sonda no conectada" : EnvironmentalRangeEvaluator.IsOutOfRange(r, ranges) ? "Fuera de rango o dato ausente con límites actuales" : "Dentro de límites actuales";
    private static string Reading(EnvironmentalReading r, EnvironmentalRanges ranges) => $"Fecha: {r.RecordedAt:dd/MM/yyyy HH:mm:ss}; origen: {r.Source}\nTemperatura: {(r.SensorNotConnected ? "NC" : N(r.TemperatureCelsius) + " °C")}; humedad: {N(r.HumidityPercent)} %\nFuera de rango guardado: {(r.IsOutOfRange ? "Sí" : "No")}; evaluación actual: {State(r, ranges)}\nImportado: {r.ImportedAt:O}; por: {r.ImportedByName}";
}

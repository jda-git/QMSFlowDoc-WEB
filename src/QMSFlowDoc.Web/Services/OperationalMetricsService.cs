using System.Globalization;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using QMSFlowDoc.Domain.Entities;
using QMSFlowDoc.Domain.Identity;
using QMSFlowDoc.Infrastructure.Persistence;
using QMSFlowDoc.Infrastructure.Services.Documents;

namespace QMSFlowDoc.Web.Services;

public sealed record OperationalMetricsQuery(int Year, bool IncludeIqc = true, bool IncludeEqa = false);
public sealed record OperationalMetric(string Code, string Label, int Numerator, int? Denominator, decimal? Percent, string Definition);
public sealed record OperationalIqcRow(Guid Id, DateTime Date, string Equipment, string Analyte, string Level, IQCStatus Status, bool FiniteValue, bool UsableTarget);
public sealed record OperationalEqaRow(Guid Id, Guid ProgramId, string ProgramCode, int Year, EQARoundStatus Status, EQAPerformance Outcome, DateTime? EvaluationDate, DateTime? ReceiptDate, bool RequiresAction);
public sealed record OperationalMetricsSnapshot(OperationalMetricsQuery Query, Guid CaptureId, DateTime CapturedUtc, string Laboratory, string Hash,
    IReadOnlyList<OperationalMetric> Metrics, IReadOnlyList<OperationalIqcRow> Iqc, IReadOnlyList<OperationalEqaRow> Eqa, int UndatedIqc, bool CanPrint);
public sealed record OperationalMetricsOptions(bool CanReadEqa);
public sealed record OperationalMetricsPdf(byte[] Bytes, string FileName, ControlledRecordReport Document, OperationalMetricsSnapshot Snapshot);
public interface IOperationalMetricsRenderer { byte[] Render(ControlledRecordReport report); }
public sealed class OperationalMetricsRenderer : IOperationalMetricsRenderer
{
    public byte[] Render(ControlledRecordReport report) => new ControlledRecordPdfService().Create(report);
}

/// <summary>Versioned operational definitions, not new approved PNT indicators or clinical decisions.</summary>
public sealed class OperationalMetricsService(IDbContextFactory<QmsDbContext> contexts, ControlledRecordAccessService access, IOperationalMetricsRenderer renderer)
{
    public const string DefinitionsVersion = "1.0";
    public const string Limits = "Resumen operativo de registros disponibles, no indicador PNT aprobado, objetivo de calidad, acreditación, liberación clínica ni validación del citómetro. No crea ni actualiza QualityIndicator, objetivos, tendencias, aprobaciones o acciones. Recuentos de filas, no pacientes, muestras asistenciales, corridas únicas ni cobertura de actividad real; no se reconstruyen borrados físicos ni fuentes externas. No mezcle IQC y EQA en un porcentaje global ni compare años como tendencia validada. Los estados guardados pueden contener errores: no se recalculan reglas Westgard, dianas, scores o conclusiones científicas. La ausencia de registros no significa cumplimiento o ausencia de incidencias. Instantánea actual de datos editables, no estado histórico congelado al cierre del año. Fechas IQC según calendario guardado sin zona inferida; EQA por campo Year, no por recepción o evaluación. Nombres de equipo/analito/nivel IQC son texto, no relaciones verificadas ni lotes. No incluye anexos, informes externos, resultados de muestras EQA, datos clínicos o evidencias de revisión. Los identificadores permiten contrastar las fichas de origen dentro de los permisos correspondientes. PDF de consulta, no firmado/cifrado ni custodiado automáticamente. El laboratorio debe conciliar definición, denominador, periodicidad, responsables y objetivos con sus PNT antes de formalizar indicadores.";

    public async Task<OperationalMetricsOptions> GetOptionsAsync(ClaimsPrincipal principal)
    {
        var actor = await access.RequireAsync(principal, "Quality", p => p.CanRead);
        await using var db = await contexts.CreateDbContextAsync(); await Require(db, actor.UserId, "Quality", false);
        var eqa = await access.GetAsync(principal, "EQA");
        return new(eqa?.Permissions.CanRead == true);
    }

    public async Task<OperationalMetricsSnapshot> ReadAsync(ClaimsPrincipal principal, OperationalMetricsQuery q)
    {
        Validate(q);
        var actor = await access.RequireAsync(principal, "Quality", p => p.CanRead);
        var canPrint = actor.Permissions.CanPrint;
        if (q.IncludeEqa) canPrint &= (await access.RequireAsync(principal, "EQA", p => p.CanRead)).Permissions.CanPrint;
        var captured = DateTime.UtcNow; var id = Guid.NewGuid(); string laboratory;
        List<OperationalIqcRow> iqc = new(); List<OperationalEqaRow> eqa = new(); int undated = 0;
        await using (var db = await contexts.CreateDbContextAsync())
        {
            await using var tx = await db.Database.BeginTransactionAsync(); await RequireAll(db, actor.UserId, q, false);
            laboratory = await db.SystemSettings.AsNoTracking().Where(s => s.Key == "Laboratory.OrganizationName").Select(s => s.Value).FirstOrDefaultAsync() ?? "QMSFlowDoc";
            if (q.IncludeIqc)
            {
                // Query minimal values only; derived validity flags are not new stored results.
                var raw = await db.IQCResults.AsNoTracking().Where(r => r.Date != DateTime.MinValue && r.Date.Year == q.Year)
                    .Select(r => new { r.Id, r.Date, r.EquipmentName, r.AnalyteName, r.Level, r.Status, r.Value, r.Mean, r.SD }).ToListAsync();
                iqc = raw.OrderBy(r => r.Date).ThenBy(r => r.Id).Select(r => new OperationalIqcRow(r.Id, r.Date, r.EquipmentName, r.AnalyteName, r.Level, r.Status, double.IsFinite(r.Value), double.IsFinite(r.Mean) && double.IsFinite(r.SD) && r.SD > 0)).ToList();
                undated = await db.IQCResults.CountAsync(r => r.Date == DateTime.MinValue);
            }
            if (q.IncludeEqa)
                eqa = await (from r in db.EQARounds.AsNoTracking() join p in db.EQAPrograms.AsNoTracking() on r.ProgramId equals p.Id
                    where r.Year == q.Year && !r.IsDeleted && !p.IsDeleted
                    orderby r.Id select new OperationalEqaRow(r.Id, p.Id, p.InternalCode, r.Year, r.Status, r.GlobalOutcome, r.InternalEvaluationDate, r.RealReceiptDate, r.RequiresAction)).ToListAsync();
            await tx.CommitAsync();
        }
        var metrics = Calculate(q, iqc, eqa);
        var hash = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new { DefinitionsVersion, q, captured, id, laboratory, iqc, eqa, undated, metrics })));
        // A new context observes revocations after the capture transaction.
        await using (var db = await contexts.CreateDbContextAsync()) await RequireAll(db, actor.UserId, q, false);
        return new(q, id, captured, laboratory, hash, metrics, iqc, eqa, undated, canPrint);
    }

    public async Task<OperationalMetricsPdf> ExportAsync(ClaimsPrincipal principal, OperationalMetricsQuery q)
    {
        Validate(q);
        var actor = await access.RequireAsync(principal, "Quality", p => p.CanPrint);
        await using (var db = await contexts.CreateDbContextAsync()) await RequireAll(db, actor.UserId, q, true);
        var snapshot = await ReadAsync(principal, q);
        var sections = new List<ControlledRecordSection>
        {
            new("QMS-OP", "Captura, fuentes y limitaciones", new ControlledRecordField[] {
                new("Identificación", $"Centro: {snapshot.Laboratory}\nAño elegido: {q.Year}; incluir IQC: {Yes(q.IncludeIqc)}; incluir EQA: {Yes(q.IncludeEqa)}\nCaptura: {snapshot.CapturedUtc:dd/MM/yyyy HH:mm:ss} UTC; ID: {snapshot.CaptureId}\nEmisor: {actor.Name}; cuenta: {actor.UserId}\nHuella de instantánea SHA-256: {snapshot.Hash}\nDefiniciones de cálculo: {DefinitionsVersion}; no son códigos REG/I del laboratorio."),
                new("Alcance", Limits),
                new("Concordancia con el cuadro del laboratorio", IndicatorConcordanceCatalog.OperationalWarning),
                new("Reglas temporales y exclusiones", Temporal(snapshot)) }),
            new("CALC", "Recuentos y proporciones calculados", snapshot.Metrics.Select(m => new ControlledRecordField(m.Label,
                $"Clave técnica: {m.Code}\nNumerador/recuento: {m.Numerator}\nDenominador: {(m.Denominator.HasValue ? m.Denominator.Value.ToString(CultureInfo.InvariantCulture) : "No aplica (recuento)")}\nProporción: {Percent(m.Percent, m.Denominator)}\nDefinición: {m.Definition}", true)).ToList())
        };
        if (q.IncludeIqc) sections.Add(new("FUENTE-IQC", "Trazabilidad de registros IQC seleccionados", new[] { new ControlledRecordField("Ámbito", $"Filas: {snapshot.Iqc.Count}; todas las seleccionadas, sin límite de filas. Datos guardados, no recálculo visual del gráfico IQC. Sin comentarios libres ni valores analíticos detallados: consulte la ficha de origen.") }.Concat(snapshot.Iqc.Select(r => new ControlledRecordField("IQC · " + r.Id,
            $"Fecha guardada: {r.Date:dd/MM/yyyy HH:mm:ss}\nEquipo (texto): {r.Equipment}; analito (texto): {r.Analyte}; nivel (texto): {r.Level}\nEstado guardado: {r.Status}; valor numérico finito: {Yes(r.FiniteValue)}; media/DE finitas y DE positiva: {Yes(r.UsableTarget)}", true))).ToList()));
        if (q.IncludeEqa) sections.Add(new("FUENTE-EQA", "Trazabilidad de rondas EQA seleccionadas", new[] { new ControlledRecordField("Ámbito", $"Rondas: {snapshot.Eqa.Count}; todas las seleccionadas. Solo programas/rondas no eliminados; todos los estados de programa. No incluye muestras, desviaciones, inscripciones, scores o anexos.") }.Concat(snapshot.Eqa.Select(r => new ControlledRecordField("Ronda · " + r.Id,
            $"Programa: {r.ProgramCode}; ID: {r.ProgramId}\nAño guardado: {r.Year}; estado: {r.Status}; resultado: {r.Outcome}\nFecha evaluación: {Date(r.EvaluationDate)}; recepción real: {Date(r.ReceiptDate)}\nMarca RequiresAction guardada: {Yes(r.RequiresAction)}; elegible para denominador evaluado: {Yes(Evaluated(r))}", true))).ToList()));
        var report = new ControlledRecordReport("QMSFlowDoc", "QMS-OP / " + snapshot.CaptureId.ToString("N")[..12], "Resumen operativo de IQC y EQA", "Copia de consulta", DefinitionsVersion, snapshot.CaptureId.ToString("N"), sections);
        var bytes = renderer.Render(report);
        await using (var db = await contexts.CreateDbContextAsync())
        {
            await using var tx = await db.Database.BeginTransactionAsync(); var user = await RequireAll(db, actor.UserId, q, true);
            DocumentControlSupport.Audit(db, actor.UserId, DocumentControlSupport.Name(user), "EXPORT_OPERATIONAL_METRICS_PDF", "OperationalMetrics", snapshot.CaptureId,
                $"Consulta {JsonSerializer.Serialize(q)}; definición {DefinitionsVersion}; captura {snapshot.CapturedUtc:O}; instantánea SHA-256 {snapshot.Hash}; PDF SHA-256 {Convert.ToHexString(SHA256.HashData(bytes))}");
            await db.SaveChangesAsync(); await tx.CommitAsync();
        }
        return new(bytes, $"Resumen_operativo_{q.Year}_{snapshot.CaptureId:N}.pdf", report, snapshot);
    }

    public static List<OperationalMetric> Calculate(OperationalMetricsQuery q, IReadOnlyList<OperationalIqcRow> iqc, IReadOnlyList<OperationalEqaRow> eqa)
    {
        var metrics = new List<OperationalMetric>();
        void Count(string code, string name, int n, string definition) => metrics.Add(new(code, name, n, null, null, definition));
        void Ratio(string code, string name, int n, int d, string definition) => metrics.Add(new(code, name, n, d, d == 0 ? null : decimal.Round(n * 100m / d, 2, MidpointRounding.AwayFromZero), definition));
        if (q.IncludeIqc)
        {
            Count("IQC_ROWS", "IQC · filas registradas en el año", iqc.Count, "Fecha guardada distinta de fecha sin informar y año de Date igual al elegido. Incluye todos los estados guardados, también desconocidos.");
            foreach (var state in Enum.GetValues<IQCStatus>()) Count("IQC_" + state, "IQC · estado guardado " + state, iqc.Count(r => r.Status == state), "Cuenta filas con ese estado, sin ejecutar Westgard ni inferir aceptación/rechazo a partir de números o texto.");
            Count("IQC_UNKNOWN", "IQC · estado no reconocido", iqc.Count(r => !Enum.IsDefined(r.Status)), "Estados que no pertenecen a la enumeración conocida; no se reclasifican como OK.");
            Count("IQC_NONFINITE", "IQC · valor no finito", iqc.Count(r => !r.FiniteValue), "Validez numérica básica, no revisión clínica. No excluye la fila del recuento de estados guardados.");
            Count("IQC_TARGET_INVALID", "IQC · diana numéricamente no utilizable", iqc.Count(r => !r.UsableTarget), "Media/DE no finitas o DE no positiva. No establece nuevas dianas ni corrige el estado guardado.");
            Ratio("IQC_REJECTED_SHARE", "IQC · proporción de filas con estado REJECTED", iqc.Count(r => r.Status == IQCStatus.REJECTED), iqc.Count, "100 × filas REJECTED / todas las filas IQC seleccionadas, incluidos estados desconocidos y valores/dianas no utilizables. No es porcentaje de corridas o pacientes rechazados, ni un objetivo PNT.");
        }
        if (q.IncludeEqa)
        {
            Count("EQA_ROUNDS", "EQA · rondas del año de programa guardado", eqa.Count, "Campo Year igual al elegido; excluye ronda/programa en papelera y padres ausentes. Incluye programas activos, suspendidos e históricos no eliminados y rondas canceladas.");
            Count("EQA_CANCELLED", "EQA · rondas canceladas", eqa.Count(r => r.Status == EQARoundStatus.CANCELLED), "Estado guardado CANCELLED. Se excluyen del denominador evaluado aunque guarden un resultado.");
            var evaluated = eqa.Where(Evaluated).ToList();
            Count("EQA_EVALUATED", "EQA · rondas con evaluación computable", evaluated.Count, "Estado EVALUATED, CLOSED o CLOSED_WITH_ACTIONS; fecha de evaluación informada; resultado SATISFACTORY, ACCEPTABLE, ACCEPTABLE_WITH_OBSERVATIONS o UNSATISFACTORY. No acredita revisión independiente ni firma.");
            Count("EQA_NOT_COMPUTABLE", "EQA · rondas no canceladas sin evaluación computable", eqa.Count(r => r.Status != EQARoundStatus.CANCELLED && !Evaluated(r)), "No cumple alguno de los criterios del denominador evaluado. No equivale necesariamente a retraso o incumplimiento; incluye NOT_EVALUABLE y fechas/estados incompletos.");
            Count("EQA_NOT_EVALUABLE", "EQA · resultado NOT_EVALUABLE declarado", eqa.Count(r => r.Status != EQARoundStatus.CANCELLED && r.Outcome == EQAPerformance.NOT_EVALUABLE), "Rondas no canceladas con resultado NOT_EVALUABLE; no se cuentan como satisfactorias ni desfavorables.");
            Count("EQA_REQUIRES_ACTION", "EQA · marca RequiresAction declarada", eqa.Count(r => r.Status != EQARoundStatus.CANCELLED && r.RequiresAction), "Marca guardada en rondas no canceladas, incluso cerradas. No demuestra que una CAPA siga abierta o que se haya verificado su eficacia.");
            Count("EQA_UNKNOWN", "EQA · estado o resultado no reconocido", eqa.Count(r => !Enum.IsDefined(r.Status) || !Enum.IsDefined(r.Outcome)), "Cuenta cada ronda una vez si alguno de sus códigos es desconocido. No se aplica estado por defecto.");
            Ratio("EQA_UNSATISFACTORY_SHARE", "EQA · proporción UNSATISFACTORY entre evaluaciones computables", evaluated.Count(r => r.Outcome == EQAPerformance.UNSATISFACTORY), evaluated.Count, "100 × rondas computables UNSATISFACTORY / rondas con evaluación computable. No incluye canceladas, pendientes, NOT_EVALUABLE, sin fecha de evaluación o códigos desconocidos. Es una cohorte por Year, no por fecha real de evaluación; no demuestra cobertura de toda la cartera.");
        }
        return metrics;
    }
    public static bool Evaluated(OperationalEqaRow r) =>
        (r.Status is EQARoundStatus.EVALUATED or EQARoundStatus.CLOSED or EQARoundStatus.CLOSED_WITH_ACTIONS)
        && r.EvaluationDate.HasValue && r.EvaluationDate != DateTime.MinValue
        && (r.Outcome is EQAPerformance.SATISFACTORY or EQAPerformance.ACCEPTABLE or EQAPerformance.ACCEPTABLE_WITH_OBSERVATIONS or EQAPerformance.UNSATISFACTORY);
    public static string Percent(decimal? value, int? denominator) => !denominator.HasValue ? "No aplica" : denominator == 0 ? "No calculable: denominador cero" : value?.ToString("0.00", CultureInfo.InvariantCulture) + " %";
    public static string Temporal(OperationalMetricsSnapshot s) => $"IQC: año natural de la fecha guardada, sin cambio de zona. IQC sin fecha excluidos de todos los años: {(s.Query.IncludeIqc ? s.UndatedIqc.ToString(CultureInfo.InvariantCulture) : "No consultado")} (recuento global, no atribuible al año elegido).\nEQA: cohorte del campo Year, no de recepción/evaluación, que pueden ser de otro año. Ronda y programa deben estar disponibles y fuera de papelera; no se consultan datos de fuentes no seleccionadas.\nDenominador cero se muestra como no calculable, nunca como 0 % satisfactorio. Se incluye la relación completa de registros seleccionados y sus campos mínimos de trazabilidad, no sus fichas completas ni resultados analíticos detallados.";
    private static string Yes(bool value) => value ? "Sí" : "No";
    private static string Date(DateTime? d) => !d.HasValue || d == DateTime.MinValue ? "No consta" : d.Value.ToString("dd/MM/yyyy HH:mm:ss", CultureInfo.InvariantCulture);
    private static void Validate(OperationalMetricsQuery q)
    { if (q.Year is < 1 or > 9999 || !q.IncludeIqc && !q.IncludeEqa) throw new ControlledRecordValidationException("Seleccione un año entre 1 y 9999 y al menos una fuente."); }
    private static async Task<ApplicationUser> Require(QmsDbContext db, Guid id, string section, bool print)
    {
        var user = await DocumentControlSupport.PermissionAsync(db, id, section, p => print ? p.CanPrint : p.CanRead);
        if (user.LockoutEnabled && user.LockoutEnd > DateTimeOffset.UtcNow) throw new UnauthorizedAccessException("Cuenta bloqueada.");
        return user;
    }
    private static async Task<ApplicationUser> RequireAll(QmsDbContext db, Guid id, OperationalMetricsQuery q, bool print)
    { var user = await Require(db, id, "Quality", print); if (q.IncludeEqa) await Require(db, id, "EQA", print); return user; }
}

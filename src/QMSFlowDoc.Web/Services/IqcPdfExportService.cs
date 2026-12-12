using System.Globalization;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using QMSFlowDoc.Application.Services.Documents;
using QMSFlowDoc.Domain.Entities;
using QMSFlowDoc.Infrastructure.Persistence;
using QMSFlowDoc.Infrastructure.Services.Documents;

namespace QMSFlowDoc.Web.Services;

public enum IqcPdfKind { HISTORY, SERIES, RESULT }
public sealed record IqcPdfRequest(IqcPdfKind Kind, Guid? ResultId = null, string? Equipment = null, string? Analyte = null, string? Level = null);
public sealed record IqcPdfResult(byte[] Bytes, string FileName, string SnapshotHash, ControlledRecordReport Report);
public interface IIqcPdfRenderer { byte[] Render(ControlledRecordReport report); }
public sealed class IqcPdfRenderer : IIqcPdfRenderer
{
    public byte[] Render(ControlledRecordReport report) => new ControlledRecordPdfService().Create(report);
}

/// <summary>Detached UI data prevents visual Westgard recalculation from changing historical database entries.</summary>
public static class IqcStoredResultReader
{
    public static Task<List<IQCResult>> LoadAsync(QmsDbContext db) => db.IQCResults.AsNoTracking().ToListAsync();
}

public sealed class IqcPdfExportService(IDbContextFactory<QmsDbContext> contexts, ControlledRecordAccessService access, IIqcPdfRenderer renderer)
{
    public const string Limits = "Copia de consulta de los datos guardados, no del recálculo visual de la pantalla. No ejecuta reglas Westgard ni calcula Z-score, CV, nuevas dianas o estadísticas; el estado/regla guardados se conservan aunque resulten incoherentes. No acepta, rechaza, libera o cierra corridas ni muestras. No verifica firmas, identidades o idoneidad clínica. Fechas de origen sin conversión ni zona inferida; emisión UTC. Sin gráfica Levey-Jennings ni fuentes primarias anexas. PDF no firmado/cifrado ni custodiado automáticamente; no certifica conformidad ISO. Controle datos sensibles y destinatarios.";
    public const string ModelLimits = "El modelo IQC no guarda unidad de medida, identificador de equipo, método/versión, lote/material de control, serie de dianas versionada, operador/fecha de revisión, decisión de liberación, acciones correctoras o documento de evidencia. Nivel y equipo son texto, no vínculos que acrediten esas relaciones. No se inventan esos campos ni se consultan Equipamiento, Métodos, Personal, EQA o auditoría global. No se reconstruyen registros borrados físicamente. Los controles funcionales del citómetro tienen su registro propio en Equipamiento; esta copia no los sustituye.";

    public async Task<IqcPdfResult> ExportAsync(ClaimsPrincipal principal, IqcPdfRequest q)
    {
        Validate(q);
        var actor = await access.RequireAsync(principal, "Quality", p => p.CanPrint);
        var captured = DateTime.UtcNow; var emission = Guid.NewGuid();
        List<ControlledRecordField> fields; string laboratory;
        await using (var db = await contexts.CreateDbContextAsync())
        {
            await using var tx = await db.Database.BeginTransactionAsync(); await Require(db, actor.UserId);
            laboratory = await db.SystemSettings.AsNoTracking().Where(s => s.Key == "Laboratory.OrganizationName").Select(s => s.Value).FirstOrDefaultAsync() ?? "QMSFlowDoc";
            var query = db.IQCResults.AsNoTracking();
            if (q.Kind == IqcPdfKind.RESULT) query = query.Where(r => r.Id == q.ResultId);
            if (q.Kind == IqcPdfKind.SERIES) query = query.Where(r => r.EquipmentName == q.Equipment && r.AnalyteName == q.Analyte && r.Level == q.Level);
            var rows = await query.ToListAsync();
            if (q.Kind == IqcPdfKind.SERIES) rows = rows.Where(r => string.Equals(r.EquipmentName,q.Equipment,StringComparison.Ordinal) && string.Equals(r.AnalyteName,q.Analyte,StringComparison.Ordinal) && string.Equals(r.Level,q.Level,StringComparison.Ordinal)).ToList();
            if (q.Kind == IqcPdfKind.RESULT && rows.Count != 1) throw new DocumentWorkflowException("No existe el resultado IQC seleccionado; actualice la consulta.");
            rows = q.Kind == IqcPdfKind.HISTORY ? rows.OrderByDescending(r => r.Date).ThenBy(r => r.Id).ToList() : rows.OrderBy(r => r.Date).ThenBy(r => r.Id).ToList();
            fields = new() { new("Ámbito de consulta", q.Kind switch {
                IqcPdfKind.HISTORY => $"Historial completo de IQC, todos los equipos/analitos/niveles. Registros: {rows.Count}. Orden por fecha guardada descendente e ID; no aplica la selección de la gráfica.",
                IqcPdfKind.SERIES => $"Serie exacta: equipo {q.Equipment}; analito {q.Analyte}; nivel {q.Level}. Registros: {rows.Count}. Orden por fecha guardada ascendente e ID. Sin recorte temporal o de filas; no mezcla series con diferencias de mayúsculas o espacios. Nivel no equivale a lote identificado. Fechas empatadas no acreditan secuencia real de adquisición.",
                _ => $"Único resultado ID: {q.ResultId}. No incorpora resultados vecinos o de otros niveles; no evalúa reglas secuenciales."
            }), new("Límites del modelo y relaciones", ModelLimits) };
            if (q.Kind == IqcPdfKind.SERIES && rows.Select(r => (r.Mean,r.SD)).Distinct().Skip(1).Any())
                fields.Add(new("Dianas diferentes en la selección", "Se conservan la media y DE guardadas en cada registro. La selección contiene dianas distintas: no se sustituye por la última, no se calcula una diana común ni se acredita que procedan de un mismo lote o periodo validado."));
            foreach (var r in rows) fields.Add(new("Resultado IQC · " + r.Id,
                $"Fecha/hora guardada: {Date(r.Date)}\nEquipo, texto guardado: {Text(r.EquipmentName)}\nAnalito, texto guardado: {Text(r.AnalyteName)}\nNivel, texto guardado: {Text(r.Level)}\nValor guardado: {Number(r.Value)}\nMedia diana guardada: {Number(r.Mean)}; DE diana guardada: {Number(r.SD)}\nEstado guardado: {r.Status}\nRegla guardada: {Text(r.WestgardRule)}\nComentarios guardados: {Text(r.Comments)}\n{(double.IsFinite(r.SD) && r.SD > 0 ? "Z-score no almacenado y no calculado en esta copia." : "DE no positiva o no finita: no se inventa Z-score cero ni se certifica resultado conforme.")}\nUnidad no guardada en el modelo: no se infiere a partir del nombre del analito.", true));
            if (rows.Count == 0) fields.Add(new("Resultado de selección", "No constan resultados IQC para este ámbito; no prueba que el control se haya realizado o que no existieran incidencias."));
            await tx.CommitAsync();
        }
        var hash = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new { Schema = 1, q, captured, fields })));
        fields.Insert(0,new("Emisión y límites", $"Centro: {laboratory}\nCaptura: {captured:dd/MM/yyyy HH:mm:ss} UTC; emisión: {emission}\nEmisor actual: {actor.Name}; cuenta: {actor.UserId}\nHuella de instantánea SHA-256: {hash}\n{Limits}"));
        var title = q.Kind switch { IqcPdfKind.HISTORY => "Historial de control de calidad interno", IqcPdfKind.SERIES => "Serie de controles IQC guardados", _ => "Resultado individual de IQC" };
        var report = new ControlledRecordReport("QMSFlowDoc","QMS-IQC / "+emission.ToString("N")[..12],title,"Copia de consulta","1.0",emission.ToString("N"),new[] { new ControlledRecordSection("QMS-IQC-"+q.Kind,"Control de calidad interno registrado",fields) });
        var bytes = renderer.Render(report);
        await using (var db = await contexts.CreateDbContextAsync())
        {
            await using var tx = await db.Database.BeginTransactionAsync(); var user = await Require(db,actor.UserId);
            DocumentControlSupport.Audit(db,actor.UserId,DocumentControlSupport.Name(user),"EXPORT_IQC_PDF",q.Kind==IqcPdfKind.RESULT ? nameof(IQCResult) : "IqcPdf",q.ResultId??Guid.Empty,
                $"Emisión {emission}; ámbito {JsonSerializer.Serialize(q)}; captura {captured:O}; estados guardados, sin recálculo Westgard; instantánea SHA-256 {hash}; PDF SHA-256 {Convert.ToHexString(SHA256.HashData(bytes))}");
            await db.SaveChangesAsync(); await tx.CommitAsync();
        }
        return new(bytes,"QMS-IQC_"+q.Kind+"_"+emission.ToString("N")+".pdf",hash,report);
    }
    private static void Validate(IqcPdfRequest q)
    {
        if (!Enum.IsDefined(q.Kind) || q.ResultId==Guid.Empty ||
            q.Kind==IqcPdfKind.RESULT && !q.ResultId.HasValue || q.Kind!=IqcPdfKind.RESULT && q.ResultId.HasValue ||
            q.Kind==IqcPdfKind.SERIES && (string.IsNullOrWhiteSpace(q.Equipment) || string.IsNullOrWhiteSpace(q.Analyte) || string.IsNullOrWhiteSpace(q.Level) || q.Equipment.Length>300 || q.Analyte.Length>300 || q.Level.Length>100) ||
            q.Kind!=IqcPdfKind.SERIES && (q.Equipment is not null || q.Analyte is not null || q.Level is not null))
            throw new DocumentWorkflowException("Seleccione un historial, una serie completa o un resultado IQC válido, sin combinar ámbitos.");
    }
    private static async Task<QMSFlowDoc.Domain.Identity.ApplicationUser> Require(QmsDbContext db,Guid id)
    {
        var user=await DocumentControlSupport.PermissionAsync(db,id,"Quality",p=>p.CanPrint);
        if (user.LockoutEnabled && user.LockoutEnd>DateTimeOffset.UtcNow) throw new UnauthorizedAccessException("Cuenta bloqueada."); return user;
    }
    private static string Date(DateTime value) => value==DateTime.MinValue ? "No consta (fecha sin informar)" : value.ToString("dd/MM/yyyy HH:mm:ss",CultureInfo.InvariantCulture);
    private static string Text(string? value) => string.IsNullOrWhiteSpace(value) ? "No consta" : value;
    private static string Number(double value) => double.IsFinite(value) ? value.ToString("R",CultureInfo.InvariantCulture) : value.ToString(CultureInfo.InvariantCulture)+" (valor no finito guardado; no interpretable)";
}

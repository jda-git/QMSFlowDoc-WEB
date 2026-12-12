using System.Globalization;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using QMSFlowDoc.Application.Services.Documents;
using QMSFlowDoc.Domain.Entities;
using QMSFlowDoc.Infrastructure.Auditing;
using QMSFlowDoc.Infrastructure.Persistence;
using QMSFlowDoc.Infrastructure.Services.Documents;

namespace QMSFlowDoc.Web.Services;

public sealed record AuditExportQuery(DateOnly? From = null, DateOnly? To = null, string Action = "", string Search = "", Guid? EventId = null);
public sealed record AuditExportRow(Guid Id, DateTime Timestamp, Guid? UserId, string UserName, string Action,
    string EntityType, Guid? EntityId, string Details, string? Reason, string? Result, string MachineName,
    int IntegrityVersion, string? IntegrityHash, long? Sequence);
public sealed record AuditExportSnapshot(DateTime CapturedAtUtc, string Laboratory, IReadOnlyList<AuditExportRow> Rows,
    AuditChainVerificationResult Verification, long? LastSequence, Guid? LastPersistedEventId, string? LastLinkHash, string? LastEventHash, bool CanPrint);
public sealed record AuditExportResult(byte[] Bytes, string FileName, string SnapshotHash, ControlledRecordReport Report);
public interface IAuditExportRenderer
{
    byte[] Pdf(ControlledRecordReport report);
    byte[] Csv(IReadOnlyList<AuditExportRow> rows, IReadOnlyList<ControlledRecordField> metadata, TimeZoneInfo zone);
}
public sealed class AuditExportRenderer : IAuditExportRenderer
{
    public byte[] Pdf(ControlledRecordReport report) => new ControlledRecordPdfService().Create(report);
    public byte[] Csv(IReadOnlyList<AuditExportRow> rows, IReadOnlyList<ControlledRecordField> metadata, TimeZoneInfo zone)
    {
        var b = new StringBuilder();
        void Line(params string?[] values) => b.AppendJoin(';', values.Select(Cell)).Append("\r\n");
        Line("Fecha local", "Usuario registrado", "Acción", "Entidad", "Detalles", "Equipo", "HashIntegridad", "Evento ID", "Fecha UTC", "Usuario ID", "Entidad ID", "Motivo", "Resultado", "Versión integridad", "Secuencia persistencia");
        foreach (var r in rows) Line(AuditExportService.LocalTime(r.Timestamp, zone), r.UserName, r.Action, r.EntityType, r.Details, r.MachineName, r.IntegrityHash,
            r.Id.ToString(), AuditExportService.Utc(r.Timestamp).ToString("O"), r.UserId?.ToString(), r.EntityId?.ToString(), r.Reason, r.Result, r.IntegrityVersion.ToString(CultureInfo.InvariantCulture), r.Sequence?.ToString(CultureInfo.InvariantCulture));
        Line(); Line("METADATOS DE CONSULTA - NO SON EVENTOS");
        foreach (var field in metadata) Line(field.Label, field.Value);
        return Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(b.ToString())).ToArray();
    }
    // Quoting alone does not prevent formula evaluation by spreadsheet applications.
    public static string Cell(string? input)
    {
        var s = input ?? ""; var probe = s.TrimStart();
        if (probe.Length > 0 && "=+-@".Contains(probe[0]) || s.Length > 0 && s[0] is '\t' or '\r' or '\n') s = "'" + s;
        return "\"" + s.Replace("\"", "\"\"") + "\"";
    }
}

/// <summary>Read-only verification and allowlisted exports; no recovery, key or chain mutation.</summary>
public sealed class AuditExportService(IDbContextFactory<QmsDbContext> contexts, ControlledRecordAccessService access,
    IAuditIntegrityKeyProvider keys, IAuditExportRenderer renderer, TimeZoneInfo? timeZone = null)
{
    private readonly TimeZoneInfo zone = timeZone ?? TimeZoneInfo.Local;
    public TimeZoneInfo Zone => zone;
    public const string Limits = "Copia de consulta, no firma digital ni evidencia autónoma de inmutabilidad. La verificación corresponde a la instantánea completa disponible y a las claves/anclaje configurados en el servidor, no solo a las filas filtradas. No certifica toda la base, conformidad ISO, ausencia de truncamiento de cola sin anclaje externo adicional ni protección frente a quien controle también las claves. El PDF/CSV no permite repetir por sí solo la verificación de la cadena: no contiene claves, manifiesto ni instantáneas antes/después. Los nombres son los registrados en el evento, no se sustituyen por nombres actuales. Controle datos personales/clínicos de los textos y custodia del archivo.";

    public async Task<AuditExportSnapshot> ReadAsync(ClaimsPrincipal principal)
    {
        var actor = await access.RequireAsync(principal, "Audit", _ => true);
        await using var db = await contexts.CreateDbContextAsync();
        await using var tx = await db.Database.BeginTransactionAsync();
        await Require(db, actor.UserId, false);
        var snapshot = await Capture(db, actor.Permissions.CanPrint);
        await Require(db, actor.UserId, false);
        await tx.CommitAsync();
        return snapshot;
    }
    public Task<AuditExportResult> PdfAsync(ClaimsPrincipal principal, AuditExportQuery query) => Export(principal, query, false);
    public Task<AuditExportResult> CsvAsync(ClaimsPrincipal principal, AuditExportQuery query) => Export(principal, query, true);

    private async Task<AuditExportResult> Export(ClaimsPrincipal principal, AuditExportQuery q, bool csv)
    {
        q = Normalize(q); Validate(q);
        if (csv && q.EventId.HasValue) throw new DocumentWorkflowException("El CSV exporta el listado; utilice PDF para un evento individual.");
        var actor = await access.RequireAsync(principal, "Audit", p => p.CanPrint);
        AuditExportSnapshot snapshot;
        await using (var db = await contexts.CreateDbContextAsync())
        {
            await using var tx = await db.Database.BeginTransactionAsync();
            await Require(db, actor.UserId, true);
            snapshot = await Capture(db, true);
            await tx.CommitAsync();
        }
        if (!snapshot.Verification.IsValid || snapshot.Verification.UnprotectedLegacyEntries != 0)
            throw new DocumentWorkflowException("La verificación de auditoría no permite exportar con garantías suficientes. Revise la alerta con el administrador; no se ha reparado ni omitido ningún evento.");
        var rows = Select(snapshot.Rows, q, zone);
        if (q.EventId.HasValue && rows.Count == 0) throw new DocumentWorkflowException("No existe el evento seleccionado.");
        var emission = Guid.NewGuid();
        var metadata = new List<ControlledRecordField> {
            new("Emisión y alcance", $"Centro: {snapshot.Laboratory}\nConsulta: {snapshot.CapturedAtUtc:dd/MM/yyyy HH:mm:ss} UTC; emisión: {emission}\nEmisor actual: {actor.Name}; cuenta: {actor.UserId}\n{Limits}"),
            new("Selección", $"Desde (día local, incluido): {q.From?.ToString("dd/MM/yyyy") ?? "Sin límite"}; hasta (incluido): {q.To?.ToString("dd/MM/yyyy") ?? "Sin límite"}\nZona del servidor: {zone.Id}; límite superior exclusivo al inicio del día siguiente.\nAcción (coincidencia exacta sin distinguir mayúsculas): {Value(q.Action)}\nBúsqueda en usuario, detalle, entidad y acción: {Value(q.Search)}\nEvento individual: {Value(q.EventId)}; filas seleccionadas: {rows.Count}, sin recorte. Orden de presentación por fecha de actividad descendente e ID, no por persistencia. La exportación actual se audita después de capturar esta instantánea y no está dentro de ella."),
            new("Verificación de la instantánea completa", Verification(snapshot)) };
        var hash = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new { Schema = 1, q, snapshot.CapturedAtUtc, snapshot.Verification, snapshot.LastSequence, snapshot.LastPersistedEventId, snapshot.LastLinkHash, snapshot.LastEventHash, rows })));
        metadata.Add(new("Huella de instantánea SHA-256", hash));
        var sections = new List<ControlledRecordSection> { new("QMS-AUD-CONSULTA", "Selección, alcance y verificación", metadata) };
        var fields = rows.Select(r => new ControlledRecordField("Evento · " + r.Id, Row(r), true)).ToList();
        if (rows.Count == 0) fields.Add(new("Resultado", "No hay eventos con estos filtros. La verificación anterior corresponde al historial completo, no a una selección vacía."));
        sections.Add(new("QMS-AUD-EVENTOS", q.EventId.HasValue ? "Evento individual registrado" : "Eventos seleccionados", fields));
        var report = new ControlledRecordReport("QMSFlowDoc", "QMS-AUD / " + emission.ToString("N")[..12], q.EventId.HasValue ? "Ficha de evento de auditoría" : "Extracto del registro de auditoría",
            "Copia de consulta", "1.0", emission.ToString("N"), sections);
        var bytes = csv ? renderer.Csv(rows, metadata, zone) : renderer.Pdf(report);
        await using (var db = await contexts.CreateDbContextAsync())
        {
            await using var tx = await db.Database.BeginTransactionAsync();
            var user = await Require(db, actor.UserId, true);
            DocumentControlSupport.Audit(db, actor.UserId, DocumentControlSupport.Name(user), csv ? "EXPORT_AUDIT_CSV" : "EXPORT_AUDIT_PDF", "AuditExport", emission,
                $"Evento origen {q.EventId}; solicitud {JsonSerializer.Serialize(q)}; consulta {snapshot.CapturedAtUtc:O}; filas {rows.Count}; secuencia al capturar {snapshot.LastSequence}; instantánea SHA-256 {hash}; archivo SHA-256 {Convert.ToHexString(SHA256.HashData(bytes))}");
            await db.SaveChangesAsync(); await tx.CommitAsync();
        }
        return new(bytes, "QMS-AUD_" + emission.ToString("N") + (csv ? ".csv" : ".pdf"), hash, report);
    }

    private async Task<AuditExportSnapshot> Capture(QmsDbContext db, bool canPrint)
    {
        var captured = DateTime.UtcNow;
        var logs = await db.AuditLogs.AsNoTracking().OrderBy(l => l.Timestamp).ThenBy(l => l.Id).ToListAsync();
        var links = await db.AuditChainLinks.AsNoTracking().OrderBy(l => l.Sequence).ToListAsync();
        var verification = AuditChainIntegrityService.Verify(logs, links, keys);
        var sequences = links.GroupBy(l => l.AuditLogId).ToDictionary(g => g.Key, g => (long?)g.First().Sequence);
        var rows = logs.Select(l => new AuditExportRow(l.Id, l.Timestamp, l.UserId, l.UserName, l.Action, l.EntityType, l.EntityId,
            l.Details, l.Reason, l.Result, l.MachineName, l.IntegrityVersion, l.IntegrityHash, sequences.GetValueOrDefault(l.Id))).ToList();
        var tail = links.LastOrDefault();
        var laboratory = await db.SystemSettings.AsNoTracking().Where(s => s.Key == "Laboratory.OrganizationName").Select(s => s.Value).FirstOrDefaultAsync() ?? "QMSFlowDoc";
        return new(captured, laboratory, rows, verification, tail?.Sequence, tail?.AuditLogId, tail?.LinkHash, tail?.EventHash, canPrint);
    }
    private static async Task<QMSFlowDoc.Domain.Identity.ApplicationUser> Require(QmsDbContext db, Guid id, bool print)
    {
        var user = await DocumentControlSupport.PermissionAsync(db, id, "Audit", p => !print || p.CanPrint);
        if (user.LockoutEnabled && user.LockoutEnd > DateTimeOffset.UtcNow) throw new UnauthorizedAccessException("Cuenta bloqueada.");
        return user;
    }
    public static DateTime Utc(DateTime d) => d.Kind == DateTimeKind.Unspecified ? DateTime.SpecifyKind(d, DateTimeKind.Utc) : d.ToUniversalTime();
    public static string LocalTime(DateTime d, TimeZoneInfo zone) => TimeZoneInfo.ConvertTimeFromUtc(Utc(d), zone).ToString("dd/MM/yyyy HH:mm:ss", CultureInfo.InvariantCulture);
    private static string Value(object? v) => v == null || v is string s && string.IsNullOrWhiteSpace(s) ? "No consta" : Convert.ToString(v, CultureInfo.InvariantCulture) ?? "No consta";
    private static AuditExportQuery Normalize(AuditExportQuery q) => q with { Action = q.Action ?? "", Search = q.Search ?? "" };
    private static void Validate(AuditExportQuery q)
    {
        if (q.Search.Length > 500 || q.Action.Length > 100 || q.From > q.To || q.From == DateOnly.MaxValue || q.To == DateOnly.MaxValue || q.EventId == Guid.Empty ||
            q.EventId.HasValue && (q.From.HasValue || q.To.HasValue || q.Action != "" || q.Search != ""))
            throw new DocumentWorkflowException("Filtros de auditoría no válidos: revise fechas/ámbito (búsqueda máxima 500, acción 100 caracteres).");
    }
    public static List<AuditExportRow> Select(IReadOnlyList<AuditExportRow> rows, AuditExportQuery query, TimeZoneInfo zone)
    {
        var q = Normalize(query); Validate(q);
        DateTime? Boundary(DateOnly? d) => d.HasValue ? TimeZoneInfo.ConvertTimeToUtc(d.Value.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified), zone) : null;
        DateTime? start, end;
        try { start = Boundary(q.From); end = Boundary(q.To?.AddDays(1)); }
        catch (ArgumentException) { throw new DocumentWorkflowException("La fecha no se puede interpretar en la zona configurada del servidor."); }
        return rows.Where(l => (!q.EventId.HasValue || l.Id == q.EventId) && (!start.HasValue || Utc(l.Timestamp) >= start) && (!end.HasValue || Utc(l.Timestamp) < end) &&
            (string.IsNullOrWhiteSpace(q.Action) || l.Action.Equals(q.Action, StringComparison.OrdinalIgnoreCase)) &&
            (string.IsNullOrWhiteSpace(q.Search) || new[] { l.UserName, l.Details, l.EntityType, l.Action }.Any(s => s.Contains(q.Search, StringComparison.OrdinalIgnoreCase))))
            .OrderByDescending(l => Utc(l.Timestamp)).ThenBy(l => l.Id).ToList();
    }
    private static string Verification(AuditExportSnapshot s) => $"Resultado interno: {(s.Verification.IsValid ? "Correcto" : "ALERTA")}; eventos disponibles: {s.Rows.Count}; verificados: {s.Verification.VerifiedEntries}; sin protección heredada: {s.Verification.UnprotectedLegacyEntries}\nSecuencia autenticada disponible: {(s.Verification.UsesAuthenticatedSequence ? "Sí" : "No")}\nEventos recuperados conservados: {s.Verification.RecoveredHistoricalEntries}; recuperación: {Value(s.Verification.RecoveryId)}\nÚltima secuencia persistida: {Value(s.LastSequence)}\nEvento de esa secuencia: {Value(s.LastPersistedEventId)}\nHash de enlace en ese punto: {Value(s.LastLinkHash)}\nHash de evento en ese punto: {Value(s.LastEventHash)}\nVersiones de protección registradas: {string.Join(", ", s.Rows.GroupBy(r => r.IntegrityVersion).OrderBy(g => g.Key).Select(g => $"v{g.Key}: {g.Count()}"))}\nLas versiones históricas sin clave no se presentan como autenticadas por HMAC. La ausencia de secuencia autenticada no se sustituye por el evento de fecha más reciente. La recuperación documentada conserva los originales, no elimina su incidencia histórica.";
    private string Row(AuditExportRow r) => $"ID: {r.Id}\nFecha de actividad UTC: {Utc(r.Timestamp):dd/MM/yyyy HH:mm:ss}\nFecha local ({zone.Id}): {LocalTime(r.Timestamp, zone)}\nSecuencia de persistencia: {Value(r.Sequence)}\nUsuario registrado: {Value(r.UserName)}; ID: {Value(r.UserId)}\nAcción: {Value(r.Action)}; resultado: {Value(r.Result)}\nEntidad: {Value(r.EntityType)}; ID: {Value(r.EntityId)}\nDetalle: {Value(r.Details)}\nMotivo: {Value(r.Reason)}\nEquipo registrado: {Value(r.MachineName)}\nVersión de integridad: {r.IntegrityVersion}\nHash del evento: {Value(r.IntegrityHash)}\nInstantáneas antes/después omitidas deliberadamente; su protección se comprueba internamente según versión, sin publicarlas ni acceder a la entidad enlazada.";
}

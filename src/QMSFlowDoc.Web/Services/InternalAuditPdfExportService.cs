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

public enum InternalAuditPdfKind { PROGRAM, DOSSIER, FINDING }
public sealed record InternalAuditPdfRequest(InternalAuditPdfKind Kind, Guid? AuditId = null, Guid? FindingId = null, int? ProgramYear = null);
public sealed record InternalAuditPdfResult(byte[] Bytes, string FileName, string SnapshotHash, ControlledRecordReport Report);
public interface IInternalAuditPdfRenderer { byte[] Render(ControlledRecordReport report); }
public sealed class InternalAuditPdfRenderer : IInternalAuditPdfRenderer
{
    public byte[] Render(ControlledRecordReport report) => new ControlledRecordPdfService().Create(report);
}

/// <summary>Internal audit planning/findings, not the system event log. No business decisions are changed.</summary>
public sealed class InternalAuditPdfExportService(IDbContextFactory<QmsDbContext> contexts, ControlledRecordAccessService access, IInternalAuditPdfRenderer renderer)
{
    public const string Limits = "Copia de consulta: no planifica, aprueba, completa ni cierra auditorías/hallazgos y no crea NC. Estados, nombres, independencia y eficacia son datos declarados, no firmas, identidades o independencia verificadas. Una fecha o texto no prueban ejecución ni eficacia favorable. La aprobación no fija una versión inmutable ni se comprueban ediciones posteriores. Referencias documentales/NC no incorporan contenido, anexos o versiones históricas. No incluye el registro global de eventos. Fechas de origen sin conversión ni zona inferida; emisión UTC. No certifica conformidad ISO ni es copia firmada, cifrada o custodiada automáticamente. Controle información sensible y destinatarios.";

    public async Task<InternalAuditPdfResult> ExportAsync(ClaimsPrincipal principal, InternalAuditPdfRequest q)
    {
        Validate(q);
        var actor = await access.RequireAsync(principal, "Quality", p => p.CanPrint);
        var captured = DateTime.UtcNow; var emission = Guid.NewGuid();
        List<ControlledRecordSection> sections; string laboratory; bool documentMetadata = false;
        await using (var db = await contexts.CreateDbContextAsync())
        {
            await using var tx = await db.Database.BeginTransactionAsync();
            await Require(db, actor.UserId, "Quality");
            laboratory = await db.SystemSettings.AsNoTracking().Where(s => s.Key == "Laboratory.OrganizationName").Select(s => s.Value).FirstOrDefaultAsync() ?? "QMSFlowDoc";
            var query = db.AuditPlans.AsNoTracking();
            if (q.Kind != InternalAuditPdfKind.PROGRAM) query = query.Where(a => a.Id == q.AuditId);
            if (q.ProgramYear.HasValue) query = query.Where(a => a.ProgramYear == q.ProgramYear.Value);
            var plans = (await query.ToListAsync()).OrderBy(a => a.ProgramYear).ThenBy(a => a.ScheduledDate).ThenBy(a => a.Id).ToList();
            if (q.Kind != InternalAuditPdfKind.PROGRAM && plans.Count != 1) throw new DocumentWorkflowException("No existe la auditoría interna seleccionada.");
            var planIds = plans.Select(a => a.Id).ToList();
            var findingQuery = db.AuditFindings.AsNoTracking().Where(f => planIds.Contains(f.AuditPlanId));
            if (q.FindingId.HasValue) findingQuery = findingQuery.Where(f => f.Id == q.FindingId);
            var findings = await findingQuery.OrderBy(f => f.Type).ThenBy(f => f.DueDate).ThenBy(f => f.Id).ToListAsync();
            if (q.Kind == InternalAuditPdfKind.FINDING && findings.Count != 1) throw new DocumentWorkflowException("El hallazgo no pertenece a la auditoría interna seleccionada.");
            var referenceIds = (q.Kind == InternalAuditPdfKind.FINDING ? Enumerable.Empty<Guid?>() : plans.Select(a => a.ReportDocumentId))
                .Concat(q.Kind == InternalAuditPdfKind.PROGRAM ? Enumerable.Empty<Guid?>() : findings.Select(f => f.EvidenceDocumentId)).Where(id => id.HasValue).Select(id => id!.Value).Distinct().ToList();
            var documents = new Dictionary<Guid, DocumentLabel>();
            if (referenceIds.Count > 0)
            {
                try { await Require(db, actor.UserId, "Documents"); documentMetadata = true; }
                catch (DocumentWorkflowException) { /* Quality printing does not grant access to Documents. */ }
                if (documentMetadata) documents = await db.Documents.IgnoreQueryFilters().AsNoTracking().Where(d => referenceIds.Contains(d.Id)).Select(d => new DocumentLabel(d.Id, d.DocCode, d.Title, d.Status, d.IsDeleted)).ToDictionaryAsync(d => d.Id);
            }
            string Reference(Guid? id)
            {
                if (!id.HasValue) return "No consta referencia documental.";
                if (!documentMetadata) return $"Documento ID: {id}. Metadatos omitidos: requieren lectura e impresión vigentes de Documents; no se consulta existencia ni contenido.";
                return documents.TryGetValue(id.Value, out var d) ? $"Documento ID: {id}\nCódigo actual: {V(d.Code)}; título actual: {V(d.Title)}\nEstado actual: {d.Status}; papelera: {V(d.Deleted)}\nReferencia al catálogo actual, no versión histórica ni verificación del archivo/firma." : $"Documento ID: {id}. No localizado en el catálogo consultado; no se sustituye ni se infiere eliminación.";
            }
            var fields = new List<ControlledRecordField>();
            if (q.Kind == InternalAuditPdfKind.PROGRAM)
            {
                fields.Add(new("Selección del programa", $"Año de programa guardado: {(q.ProgramYear.HasValue ? q.ProgramYear.Value.ToString(CultureInfo.InvariantCulture) : "Todos, incluidos años no informados/atípicos")}; auditorías: {plans.Count}. Filtra ProgramYear, no el año de la fecha programada. Orden por año de programa, fecha programada e ID. Sin límite de filas; incluye canceladas. La ausencia de registros no prueba que se haya evaluado la necesidad de auditorías."));
                foreach (var a in plans) fields.Add(new("Auditoría · " + a.Id,
                    $"Título: {V(a.Title)}\nAño de programa: {a.ProgramYear}; fecha programada: {V(a.ScheduledDate)}\n{YearNote(a)}\nEstado registrado: {a.Status}\nAlcance: {V(a.Scope)}\nObjetivos: {V(a.Objectives)}\nCriterios: {V(a.Criteria)}\nAuditor líder declarado: {V(a.LeadAuditor)}\nEquipo auditor declarado: {V(a.InternalAuditors)}\nDeclaración de independencia: {V(a.AuditorIndependenceStatement)}\nFinalización registrada: {V(a.CompletedAt)}\nAprobación declarada: {V(a.ApprovedByName)}; fecha: {V(a.ApprovedAt)}\nReferencia: {Reference(a.ReportDocumentId)}\nHallazgos estructurados registrados: {findings.Count(f => f.AuditPlanId == a.Id)}. Sin inferir ausencia de NC por falta de hallazgos; detalle completo en el expediente.", true));
                if (plans.Count == 0) fields.Add(new("Resultado", "No constan auditorías internas para este año/selección."));
                sections = new() { new("QMS-AI-PROGRAMA", "Programa de auditorías internas", fields) };
            }
            else
            {
                var a = plans.Single();
                if (q.Kind == InternalAuditPdfKind.DOSSIER)
                {
                    fields.Add(new("Identificación y planificación", $"ID: {a.Id}\nTítulo: {V(a.Title)}\nAño de programa: {a.ProgramYear}; fecha programada: {V(a.ScheduledDate)}\n{YearNote(a)}\nEstado registrado: {a.Status}\nAlcance: {V(a.Scope)}\nObjetivos: {V(a.Objectives)}\nCriterios: {V(a.Criteria)}"));
                    fields.Add(new("Equipo e independencia declarados", $"Auditor líder: {V(a.LeadAuditor)}\nEquipo auditor: {V(a.InternalAuditors)}\nDeclaración de independencia: {V(a.AuditorIndependenceStatement)}\nNombres y declaración en texto libre: no verifican competencia, identidad ni independencia efectiva.", true));
                    fields.Add(new("Checklist o puntos verificados (contenido guardado)", V(a.ChecklistJson) + "\nSe imprime el campo ChecklistJson tal como consta (JSON o texto libre). No se ejecuta ni se valida su esquema, contenido o realización."));
                    fields.Add(new("Informe y seguimiento registrados", $"Resumen/informe: {V(a.SummaryReport)}\nConclusiones: {V(a.Conclusions)}\nAcciones de seguimiento: {V(a.FollowUpActions)}\nFinalización registrada: {V(a.CompletedAt)}"));
                    fields.Add(new("Aprobación y referencia", $"Nombre declarado: {V(a.ApprovedByName)}\nFecha registrada: {V(a.ApprovedAt)}\nNotas: {V(a.ApprovalNotes)}\nReferencia del informe: {Reference(a.ReportDocumentId)}\nNo se infiere aprobación vigente de esta versión ni firma digital.", true));
                    sections = new() { new("QMS-AI-EXPEDIENTE", "Expediente de auditoría interna", fields) };
                }
                else
                {
                    fields.Add(new("Contexto mínimo del hallazgo", $"Auditoría ID: {a.Id}; año de programa guardado: {a.ProgramYear}\nFecha programada: {V(a.ScheduledDate)}; estado registrado: {a.Status}\nNo se incluyen título/alcance, checklist, informe del padre ni hallazgos hermanos."));
                    sections = new() { new("QMS-AI-HALLAZGO", "Ficha individual de hallazgo", fields) };
                }
                var findingFields = new List<ControlledRecordField>();
                if (q.Kind == InternalAuditPdfKind.DOSSIER) findingFields.Add(new("Alcance de hallazgos", $"Registros estructurados: {findings.Count}, sin recorte. Orden por tipo almacenado, plazo e ID; no es cronología de alta. El modelo no guarda fecha de alta, estado de cierre, fecha/actor de verificación ni eliminación lógica del hallazgo. No se reconstruyen registros borrados físicamente."));
                foreach (var f in findings) findingFields.Add(new("Hallazgo · " + f.Id, $"ID: {f.Id}; auditoría de origen: {f.AuditPlanId}\nTipo registrado: {f.Type}\nRequisito ISO referenciado (texto no validado): {V(f.IsoRequirement)}\nDescripción: {V(f.Description)}\nResponsable declarado: {V(f.Responsible)}\nPlazo: {V(f.DueDate)}\nRevisión de eficacia guardada: {V(f.EffectivenessReview)}\nNC referenciada (solo ID): {V(f.RelatedNCId)}\n{NCNote(f)}\nEvidencia: {Reference(f.EvidenceDocumentId)}\nEl texto de eficacia no prueba cierre formal ni eficacia favorable. El modelo no aporta estado/fecha/actor de cierre o verificación independiente.", true));
                if (findings.Count == 0) findingFields.Add(new("Resultado", "No constan hallazgos estructurados; no equivale a un dictamen favorable ni a ausencia de no conformidades."));
                if (q.Kind == InternalAuditPdfKind.FINDING) sections[0] = sections[0] with { Fields = fields.Concat(findingFields).ToList() };
                else sections.Add(new("QMS-AI-HALLAZGOS", "Hallazgos y seguimiento registrados", findingFields));
            }
            await tx.CommitAsync();
        }
        var hash = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new { Schema = 1, q, captured, sections })));
        sections[0] = sections[0] with { Fields = new[] { new ControlledRecordField("Emisión y límites", $"Centro: {laboratory}\nConsulta: {captured:dd/MM/yyyy HH:mm:ss} UTC; emisión: {emission}\nEmisor actual: {actor.Name}; cuenta: {actor.UserId}\nHuella de instantánea SHA-256: {hash}\n{Limits}") }.Concat(sections[0].Fields).ToList() };
        var title = q.Kind == InternalAuditPdfKind.PROGRAM ? q.ProgramYear.HasValue ? $"Programa de auditorías internas · {q.ProgramYear}" : "Programa de auditorías internas · todos los años" : q.Kind == InternalAuditPdfKind.DOSSIER ? "Expediente de auditoría interna" : "Ficha de hallazgo de auditoría interna";
        var report = new ControlledRecordReport("QMSFlowDoc", "QMS-AI / " + emission.ToString("N")[..12], title, "Copia de consulta", "1.0", emission.ToString("N"), sections);
        var bytes = renderer.Render(report);
        await using (var db = await contexts.CreateDbContextAsync())
        {
            await using var tx = await db.Database.BeginTransactionAsync(); var user = await Require(db, actor.UserId, "Quality");
            if (documentMetadata) await Require(db, actor.UserId, "Documents");
            DocumentControlSupport.Audit(db, actor.UserId, DocumentControlSupport.Name(user), "EXPORT_INTERNAL_AUDIT_PDF", q.Kind == InternalAuditPdfKind.PROGRAM ? "InternalAuditPdf" : q.Kind == InternalAuditPdfKind.DOSSIER ? nameof(AuditPlan) : nameof(AuditFinding), q.FindingId ?? q.AuditId ?? Guid.Empty,
                $"Emisión {emission}; solicitud {JsonSerializer.Serialize(q)}; captura {captured:O}; instantánea SHA-256 {hash}; PDF SHA-256 {Convert.ToHexString(SHA256.HashData(bytes))}");
            await db.SaveChangesAsync(); await tx.CommitAsync();
        }
        return new(bytes, "QMS-AI_" + emission.ToString("N") + ".pdf", hash, report);
    }
    private sealed record DocumentLabel(Guid Id, string Code, string Title, DocumentStatus Status, bool Deleted);
    private static async Task<QMSFlowDoc.Domain.Identity.ApplicationUser> Require(QmsDbContext db, Guid id, string section)
    {
        var user = await DocumentControlSupport.PermissionAsync(db, id, section, p => p.CanPrint);
        if (user.LockoutEnabled && user.LockoutEnd > DateTimeOffset.UtcNow) throw new UnauthorizedAccessException("Cuenta bloqueada."); return user;
    }
    private static void Validate(InternalAuditPdfRequest q)
    {
        if (!Enum.IsDefined(q.Kind) || q.ProgramYear is < 1 or > 9999 || q.AuditId == Guid.Empty || q.FindingId == Guid.Empty ||
            (q.Kind == InternalAuditPdfKind.PROGRAM ? q.AuditId.HasValue || q.FindingId.HasValue : !q.AuditId.HasValue || q.ProgramYear.HasValue) ||
            (q.Kind == InternalAuditPdfKind.FINDING ? !q.FindingId.HasValue : q.FindingId.HasValue)) throw new DocumentWorkflowException("Seleccione programa/año, auditoría o hallazgo con un ámbito válido.");
    }
    public static List<AuditPlan> SelectProgram(IEnumerable<AuditPlan> rows, int? year)
    {
        Validate(new(InternalAuditPdfKind.PROGRAM, ProgramYear: year)); return rows.Where(a => !year.HasValue || a.ProgramYear == year).OrderBy(a => a.ProgramYear).ThenBy(a => a.ScheduledDate).ThenBy(a => a.Id).ToList();
    }
    public static string YearNote(AuditPlan a) => a.ProgramYear is < 1 or > 9999 ? "Año de programa ausente/atípico: se conserva el valor, sin sustituirlo por el año actual o el de la fecha." : a.ScheduledDate != DateTime.MinValue && a.ScheduledDate.Year != a.ProgramYear ? "Año de programa distinto al de la fecha programada; se conservan ambos sin conciliarlos automáticamente." : "El año de programa se conserva tal como consta, sin inferir cobertura anual completa.";
    public static string NCNote(AuditFinding f) => f.RelatedNCId.HasValue ? "Referencia a NC presente: no se consulta su existencia, contenido, estado ni cierre; no acredita creación o resolución." : f.Type is FindingType.MINOR_NC or FindingType.MAJOR_NC ? "Hallazgo clasificado como NC sin referencia a una NC vinculada; no se crea automáticamente." : "Sin NC referenciada; no se infiere obligación ni ausencia de NC a partir de este texto.";
    private static string V(object? v) => v switch { null => "No consta", string s when string.IsNullOrWhiteSpace(s) => "No consta", DateTime d when d == DateTime.MinValue => "No consta (fecha sin informar)", DateTime d => d.ToString("dd/MM/yyyy HH:mm:ss", CultureInfo.InvariantCulture), bool b => b ? "Sí" : "No", _ => Convert.ToString(v, CultureInfo.InvariantCulture) ?? "No consta" };
}

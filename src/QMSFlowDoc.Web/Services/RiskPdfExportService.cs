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

public sealed record RiskPdfResult(byte[] Bytes, string FileName, string SnapshotHash, ControlledRecordReport Report);
public interface IRiskPdfRenderer { byte[] Render(ControlledRecordReport report); }
public sealed class RiskPdfRenderer : IRiskPdfRenderer
{
    public byte[] Render(ControlledRecordReport report) => new ControlledRecordPdfService().Create(report);
}

/// <summary>Read-only copies: current criteria are not represented as historical approval criteria.</summary>
public sealed class RiskPdfExportService(IDbContextFactory<QmsDbContext> contexts, ControlledRecordAccessService access, IRiskPdfRenderer renderer)
{
    public const string Limits = "Copia de consulta: no acepta, mitiga, retira, aprueba ni cierra riesgos. Puntuaciones/niveles son cálculos informativos con datos y criterios actuales, no validación clínica ni prueba de controles implantados. Sin reconstrucción de criterios históricos ni cambios de matriz. Nombres, estados y aprobación son datos declarados, no firmas o identidades verificadas. La aprobación no fija una versión inmutable ni se comprueban ediciones posteriores. No incorpora auditoría global ni anexos/versiones documentales. Fechas de origen sin conversión/zona inferida; emisión UTC. No certifica conformidad ISO ni es archivo firmado, cifrado o custodiado automáticamente. Controle datos sensibles, destinatarios y retención.";
    public async Task<RiskPdfResult> ExportAsync(ClaimsPrincipal principal, Guid? riskId = null)
    {
        if (riskId == Guid.Empty) throw new DocumentWorkflowException("Seleccione un riesgo válido.");
        var actor = await access.RequireAsync(principal, "Quality", p => p.CanPrint);
        var captured = DateTime.UtcNow; var emission = Guid.NewGuid();
        List<ControlledRecordSection> sections; string laboratory; bool documentMetadata = false;
        await using (var db = await contexts.CreateDbContextAsync())
        {
            await using var tx = await db.Database.BeginTransactionAsync();
            await Require(db, actor.UserId, "Quality");
            laboratory = await db.SystemSettings.AsNoTracking().Where(s => s.Key == "Laboratory.OrganizationName").Select(s => s.Value).FirstOrDefaultAsync() ?? "QMSFlowDoc";
            var criteria = Criteria.From(await db.SystemSettings.AsNoTracking().Where(s => s.Key.StartsWith("Improvement.RiskMatrix.")).ToDictionaryAsync(s => s.Key, s => s.Value));
            var query = db.Risks.AsNoTracking(); if (riskId.HasValue) query = query.Where(r => r.Id == riskId);
            var rows = (await query.ToListAsync()).OrderByDescending(r => Score(r.Likelihood, r.Impact) ?? -1).ThenBy(r => r.Title, StringComparer.Ordinal).ThenBy(r => r.Id).ToList();
            if (riskId.HasValue && rows.Count == 0) throw new DocumentWorkflowException("No existe el riesgo seleccionado.");
            var ids = rows.Where(r => r.EvidenceDocumentId.HasValue).Select(r => r.EvidenceDocumentId!.Value).Distinct().ToList();
            var documents = new Dictionary<Guid, DocumentLabel>();
            if (ids.Count > 0)
            {
                try { await Require(db, actor.UserId, "Documents"); documentMetadata = true; }
                catch (DocumentWorkflowException) { /* Quality does not grant document metadata access. */ }
                if (documentMetadata) documents = await db.Documents.IgnoreQueryFilters().AsNoTracking().Where(d => ids.Contains(d.Id)).Select(d => new DocumentLabel(d.Id, d.DocCode, d.Title, d.Status, d.IsDeleted)).ToDictionaryAsync(d => d.Id);
            }
            string Evidence(Risk r)
            {
                if (!r.EvidenceDocumentId.HasValue) return "No consta referencia documental.";
                var id = r.EvidenceDocumentId.Value;
                if (!documentMetadata) return $"Documento ID: {id}. Metadatos omitidos: requieren lectura e impresión vigentes de Documents; no se consulta existencia ni contenido.";
                return documents.TryGetValue(id, out var d) ? $"Documento ID: {id}\nCódigo actual: {V(d.Code)}; título actual: {V(d.Title)}\nEstado actual: {d.Status}; papelera: {V(d.Deleted)}\nReferencia al catálogo actual, no versión histórica ni verificación del archivo/firma." : $"Documento ID: {id}. No localizado en el catálogo consultado; no se sustituye ni se infiere eliminación.";
            }
            sections = new() { new("QMS-RIESGO-CRITERIOS", "Criterios actuales de la consulta", criteria.Fields()) };
            var fields = new List<ControlledRecordField>();
            if (!riskId.HasValue) fields.Add(new("Selección", $"Ámbito: Todos los riesgos almacenados, incluidos retirados; registros: {rows.Count}. Sin límite de filas. Orden por puntuación inicial válida descendente, título e ID; valores no evaluables al final. No se filtra por estado ni se infiere que una retirada elimine su evidencia."));
            foreach (var r in rows)
            {
                var rating = $"Probabilidad inicial: {V(r.Likelihood)} ({(int)r.Likelihood}); impacto inicial: {V(r.Impact)} ({(int)r.Impact})\nPuntuación inicial informativa P x I: {V(Score(r.Likelihood, r.Impact))}; nivel con criterios actuales: {criteria.Level(Score(r.Likelihood, r.Impact))}\nProbabilidad residual: {V(r.ResidualLikelihood)}; impacto residual: {V(r.ResidualImpact)}\nPuntuación residual informativa P x I: {V(Score(r.ResidualLikelihood, r.ResidualImpact))}; nivel con criterios actuales: {criteria.Level(Score(r.ResidualLikelihood, r.ResidualImpact))}\nSin dos valores válidos de 1 a 5 no se calcula puntuación; un residual ausente no es cero ni aceptación. No se presume que la valoración residual se realizara después de implantar medidas.";
                if (!riskId.HasValue)
                {
                    fields.Add(new("Riesgo · " + r.Id, $"Título: {V(r.Title)}\nCategoría: {V(r.Category)}; estado registrado: {V(r.Status)}\n{rating}\nResponsable declarado: {V(r.Responsible)}; propietario nominal guardado: {V(r.OwnerName)}; propietario ID: {V(r.OwnerUserId)}\nPlazo: {V(r.DueDate)}; revisión de eficacia: {V(r.EffectivenessReviewDate)}\nAprobación declarada: {V(r.ApprovedByName)}; fecha: {V(r.ApprovedAt)}\nReferencia: {Evidence(r)}\nPlanes, oportunidad, eficacia y notas completos en la ficha individual.", true));
                    continue;
                }
                fields.Add(new("Identificación y situación", $"ID: {r.Id}\nTítulo: {V(r.Title)}\nDescripción: {V(r.Description)}\nCategoría: {V(r.Category)}; estado registrado: {V(r.Status)}\nAlta registrada: {V(r.CreatedAt)}\nÚltima actualización registrada: {V(r.UpdatedAt)}\nResponsable declarado (texto): {V(r.Responsible)}\nPropietario nominal guardado: {V(r.OwnerName)}; propietario ID: {V(r.OwnerUserId)}\nLos nombres/ID no se resuelven contra Personal ni se convierten en firmas."));
                fields.Add(new("Valoración inicial y residual", rating, true));
                fields.Add(new("Mitigación, oportunidad y acción", $"Plan de mitigación: {V(r.MitigationPlan)}\nOportunidad: {V(r.Opportunity)}\nPlan de acción: {V(r.ActionPlan)}\nPlazo: {V(r.DueDate)}\nSe conservan ambos planes por separado; no se sustituye uno por otro ni se infiere ejecución."));
                fields.Add(new("Eficacia y aprobación registradas", $"Revisión de eficacia: {V(r.EffectivenessReview)}\nFecha de revisión de eficacia: {V(r.EffectivenessReviewDate)}\nNombre de aprobación declarado: {V(r.ApprovedByName)}\nFecha de aprobación: {V(r.ApprovedAt)}\nNotas: {V(r.ApprovalNotes)}\nUn texto/fecha o el estado ACCEPTED/MITIGATED no prueban por sí mismos eficacia favorable, aceptación formal vigente o verificación independiente.", true));
                fields.Add(new("Referencia documental", Evidence(r), true));
            }
            if (rows.Count == 0) fields.Add(new("Resultado", "No constan riesgos almacenados; no se infiere ausencia de riesgos en el laboratorio."));
            sections.Add(new(riskId.HasValue ? "QMS-RIESGO-FICHA" : "QMS-RIESGO-MATRIZ", riskId.HasValue ? "Ficha individual del riesgo" : "Matriz de riesgos registrados", fields));
            await tx.CommitAsync();
        }
        var hash = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new { Schema = 1, riskId, captured, sections })));
        sections[0] = sections[0] with { Fields = new[] { new ControlledRecordField("Emisión y límites", $"Centro: {laboratory}\nConsulta: {captured:dd/MM/yyyy HH:mm:ss} UTC; emisión: {emission}\nEmisor actual: {actor.Name}; cuenta: {actor.UserId}\nHuella de instantánea SHA-256: {hash}\n{Limits}") }.Concat(sections[0].Fields).ToList() };
        var report = new ControlledRecordReport("QMSFlowDoc", "QMS-RIESGO / " + emission.ToString("N")[..12], riskId.HasValue ? "Ficha de riesgo y seguimiento" : "Matriz de riesgos y criterios", "Copia de consulta", "1.0", emission.ToString("N"), sections);
        var bytes = renderer.Render(report);
        await using (var db = await contexts.CreateDbContextAsync())
        {
            await using var tx = await db.Database.BeginTransactionAsync(); var user = await Require(db, actor.UserId, "Quality");
            if (documentMetadata) await Require(db, actor.UserId, "Documents");
            DocumentControlSupport.Audit(db, actor.UserId, DocumentControlSupport.Name(user), "EXPORT_RISK_PDF", riskId.HasValue ? nameof(Risk) : "RiskPdf", riskId ?? Guid.Empty,
                $"Emisión {emission}; riesgo {riskId}; captura {captured:O}; criterios actuales no históricos; instantánea SHA-256 {hash}; PDF SHA-256 {Convert.ToHexString(SHA256.HashData(bytes))}");
            await db.SaveChangesAsync(); await tx.CommitAsync();
        }
        return new(bytes, "QMS-RIESGO_" + emission.ToString("N") + ".pdf", hash, report);
    }
    private sealed record DocumentLabel(Guid Id, string Code, string Title, DocumentStatus Status, bool Deleted);
    private static async Task<QMSFlowDoc.Domain.Identity.ApplicationUser> Require(QmsDbContext db, Guid id, string section)
    {
        var user = await DocumentControlSupport.PermissionAsync(db, id, section, p => p.CanPrint);
        if (user.LockoutEnabled && user.LockoutEnd > DateTimeOffset.UtcNow) throw new UnauthorizedAccessException("Cuenta bloqueada."); return user;
    }
    public static int? Score(RiskLikelihood? probability, RiskImpact? impact) => probability.HasValue && impact.HasValue && Enum.IsDefined(probability.Value) && Enum.IsDefined(impact.Value) ? (int)probability.Value * (int)impact.Value : null;
    private static string V(object? v) => v switch { null => "No consta", string s when string.IsNullOrWhiteSpace(s) => "No consta", DateTime d when d == DateTime.MinValue => "No consta (fecha sin informar)", DateTime d => d.ToString("dd/MM/yyyy HH:mm:ss", CultureInfo.InvariantCulture), bool b => b ? "Sí" : "No", _ => Convert.ToString(v, CultureInfo.InvariantCulture) ?? "No consta" };

    public sealed record Criteria(int Low, int Medium, int High, string ThresholdSource, string Probability, string Impact, string Acceptance, string TextSources)
    {
        public bool Valid => Low < Medium && Medium < High;
        public string Level(int? score) => !score.HasValue ? "No evaluable (componentes ausentes o inválidos)" : !Valid ? "No evaluable (umbrales efectivos no estrictamente crecientes)" : score <= Low ? "Bajo" : score <= Medium ? "Medio" : score <= High ? "Alto" : "Crítico";
        public static Criteria From(IReadOnlyDictionary<string, string> settings)
        {
            const string prefix = "Improvement.RiskMatrix."; var origins = new List<string>();
            int Read(string name, int fallback)
            {
                if (settings.TryGetValue(prefix + name, out var raw) && int.TryParse(raw, out var n)) { origins.Add($"{name} guardado: {raw}"); return n; }
                origins.Add($"{name} guardado: {(settings.ContainsKey(prefix + name) ? V(settings[prefix + name]) + " (no interpretable)" : "No consta")}; se usa defecto {fallback}"); return fallback;
            }
            var low = Math.Clamp(Read("LowMax", 5), 1, 24);
            var medium = Math.Clamp(Math.Max(Read("MediumMax", 11), low + 1), 2, 25);
            var high = Math.Clamp(Math.Max(Read("HighMax", 15), medium + 1), 3, 25);
            var texts = new List<string>();
            string Text(string name, string fallback) { var exists = settings.TryGetValue(prefix + name, out var value); texts.Add(name + ": " + (exists ? "Texto guardado actual (puede estar vacío)" : "Valor por defecto, no texto guardado")); return exists ? value! : fallback; }
            var p = Text("LikelihoodCriteria", "1 Rara: evento excepcional.\n2 Improbable: poco frecuente.\n3 Posible: puede ocurrir.\n4 Probable: ocurre de forma recurrente.\n5 Casi segura: se espera que ocurra.");
            var i = Text("ImpactCriteria", "1 Insignificante: sin impacto en resultados o pacientes.\n2 Menor: impacto limitado y controlable.\n3 Moderado: afecta proceso o requiere accion correctiva.\n4 Mayor: posible impacto en resultados o servicio.\n5 Catastrofico: impacto grave en seguridad del paciente o acreditacion.");
            var a = Text("AcceptanceCriteria", "Riesgo residual bajo: aceptable. Medio: requiere seguimiento. Alto o critico: requiere aprobacion formal, plan de accion y revision de eficacia.");
            return new(low, medium, high, string.Join("; ", origins), p, i, a, string.Join("\n", texts));
        }
        public IReadOnlyList<ControlledRecordField> Fields() => new[] {
            new ControlledRecordField("Temporalidad y origen de criterios", "Criterios actuales, no necesariamente los usados al valorar o aprobar el riesgo. Sin versión histórica vinculada; defectos y normalización según pantalla, no se guardan ajustes al imprimir.\n" + TextSources),
            new ControlledRecordField("Umbrales guardados y efectivos", $"{ThresholdSource}\nEfectivos tras normalización: bajo <= {Low}; medio <= {Medium}; alto <= {High}; crítico > {High}.\nNormalización: bajo entre 1 y 24; medio al menos bajo+1, entre 2 y 25; alto al menos medio+1, entre 3 y 25.\nOrden efectivo estrictamente creciente: {V(Valid)}. Si no lo es, no se asignan niveles en la copia, aunque se conservan los valores."),
            new ControlledRecordField("Criterios de probabilidad", V(Probability), true),
            new ControlledRecordField("Criterios de impacto", V(Impact), true),
            new ControlledRecordField("Criterios de aceptación residual", V(Acceptance) + "\nTexto de criterio, no aceptación automática de los riesgos de esta copia.", true) };
    }
}

using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using QMSFlowDoc.Application.Services.Documents;
using QMSFlowDoc.Domain.Entities;
using QMSFlowDoc.Infrastructure.Services.Documents;

namespace QMSFlowDoc.Web.Services;

public sealed record AmfeExport(byte[] Bytes, string FileName, string ContentType);

public sealed partial class AmfeService
{
    public static string StateName(AmfeState state) => state switch
    {
        AmfeState.Draft => "Borrador", AmfeState.Reviewed => "Revisado", AmfeState.Approved => "Aprobado",
        AmfeState.Accepted => "Aceptado / beneficio verificado", AmfeState.Retired => "Retirado", _ => "No reconocido"
    };
    public static string LevelName(AmfeLevel level) => level switch
    {
        AmfeLevel.Low => "Bajo", AmfeLevel.Moderate => "Moderado", AmfeLevel.High => "Alto",
        AmfeLevel.Critical => "Crítico", _ => "Sin evaluar"
    };
    public static string ClinicalNames(AmfeClinicalTrigger triggers) => triggers == AmfeClinicalTrigger.None ? "Sin supuesto cualitativo declarado" :
        string.Join("; ", new[]
        {
            triggers.HasFlag(AmfeClinicalTrigger.PatientIdentity) ? "Identidad del paciente" : null,
            triggers.HasFlag(AmfeClinicalTrigger.CriticalDataIntegrity) ? "Integridad crítica de datos" : null,
            triggers.HasFlag(AmfeClinicalTrigger.VitalFinding) ? "Hallazgo de riesgo vital" : null
        }.Where(s => s != null));
    public static string ActionName(string action) => action switch
    {
        "SAVE_DRAFT" => "Guardar borrador", "PREPARE_TEMPLATE" => "Preparar propuesta del anexo",
        "REVIEW" => "Revisión", "APPROVE" => "Aprobación", "APPROVE_METHOD" => "Aprobar metodología",
        "CLEAR_OVERRIDE" => "Autorizar levantamiento del override residual", "ACCEPT" => "Aceptar residual / verificar beneficio",
        "RETIRE" => "Retirada motivada", _ => action
    };
    public static string StageName(AmfeStage stage) => stage switch
    {
        AmfeStage.Initial => "Inicial", AmfeStage.PlannedResidual => "Residual previsto (no demuestra eficacia)",
        _ => "Residual observado"
    };
    private static string V(object? v) => v switch
    {
        null => "No consta", string s when string.IsNullOrWhiteSpace(s) => "No consta",
        DateTime d => d.ToString("dd/MM/yyyy"), _ => v.ToString() ?? "No consta"
    };
    private static string RatingText(AmfeMethod? method, AmfeSnapshot form, AmfeStage stage)
    {
        var risk = form.Risk!;
        if (method == null) return "Sin edición metodológica aprobada vinculada. Valoración pendiente, no se usa un método por defecto.";
        var rating = AmfeCalculator.Rate(method, risk, stage, form.ResidualClinicalOverrideCleared);
        var p = stage == AmfeStage.Initial ? risk.Probability : stage == AmfeStage.PlannedResidual ? risk.PlannedProbability : risk.ObservedProbability;
        var d = stage == AmfeStage.Initial ? risk.Detection : stage == AmfeStage.PlannedResidual ? risk.PlannedDetection : risk.ObservedDetection;
        return $"P {V(p)} × S {V(risk.Severity)} × D {V(d)}; NPR {V(rating.Npr)}; nivel {LevelName(rating.Level)}. " +
            $"Override S=5 y P×D: {(rating.QuantitativeOverride ? "Sí" : "No")}; override clínico activo: {(rating.ClinicalOverride ? "Sí" : "No")}." +
            (rating.PlannedOnly ? "\nPREVISTO: no computa como control implantado ni eficacia real." : "") +
            (rating.EffectivenessMissing ? "\nOBSERVADO SIN EVIDENCIA COMPLETA: no acredita eficacia ni permite aceptación." : "") +
            (!rating.Npr.HasValue ? "\nComponentes incompletos; el NPR ausente no equivale a cero ni a riesgo aceptable." : "");
    }

    public async Task<AmfeExport> ExportAsync(ClaimsPrincipal principal, bool csv = false, Guid? recordId = null)
    {
        if (recordId == Guid.Empty) throw new DocumentWorkflowException("Seleccione un expediente válido.");
        List<AmfeRecord> roots; ApplicationUserHolder issuer;
        var captured = Now;
        string laboratory;
        await using (var db = await contexts.CreateDbContextAsync())
        {
            await using var tx = await db.Database.BeginTransactionAsync();
            var user = await Require(db, principal, p => p.CanPrint);
            roots = await History(db);
            if (recordId.HasValue && !roots.Any(r => r.Id == recordId)) throw new DocumentWorkflowException("No se encuentra el expediente.");
            laboratory = await db.SystemSettings.Where(s => s.Key == "Laboratory.OrganizationName").Select(s => s.Value).FirstOrDefaultAsync() ?? "QMSFlowDoc";
            issuer = new(user.Id, DocumentControlSupport.Name(user));
            await tx.CommitAsync();
        }
        var selected = roots.Where(r => !recordId.HasValue || r.Id == recordId).OrderBy(r => r.Code, StringComparer.Ordinal).ToList();
        var methods = Methods(roots);
        var sections = new List<ControlledRecordSection>
        {
            new("AMFE-ALCANCE", "Alcance y trazabilidad", new[]
            {
                new ControlledRecordField("Emisión", $"Captura {captured:dd/MM/yyyy HH:mm:ss} UTC; emisor {issuer.Name}; cuenta {issuer.Id}"),
                new ControlledRecordField("Límites", "Copia de consulta del maestro AMFE. No es una aprobación nueva ni certifica conformidad ISO. Incluye la última revisión de los expedientes seleccionados y su edición metodológica vinculada; no convierte el histórico P×I. Los residuales previstos no son eficacia observada. No contiene archivos anexos ni datos de pacientes. La firma de una decisión consta en el historial, no es una firma digital de este PDF. Custodiar versiones y copias conforme al PNT del centro.")
            })
        };
        foreach (var record in selected)
        {
            var entry = Latest(record); var form = Form(entry);
            var fields = new List<ControlledRecordField>
            {
                new("Identificación y revisión", $"{record.Code}; ID {record.Id}; revisión {entry.Sequence}; ID revisión {entry.Id}\nEstado {StateName(form.State)}; acción {ActionName(entry.Action)}; autor registrado {entry.RecordedByName}; cuenta {entry.RecordedByUserId}; fecha {entry.RecordedUtc:dd/MM/yyyy HH:mm:ss} UTC\nMotivo {entry.Reason}\nCondiciones/decisiones {V(form.DecisionConditions)}")
            };
            if (form.Method is { } config)
                fields.Add(new("Configuración de metodología", $"Edición {config.Edition}; bajo ≤{config.LowMax}; moderado ≤{config.ModerateMax}; alto ≤{config.HighMax}; crítico superior u override. S=5 y P×D≥{config.MaximumSeverityOverrideProduct}. Rodaje mínimo: {config.MinimumObservationMonths} meses o prueba trazadora.\nP:\n{config.ProbabilityScale}\nS:\n{config.SeverityScale}\nD:\n{config.DetectionScale}\nAceptación:\n{config.AcceptanceCriteria}\nVersión documental de origen {V(config.SourceDocumentVersionId)}"));
            if (form.Risk is { } risk)
            {
                var method = methods.SingleOrDefault(m => m.Id == risk.MethodRevisionId);
                fields.Add(new("Fallo, daño y controles", $"{risk.Title}\nFase {V(risk.Phase)}\nModo de fallo {V(risk.FailureMode)}\nCausas {V(risk.Causes)}\nDaño clínico {V(risk.ClinicalHarm)}\nControles actuales declarados {V(risk.CurrentControls)}\nFuente {V(risk.InformationSource)}\nIncertidumbre de estimación {V(risk.EstimationUncertainty)}\nSupuestos clínicos {ClinicalNames(risk.ClinicalTriggers)}"));
                fields.Add(new("Metodología fijada", method == null ? "Sin metodología aprobada vinculada" :
                    $"Edición {method.Edition}; revisión aprobada {method.Id}\nP:\n{method.Rules.ProbabilityScale}\nS:\n{method.Rules.SeverityScale}\nD:\n{method.Rules.DetectionScale}\nCriterios {method.Rules.AcceptanceCriteria}"));
                foreach (var stage in Enum.GetValues<AmfeStage>()) fields.Add(new(StageName(stage), RatingText(method?.Rules, form, stage), true));
                fields.Add(new("Fundamento de la verificación", risk.VerificationBasis switch
                {
                    AmfeVerificationBasis.ObservationPeriod => $"Periodo de observación; mínimo de la edición vinculada: {method?.Rules.MinimumObservationMonths} meses.",
                    AmfeVerificationBasis.TracerTest => "Prueba trazadora documentada. No sustituir por una mejora solamente planificada.",
                    _ => "Sin fundamento de verificación declarado."
                }, true));
                fields.Add(new("Acción y eficacia", $"Plan {V(risk.MitigationPlan)}\nRecursos {V(risk.Resources)}\nResponsable {V(risk.Responsible)}; plazo {V(risk.DueDate)}; próxima revisión {V(risk.NextReviewDate)}\nImplantación {V(risk.ControlsImplementedOn)}; verificación {V(risk.EffectivenessVerifiedOn)}; verificador ID {V(risk.VerifiedByUserId)}\nEvidencia {V(risk.EffectivenessEvidence)}; versión documental {V(risk.EvidenceDocumentVersionId)}\nComunicación residual {V(risk.ResidualCommunication)}\nOverride cualitativo residual levantado por decisión expresa: {(form.ResidualClinicalOverrideCleared ? "Sí (consultar historial)" : "No")}"));
                fields.Add(new("Referencias sin duplicar planes", string.Join("\n", risk.Links.Select(l => $"{l.Type}: {l.RecordId}"))));
            }
            if (form.Opportunity is { } opp)
            {
                fields.Add(new("Oportunidad (sin puntuación AMFE)", $"{opp.Title}\nÁmbito {V(opp.Scope)}\nOrigen {V(opp.Origin)}\nBeneficio esperado {V(opp.ExpectedBenefit)}\nFactibilidad {V(opp.Feasibility)}\nRecursos {V(opp.Resources)}\nNuevos riesgos y controles {V(opp.NewRisksAndControls)}\nResponsable {V(opp.Responsible)}; plazo {V(opp.DueDate)}\nEvidencia final {V(opp.BenefitEvidence)}\nVersión documental {V(opp.EvidenceDocumentVersionId)}\nReferencias {string.Join("; ", opp.Links.Select(l => $"{l.Type}: {l.RecordId}"))}"));
            }
            if (recordId.HasValue)
                foreach (var old in record.Revisions.OrderBy(r => r.Sequence))
                    fields.Add(new("Historial · revisión " + old.Sequence, $"{old.Id}; {ActionName(old.Action)}; {StateName(Form(old).State)}\n{old.RecordedUtc:dd/MM/yyyy HH:mm:ss} UTC; {old.RecordedByName}; cuenta {old.RecordedByUserId}\nMotivo/decisión {old.Reason}", true));
            sections.Add(new(record.Code, form.Risk?.Title ?? form.Opportunity?.Title ?? "Metodología AMFE", fields));
        }
        var snapshotHash = Digest(new { captured, recordId, sections });
        var report = new ControlledRecordReport(laboratory, "ANX-CIT-005 / " + snapshotHash[..12],
            recordId.HasValue ? "Ficha AMFE / oportunidad y revisiones" : "Matriz AMFE y oportunidades",
            "Copia de consulta", "AMFE-1.0", snapshotHash, sections);
        var bytes = csv ? Encoding.UTF8.GetBytes("\uFEFF" + Csv(selected, methods)) : renderer.Render(report);
        await using (var db = await contexts.CreateDbContextAsync())
        {
            await using var tx = await db.Database.BeginTransactionAsync();
            var user = await Require(db, principal, p => p.CanPrint);
            DocumentControlSupport.Audit(db, user.Id, DocumentControlSupport.Name(user), csv ? "EXPORT_AMFE_CSV" : "EXPORT_AMFE_PDF",
                "AmfeExport", recordId ?? Guid.Empty, $"Captura {captured:O}; instantánea SHA256 {snapshotHash}; archivo SHA256 {Convert.ToHexString(SHA256.HashData(bytes))}");
            await db.SaveChangesAsync(); await tx.CommitAsync();
        }
        return new(bytes, "QMS-AMFE-" + snapshotHash[..12] + (csv ? ".csv" : ".pdf"), csv ? "text/csv;charset=utf-8" : "application/pdf");
    }

    private sealed record ApplicationUserHolder(Guid Id, string Name);
    private static string Csv(List<AmfeRecord> records, List<AmfeMethodChoice> methods)
    {
        static string Cell(object? value)
        {
            var s = value?.ToString() ?? "";
            if (s.Length > 0 && (s.TrimStart().StartsWith('=') || s.TrimStart().StartsWith('+') ||
                s.TrimStart().StartsWith('-') || s.TrimStart().StartsWith('@') || s[0] is '\t' or '\r'))
                s = "'" + s;
            return "\"" + s.Replace("\"", "\"\"") + "\"";
        }
        var sb = new StringBuilder();
        sb.AppendLine("Codigo;Tipo;Revision;Estado;Titulo;Etapa;MetodoEdicion;MetodoRevisionId;P;S;D;NPR;Nivel;OverrideCuantitativo;OverrideClinico;EficaciaIncompleta;Fase;Causas;Danio;ControlesActuales;Plan;Recursos;Responsable;Plazo;ProximaRevision;Evidencia;DocumentoVersionId;Referencias;Fallo;Fuente;Incertidumbre;SupuestosClinicos;FechaImplantacion;FechaVerificacion;VerificadorId;ComunicacionResidual;OverrideResidualLevantado;CondicionesDecision;Factibilidad;BeneficioEsperado;NuevosRiesgos;OrigenOportunidad;EvidenciaBeneficio;AutorRevision;CuentaAutor;FechaRevisionUtc;MotivoRevision;EscalaP;EscalaS;EscalaD;CriteriosAceptacion");
        foreach (var record in records)
        {
            var entry = Latest(record); var form = Form(entry);
            if (form.Risk is { } risk)
            {
                var method = methods.SingleOrDefault(m => m.Id == risk.MethodRevisionId);
                foreach (var stage in Enum.GetValues<AmfeStage>())
                {
                    var rating = method == null ? null : AmfeCalculator.Rate(method.Rules, risk, stage, form.ResidualClinicalOverrideCleared);
                    sb.AppendLine(string.Join(";", new object?[] { record.Code, "AMFE", entry.Sequence, StateName(form.State), risk.Title, StageName(stage),
                        method?.Edition, method?.Id, stage == AmfeStage.Initial ? risk.Probability : stage == AmfeStage.PlannedResidual ? risk.PlannedProbability : risk.ObservedProbability,
                        risk.Severity, stage == AmfeStage.Initial ? risk.Detection : stage == AmfeStage.PlannedResidual ? risk.PlannedDetection : risk.ObservedDetection,
                        rating?.Npr, rating == null ? "Sin metodología aprobada" : LevelName(rating.Level), rating?.QuantitativeOverride, rating?.ClinicalOverride,
                        rating?.EffectivenessMissing, risk.Phase, risk.Causes, risk.ClinicalHarm, risk.CurrentControls, risk.MitigationPlan, risk.Resources,
                        risk.Responsible, V(risk.DueDate), V(risk.NextReviewDate), risk.EffectivenessEvidence, risk.EvidenceDocumentVersionId,
                        string.Join(" | ", risk.Links.Select(l => l.Type + ":" + l.RecordId)), risk.FailureMode, risk.InformationSource,
                        risk.EstimationUncertainty, ClinicalNames(risk.ClinicalTriggers), V(risk.ControlsImplementedOn), V(risk.EffectivenessVerifiedOn),
                        risk.VerifiedByUserId, risk.ResidualCommunication, form.ResidualClinicalOverrideCleared, form.DecisionConditions,
                        null,null,null,null,null,entry.RecordedByName,entry.RecordedByUserId,entry.RecordedUtc.ToString("O"),entry.Reason,
                        method?.Rules.ProbabilityScale,method?.Rules.SeverityScale,method?.Rules.DetectionScale,method?.Rules.AcceptanceCriteria }.Select(Cell)));
                }
            }
            else if (form.Opportunity is { } opp)
                sb.AppendLine(string.Join(";", new object?[] { record.Code, "OPP", entry.Sequence, StateName(form.State), opp.Title, "Sin valoración de fallo",
                    null,null,null,null,null,null,null,null,null,null,opp.Scope,opp.Origin,opp.ExpectedBenefit,opp.NewRisksAndControls,opp.BenefitEvidence,
                    opp.Resources,opp.Responsible,V(opp.DueDate),null,opp.BenefitEvidence,opp.EvidenceDocumentVersionId,
                    string.Join(" | ", opp.Links.Select(l => l.Type + ":" + l.RecordId)), null,null,null,null,null,null,null,null,null,
                    form.DecisionConditions,opp.Feasibility,opp.ExpectedBenefit,opp.NewRisksAndControls,opp.Origin,opp.BenefitEvidence,
                    entry.RecordedByName,entry.RecordedByUserId,entry.RecordedUtc.ToString("O"),entry.Reason,null,null,null,null }.Select(Cell)));
        }
        return sb.ToString();
    }
}

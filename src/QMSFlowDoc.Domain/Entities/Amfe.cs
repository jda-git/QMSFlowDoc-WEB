namespace QMSFlowDoc.Domain.Entities;

public enum AmfeRecordKind { Method, Risk, Opportunity }
public enum AmfeState { Draft, Reviewed, Approved, Accepted, Retired }
public enum AmfeLevel { NotEvaluated, Low, Moderate, High, Critical }
public enum AmfeStage { Initial, PlannedResidual, ObservedResidual }
public enum AmfeVerificationBasis { NotSpecified, ObservationPeriod, TracerTest }
[Flags]
public enum AmfeClinicalTrigger { None = 0, PatientIdentity = 1, CriticalDataIntegrity = 2, VitalFinding = 4 }

/// <summary>Append-only revisions. The existing P x I Risk table is never converted implicitly.</summary>
public sealed class AmfeRecord
{
    public Guid Id { get; set; }
    public string Code { get; set; } = "";
    public AmfeRecordKind Kind { get; set; }
    public Guid? LegacyRiskId { get; set; }
    public DateTime CreatedUtc { get; set; }
    public Guid CreatedByUserId { get; set; }
    public Guid RevisionToken { get; set; }
    public List<AmfeRevision> Revisions { get; set; } = [];
}

public sealed class AmfeRevision
{
    public Guid Id { get; set; }
    public Guid RecordId { get; set; }
    public int Sequence { get; set; }
    public Guid? PreviousRevisionId { get; set; }
    public string Action { get; set; } = "";
    public string SnapshotJson { get; set; } = "";
    public string Reason { get; set; } = "";
    public DateTime RecordedUtc { get; set; }
    public Guid RecordedByUserId { get; set; }
    public string RecordedByName { get; set; } = "";
}

public sealed class AmfeMethod
{
    public string Edition { get; set; } = "1.0";
    public int LowMax { get; set; } = 14;
    public int ModerateMax { get; set; } = 35;
    public int HighMax { get; set; } = 59;
    public int MaximumSeverityOverrideProduct { get; set; } = 8;
    public int MinimumObservationMonths { get; set; } = 3;
    public string ProbabilityScale { get; set; } = "1 Muy improbable (<1/10.000 muestras)\n2 Improbable (~1 vez/año)\n3 Ocasional (2-6 veces/año)\n4 Frecuente (1-2 veces/mes)\n5 Muy frecuente (>1 vez/semana)";
    public string SeverityScale { get; set; } = "1 Insignificante: sin impacto clínico\n2 Menor: repetición SP sin daño terapéutico\n3 Moderada: retraso diagnóstico 24-48 h\n4 Grave: repetición MO/LCR/biopsia o cambio terapéutico\n5 Catastrófica: error diagnóstico mayor LA/EMR, identidad o riesgo vital";
    public string DetectionScale { get; set; } = "1 Casi segura: bloqueo automático/SIL/alarma\n2 Alta: doble lectura, backbone o escáner\n3 Moderada: revisión visual manual\n4 Baja: detección casual, sin control específico\n5 Indetectable antes de liberar el informe";
    public string AcceptanceCriteria { get; set; } = "Bajo: revisión anual. Moderado: controles y seguimiento. Alto: plan, recursos, responsable, plazo y seguimiento trimestral. Crítico: contención inmediata y escalado. El residual observado exige eficacia demostrada. La severidad no se reduce. Levantar un override cualitativo o aceptar excepcionalmente un residual alto/crítico exige Dirección.";
    public Guid? SourceDocumentVersionId { get; set; }
}

public sealed class AmfeRisk
{
    public string Title { get; set; } = "";
    public string Phase { get; set; } = "";
    public string FailureMode { get; set; } = "";
    public string Causes { get; set; } = "";
    public string ClinicalHarm { get; set; } = "";
    public string CurrentControls { get; set; } = "";
    public string InformationSource { get; set; } = "";
    public string EstimationUncertainty { get; set; } = "";
    public Guid? MethodRevisionId { get; set; }
    public int? Probability { get; set; }
    public int? Severity { get; set; }
    public int? Detection { get; set; }
    public AmfeClinicalTrigger ClinicalTriggers { get; set; }
    public int? PlannedProbability { get; set; }
    public int? PlannedDetection { get; set; }
    public int? ObservedProbability { get; set; }
    public int? ObservedDetection { get; set; }
    public string MitigationPlan { get; set; } = "";
    public string Resources { get; set; } = "";
    public string Responsible { get; set; } = "";
    public DateTime? DueDate { get; set; }
    public DateTime? NextReviewDate { get; set; }
    public DateTime? ControlsImplementedOn { get; set; }
    public DateTime? EffectivenessVerifiedOn { get; set; }
    public Guid? VerifiedByUserId { get; set; }
    public AmfeVerificationBasis VerificationBasis { get; set; }
    public string EffectivenessEvidence { get; set; } = "";
    public Guid? EvidenceDocumentVersionId { get; set; }
    public string ResidualCommunication { get; set; } = "";
    public List<AmfeLink> Links { get; set; } = [];
}

public sealed class AmfeOpportunity
{
    public string Title { get; set; } = "";
    public string Scope { get; set; } = "";
    public string Origin { get; set; } = "";
    public string ExpectedBenefit { get; set; } = "";
    public string Feasibility { get; set; } = "";
    public string Resources { get; set; } = "";
    public string NewRisksAndControls { get; set; } = "";
    public string Responsible { get; set; } = "";
    public DateTime? DueDate { get; set; }
    public string BenefitEvidence { get; set; } = "";
    public Guid? EvidenceDocumentVersionId { get; set; }
    public List<AmfeLink> Links { get; set; } = [];
}

/// <summary>Supported types: NC, CAPA, Complaint, EQA, Indicator, Method, Equipment, Document.</summary>
public sealed record AmfeLink(string Type, Guid RecordId);

public sealed class AmfeSnapshot
{
    public AmfeState State { get; set; } = AmfeState.Draft;
    public AmfeMethod? Method { get; set; }
    public AmfeRisk? Risk { get; set; }
    public AmfeOpportunity? Opportunity { get; set; }
    // Set only by a separate authenticated Directorate decision for this exact revision.
    public bool ResidualClinicalOverrideCleared { get; set; }
    public string DecisionConditions { get; set; } = "";
}

public sealed record AmfeRating(int? Npr, AmfeLevel Level, bool QuantitativeOverride,
    bool ClinicalOverride, bool PlannedOnly, bool EffectivenessMissing);

public static class AmfeCalculator
{
    public static void Validate(AmfeMethod method)
    {
        if (string.IsNullOrWhiteSpace(method.Edition) || method.Edition.Length > 40 ||
            method.LowMax < 1 || method.LowMax >= method.ModerateMax ||
            method.ModerateMax >= method.HighMax || method.HighMax >= 125 ||
            method.MaximumSeverityOverrideProduct is < 1 or > 25 || method.MinimumObservationMonths is < 3 or > 6 ||
            string.IsNullOrWhiteSpace(method.ProbabilityScale) || string.IsNullOrWhiteSpace(method.SeverityScale) ||
            string.IsNullOrWhiteSpace(method.DetectionScale) || string.IsNullOrWhiteSpace(method.AcceptanceCriteria))
            throw new ArgumentException("Indique una edición, escalas y criterios completos, y umbrales crecientes dentro del rango 1-125. No se corrigen valores automáticamente.");
    }

    public static AmfeRating Rate(AmfeMethod method, AmfeRisk risk, AmfeStage stage, bool residualClinicalOverrideCleared = false)
    {
        Validate(method);
        if (!Enum.IsDefined(stage) || ((int)risk.ClinicalTriggers & ~7) != 0)
            throw new ArgumentException("Fase de evaluación o supuestos clínicos no válidos.");
        var p = stage switch { AmfeStage.Initial => risk.Probability, AmfeStage.PlannedResidual => risk.PlannedProbability, _ => risk.ObservedProbability };
        var d = stage switch { AmfeStage.Initial => risk.Detection, AmfeStage.PlannedResidual => risk.PlannedDetection, _ => risk.ObservedDetection };
        foreach (var value in new[] { p, risk.Severity, d })
            if (value is < 1 or > 5) throw new ArgumentException("P, S y D deben estar entre 1 y 5.");
        bool clinical = risk.ClinicalTriggers != AmfeClinicalTrigger.None &&
            !(stage == AmfeStage.ObservedResidual && residualClinicalOverrideCleared);
        bool verificationMissing = stage == AmfeStage.ObservedResidual &&
            (!risk.ControlsImplementedOn.HasValue || !risk.EffectivenessVerifiedOn.HasValue ||
             !risk.VerifiedByUserId.HasValue || risk.VerifiedByUserId == Guid.Empty ||
             string.IsNullOrWhiteSpace(risk.EffectivenessEvidence) || !risk.EvidenceDocumentVersionId.HasValue ||
             risk.EffectivenessVerifiedOn.Value.Date < risk.ControlsImplementedOn.Value.Date ||
             risk.VerificationBasis == AmfeVerificationBasis.NotSpecified || !Enum.IsDefined(risk.VerificationBasis) ||
             risk.VerificationBasis == AmfeVerificationBasis.ObservationPeriod &&
                risk.EffectivenessVerifiedOn.Value.Date < risk.ControlsImplementedOn.Value.Date.AddMonths(method.MinimumObservationMonths));
        // A planned or unverified residual must not be used as evidence of actual mitigation.
        int? npr = p * risk.Severity * d;
        bool quantitative = risk.Severity == 5 && p * d >= method.MaximumSeverityOverrideProduct;
        var level = clinical || quantitative ? AmfeLevel.Critical : !npr.HasValue ? AmfeLevel.NotEvaluated :
            npr <= method.LowMax ? AmfeLevel.Low : npr <= method.ModerateMax ? AmfeLevel.Moderate :
            npr <= method.HighMax ? AmfeLevel.High : AmfeLevel.Critical;
        return new(npr, level, quantitative, clinical, stage == AmfeStage.PlannedResidual, verificationMissing);
    }
}

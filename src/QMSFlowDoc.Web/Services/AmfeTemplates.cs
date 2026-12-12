using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using QMSFlowDoc.Domain.Entities;

namespace QMSFlowDoc.Web.Services;

/// <summary>Summaries for LOCAL REVIEW, not certified transcription, controls implemented or automatic acceptance.</summary>
public static class AmfeTemplates
{
    public const string Source = "Propuesta resumida de ANX-CIT-005 Ed.1.0 y PNT-CIT-RIES-001 Ed.1.0 remitidos por el laboratorio. Validación local pendiente. AMFE-16 aplica override vital según decisión del usuario de 12/12/2026. Residuales solo PREVISTOS; nunca observados.";
    public static IReadOnlyList<AmfeRisk> Risks()
    {
        var rows = new (string Title, string Phase, string Causes, string Harm, string Controls, string Plan, string Owner, int P, int S, int D, int RP, int RD, AmfeClinicalTrigger Trigger)[]
        {
            ("Identificación de paciente o muestra crítica", "Preanalítica", "Tubo sin etiqueta, homonimia o cruce en recepción", "Diagnóstico/tratamiento asignado a otro paciente o repetición invasiva", "Verificación visual de nombre e identificador en petición y tubo", "Doble identificador, aceptación excepcional documentada, código de barras y correlación clínica", "Coordinación técnica / Facultativos", 2,5,4,1,2,AmfeClinicalTrigger.PatientIdentity),
            ("Pérdida de viabilidad en transporte", "Preanalítica", "Demora, temperatura extrema o ausencia de estabilizador en LCR", "Falso negativo o unión inespecífica", "Recomendación de envío rápido a temperatura ambiente", "Guía de estabilidad, control de tiempos y temperaturas y exclusión de células muertas", "Coordinación técnica / Calidad",4,4,3,2,1,0),
            ("Hemodilución, coagulación o volumen insuficiente", "Preanalítica", "Exceso de volumen en primer aspirado, orden de tubos o mezcla tardía", "Infraestimación de blastos/plasmáticas o falso negativo en EMR", "Revisión visual de coágulos", "Instrucciones de aspirado y evaluación sistemática de calidad de médula", "Facultativos / Enfermería",4,4,3,3,1,0),
            ("Tejidos enviados en formol", "Preanalítica", "Aplicación por inercia del circuito de Anatomía Patológica", "Pérdida irreversible de viabilidad y retraso diagnóstico", "Instrucción general en cartera", "Cartelería, kits con medio adecuado y aviso previo de biopsias", "Facultativos / Calidad",2,4,2,1,1,0),
            ("Petición sin información clínica o inmunoterapia", "Preanalítica", "Petición incompleta o acceso difícil al historial terapéutico", "Panel inadecuado o falso negativo por bloqueo antigénico", "Consulta manual de historia ante sospecha", "Campos clínicos obligatorios y marcadores/clones alternativos", "Facultativos / TIC",4,4,3,2,2,0),
            ("Etiquetado o trazabilidad de tubos secundarios", "Preanalítica", "Rotulación ilegible o borrada por reactivos", "Cruce de tubos y emisión de inmunofenotipos falsos", "Rotulación manual correlativa", "Etiquetado Code 128 resistente y lectura por escáner", "Coordinación técnica / TIC",3,5,4,1,2,AmfeClinicalTrigger.PatientIdentity),
            ("Degradación de tándems o compensación desactualizada", "Analítica / Reactivos", "Luz, calor, fijación o cambio de lote sin verificar spillover", "Señal espuria o interpretación aberrante", "Conservación refrigerada y compensación periódica", "Telemetría, protección de luz, verificación lote-a-lote y QC diario", "Coordinación técnica / Facultativos",3,4,4,2,2,0),
            ("Omisión de anticuerpo o cóctel/lote no verificado", "Analítica / Cócteles", "Distracción de pipeteo o falta de aceptación lote-a-lote", "Falso negativo de marcador esencial y clasificación errónea", "Comprobación visual de volumen y experiencia del operador", "Segregación de cuarentena, aceptación de lotes, registro de cócteles y controles intrínsecos", "Coordinación técnica / Facultativos",3,5,3,1,2,0),
            ("Mezcla de tubos en preparación/adquisición", "Analítica", "Colocación incorrecta sin worklist ni lectura óptica", "Fusión de tubos de pacientes distintos y asignación cruzada", "Orden físico y revisión visual", "Código individual, worklist escaneada y coherencia de backbone", "Coordinación técnica / TIC",3,5,3,1,1,AmfeClinicalTrigger.PatientIdentity),
            ("Arrastre celular hacia estudios EMR", "Analítica / Alta sensibilidad", "Lavado insuficiente o secuencia inadecuada", "EMR falsamente positiva y escalada terapéutica", "Lavado automático estándar", "Validar carry-over, limpieza y blanco verificado antes de EMR", "Coordinación técnica / Facultativos",3,5,4,1,2,0),
            ("Deriva óptica/fluídica o modificación de ajustes", "Analítica / Equipamiento", "Desajuste láser, obstrucción, temperatura o permisos abiertos", "Pérdida de sensibilidad o error cuantitativo", "CS&T diario sin análisis formal de tendencias", "Perfiles bloqueados, seguimiento MFI/rCV y mantenimiento", "Coordinación técnica / Electromedicina",3,4,3,2,1,0),
            ("Error volumétrico en recuento absoluto", "Analítica / Cuantificación", "Pipeta descalibrada, burbujas o técnica inadecuada", "Decisión errónea sobre aféresis o dosis CD34+", "Revisión visual y control ocasional", "Calibración/verificación de pipetas, formación e IQC en dos niveles", "Coordinación técnica / Calidad",3,5,3,1,2,0),
            ("Discordancia entre plataformas", "Analítica / Comparabilidad", "Configuraciones no armonizadas o cambio de equipo sin verificación", "Sesgo en seguimiento o recuentos", "Aplicabilidad condicionada a coexistencia de citómetros; validar antes de incorporar otro", "Comparabilidad con muestras y criterios de aceptación", "Facultativos / Coordinación técnica",3,4,4,1,2,0),
            ("Error de gating o exclusión de poblaciones", "Analítica / Análisis", "Ventanas restrictivas, fatiga o falta de revisión abierta", "Clasificación errónea o pérdida del clon tumoral", "Revisión individual por facultativo", "Plantillas controladas, correlación morfológica, competencia ciega y EQA", "Facultativos especialistas",3,5,3,2,2,0),
            ("Variabilidad o cálculo incorrecto en EMR", "Analítica / EMR", "Criterios heterogéneos de sensibilidad, denominador o falta de doble lectura", "Clasificación EMR errónea y cambio terapéutico", "Análisis por único facultativo", "Validar LOB/LOD/LLOQ, doble revisión independiente y EQA", "Facultativos especialistas",3,5,3,1,2,0),
            ("Demora en comunicar hallazgo vital", "Postanalítica", "Sin listado formal, escalado o registro", "Retraso vital de tratamiento, incluida sospecha de LAP", "Llamada telefónica informal", "Listado y circuito de críticos, escalado y read-back documentado", "Facultativos / Dirección",2,5,3,1,1,AmfeClinicalTrigger.VitalFinding),
            ("Transcripción o informe incompleto", "Postanalítica", "Copia manual o plantilla incompleta", "Interpretación clínica errónea por dato o contexto incorrectos", "Lectura previa rápida", "Volcado estructurado, checklist y doble comprobación de datos críticos", "Facultativos / TIC",3,4,3,1,2,0),
            ("Rectificación sin trazabilidad ni aviso", "Postanalítica", "Sobrescritura o ausencia de comunicación activa", "Decisión terapéutica basada en informe erróneo", "Edición en SIL con aviso no protocolizado", "Versionado, motivo, enlace al original y aviso documentado", "Facultativos / TIC",2,5,4,1,1,AmfeClinicalTrigger.CriticalDataIntegrity),
            ("Excursión térmica o pérdida de datos/servicio", "Soporte / TI y cadena de frío", "Corte eléctrico, fallo de disco o red", "Degradación del stock, pérdida de trazabilidad o retraso urgente", "Lectura manual en jornada y copias ocasionales", "Telemetría, copias, pruebas de restauración y continuidad", "Coordinación técnica / TIC",3,4,3,1,1,0),
            ("Exposición biológica por aerosol o derrame", "Soporte / Bioseguridad", "Centrifugación sin protección o manipulación abierta", "Daño al personal e interrupción operativa", "EPIs y limpieza", "CSB, recipientes herméticos, kits de derrames y formación PRL", "Coordinación técnica / PRL",2,4,2,1,1,0)
        };
        return rows.Select(r => new AmfeRisk { Title = r.Title, Phase = r.Phase, FailureMode = r.Title,
            Causes = r.Causes, ClinicalHarm = r.Harm, CurrentControls = r.Controls, MitigationPlan = r.Plan,
            Responsible = r.Owner, Probability = r.P, Severity = r.S, Detection = r.D, PlannedProbability = r.RP,
            PlannedDetection = r.RD, ClinicalTriggers = r.Trigger, InformationSource = Source,
            EstimationUncertainty = "Línea base resumida pendiente de validar con datos y práctica local. Contrastar controles e hipótesis con el anexo original." }).ToList();
    }

    public static IReadOnlyList<AmfeOpportunity> Opportunities() =>
    [
        new() { Title="Implantación integral de QMS", Scope="Digitalización SGC", ExpectedBenefit="Menos errores documentales y trazabilidad", Feasibility="Alta", Resources="Configuración, validación y formación", NewRisksAndControls="Dependencia del servidor; respaldos y restauración probada", Responsible="Calidad / TIC", Origin=Source },
        new() { Title="Etiquetado y worklists Code 128", Scope="Trazabilidad preanalítica", ExpectedBenefit="Reducir cruces y transcripción", Feasibility="Alta", Resources="Impresora, etiquetas y verificación de interfaz", NewRisksAndControls="Mapeo erróneo; validación previa de interfaz", Responsible="Coordinación técnica / TIC", Origin=Source },
        new() { Title="Monitorización térmica continua", Scope="Automatización", ExpectedBenefit="Detección fuera de jornada y protección del stock", Feasibility="Alta", Resources="Calibración y pruebas de alarmas", NewRisksAndControls="Conectividad o falsas alarmas; registro local y pruebas periódicas", Responsible="Coordinación técnica", Origin=Source },
        new() { Title="Expedientes de validación LDT", Scope="Acreditación / Alcance", ExpectedBenefit="Consolidar evidencias de validación", Feasibility="Media-alta", Resources="Dedicación de facultativos y compilación de datos", NewRisksAndControls="Sobrecarga transitoria; priorización por bloques", Responsible="Facultativos / Calidad", Origin=Source },
        new() { Title="Doble lectura ciega y plantillas de EMR", Scope="Estandarización EMR", ExpectedBenefit="Reproducibilidad interobservador", Feasibility="Alta", Resources="Agenda y facultativos autorizados", NewRisksAndControls="Demora; priorizar y planificar", Responsible="Facultativos especialistas", Origin=Source },
        new() { Title="Información terapéutica en peticiones", Scope="Integración clínica", ExpectedBenefit="Evitar falsos negativos por bloqueo antigénico", Feasibility="Media", Resources="Coordinación con clínicos y TIC", NewRisksAndControls="Carga de cumplimentación; selector sencillo", Responsible="Jefatura / Facultativos / TIC", Origin=Source }
    ];
}

public sealed partial class AmfeService
{
    public async Task<int> PrepareTemplatesAsync(ClaimsPrincipal principal)
    {
        await using var db = await contexts.CreateDbContextAsync();
        await using var tx = await db.Database.BeginTransactionAsync();
        var user = await Require(db, principal, p => p.CanCreate);
        var roots = await History(db);
        var codes = roots.Select(r => r.Code).ToHashSet(StringComparer.OrdinalIgnoreCase);
        int count = 0;
        void Draft(string code, AmfeRecordKind kind, AmfeSnapshot form)
        {
            if (!codes.Add(code)) return; // Never replace an existing user's case or approval.
            var record = New(db, kind, code, user);
            Append(db, record, form, user, "PREPARE_TEMPLATE", AmfeTemplates.Source);
            count++;
        }
        Draft("AMFE-METODO-01", AmfeRecordKind.Method, new() { Method = new() });
        int i = 0;
        foreach (var risk in AmfeTemplates.Risks()) Draft("AMFE-" + (++i).ToString("D2"), AmfeRecordKind.Risk, new() { Risk = risk });
        i = 0;
        foreach (var opportunity in AmfeTemplates.Opportunities()) Draft("OPP-" + (++i).ToString("D2"), AmfeRecordKind.Opportunity, new() { Opportunity = opportunity });
        await db.SaveChangesAsync(); await tx.CommitAsync();
        return count;
    }
}

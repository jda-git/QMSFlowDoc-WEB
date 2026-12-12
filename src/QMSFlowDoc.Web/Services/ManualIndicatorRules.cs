using System.Security.Cryptography;
using System.Text.Json;
using QMSFlowDoc.Application.Services.Documents;
using QMSFlowDoc.Domain.Entities;

namespace QMSFlowDoc.Web.Services;

public sealed record ManualCountField(string Key,string Label);
public sealed record ManualIndicatorDefinition(string Code,string Name,string Unit,string Semantics,IReadOnlyList<ManualCountField> Fields);
public sealed record ManualIndicatorResult(string State,int? Numerator,int? Denominator,decimal? Percentage,IReadOnlyList<string> Warnings);

public static class ManualIndicatorRules
{
    public const string Version="IND-MAN-1.0";
    public const string Scope="Registro MANUAL de agregados para I-01/I-02/I-03/I-06/I-07/I-12. Datos y cálculos locales PROVISIONALES, no indicadores institucionales aprobados ni certificación ISO. No importa MiniLIS ni deduce datos del PDF. El operador debe contrastar población, unidad, componentes, periodo/corte/reloj, evidencia y privacidad. No pegar identificadores de pacientes, historias, FCS ni credenciales. No sumar ámbitos/periodos solapados, causas, porcentajes o medianas. I-12 no tiene tasa única. Firma real con contraseña, revisiones inmutables y retirada por admin; ningún registro real se crea automáticamente.";
    private static ManualCountField F(string key,string label)=>new(key,label);
    public static IReadOnlyList<ManualIndicatorDefinition> Definitions { get; }=Array.AsReadOnly(new[]
    {
        new ManualIndicatorDefinition("I-01","Calidad y adecuación preanalítica","muestras",
            "Muestras con una o más incidencias / recibidas. Cada muestra una vez; causas no aditivas. Eventos de identidad con impacto y su gestión se mantienen visibles, aunque la tasa sea baja.",new[]{F("affected","Muestras únicas con una o más incidencias"),F("received","Muestras recibidas elegibles"),F("identityImpact","Eventos de identidad con impacto"),F("identityUnmanaged","Eventos de identidad con impacto sin gestión inmediata")} ),
        new ManualIndicatorDefinition("I-02","Cumplimiento de TAT","informes",
            "Informes elegibles emitidos dentro del objetivo / informes elegibles emitidos. Separar prestación y urgencia; objetivo/reloj ANX-CIT-010. Pendientes vencidos al corte fuera del denominador de emitidos, nunca ocultos. Mediana/P90 opcionales en horas, no media.",new[]{F("within","Informes elegibles emitidos dentro del objetivo"),F("issued","Informes elegibles emitidos"),F("overdueOpen","Informes pendientes vencidos al corte (incluidos anteriores)")} ),
        new ManualIndicatorDefinition("I-03","Repetición y no evaluabilidad analítica","estudios",
            "Unión de estudios con repetición no planificada analítica y no evaluables analíticos / estudios realizados. N = repetidos + no evaluables - coincidencia. Excluir planificación y causa preanalítica; mantener sus recuentos separados, no sumarlos como estudios distintos.",new[]{F("repeated","Estudios con repetición no planificada por causa analítica"),F("notEvaluable","Estudios no evaluables por causa analítica"),F("both","Estudios que cumplen ambas condiciones anteriores"),F("performed","Estudios realizados elegibles"),F("plannedExcluded","Repeticiones planificadas excluidas (contexto)"),F("preanalyticalExcluded","Repeticiones/no evaluables preanalíticos excluidos (contexto)")} ),
        new ManualIndicatorDefinition("I-06","Integridad de datos y trazabilidad","trazadores",
            "Trazadores completos muestra-FCS-análisis-informe / auditados; selección por riesgo, lotes/versiones/recuperación aplicables. Un trazador una vez. Una brecha crítica conserva su gestión aunque el porcentaje sea alto; no contar eventos HMAC como trazadores.",new[]{F("complete","Trazadores completos"),F("audited","Trazadores auditados"),F("critical","Brechas críticas detectadas"),F("uncontained","Brechas críticas sin contención/gestión")} ),
        new ManualIndicatorDefinition("I-07","Seguridad de informe y comunicación","comunicaciones y rectificaciones separadas",
            "A: comunicaciones críticas/relevantes requeridas y trazables / requeridas. B: número de rectificaciones prevenibles con impacto detectadas. No sumar ni compensar componentes; revisar tiempos, causas y acciones.",new[]{F("traceable","Comunicaciones requeridas trazables"),F("required","Comunicaciones críticas/relevantes requeridas"),F("rectifications","Rectificaciones prevenibles con impacto detectadas"),F("unmanaged","Rectificaciones con impacto sin acción")} ),
        new ManualIndicatorDefinition("I-12","Usuarios y reclamaciones","expedientes por canal y tipo; sin porcentaje",
            "Síntesis por periodo/canal/tipo. Cohorte recibida: cerrados + abiertos + otras terminaciones explícitas = recibidos. Vencidos son subconjunto de abiertos. Anteriores cerrados y pendientes al corte separados, con temas, plazos, mejora/efecto y cobertura anual. No es satisfacción ni porcentaje único.",new[]{F("received","Expedientes recibidos en el periodo"),F("closed","De los recibidos: cerrados al corte"),F("open","De los recibidos: abiertos al corte"),F("overdue","De los recibidos aún abiertos: vencidos al corte"),F("otherEnded","De los recibidos: otras terminaciones (justificar, sin ocultarlas)"),F("previousClosed","Expedientes anteriores cerrados en el periodo"),F("previousOpen","Expedientes anteriores aún abiertos al corte"),F("previousOverdue","De los anteriores aún abiertos: vencidos al corte")} )
    }.Select(d=>d with{Fields=Array.AsReadOnly(d.Fields.ToArray())}).ToArray());
    public static ManualIndicatorDefinition Require(string code)=>Definitions.SingleOrDefault(d=>d.Code==code)??throw new DocumentWorkflowException("Indicador no admitido en el registro manual.");
    public static string State(ManualIndicatorDataState? state)=>state switch {ManualIndicatorDataState.PENDING=>"Datos pendientes / sin cálculo",ManualIndicatorDataState.CONTRASTED=>"Datos contrastados LOCALMENTE; cálculo provisional",ManualIndicatorDataState.NOT_APPLICABLE=>"No aplicable declarado y motivado; sin cálculo",_=>"Sin seleccionar"};
    public static IReadOnlyList<(string Label,bool Checked)> Checks(ManualIndicatorForm f)=>new[]{("Población y ámbito completos contrastados",f.PopulationChecked),("Unidad y duplicados/uniones contrastados",f.DeduplicationChecked),("Periodo, corte, reloj y objetivos contrastados",f.TimingChecked),("Componentes, causas y pendientes separados",f.ComponentsChecked),("Agregados cotejados con evidencia original minimizada",f.EvidenceChecked),("Minimización, acceso y custodia contrastados",f.PrivacyChecked)};
    private static void Required(string value,string label,int max=4000)=>DocumentReviewPolicy.Required(value,label,max);
    public static string ScopeKey(ManualIndicatorForm f)
    {
        string N(string s)=>(s??"").Trim().ToUpperInvariant();
        return Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new{f.Code,From=f.From?.Ticks,To=f.To?.Ticks,Scope=N(f.Scope),Service=N(f.Service),Urgency=N(f.Urgency),Channel=N(f.Channel),Type=N(f.ContactType)})));
    }
    public static void Validate(ManualIndicatorForm f,DateTime now)
    {
        if(new[]{f.Code,f.Scope,f.Service,f.Urgency,f.Channel,f.ContactType,f.SourceAndMethod,f.InterpretationAndActions}.Any(s=>s==null))throw new DocumentWorkflowException("Campos de texto no válidos; complete el formulario sin valores nulos.");
        var d=Require(f.Code);var day=CapaIndicatorRules.Day(now);
        if(!f.From.HasValue||!f.To.HasValue||f.From!=f.From.Value.Date||f.To!=f.To.Value.Date||f.To<f.From||f.To.Value.Date>day)throw new DocumentWorkflowException("Seleccione periodo civil desde-hasta válido, sin días futuros.");
        if(!f.CutoffUtc.HasValue||f.CutoffUtc.Value.Date<f.To.Value.Date||f.CutoffUtc>now)throw new DocumentWorkflowException("Indique corte UTC no futuro, igual o posterior al último día del periodo. El reloj se documenta en el contrato.");
        Required(f.Scope,"ámbito/estrato (sin identificadores)",200);Required(f.SourceAndMethod,"fuente, método y referencia al cuadro/procedimiento");Required(f.InterpretationAndActions,"interpretación, límites, responsables y acciones");
        if(!f.State.HasValue||!Enum.IsDefined(f.State.Value))throw new DocumentWorkflowException("Seleccione estado de los datos.");
        if(f.Code=="I-02"){Required(f.Service,"prestación",120);Required(f.Urgency,"urgencia",80);}
        else if(f.Service.Length!=0||f.Urgency.Length!=0)throw new DocumentWorkflowException("Prestación/urgencia solo se usan para I-02; cambie de indicador con formulario limpio.");
        if(f.Code=="I-12"){Required(f.Channel,"canal",120);if(f.ContactType is not("CONSULTA" or "FEEDBACK" or "RECLAMACION"))throw new DocumentWorkflowException("Seleccione tipo de expediente.");}
        else if(f.Channel.Length!=0||f.ContactType.Length!=0)throw new DocumentWorkflowException("Canal/tipo solo se usan para I-12.");
        if(f.Counts==null||f.Counts.Keys.Any(k=>d.Fields.All(x=>x.Key!=k))||f.Counts.Values.Any(v=>v<0||v>100000000))throw new DocumentWorkflowException("Recuento desconocido, negativo o fuera del límite técnico.");
        if(f.Code!="I-02"&&(f.MedianHours.HasValue||f.P90Hours.HasValue))throw new DocumentWorkflowException("Mediana/P90 solo corresponden a I-02.");
        if(f.MedianHours<0||f.P90Hours<0||f.MedianHours>1000000||f.P90Hours>1000000||(f.P90Hours.HasValue&&f.MedianHours.HasValue&&f.P90Hours<f.MedianHours))throw new DocumentWorkflowException("Mediana/P90 en horas no válidos; P90 no puede ser inferior a mediana.");
        if(f.State==ManualIndicatorDataState.NOT_APPLICABLE&&(f.Counts.Values.Any(v=>v.HasValue)||f.MedianHours.HasValue||f.P90Hours.HasValue))throw new DocumentWorkflowException("No aplicable no puede contener cifras; motive en fuente/interpretación.");
        if(f.State==ManualIndicatorDataState.CONTRASTED&&(Checks(f).Any(c=>!c.Checked)||d.Fields.Any(x=>!f.Counts.GetValueOrDefault(x.Key).HasValue)||!f.ContractEntryId.HasValue))throw new DocumentWorkflowException("Datos contrastados requieren todos los recuentos explícitos (cero no es vacío), contrastes y contrato seleccionado.");
        int? C(string key)=>f.Counts.GetValueOrDefault(key);
        void Subset(string n,string den){if(C(n).HasValue&&C(den).HasValue&&C(n)>C(den))throw new DocumentWorkflowException("Un subconjunto no puede exceder su total. Revise recuentos y unidades.");}
        switch(f.Code)
        {
            case "I-01":Subset("affected","received");Subset("identityUnmanaged","identityImpact");break;
            case "I-02":Subset("within","issued");if(C("issued")==0&&(f.MedianHours.HasValue||f.P90Hours.HasValue))throw new DocumentWorkflowException("Sin emitidos no se declara duración de los emitidos.");break;
            case "I-03":Subset("both","repeated");Subset("both","notEvaluable");Subset("repeated","performed");Subset("notEvaluable","performed");if(new[]{"repeated","notEvaluable","both","performed"}.All(k=>C(k).HasValue)&&C("repeated")+C("notEvaluable")-C("both")>C("performed"))throw new DocumentWorkflowException("La unión de estudios no puede exceder los realizados.");break;
            case "I-06":Subset("complete","audited");Subset("uncontained","critical");break;
            case "I-07":Subset("traceable","required");Subset("unmanaged","rectifications");break;
            case "I-12":Subset("overdue","open");Subset("previousOverdue","previousOpen");if(new[]{"received","closed","open","otherEnded"}.All(k=>C(k).HasValue)&&C("closed")+C("open")+C("otherEnded")!=C("received"))throw new DocumentWorkflowException("La cohorte recibida debe conciliar cerrados, abiertos y otras terminaciones; los anteriores van aparte.");break;
        }
    }
    public static ManualIndicatorResult Calculate(ManualIndicatorForm f)
    {
        if(f.State!=ManualIndicatorDataState.CONTRASTED)return new(State(f.State),null,null,null,Array.Empty<string>());
        int C(string key)=>f.Counts[key]!.Value;var warnings=new List<string>();int? n=null,d=null;
        switch(f.Code)
        {
            case "I-01":n=C("affected");d=C("received");if(C("identityUnmanaged")>0)warnings.Add("Eventos de identidad con impacto sin gestión inmediata: requieren actuación, sin compensación por la tasa.");break;
            case "I-02":n=C("within");d=C("issued");if(C("overdueOpen")>0)warnings.Add("Hay pendientes vencidos al corte; no están en D de emitidos ni pueden ocultarse por una tasa favorable.");break;
            case "I-03":n=C("repeated")+C("notEvaluable")-C("both");d=C("performed");break;
            case "I-06":n=C("complete");d=C("audited");if(C("uncontained")>0)warnings.Add("Brechas críticas sin contención/gestión: requieren actuación aunque el porcentaje sea alto.");break;
            case "I-07":n=C("traceable");d=C("required");warnings.Add($"Componente B separado: {C("rectifications")} rectificaciones prevenibles con impacto; {C("unmanaged")} sin acción. No se compensa con el porcentaje de comunicaciones.");if(C("unmanaged")>0)warnings.Add("Hay rectificaciones prevenibles con impacto sin acción; requieren gestión.");break;
            case "I-12":warnings.Add($"Cohorte recibida: {C("received")} recibidos; {C("closed")} cerrados; {C("open")} abiertos, de ellos {C("overdue")} vencidos; {C("otherEnded")} otras terminaciones.\nAnteriores: {C("previousClosed")} cerrados en periodo; {C("previousOpen")} pendientes al corte, de ellos {C("previousOverdue")} vencidos.\nSíntesis por canal/tipo, sin tasa única ni satisfacción inferida. Revisar cobertura y efecto de mejoras.");break;
        }
        if(d==0)warnings.Add("D=0 declarado: sin porcentaje, no es 0 % ni 100 % y no prueba ausencia de actividad fuera de este ámbito.");
        return new("PROVISIONAL LOCAL; no indicador aprobado",n,d,d>0?decimal.Round(100m*n!.Value/d.Value,4):null,warnings);
    }
    public static string ResultText(ManualIndicatorResult r)=>$"{r.State}\n"+(r.Numerator.HasValue?$"N {r.Numerator}; D {r.Denominator}; porcentaje {(r.Percentage.HasValue?r.Percentage.Value.ToString("0.####",System.Globalization.CultureInfo.GetCultureInfo("es-ES"))+" %":"no calculable")}.\n":r.State.StartsWith("PROVISIONAL",StringComparison.Ordinal)?"Síntesis de recuentos; sin porcentaje único.\n":"Sin cálculo; datos ausentes no equivalen a cero.\n")+string.Join("\n",r.Warnings);
}

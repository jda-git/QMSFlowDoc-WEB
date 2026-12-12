using QMSFlowDoc.Application.Services.Documents;
using QMSFlowDoc.Domain.Entities;
namespace QMSFlowDoc.Web.Services;

public sealed record I10Rules(string Version,string Specification,string SourceSha256,string Formula,string Counts,string Timing,string Alternatives,string Limits);
public sealed record I10Alternative(string Code,ServiceAlternativeStatus Status,DateTime? StartUtc,DateTime? EndUtc,DateTime? AuthorizationUtc,bool FullScope,Guid? AuthorizationEvidenceId,Guid? EffectivenessEvidenceId);
public sealed record I10Episode(Guid Id,string Reference,Guid Token,Guid EntryId,DateTime SignedUtc,bool Withdrawn,bool CalendarMatches,ServiceDisruptionClass Classification,DateTime? StartUtc,DateTime? EndUtc,bool AlternativesReviewed,bool CalendarReviewed,IReadOnlyList<I10Alternative> Alternatives);
public sealed record I10SourceService(Guid Id,string Code,string Name,Guid CalendarEntryId,Guid Token,bool Retired,bool SourceCurrent,DateTime? ValidFrom,DateTime? ValidTo,IReadOnlyList<PlannedServiceWindow> Windows,IReadOnlyList<string> CalendarIssues,IReadOnlyList<I10Episode> Episodes);
public sealed record I10Source(DateTime From,DateTime To,DateTime CutoffUtc,IReadOnlyList<I10SourceService> Services);
public sealed record I10ServiceResult(I10SourceService Source,decimal? PlannedMinutes,decimal? GrossMinutes,decimal? NetMinutes,decimal? UnplannedNetMinutes,decimal? PlannedNetMinutes,decimal? GrossUnavailablePercent,decimal? NetUnavailablePercent,decimal? UnplannedNetUnavailablePercent,int UnplannedStarts,int UnplannedStartsAffectingSchedule,int PriorUnplannedAffecting,int UnclassifiedRelevant,int WithdrawnCount,IReadOnlyList<ServiceUtcInterval> GrossIntervals,IReadOnlyList<ServiceUtcInterval> NetIntervals,IReadOnlyList<string> Blocks,IReadOnlyList<string> Notices);
public sealed record I10Result(I10Rules Rules,DateTime From,DateTime To,DateTime CutoffUtc,bool PeriodCompleteAtCutoff,IReadOnlyList<I10ServiceResult> Services);

public static class ServiceAvailabilityRules
{
    public static I10Rules Active { get; } = new("I10-TEC-1.0","IND-CIT-EVAL-001 2.1 BORRADOR, especificación aportada; no aprobación institucional","23CF7A55632F76F8748BE41229D36AB933F5C96871D91BCCC7AFEB8D42201D9A",
        "Por prestación: indisponibilidad bruta/neta = unión de minutos no disponibles / unión de minutos planificados TRANSCURRIDOS al corte ×100. La tasa es INDISPONIBILIDAD, no disponibilidad. Se muestra también neto no planificado. No promediar/sumar porcentajes de prestaciones ni presentar agregado institucional.",
        "Política técnica provisional: contar episodios no planificados cuyo inicio civil Madrid cae en el periodo y es anterior al corte; mostrar aparte cuántos afectan horario y los anteriores que siguen afectándolo. No es número de franjas ni unión de episodios: causas distintas conservan identidad aunque solapen. Retirados visibles, no hechos activos; no se validan exclusiones institucionales.",
        "Intervalos [inicio,fin), unión UTC real, Madrid para días; calendario/vigencia/excepciones explícitos, solo tiempo transcurrido al corte no futuro. Fuente ACTUAL con corte temporal, no reconstrucción del estado histórico. Periodos incompletos explícitos. Calendario retirado/no actual/ambiguo, D=0 o fuentes sin cotejar no dan porcentajes.",
        "Solo alternativa autorizada, eficaz y de alcance completo resta a SU episodio; otra causa simultánea sigue contando. Ausencia/alternativas sin valorar bloquean netos. Clasificación pendiente bloquea desglose/tasas. Minutos planificados y no planificados pueden solaparse: no sumarlos, usar unión combinada.",
        "SIEMPRE PROVISIONAL sobre universo conocido. Sin contraste DECLARADO de maestro y de la prestación, tasas bloqueadas (los minutos conocidos siguen visibles). Cero episodios no demuestra ausencia ni autoriza 0%. No aprueba completitud, metas, autoridad, custodia o ISO; no cambia calendario/episodios ni libera actividad clínica. Supuestos se aceptarán/versionarán institucionalmente, sin reescribir capturas previas.");
    private static readonly TimeZoneInfo Zone=TimeZoneInfo.FindSystemTimeZoneById(ServiceCalendarMath.TimeZoneId);
    private static DateTime Day(DateTime utc)=>TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc,DateTimeKind.Utc),Zone).Date;
    public static I10Source Snapshot(ServiceDisruptionView v)
    {
        var services=v.Groups.Select(g=>new I10SourceService(g.Service.Id,g.Service.Code,g.Service.Calendar.Name,
            g.Service.History.Last(e=>e.Kind==ServiceCalendarKind.CALENDAR_RECORDED).Id,g.Service.Token,g.Service.Retired,g.Service.SourceCurrent,g.Service.Calendar.ValidFrom,g.Service.Calendar.ValidTo,
            g.Service.Projection?.Windows??Array.Empty<PlannedServiceWindow>(),g.Service.Projection?.Issues??new[]{"Calendario no actual: no se estima denominador"},
            g.Episodes.Select(e=>new I10Episode(e.Id,e.Reference,e.Token,e.History[^1].Id,e.History[^1].RecordedUtc,e.Withdrawn,e.CalendarMatches,e.Form.Classification,e.Form.StartUtc,e.Form.EndUtc,e.Form.AlternativesReviewed,e.Form.CalendarReviewed,
                e.Form.Alternatives.Select(a=>new I10Alternative(a.Code,a.Status,a.StartUtc,a.EndUtc,a.AuthorizationUtc,a.FullScopeConfirmed,a.AuthorizationEvidenceVersionId,a.EffectivenessEvidenceVersionId)).ToArray())).OrderBy(e=>e.Id).ToArray())).OrderBy(s=>s.Id).ToArray();
        return new(v.Calendar.From,v.Calendar.To,v.CutoffUtc,services);
    }
    public static I10ReviewForm Draft(I10Source source)=>new(){Services=source.Services.Select(s=>new I10ServiceReview{ServiceId=s.Id}).ToList()};
    private static ServiceDisruptionForm Form(I10Episode e)=>new(){Reference=e.Reference,Classification=e.Classification,StartUtc=e.StartUtc,EndUtc=e.EndUtc,AlternativesReviewed=e.AlternativesReviewed,CalendarReviewed=e.CalendarReviewed,Alternatives=e.Alternatives.Select(a=>new ServiceAlternativePeriod{Code=a.Code,Status=a.Status,StartUtc=a.StartUtc,EndUtc=a.EndUtc,AuthorizationUtc=a.AuthorizationUtc,FullScopeConfirmed=a.FullScope,AuthorizationEvidenceVersionId=a.AuthorizationEvidenceId,EffectivenessEvidenceVersionId=a.EffectivenessEvidenceId}).ToList()};
    private static decimal? Rate(decimal? n,decimal? d)=>n.HasValue&&d>0?decimal.Round(n.Value*100m/d.Value,4,MidpointRounding.AwayFromZero):null;
    public static I10Result Evaluate(I10Source source,I10ReviewForm review)
    {
        ServiceCalendarMath.Period(source.From,source.To);if(source.Services.Select(s=>s.Id).Distinct().Count()!=source.Services.Count||review.Services.Select(s=>s.ServiceId).Distinct().Count()!=review.Services.Count||review.Services.Any(r=>source.Services.All(s=>s.Id!=r.ServiceId)))throw new DocumentWorkflowException("Prestaciones/contrastes duplicados o ajenos al cálculo.");
        var rows=new List<I10ServiceResult>();
        foreach(var s in source.Services)
        {
            if(s.Episodes.Select(e=>e.Id).Distinct().Count()!=s.Episodes.Count)throw new DocumentWorkflowException("Episodios duplicados en cálculo.");
            var blocks=new List<string>();var notices=new List<string>();var windows=ServiceDisruptionMath.Union(s.Windows.Where(w=>w.StartUtc<source.CutoffUtc).Select(w=>new ServiceUtcInterval(w.StartUtc,w.EndUtc<source.CutoffUtc?w.EndUtc:source.CutoffUtc)));decimal? d=s.SourceCurrent&&!s.Retired&&s.CalendarIssues.Count==0?windows.Sum(w=>w.Minutes):null;
            if(!s.SourceCurrent||s.Retired||s.CalendarIssues.Count>0)blocks.Add("Calendario retirado/no actual/extremos no resueltos; denominador pendiente");if(d==null||d<=0)blocks.Add("Sin tiempo planificado transcurrido computable: no 0% ni 100% conforme");
            if(!review.MasterCompared)blocks.Add("Contraste declarado del maestro/población pendiente");if(review.Services.SingleOrDefault(r=>r.ServiceId==s.Id)?.SourceCompared!=true)blocks.Add("Contraste declarado de esta prestación, episodios y ausencia/retiradas pendiente");
            bool Relevant(I10Episode e)=>e.StartUtc.HasValue&&ServiceDisruptionMath.Intersect(new[]{new ServiceUtcInterval(e.StartUtc.Value,e.EndUtc.HasValue&&e.EndUtc<source.CutoffUtc?e.EndUtc.Value:source.CutoffUtc)},windows).Count>0;
            var active=s.Episodes.Where(e=>!e.Withdrawn).ToArray();var relevant=active.Where(Relevant).ToArray();if(active.Any(e=>!e.StartUtc.HasValue))blocks.Add("Episodio sin inicio: no puede descartarse del intervalo");if(relevant.Any(e=>!e.CalendarMatches||!e.CalendarReviewed))blocks.Add("Cotejo de episodio con revisión actual del calendario pendiente");var unknown=relevant.Count(e=>e.Classification==ServiceDisruptionClass.UNKNOWN);if(unknown>0)blocks.Add("Clasificación no resuelta en episodios que afectan horario");
            ServiceDisruptionMeasure? m=null;if(d.HasValue&&active.All(e=>e.StartUtc.HasValue)&&relevant.All(e=>e.CalendarMatches&&e.CalendarReviewed))m=ServiceDisruptionMath.Measure(active.Select(Form),s.Windows,source.CutoffUtc);
            if(m!=null)notices.AddRange(m.Issues);if(m?.NetMinutes==null)blocks.Add("Unión neta/alternativas pendiente");if(m!=null&&(m.GrossMinutes<0||m.GrossMinutes>d||m.NetMinutes<0||m.NetMinutes>m.GrossMinutes))throw new DocumentWorkflowException("Componentes temporales incoherentes: no limitar porcentajes artificialmente.");
            var starts=active.Where(e=>e.Classification==ServiceDisruptionClass.UNPLANNED&&e.StartUtc.HasValue&&e.StartUtc<source.CutoffUtc&&Day(e.StartUtc.Value)>=source.From&&Day(e.StartUtc.Value)<=source.To).ToArray();
            if(active.Length==0)notices.Add("Sin episodios activos conocidos; la ausencia exige contraste, no se infiere disponibilidad completa");if(s.Episodes.Any(e=>e.Withdrawn))notices.Add("Retirados conservados con identidad/firma: revisar legitimidad, no homologar exclusión institucional");if(s.ValidFrom>source.From||s.ValidTo<source.To)notices.Add("Vigencia del calendario no cubre todo el rango: el denominador solo contiene sus ventanas declaradas");
            var gate=blocks.Count==0;rows.Add(new(s,d,m?.GrossMinutes,m?.NetMinutes,m?.UnplannedNetMinutes,m?.PlannedNetMinutes,gate?Rate(m?.GrossMinutes,d):null,gate?Rate(m?.NetMinutes,d):null,gate?Rate(m?.UnplannedNetMinutes,d):null,starts.Length,starts.Count(Relevant),relevant.Count(e=>e.Classification==ServiceDisruptionClass.UNPLANNED&&Day(e.StartUtc!.Value)<source.From),unknown,s.Episodes.Count(e=>e.Withdrawn),m?.Gross??Array.Empty<ServiceUtcInterval>(),m?.Net??Array.Empty<ServiceUtcInterval>(),blocks,notices));
        }
        return new(Active,source.From,source.To,source.CutoffUtc,Day(source.CutoffUtc)>source.To,rows);
    }
}

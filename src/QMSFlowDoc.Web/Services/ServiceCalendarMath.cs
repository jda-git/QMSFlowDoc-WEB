using QMSFlowDoc.Domain.Entities;
using QMSFlowDoc.Application.Services.Documents;

namespace QMSFlowDoc.Web.Services;

public sealed record PlannedServiceWindow(DateTime StartLocal,DateTime EndLocal,DateTime StartUtc,DateTime EndUtc)
{
    public decimal Minutes=>(EndUtc.Ticks-StartUtc.Ticks)/(decimal)TimeSpan.TicksPerMinute;
}
public sealed record ServiceCalendarProjection(IReadOnlyList<PlannedServiceWindow> Windows,IReadOnlyList<string> Issues)
{
    public decimal? PlannedMinutes=>Issues.Count==0?Windows.Sum(w=>w.Minutes):null;
}

/// <summary>Declared civil-time calendar in Madrid. Unknown/ambiguous endpoints are never guessed.</summary>
public static class ServiceCalendarMath
{
    public const string TimeZoneId="Europe/Madrid";
    public static DateTime Civil(DateTime value)=>DateTime.SpecifyKind(value.Date,DateTimeKind.Unspecified);
    public static void Period(DateTime from,DateTime to)
    {
        if(from.Year<2||to.Year>9998||to.Date<from.Date||(to.Date-from.Date).Days>=366)throw new DocumentWorkflowException("Consulte de 1 a 366 días, con fechas coherentes entre los años 2 y 9998 (límite técnico).");
    }
    private static long Duration(ServiceWeeklyWindow w)=>(w.EndsNextDay?1440L:0)+w.EndMinute-w.StartMinute;
    public static void Validate(ServiceCalendarForm f)
    {
        if(f.ValidFrom==null||f.ValidTo==null||f.ValidFrom.Value.Year<2||f.ValidTo.Value.Year>9998||f.ValidTo.Value.Date<f.ValidFrom.Value.Date||(f.ValidTo.Value.Date-f.ValidFrom.Value.Date).Days>3660)throw new DocumentWorkflowException("Declare vigencia coherente de hasta 3660 días (límite técnico).");
        if(f.Windows==null||f.Windows.Count is <1 or >64)throw new DocumentWorkflowException("Declare de 1 a 64 franjas semanales.");
        var spans=new List<(long From,long To)>();const long week=7*1440;
        foreach(var w in f.Windows)
        {
            if(!Enum.IsDefined(w.Day)||w.StartMinute is <0 or >1439||w.EndMinute is <0 or >1439||Duration(w) is <=0 or >1440)throw new DocumentWorkflowException("Franja inválida: declare día y horas, y marque fin al día siguiente para medianoche/24 horas; máximo 24 horas por franja.");
            var start=(long)w.Day*1440+w.StartMinute;var end=start+Duration(w);if(end<=week)spans.Add((start,end));else{spans.Add((start,week));spans.Add((0,end-week));}
        }
        var ordered=spans.OrderBy(s=>s.From).ThenBy(s=>s.To).ToArray();for(var i=1;i<ordered.Length;i++)if(ordered[i].From<ordered[i-1].To)throw new DocumentWorkflowException("Franjas semanales solapadas o duplicadas, incluso al cruzar domingo/lunes.");
        if(f.ExcludedDates==null||f.ExcludedDates.Count>1000||f.ExcludedDates.Any(d=>d.Date<f.ValidFrom.Value.Date||d.Date>f.ValidTo.Value.Date)||f.ExcludedDates.Select(d=>d.Date).Distinct().Count()!=f.ExcludedDates.Count)throw new DocumentWorkflowException("Excepciones: hasta 1000 fechas únicas dentro de la vigencia.");
        if(f.ExcludedDates.Count>0)DocumentReviewPolicy.Required(f.ExceptionsRationale,"justificación/fuente de excepciones",4000);
    }
    public static ServiceCalendarProjection Project(ServiceCalendarForm f,DateTime from,DateTime to)
    {
        from=Civil(from);to=Civil(to);Period(from,to);Validate(f);var zone=TimeZoneInfo.FindSystemTimeZoneById(TimeZoneId);
        var lower=from>Civil(f.ValidFrom!.Value)?from:Civil(f.ValidFrom.Value);var upper=to<Civil(f.ValidTo!.Value)?to.AddDays(1):Civil(f.ValidTo.Value).AddDays(1);
        if(upper<=lower)return new(Array.Empty<PlannedServiceWindow>(),Array.Empty<string>());
        var rows=new List<PlannedServiceWindow>();var issues=new List<string>();var exclusions=f.ExcludedDates.Select(Civil).OrderBy(d=>d).ToArray();
        for(var day=lower.AddDays(-1);day<upper;day=day.AddDays(1))foreach(var w in f.Windows.Where(w=>w.Day==day.DayOfWeek))
        {
            var start=day.AddMinutes(w.StartMinute);var end=day.AddMinutes(w.EndMinute).AddDays(w.EndsNextDay?1:0);start=start<lower?lower:start;end=end>upper?upper:end;if(end<=start)continue;
            var pieces=new List<(DateTime Start,DateTime End)>{(start,end)};
            foreach(var excluded in exclusions.Where(d=>d<end&&d.AddDays(1)>start))
            {
                var stop=excluded.AddDays(1);var next=new List<(DateTime Start,DateTime End)>();foreach(var piece in pieces){if(excluded>=piece.End||stop<=piece.Start)next.Add(piece);else{if(excluded>piece.Start)next.Add((piece.Start,excluded));if(stop<piece.End)next.Add((stop,piece.End));}}pieces=next;
            }
            foreach(var piece in pieces)
            {
                if(zone.IsInvalidTime(piece.Start)||zone.IsInvalidTime(piece.End)||zone.IsAmbiguousTime(piece.Start)||zone.IsAmbiguousTime(piece.End)){issues.Add($"{piece.Start:dd/MM/yyyy HH:mm} - {piece.End:dd/MM/yyyy HH:mm}: extremo inexistente/ambiguo en Madrid; contraste y resuelva explícitamente el calendario. No se estima ese tramo.");continue;}
                rows.Add(new(piece.Start,piece.End,TimeZoneInfo.ConvertTimeToUtc(piece.Start,zone),TimeZoneInfo.ConvertTimeToUtc(piece.End,zone)));
            }
        }
        // Preserve declared fragments; sum only non-overlapping UTC intervals. Adjacent fragments are legitimate.
        var sorted=rows.OrderBy(r=>r.StartUtc).ThenBy(r=>r.EndUtc).ToArray();for(var i=1;i<sorted.Length;i++)if(sorted[i].StartUtc<sorted[i-1].EndUtc)issues.Add("Solapamiento al materializar el calendario; no se calcula un total completo.");
        return new(sorted,issues.Distinct().ToArray());
    }
    public static string Day(DayOfWeek day)=>day switch{DayOfWeek.Monday=>"Lunes",DayOfWeek.Tuesday=>"Martes",DayOfWeek.Wednesday=>"Miércoles",DayOfWeek.Thursday=>"Jueves",DayOfWeek.Friday=>"Viernes",DayOfWeek.Saturday=>"Sábado",_=>"Domingo"};
    public static string Hour(int minute)=>$"{minute/60:00}:{minute%60:00}";
}

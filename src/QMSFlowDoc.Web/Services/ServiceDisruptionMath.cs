using QMSFlowDoc.Application.Services.Documents;
using QMSFlowDoc.Domain.Entities;
namespace QMSFlowDoc.Web.Services;

public sealed record ServiceUtcInterval(DateTime Start,DateTime End)
{
    public decimal Minutes=>(End.Ticks-Start.Ticks)/(decimal)TimeSpan.TicksPerMinute;
}
public sealed record ServiceDisruptionMeasure(decimal GrossMinutes,decimal? NetMinutes,decimal? UnplannedNetMinutes,decimal? PlannedNetMinutes,IReadOnlyList<ServiceUtcInterval> Gross,IReadOnlyList<ServiceUtcInterval> Net,IReadOnlyList<string> Issues);
public static class ServiceDisruptionMath
{
    public static (DateTime Utc,int OffsetMinutes) Resolve(DateTime? value,int? offset,string label)
    {
        if(!value.HasValue||value.Value.Year<2||value.Value.Year>9998)throw new DocumentWorkflowException($"Indique {label} en Madrid.");var local=DateTime.SpecifyKind(value.Value,DateTimeKind.Unspecified);var zone=TimeZoneInfo.FindSystemTimeZoneById(ServiceCalendarMath.TimeZoneId);if(zone.IsInvalidTime(local))throw new DocumentWorkflowException($"{label}: hora inexistente en Madrid por cambio horario.");
        var offsets=zone.IsAmbiguousTime(local)?zone.GetAmbiguousTimeOffsets(local):new[]{zone.GetUtcOffset(local)};
        if(offsets.Length>1&&!offset.HasValue)throw new DocumentWorkflowException($"{label}: hora repetida; indique explícitamente UTC+01 o UTC+02 según la evidencia.");var selected=offset.HasValue?TimeSpan.FromMinutes(offset.Value):offsets[0];if(!offsets.Contains(selected))throw new DocumentWorkflowException($"{label}: desplazamiento UTC no válido para esa hora de Madrid.");return(new DateTimeOffset(local,selected).UtcDateTime,(int)selected.TotalMinutes);
    }
    public static IReadOnlyList<ServiceUtcInterval> Union(IEnumerable<ServiceUtcInterval> input)
    {
        var rows=input.Where(r=>r.End>r.Start).OrderBy(r=>r.Start).ThenBy(r=>r.End).ToArray();var result=new List<ServiceUtcInterval>();foreach(var r in rows){if(result.Count==0||r.Start>result[^1].End)result.Add(r);else if(r.End>result[^1].End)result[^1]=result[^1] with{End=r.End};}return result;
    }
    public static IReadOnlyList<ServiceUtcInterval> Intersect(IEnumerable<ServiceUtcInterval> input,IEnumerable<ServiceUtcInterval> limits)=>Union(from a in input from b in limits let start=a.Start>b.Start?a.Start:b.Start let end=a.End<b.End?a.End:b.End where end>start select new ServiceUtcInterval(start,end));
    public static IReadOnlyList<ServiceUtcInterval> Subtract(IEnumerable<ServiceUtcInterval> input,IEnumerable<ServiceUtcInterval> removals)
    {
        var result=Union(input).ToList();foreach(var removal in Union(removals)){var next=new List<ServiceUtcInterval>();foreach(var r in result){if(removal.End<=r.Start||removal.Start>=r.End)next.Add(r);else{if(removal.Start>r.Start)next.Add(new(r.Start,removal.Start));if(removal.End<r.End)next.Add(new(removal.End,r.End));}}result=next;}return result;
    }
    public static ServiceDisruptionMeasure Measure(IEnumerable<ServiceDisruptionForm> forms,IReadOnlyList<PlannedServiceWindow> planned,DateTime captureUtc)
    {
        var limits=Union(planned.Where(w=>w.StartUtc<captureUtc).Select(w=>new ServiceUtcInterval(w.StartUtc,w.EndUtc<captureUtc?w.EndUtc:captureUtc)));var gross=new List<ServiceUtcInterval>();var net=new List<ServiceUtcInterval>();var unplanned=new List<ServiceUtcInterval>();var scheduled=new List<ServiceUtcInterval>();var issues=new List<string>();var unknownClass=false;
        foreach(var f in forms)
        {
            if(!f.StartUtc.HasValue)throw new DocumentWorkflowException("Interrupción sin fecha UTC resuelta.");var end=f.EndUtc??captureUtc;if(end>captureUtc)end=captureUtc;var fragment=Intersect(new[]{new ServiceUtcInterval(f.StartUtc.Value,end)},limits);if(fragment.Count==0)continue;gross.AddRange(fragment);
            if(!f.AlternativesReviewed)issues.Add($"{f.Reference}: valoración de alternativas/ausencia pendiente.");if(f.Alternatives.Any(a=>a.Status==ServiceAlternativeStatus.NOT_ASSESSED&&a.StartUtc.HasValue&&Intersect(new[]{new ServiceUtcInterval(a.StartUtc.Value,a.EndUtc??captureUtc)},fragment).Count>0))issues.Add($"{f.Reference}: alternativa sin valorar; neto pendiente.");
            var effective=f.Alternatives.Where(a=>a.Status==ServiceAlternativeStatus.AUTHORIZED_EFFECTIVE&&a.FullScopeConfirmed&&a.AuthorizationUtc<=a.StartUtc&&a.StartUtc.HasValue&&a.AuthorizationEvidenceVersionId.HasValue&&a.EffectivenessEvidenceVersionId.HasValue).Select(a=>new ServiceUtcInterval(a.StartUtc!.Value,a.EndUtc??captureUtc));
            // Subtract only from the linked episode BEFORE union across episodes; another simultaneous cause remains.
            var remaining=Subtract(fragment,effective);net.AddRange(remaining);if(f.Classification==ServiceDisruptionClass.UNPLANNED)unplanned.AddRange(remaining);else if(f.Classification==ServiceDisruptionClass.PLANNED)scheduled.AddRange(remaining);else unknownClass=true;
        }
        var unitedGross=Union(gross);var unitedNet=Union(net);var missing=issues.Count>0;if(unknownClass)issues.Add("Clasificación desconocida en registros con tiempo planificado: no desglosar como planificado/no planificado.");
        return new(unitedGross.Sum(r=>r.Minutes),missing?null:unitedNet.Sum(r=>r.Minutes),missing||unknownClass?null:Union(unplanned).Sum(r=>r.Minutes),missing||unknownClass?null:Union(scheduled).Sum(r=>r.Minutes),unitedGross,unitedNet,issues.Distinct().ToArray());
    }
}

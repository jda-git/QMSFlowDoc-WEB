using System.Text.Json;

namespace QMSFlowDoc.Domain.Entities;

/// <summary>Single replay policy shared by the web and primary NC closure. No database writes.</summary>
public static class CapaPlanTimeline
{
    public static CapaPlanForm Form(CapaPlanEntry entry)=>JsonSerializer.Deserialize<CapaPlanForm>(entry.FormJson)??throw new InvalidOperationException("Formulario CAPA no interpretable.");
    public static CapaPlanEntry? Decision(IReadOnlyList<CapaPlanEntry> active)=>active.LastOrDefault(e=>e.Kind==CapaPlanKind.VERIFY_EFFECTIVENESS)??active.SingleOrDefault(e=>e.Kind==CapaPlanKind.RECORD_IMPLEMENTATION)??active.FirstOrDefault();
    public static IReadOnlyList<CapaPlanEntry> Active(IEnumerable<CapaPlanEntry> history)
    {
        var active=new List<CapaPlanEntry>();Guid? previous=null;var sequence=0;
        foreach(var e in history.OrderBy(e=>e.Sequence))
        {
            if(e.Sequence!=++sequence||e.PreviousEntryId!=previous||!Enum.IsDefined(e.Kind))throw new InvalidOperationException("Secuencia de control CAPA incoherente.");
            if(e.Kind==CapaPlanKind.WITHDRAW_LAST)
            {
                if(active.Count==0||e.TargetEntryId!=active[^1].Id)throw new InvalidOperationException("Retirada CAPA incoherente.");active.RemoveAt(active.Count-1);
            }
            else if(e.Kind==CapaPlanKind.REGISTER_PLAN)
            {
                if(active.Count!=0||e.TargetEntryId.HasValue)throw new InvalidOperationException("Original CAPA duplicado.");active.Add(e);
            }
            else if(e.Kind==CapaPlanKind.RECONCILE_PRIMARY)
            {
                if(active.Count==0||e.TargetEntryId!=Decision(active)?.Id)throw new InvalidOperationException("Conciliación CAPA sin decisión vinculada.");
                // Reconciliation is a receipt, not a clinical decision. Never resurrects or withdraws decisions.
            }
            else if(e.Kind==CapaPlanKind.VERIFY_EFFECTIVENESS)
            {
                var implementation=active.SingleOrDefault(x=>x.Kind==CapaPlanKind.RECORD_IMPLEMENTATION);
                if(implementation==null||e.TargetEntryId!=implementation.Id||Form(implementation).ImplementationByUserId==e.RecordedByUserId)throw new InvalidOperationException("Verificación sin implantación o independencia.");active.Add(e);
            }
            else
            {
                if(active.Count==0||e.TargetEntryId!=active[0].Id)throw new InvalidOperationException("Entrada sin plan de origen.");
                if(e.Kind==CapaPlanKind.RECORD_IMPLEMENTATION&&active.Any(x=>x.Kind==e.Kind))throw new InvalidOperationException("Implantación duplicada.");active.Add(e);
            }
            previous=e.Id;
        }
        return active.AsReadOnly();
    }
}

/// <summary>Exact bounded primary fields, including preserved ownership/deadline/scope.</summary>
public sealed record CapaPrimarySnapshot(Guid Id,Guid? NCId,CAPAActionType ActionType,string Description,CAPAStatus Status,Guid? OwnerUserId,Guid? ClosedByUserId,DateTime? DueDate,DateTime? CompletedAt,string? EffectivenessCheck,bool IsDeleted)
{
    public static CapaPrimarySnapshot Capture(CapaAction c)=>new(c.Id,c.NCId,c.ActionType,c.Description,c.Status,c.OwnerUserId,c.ClosedByUserId,c.DueDate,c.CompletedAt,c.EffectivenessCheck,c.IsDeleted);
    public void Apply(CapaAction c)
    {
        // Never change identity, description, ownership, deadline or archival state.
        c.Status=Status;c.ClosedByUserId=ClosedByUserId;c.CompletedAt=CompletedAt;c.EffectivenessCheck=EffectivenessCheck;
    }
}
public sealed record CapaPrimaryTransition(CapaPrimarySnapshot Before,CapaPrimarySnapshot After);

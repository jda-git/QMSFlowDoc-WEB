using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using QMSFlowDoc.Application.Services.Documents;
using QMSFlowDoc.Domain.Entities;
using QMSFlowDoc.Infrastructure.Auditing;
using QMSFlowDoc.Infrastructure.Persistence;

namespace QMSFlowDoc.Infrastructure.Services.Quality;

public sealed record CapaRecurrenceLink(Guid EntryId,Guid OriginCapaId,Guid RelatedCapaId,DateTime OccurredOn,DateTime RecordedUtc);
public static class CapaHistoryGuard
{
    private static string Encode<T>(T value)=>JsonSerializer.Serialize(value);
    public static string PrimaryHash(CapaAction c)=>Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Encode(CapaPrimarySnapshot.Capture(c)))));
    public static async Task<List<CapaPlanRecord>> ReadAsync(QmsDbContext db,IAuditIntegrityKeyProvider keys,bool tracking=true)
    {
        IQueryable<CapaPlanRecord> query=db.CapaPlanRecords;if(!tracking)query=query.AsNoTracking();
        var roots=await query.Include(r=>r.Entries).AsSplitQuery().ToListAsync();
        var logs=await db.AuditLogs.AsNoTracking().Where(a=>a.Action=="CREATE_CAPA_PLAN"&&a.EntityType==nameof(CapaPlanRecord)||a.Action=="APPEND_CAPA_PLAN"&&a.EntityType==nameof(CapaPlanEntry)).ToListAsync();
        if(roots.Count==0&&logs.Count==0&&!await db.AuditLogs.AnyAsync())return roots;
        var check=await AuditChainIntegrityService.VerifyAsync(db,keys);
        if(!check.IsValid||!check.UsesAuthenticatedSequence)throw new DocumentWorkflowException("No se puede autenticar la auditoría de controles CAPA.");
        var creates=logs.Where(a=>a.Action=="CREATE_CAPA_PLAN").ToArray();var entries=logs.Where(a=>a.Action=="APPEND_CAPA_PLAN").ToArray();
        if(creates.Length!=roots.Count||entries.Length!=roots.Sum(r=>r.Entries.Count))throw new DocumentWorkflowException("Faltan controles/entradas CAPA autenticados.");
        foreach(var root in roots)
        {
            if(creates.Count(a=>a.EntityId==root.Id&&a.Reason==Encode(new{root.Id,root.CapaId}))!=1)throw new DocumentWorkflowException("Identidad de control CAPA alterada.");
            foreach(var e in root.Entries)
            {
                var stamp=Encode(new{e.Id,e.RecordId,e.CapaId,e.Sequence,e.PreviousEntryId,e.TargetEntryId,e.Kind,e.FormJson,e.SourcesJson,e.Reason,Ticks=e.RecordedUtc.Ticks,e.RecordedByUserId,e.RecordedByName});
                if(e.RecordId!=root.Id||e.CapaId!=root.CapaId||entries.Count(a=>a.EntityId==e.Id&&a.UserId==e.RecordedByUserId&&a.Reason==stamp)!=1)throw new DocumentWorkflowException("El historial CAPA no coincide con su auditoría autenticada.");
            }
            try{CapaPlanTimeline.Active(root.Entries);}catch(InvalidOperationException ex){throw new DocumentWorkflowException(ex.Message);}
        }
        return roots;
    }
    public static IReadOnlyList<CapaRecurrenceLink> Links(IEnumerable<CapaPlanRecord> roots)=>roots.SelectMany(root=>CapaPlanTimeline.Active(root.Entries).Where(e=>e.Kind==CapaPlanKind.LINK_RECURRENCE).Select(e=>
    {
        var f=CapaPlanTimeline.Form(e);if(!f.RelatedCapaId.HasValue||!f.OccurrenceDate.HasValue)throw new DocumentWorkflowException("Referencia de recurrencia incompleta.");
        return new CapaRecurrenceLink(e.Id,root.CapaId,f.RelatedCapaId.Value,f.OccurrenceDate.Value.Date,e.RecordedUtc);
    })).OrderBy(l=>l.EntryId).ToArray();
    public static IReadOnlyList<CapaRecurrenceLink> Incoming(IEnumerable<CapaPlanRecord> roots,Guid capaId)=>Links(roots).Where(l=>l.RelatedCapaId==capaId).ToArray();
    public static string RecurrenceDigest(IEnumerable<CapaRecurrenceLink> links)=>Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Encode(links.OrderBy(l=>l.EntryId).ToArray()))));
    public static bool NeedsRecurrenceReview(CapaPlanRecord root,IReadOnlyCollection<CapaPlanRecord> all)
    {
        var incoming=Incoming(all,root.CapaId);if(incoming.Count==0)return false;
        var verification=CapaPlanTimeline.Active(root.Entries).LastOrDefault(e=>e.Kind==CapaPlanKind.VERIFY_EFFECTIVENESS);
        return verification==null||!CapaPlanTimeline.Form(verification).RecurrenceLinksReviewed||CapaPlanTimeline.Form(verification).RecurrenceReviewHash!=RecurrenceDigest(incoming);
    }
    public static bool WouldCycle(IReadOnlyCollection<CapaPlanRecord> all,Guid origin,Guid antecedent)
    {
        var edges=Links(all);var pending=new Stack<Guid>();pending.Push(antecedent);var seen=new HashSet<Guid>();
        while(pending.TryPop(out var node)){if(node==origin)return true;if(!seen.Add(node))continue;foreach(var next in edges.Where(l=>l.OriginCapaId==node))pending.Push(next.RelatedCapaId);}return false;
    }
    public static CapaPrimarySnapshot Project(CapaAction c,CapaPlanRecord root,IReadOnlyCollection<CapaPlanRecord> all)
    {
        var active=CapaPlanTimeline.Active(root.Entries);if(active.Count==0)throw new DocumentWorkflowException("No existe un plan original activo para conciliar.");
        var implementation=active.SingleOrDefault(e=>e.Kind==CapaPlanKind.RECORD_IMPLEMENTATION);
        var verification=active.LastOrDefault(e=>e.Kind==CapaPlanKind.VERIFY_EFFECTIVENESS);
        var f=implementation==null?null:CapaPlanTimeline.Form(implementation);
        var outcome=verification==null?null:CapaPlanTimeline.Form(verification).EffectivenessResult;
        var needsReview=NeedsRecurrenceReview(root,all);var effective=outcome==CapaEffectivenessResult.EFFECTIVE&&!needsReview;
        var recurrenceNote=Incoming(all,c.Id).Count==0?"":$"; revisión de recurrencias vinculadas pendiente: {(needsReview?"SÍ":"No")}";
        // Preserve the exact 1.2 projection when there are no linked recurrences.
        var text=$"Control CAPA {root.Id}; implantación {(implementation==null?"pendiente":implementation.Id.ToString())}; verificación {(verification==null?"pendiente":verification.Id.ToString())}; resultado {(outcome?.ToString()??"SIN VERIFICAR")}{recurrenceNote}. Consulte el control y su historial; no es cierre de NC ni cálculo I-08.";
        return CapaPrimarySnapshot.Capture(c) with{Status=implementation==null?CAPAStatus.OPEN:effective?CAPAStatus.VERIFIED:CAPAStatus.DONE,CompletedAt=f?.ImplementationDate?.Date,ClosedByUserId=f?.ImplementationByUserId,EffectivenessCheck=text};
    }
    public static bool IsCurrent(CapaAction c,CapaPlanRecord root,IReadOnlyCollection<CapaPlanRecord> all)
    {
        var last=root.Entries.MaxBy(e=>e.Sequence);if(last?.Kind!=CapaPlanKind.RECONCILE_PRIMARY)return false;
        var active=CapaPlanTimeline.Active(root.Entries);if(active.Count==0||last.TargetEntryId!=CapaPlanTimeline.Decision(active)?.Id)return false;
        using var source=JsonDocument.Parse(last.SourcesJson);
        if(!source.RootElement.TryGetProperty("PrimaryTransition",out var property)||property.ValueKind!=JsonValueKind.Object)return false;
        var transition=property.Deserialize<CapaPrimaryTransition>();
        return transition!=null&&transition.After==CapaPrimarySnapshot.Capture(c)&&transition.After==Project(c,root,all);
    }
    public static bool ReferencesNC(CapaPlanRecord root,Guid id)
    {
        foreach(var entry in root.Entries.Where(e=>e.Kind==CapaPlanKind.REGISTER_PLAN))
        {
            using var source=JsonDocument.Parse(entry.SourcesJson);using var identity=JsonDocument.Parse(source.RootElement.GetProperty("Identity").GetString()!);
            if(identity.RootElement.TryGetProperty("NCId",out var parent)&&parent.ValueKind==JsonValueKind.String&&parent.GetGuid()==id)return true;
        }
        return false;
    }
}

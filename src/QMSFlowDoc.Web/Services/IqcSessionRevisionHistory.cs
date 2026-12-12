using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using QMSFlowDoc.Application.Services.Documents;
using QMSFlowDoc.Domain.Entities;

namespace QMSFlowDoc.Web.Services;

/// <summary>Schema 1 codec: never change its serialized shape when introducing later schemas.</summary>
public static class IqcSessionRevisionHistory
{
    private sealed record StateV1(string ProcedureReference, string PlanningEvidence, string PlanningNotes, string RequiredControlsJson, List<IqcSessionFact> Facts);
    private static string Encode(IqcScheduledSession s) => JsonSerializer.Serialize(new StateV1(s.ProcedureReference,s.PlanningEvidence,s.PlanningNotes,s.RequiredControlsJson,s.Facts.OrderBy(f=>f.Id).ToList()));
    private static string Hash(string text) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
    private static string IdentityHash(IqcScheduledSession s)=>Hash(JsonSerializer.Serialize(new{s.Id,s.EquipmentId,s.EquipmentLabel,ScheduledDate=DateTime.SpecifyKind(s.ScheduledDate,DateTimeKind.Unspecified),QcRequiredBeforeLocal=DateTime.SpecifyKind(s.QcRequiredBeforeLocal,DateTimeKind.Unspecified),s.TimeZoneId,CreatedAtUtc=DateTime.SpecifyKind(s.CreatedAtUtc,DateTimeKind.Utc),s.CreatedByUserId,s.CreatedByName}));
    private static IqcScheduledSession CopyIdentity(IqcScheduledSession s) => new() { Id=s.Id,EquipmentId=s.EquipmentId,EquipmentLabel=s.EquipmentLabel,ScheduledDate=s.ScheduledDate,QcRequiredBeforeLocal=s.QcRequiredBeforeLocal,TimeZoneId=s.TimeZoneId,CreatedAtUtc=s.CreatedAtUtc,CreatedByUserId=s.CreatedByUserId,CreatedByName=s.CreatedByName,RevisionToken=s.RevisionToken };
    private static IqcScheduledSession Decode(IqcScheduledSession identity,string json)
    {
        var state=JsonSerializer.Deserialize<StateV1>(json) ?? throw new DocumentWorkflowException("Estado de jornada IQC no interpretable.");
        var result=CopyIdentity(identity); result.ProcedureReference=state.ProcedureReference; result.PlanningEvidence=state.PlanningEvidence; result.PlanningNotes=state.PlanningNotes; result.RequiredControlsJson=state.RequiredControlsJson; result.Facts=state.Facts; return result;
    }
    public static IqcScheduledSession Original(IqcScheduledSession s) => Decode(s,Encode(s));
    public static IqcScheduledSession Effective(IqcScheduledSession root)
    {
        var state=Encode(root); Guid? previous=null; var sequence=0;
        foreach(var r in root.Revisions.OrderBy(r=>r.Sequence))
        {
            if(r.SessionId!=root.Id || r.Sequence!=++sequence || r.PreviousEntryId!=previous || r.StateSchemaVersion!=1 || r.IdentityHash!=IdentityHash(root) || r.BeforeHash!=Hash(state) || r.AfterHash!=Hash(r.StateJson))
                throw new DocumentWorkflowException("El historial IQC no es consistente. No se calculará ni exportará como válido; investigue su integridad.");
            state=r.StateJson; previous=r.Id;
        }
        var effective=Decode(root,state);
        if(effective.Facts.Any(f=>f.SessionId!=root.Id) || effective.Facts.Select(f=>f.Id).Distinct().Count()!=effective.Facts.Count)
            throw new DocumentWorkflowException("Identidad de hechos IQC inconsistente.");
        return effective;
    }
    public static IqcSessionRevision Create(IqcScheduledSession root,IqcScheduledSession next,IqcRevisionKind kind,Guid? target,string reason,string evidence,DateTime utc,Guid user,string name)
    {
        var current=Effective(root); var state=Encode(next); var previous=root.Revisions.OrderBy(r=>r.Sequence).LastOrDefault();
        return new() { Id=Guid.NewGuid(),SessionId=root.Id,Sequence=(previous?.Sequence??0)+1,PreviousEntryId=previous?.Id,Kind=kind,TargetFactId=target,IdentityHash=IdentityHash(root),BeforeHash=Hash(Encode(current)),AfterHash=Hash(state),StateJson=state,Reason=reason,EvidenceReference=evidence,RecordedAtUtc=utc,RecordedByUserId=user,RecordedByName=name };
    }
    public static string Label(IqcRevisionKind k)=>k switch { IqcRevisionKind.AMEND_FACT=>"Rectificación de hecho",IqcRevisionKind.WITHDRAW_FACT=>"Retirada lógica por error",IqcRevisionKind.AMEND_PROGRAM=>"Rectificación de referencias/programa",IqcRevisionKind.REOPEN=>"Reapertura de revisión",IqcRevisionKind.APPEND_FACT=>"Hecho añadido tras enmienda",_=>"Nueva revisión autenticada" };
    public static string DescribeFact(IqcScheduledSession plan,IqcSessionFact? f)
    {
        if(f==null)return "No existe en esta representación vigente (el original/historial se conserva).";
        return $"ID lógico: {f.Id}; {IqcSessionService.Kind(f.Kind)}\nControl: {IqcSessionService.Controls(plan).FirstOrDefault(c=>c.Id==f.ControlId)?.Name??f.ControlId?.ToString()??"No procede"}\nOcurrió: {f.OccurredAtLocal:dd/MM/yyyy HH:mm:ss} ({plan.TimeZoneId}); fin uso: {f.EndAtLocal:dd/MM/yyyy HH:mm:ss}; validez QC: {f.ValidUntilLocal:dd/MM/yyyy HH:mm:ss}\nResultado: {(f.Outcome==null?"No procede":IqcSessionService.Outcome(f.Outcome.Value))}\nReferencia: {f.EvidenceReference}\nNotas: {f.Notes}\nAlta de esta representación: {f.RecordedAtUtc:dd/MM/yyyy HH:mm:ss} UTC por {f.RecordedByName} ({f.RecordedByUserId})";
    }
    public static string DescribeProgram(IqcScheduledSession s)=>$"PNT y edición: {s.ProcedureReference}\nPlanificación: {s.PlanningEvidence}\nNotas: {s.PlanningNotes}\nRequisitos:\n"+string.Join("\n",IqcSessionService.Controls(s).Select(c=>$"{c.Name} · {c.Id}"));
    public static string DescribeChange(IqcScheduledSession root,IqcSessionRevision entry)
    {
        var previous=root.Revisions.SingleOrDefault(r=>r.Id==entry.PreviousEntryId);
        var before=previous==null?Original(root):Decode(root,previous.StateJson); var after=Decode(root,entry.StateJson);
        string b,a;
        if(entry.Kind==IqcRevisionKind.AMEND_PROGRAM) { b=DescribeProgram(before); a=DescribeProgram(after); }
        else { b=DescribeFact(before,before.Facts.SingleOrDefault(f=>f.Id==entry.TargetFactId));a=DescribeFact(after,after.Facts.SingleOrDefault(f=>f.Id==entry.TargetFactId)); }
        return $"Entrada {entry.Sequence}: {Label(entry.Kind)}; ID: {entry.Id}; previa: {entry.PreviousEntryId}\nMotivo: {entry.Reason}\nEvidencia: {entry.EvidenceReference}\nAutor: {entry.RecordedByName} ({entry.RecordedByUserId}); {entry.RecordedAtUtc:dd/MM/yyyy HH:mm:ss} UTC\nHuella estado anterior: {entry.BeforeHash}\nHuella estado posterior: {entry.AfterHash}\nANTES:\n{b}\nDESPUÉS:\n{a}\nLas rectificaciones/reaperturas requieren nueva revisión; las revisiones anteriores siguen conservadas. Las huellas enlazan estados; su registro en auditoría HMAC aporta la protección autenticada, no estas huellas sin clave por sí solas.";
    }
}

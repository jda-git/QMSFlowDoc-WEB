using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace QMSFlowDoc.Domain.Entities;

public sealed class OrganizationPeriodicReviewForm
{
    public DateTime ActivityOn { get; set; } = DateTime.Today;
    public DateTime NextReviewOn { get; set; } = DateTime.Today.AddMonths(6);
    public string ParticipantsAndAuthority { get; set; } = "";
    public string StructureFunctionsAndRaci { get; set; } = "";
    public string StaffingAbsencesAndSubstitutions { get; set; } = "";
    public string CompetenceAndAuthorizationReferences { get; set; } = "";
    public string RisksChangesAndCommunication { get; set; } = "";
    public string Conclusion { get; set; } = "";
    public bool NoChangesToDesignationAndAcceptances { get; set; }
    public RestrictedEvidenceReference Evidence { get; set; } = new();
}

/// <summary>Append-only coherence review. Does not replace REG-CIT-PER-001-09 or extend appointment validity.</summary>
public sealed class OrganizationPeriodicReview
{
    public Guid Id { get; set; }
    public Guid AssignmentId { get; set; }
    [JsonIgnore] public OrganizationAssignment? Assignment { get; set; }
    public Guid? PreviousReviewId { get; set; }
    public string AssignmentSnapshot { get; set; } = "";
    public string AssignmentHash { get; set; } = "";
    public string CheckedSourcesSnapshot { get; set; } = "";
    public string FormJson { get; set; } = "{}";
    public string ContentHash { get; set; } = "";
    public DateTime RecordedAt { get; set; } = DateTime.UtcNow;
    public Guid RecordedByUserId { get; set; }
    public string RecordedByName { get; set; } = "";
}

public static class OrganizationReviewIntegrity
{
    public static string AssignmentSnapshot(OrganizationAssignment a)=>JsonSerializer.Serialize(new {
        Schema=1,a.Id,a.RecordNumber,a.Version,a.TemplateVersion,a.Type,a.FunctionName,a.AuthorityScope,a.Duties,a.Limitations,a.SubstitutionReason,a.AppointmentReference,
        a.HolderStaffId,a.HolderName,a.SubstituteStaffId,a.SubstituteName,a.EffectiveFrom,a.EffectiveUntil,a.ReviewDueDate,a.HolderAcceptedOn,a.SubstituteAcceptedOn,
        a.AppointmentEvidenceVersionId,a.HolderAcceptanceVersionId,a.SubstituteAcceptanceVersionId,a.EvidenceSnapshot,a.CreatedAt,a.CreatedByName,a.ChangeReason,
        a.ApprovedByUserId,a.ApprovedByName,a.ApprovedAt,a.ApprovalNotes });
    public static string Hash(string text)=>Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(text)));
    public static string ContentHash(OrganizationPeriodicReview r)=>Hash(JsonSerializer.Serialize(new {
        Schema=1,r.Id,r.AssignmentId,r.PreviousReviewId,r.AssignmentSnapshot,r.AssignmentHash,r.CheckedSourcesSnapshot,r.FormJson,RecordedAtTicks=r.RecordedAt.Ticks,r.RecordedByUserId,r.RecordedByName }));
    public static bool Valid(OrganizationPeriodicReview r)=>r.AssignmentHash==Hash(r.AssignmentSnapshot)&&r.ContentHash==ContentHash(r);
    public static bool TryLatest(IReadOnlyCollection<OrganizationPeriodicReview> records,out OrganizationPeriodicReview? latest)
    {
        latest=null;if(records.Count==0)return true;
        if(records.Any(r=>!Valid(r))||records.Select(r=>r.Id).Distinct().Count()!=records.Count||records.Select(r=>r.AssignmentId).Distinct().Count()!=1)return false;
        var lookup=records.ToDictionary(r=>r.Id);var referenced=new HashSet<Guid>();
        foreach(var r in records)if(r.PreviousReviewId is {} previous&&(!lookup.ContainsKey(previous)||!referenced.Add(previous)))return false;
        var tails=records.Where(r=>!referenced.Contains(r.Id)).ToList();if(tails.Count!=1)return false;
        var visited=new HashSet<Guid>();var current=tails[0];
        while(true){if(!visited.Add(current.Id))return false;if(current.PreviousReviewId is not {} previous)break;current=lookup[previous];}
        if(visited.Count!=records.Count)return false;latest=tails[0];return true;
    }
    public static IReadOnlyList<OrganizationPeriodicReview> Ordered(IReadOnlyCollection<OrganizationPeriodicReview> records)
    {
        if(!TryLatest(records,out var last))return records.OrderBy(r=>r.RecordedAt).ThenBy(r=>r.Id).ToList();
        var lookup=records.ToDictionary(r=>r.Id);var result=new List<OrganizationPeriodicReview>();
        while(last!=null){result.Add(last);last=last.PreviousReviewId is {} previous?lookup[previous]:null;}
        result.Reverse();return result;
    }
    public static OrganizationPeriodicReviewForm Form(OrganizationPeriodicReview r)=>JsonSerializer.Deserialize<OrganizationPeriodicReviewForm>(r.FormJson)??throw new InvalidOperationException("Formato de revisión no válido.");
}

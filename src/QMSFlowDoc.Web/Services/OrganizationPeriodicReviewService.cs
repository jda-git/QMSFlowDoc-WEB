using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using QMSFlowDoc.Application.Services.Documents;
using QMSFlowDoc.DocumentStorage;
using QMSFlowDoc.Domain.Entities;
using QMSFlowDoc.Domain.Identity;
using QMSFlowDoc.Infrastructure.Persistence;
using QMSFlowDoc.Infrastructure.Services.Documents;

namespace QMSFlowDoc.Web.Services;

public sealed class OrganizationPeriodicReviewService(IDbContextFactory<QmsDbContext> contexts,ControlledRecordAccessService access,UserManager<ApplicationUser> users,IDocumentStorageService storage)
{
    public const string Section="Organization";
    public async Task<Guid> RecordAsync(ClaimsPrincipal user,Guid id,Guid token,OrganizationPeriodicReviewForm input,string password)
    {
        var actor=await access.RequireAsync(user,Section,p=>p.CanApprove);
        var p=JsonSerializer.Deserialize<OrganizationPeriodicReviewForm>(JsonSerializer.Serialize(input))!;
        Validate(p);
        await using var db=await contexts.CreateDbContextAsync();
        await DocumentControlSupport.ConfirmAsync(db,users,actor.UserId,password);
        if(!await db.StaffProfiles.AnyAsync(s=>s.UserId==actor.UserId&&s.IsActive))throw new DocumentWorkflowException("La revisión requiere un perfil activo de Personal para quien confirma.");
        await using var tx=await db.Database.BeginTransactionAsync();
        await DocumentControlSupport.PermissionAsync(db,actor.UserId,Section,p=>p.CanApprove);
        await DocumentControlSupport.PermissionAsync(db,actor.UserId,"Documents",p=>p.CanRead);
        var a=await db.OrganizationAssignments.Include(a=>a.PeriodicReviews).SingleOrDefaultAsync(a=>a.Id==id)??throw new DocumentWorkflowException("No existe la designación.");
        if(a.RevisionToken!=token)throw new DbUpdateConcurrencyException();
        if(a.Status!=OrganizationAssignmentStatus.APPROVED||a.EffectiveFrom.Date>DateTime.Today||a.EffectiveUntil?.Date<DateTime.Today)
            throw new DocumentWorkflowException("Solo se revisa sin cambios una designación aprobada y actualmente en vigor. No rehabilita revocadas, anuladas, sustituidas ni vencidas.");
        if(!a.ApprovedAt.HasValue||!a.ApprovedByUserId.HasValue||a.ApprovedAt>DateTime.UtcNow||string.IsNullOrWhiteSpace(a.EvidenceSnapshot))
            throw new DocumentWorkflowException("La aprobación histórica no está completa. Regularice mediante una nueva revisión documentada, sin inventar datos anteriores.");
        if(p.ActivityOn.Date<a.ApprovedAt.Value.ToLocalTime().Date||p.ActivityOn.Date<a.EffectiveFrom.Date)
            throw new DocumentWorkflowException("La revisión no puede preceder a la aprobación ni al inicio de vigencia.");
        if(a.EffectiveUntil.HasValue&&p.NextReviewOn.Date>a.EffectiveUntil.Value.Date)
            throw new DocumentWorkflowException("La próxima comprobación no puede exceder el fin del nombramiento. Esta vía no amplía suplencias ni autoridad.");
        var source=OrganizationReviewIntegrity.AssignmentSnapshot(a);var sourceHash=OrganizationReviewIntegrity.Hash(source);
        if(!OrganizationReviewIntegrity.TryLatest(a.PeriodicReviews,out var previous)||a.PeriodicReviews.Any(r=>r.AssignmentHash!=sourceHash))
            throw new DocumentWorkflowException("La historia de revisión o la designación no coincide con su huella. Investigue la integridad; no se oculta mediante otra revisión.");
        if(previous!=null&&p.ActivityOn.Date<OrganizationReviewIntegrity.Form(previous).ActivityOn.Date)
            throw new DocumentWorkflowException("Una revisión anterior no puede sustituir el seguimiento de una posterior. Registre una comprobación actual.");
        var staffSnapshot=await CheckStaffAsync(db,a);
        var sources=await CheckedSourcesAsync(db,a,storage)+staffSnapshot;
        if(previous!=null&&Normalize(previous.CheckedSourcesSnapshot)!=Normalize(sources))throw new DocumentWorkflowException("Han cambiado las identidades de Personal o las fuentes comprobadas. Valore el cambio; no se confirma como sin cambios.");
        p.ActivityOn=p.ActivityOn.Date;p.NextReviewOn=p.NextReviewOn.Date;
        var review=new OrganizationPeriodicReview{Id=Guid.NewGuid(),AssignmentId=a.Id,PreviousReviewId=previous?.Id,AssignmentSnapshot=source,AssignmentHash=sourceHash,CheckedSourcesSnapshot=sources,FormJson=JsonSerializer.Serialize(p),RecordedAt=DateTime.UtcNow,RecordedByUserId=actor.UserId,RecordedByName=actor.Name};
        review.ContentHash=OrganizationReviewIntegrity.ContentHash(review);db.OrganizationPeriodicReviews.Add(review);
        // Only the concurrency token changes. Appointment, signatures, approval and original review date stay intact.
        a.RevisionToken=Guid.NewGuid();
        DocumentControlSupport.Audit(db,actor.UserId,actor.Name,"ORGANIZATION_REVIEW_NO_CHANGE",nameof(OrganizationAssignment),a.Id,$"Coherencia semestral; revisión {review.Id}; actividad {p.ActivityOn:yyyy-MM-dd}; próxima {p.NextReviewOn:yyyy-MM-dd}; huella {review.ContentHash}");
        DocumentControlSupport.Audit(db,actor.UserId,actor.Name,"CREATE",nameof(OrganizationPeriodicReview),review.Id,p.Conclusion);
        await db.SaveChangesAsync();await tx.CommitAsync();return review.Id;
    }
    public async Task<OrganizationPeriodicReview> GetAsync(ClaimsPrincipal user,Guid id,bool export=false)
    {
        await access.RequireAsync(user,Section,p=>!export||p.CanPrint);await using var db=await contexts.CreateDbContextAsync();
        var r=await db.OrganizationPeriodicReviews.AsNoTracking().SingleOrDefaultAsync(r=>r.Id==id)??throw new DocumentWorkflowException("No existe la revisión.");
        if(!OrganizationReviewIntegrity.Valid(r))throw new DocumentWorkflowException("La revisión no coincide con su huella. Investigue antes de emitir constancia.");return r;
    }
    public async Task LogExportAsync(ClaimsPrincipal user,Guid reviewId,byte[] bytes)
    {
        var actor=await access.RequireAsync(user,Section,p=>p.CanPrint);await GetAsync(user,reviewId,true);await using var db=await contexts.CreateDbContextAsync();
        DocumentControlSupport.Audit(db,actor.UserId,actor.Name,"EXPORT_ORGANIZATION_REVIEW",nameof(OrganizationPeriodicReview),reviewId,"PDF de constancia; SHA-256 "+Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes)));await db.SaveChangesAsync();
    }
    public static async Task AnnotateAsync(QmsDbContext db,IReadOnlyList<OrganizationAssignment> records)
    {
        foreach(var a in records)
        {
            var basis=a.ApprovedAt?.ToLocalTime().Date??a.EffectiveFrom.Date;
            var periodic=a.Status==OrganizationAssignmentStatus.DRAFT?a.ReviewDueDate.Date:basis.AddMonths(6);a.FollowUpDueOn=a.ReviewDueDate.Date<periodic?a.ReviewDueDate.Date:periodic;
            var warnings=new List<string>();var sourceHash=OrganizationReviewIntegrity.Hash(OrganizationReviewIntegrity.AssignmentSnapshot(a));
            var invalid=!OrganizationReviewIntegrity.TryLatest(a.PeriodicReviews,out var last)||a.PeriodicReviews.Any(r=>r.AssignmentHash!=sourceHash);
            if(invalid)warnings.Add("Revisar integridad de designación/historia; no se aplica una ampliación de seguimiento.");
            else if(last!=null)a.FollowUpDueOn=OrganizationReviewIntegrity.Form(last).NextReviewOn.Date;
            if(a.EffectiveUntil.HasValue&&a.FollowUpDueOn>a.EffectiveUntil.Value.Date)a.FollowUpDueOn=a.EffectiveUntil.Value.Date;
            if(a.Status==OrganizationAssignmentStatus.APPROVED)
            {
                string? staffSnapshot=null,sources=null;
                try{staffSnapshot=await CheckStaffAsync(db,a);}catch(DocumentWorkflowException ex){warnings.Add(ex.Message);}
                try{sources=await CheckedSourcesAsync(db,a,null);}catch(DocumentWorkflowException ex){warnings.Add(ex.Message);}
                if(last!=null&&staffSnapshot!=null&&sources!=null&&Normalize(last.CheckedSourcesSnapshot)!=Normalize(sources+staffSnapshot))warnings.Add("Identidad de Personal o fuentes distintas de la última comprobación; valorar cambios.");
                if(!a.ApprovedAt.HasValue||!a.ApprovedByUserId.HasValue)warnings.Add("La aprobación histórica requiere valoración; no se completa retrospectivamente.");
            }
            a.FollowUpWarning=string.Join("\n",warnings);
        }
    }
    public static DateTime Due(OrganizationAssignment a)=>a.FollowUpDueOn??a.ReviewDueDate;
    public static bool Active(OrganizationAssignment a)=>a.Status==OrganizationAssignmentStatus.APPROVED&&a.EffectiveFrom.Date<=DateTime.Today&&(!a.EffectiveUntil.HasValue||a.EffectiveUntil.Value.Date>=DateTime.Today);
    private static void Validate(OrganizationPeriodicReviewForm p)
    {
        foreach(var pair in new[]{(p.ParticipantsAndAuthority,"participantes y autoridad competente"),(p.StructureFunctionsAndRaci,"estructura, funciones, autoridad y RACI"),(p.StaffingAbsencesAndSubstitutions,"dotación, disponibilidad, ausencias y suplencias"),(p.CompetenceAndAuthorizationReferences,"coherencia con competencia y matriz maestra de autorizaciones"),(p.RisksChangesAndCommunication,"riesgos, cambios y comunicación"),(p.Conclusion,"conclusión")})DocumentReviewPolicy.Required(pair.Item1,pair.Item2,4000);
        if(!p.NoChangesToDesignationAndAcceptances)throw new DocumentWorkflowException("Si cambian titular, suplente, funciones, autoridad, vigencia o aceptaciones, prepare una nueva revisión de la designación; no marque sin cambios.");
        if(p.ActivityOn==default||p.ActivityOn.Date>DateTime.Today||p.NextReviewOn.Date<=DateTime.Today||p.NextReviewOn.Date>p.ActivityOn.Date.AddMonths(6))
            throw new DocumentWorkflowException("Indique actividad real no futura y próxima comprobación futura, como máximo seis meses desde la actividad.");
        DocumentReviewPolicy.Evidence(p.Evidence,"comprobación de coherencia organizativa");
    }
    private static async Task<string> CheckStaffAsync(QmsDbContext db,OrganizationAssignment a)
    {
        var holder=await db.StaffProfiles.AsNoTracking().Include(s=>s.User).SingleOrDefaultAsync(s=>s.Id==a.HolderStaffId);
        if(holder?.IsActive!=true||holder.User?.IsActive!=true||holder.User.FullName!=a.HolderName)throw new DocumentWorkflowException("Titular: comprobar perfil/cuenta activos e identidad frente al nombramiento; requiere valoración organizativa.");
        var snapshot=$"Titular comprobado: perfil {holder.Id}; cuenta {holder.UserId}; nombre {holder.User.FullName}\n";
        if(a.Type==OrganizationAssignmentType.PERMANENT&&!a.SubstituteStaffId.HasValue)throw new DocumentWorkflowException("Designación permanente sin suplente identificado: regularice su cobertura.");
        if(a.SubstituteStaffId.HasValue){var substitute=await db.StaffProfiles.AsNoTracking().Include(s=>s.User).SingleOrDefaultAsync(s=>s.Id==a.SubstituteStaffId);if(substitute?.IsActive!=true||substitute.User?.IsActive!=true||substitute.User.FullName!=a.SubstituteName)throw new DocumentWorkflowException("Suplente: comprobar perfil/cuenta activos e identidad frente al nombramiento; requiere valoración organizativa.");snapshot+=$"Suplente comprobado: perfil {substitute.Id}; cuenta {substitute.UserId}; nombre {substitute.User.FullName}\n";}
        return snapshot;
    }
    private static async Task<string> CheckedSourcesAsync(QmsDbContext db,OrganizationAssignment a,IDocumentStorageService? storage)
    {
        var snapshot=new StringBuilder();
        foreach(var pair in new[]{(a.AppointmentEvidenceVersionId,"Acto de designación"),(a.HolderAcceptanceVersionId,"Aceptación firmada del titular"),(a.SubstituteAcceptanceVersionId,"Aceptación firmada del suplente")})
        {
            if(pair.Item2=="Aceptación firmada del suplente"&&!a.SubstituteStaffId.HasValue)continue;
            var version=await db.DocumentVersions.AsNoTracking().SingleOrDefaultAsync(v=>v.Id==pair.Item1)??throw new DocumentWorkflowException(pair.Item2+": falta versión fijada; no puede confirmarse sin cambios.");
            var doc=await db.Documents.IgnoreQueryFilters().AsNoTracking().SingleAsync(d=>d.Id==version.DocumentId);
            DocumentReviewPolicy.Source(doc,version,DocumentReviewKind.PERIODIC_NO_CHANGE);
            if(doc.NextReviewDue?.Date<DateTime.Today)throw new DocumentWorkflowException(pair.Item2+": fuente documental pendiente de revisión. Regularice su circuito sin alterar la referencia histórica.");
            if(storage!=null)await DocumentControlSupport.VerifyFileAsync(storage,version);
            snapshot.AppendLine($"{pair.Item2}: {doc.DocCode} - {doc.Title}; versión {version.VersionLabel}; archivo {version.FileName}; ID de versión {version.Id}; SHA-256 {version.Sha256}");
        }
        if(Normalize(snapshot.ToString())!=Normalize(a.EvidenceSnapshot??""))throw new DocumentWorkflowException("Las fuentes actuales no coinciden con las evidencias fijadas al aprobar. Valore el cambio y prepare nueva revisión si procede; el histórico no se reescribe.");
        return snapshot.ToString();
    }
    private static string Normalize(string value)=>value.Replace("\r\n","\n").Trim();
}

using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using QMSFlowDoc.Application.Services.Documents;
using QMSFlowDoc.DocumentStorage;
using QMSFlowDoc.Domain.Entities;
using QMSFlowDoc.Domain.Identity;
using QMSFlowDoc.Infrastructure.Auditing;
using QMSFlowDoc.Infrastructure.Persistence;
using QMSFlowDoc.Infrastructure.Services.Documents;

namespace QMSFlowDoc.Web.Services;

public sealed record CapaCoverageRow(Guid CapaId,Guid? NCId,string Title,Guid Token,string PrimaryHash,string SourceHash,bool ParentClosed,string IncomingDigest,bool SourceMatches,bool Archived,DateTime? OriginalDue,string Text);
public sealed record CapaCoverageSnapshot(DateTime From,DateTime To,bool IncludeArchived,string Laboratory,DateTime CaptureUtc,DateTime LocalDay,IReadOnlyList<CapaCoverageRow> Rows)
{
    // Membership/content freshness, not passage of time. The stored snapshot retains its actual capture/cut.
    public string Fingerprint=>Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new{From,To,IncludeArchived,Laboratory,Rows=Rows.OrderBy(r=>r.CapaId).Select(r=>new{r.CapaId,r.NCId,r.Title,r.Token,r.PrimaryHash,r.SourceHash,r.ParentClosed,r.IncomingDigest,r.SourceMatches,r.Archived,r.OriginalDue})})));
}
public sealed record CapaCoverageView(CapaCoverageSnapshot Current,Guid? RecordId,Guid Token,IReadOnlyList<CapaCoverageEntry> History,CapaCoverageEntry? Active,bool ActiveMatchesSource,IReadOnlyList<CoverageChoice> Documents,bool CanRecord,bool CanWithdraw,bool CanPrint,bool IsAdmin);
public sealed record CapaCoveragePdf(byte[] Bytes,string FileName,ControlledRecordReport Report);
public sealed record CapaCoverageEvidence(string DocCode,string Title,Guid Id,string VersionLabel,string Sha256);

/// <summary>A signed documentary review of a local inventory. Never activates I-08 or certifies institutional completeness.</summary>
public sealed class CapaCoverageService(CapaPlanService plans,IDbContextFactory<QmsDbContext> contexts,UserManager<ApplicationUser> users,IDocumentStorageService storage,TimeProvider clock,IAuditIntegrityKeyProvider keys,IQualityPdfRenderer renderer)
{
    public const string Version="1.0-revision-inventario";
    public const string Scope="Revisión documental del inventario local CAPA, no cálculo, denominador validado ni aprobación de I-08. La instantánea conserva situación ACTUAL, no reconstruye el fin del periodo. Las declaraciones, recuentos y comprobaciones humanas requieren evidencia y validación institucional. Con archivo oculto solo se permite documentar brechas. Declarar inventario conciliado exige fuente con archivo incluido, originales contrastados y cotejo explícito con inventario maestro; no demuestra exhaustividad por sí solo. Pendientes de ejecución/eficacia no se confunden con cobertura. No modifica CAPA, NC, metas ni indicadores.";
    private DateTime Now=>clock.GetUtcNow().UtcDateTime;
    private DateTime Day=>TimeZoneInfo.ConvertTimeFromUtc(Now,TimeZoneInfo.FindSystemTimeZoneById("Europe/Madrid")).Date;
    private static string Encode<T>(T x)=>JsonSerializer.Serialize(x);
    public static CapaCoverageForm Form(CapaCoverageEntry e)=>JsonSerializer.Deserialize<CapaCoverageForm>(e.FormJson)??throw new DocumentWorkflowException("Revisión no interpretable.");
    public static CapaCoverageSnapshot Snapshot(CapaCoverageEntry e)=>JsonSerializer.Deserialize<CapaCoverageSnapshot>(e.SnapshotJson)??throw new DocumentWorkflowException("Instantánea no interpretable.");
    public static string Conclusion(CapaCoverageConclusion? c)=>c switch{CapaCoverageConclusion.GAPS_IDENTIFIED=>"Brechas identificadas",CapaCoverageConclusion.LOCAL_INVENTORY_RECONCILED=>"Inventario local conciliado (declaración documental)",_=>"Sin conclusión"};
    public static string Kind(CapaCoverageKind kind)=>kind==CapaCoverageKind.REVIEW_RECORDED?"Revisión registrada":"Retirada de revisión";
    public static string DescribeEvidence(CapaCoverageEntry entry)
    {
        var e=JsonSerializer.Deserialize<CapaCoverageEvidence>(entry.EvidenceJson)??throw new DocumentWorkflowException("Evidencia no interpretable.");
        return $"{e.DocCode} · {e.Title}\nVersión {e.VersionLabel}; ID de versión {e.Id}\nSHA-256 del archivo cotejado: {e.Sha256}";
    }
    private static string Yes(bool value)=>value?"Sí":"No";
    private static string RootStamp(CapaCoverageRecord r)=>Encode(new{r.Id,FromTicks=r.PeriodFrom.Ticks,ToTicks=r.PeriodTo.Ticks,r.IncludeArchived});
    private static string Stamp(CapaCoverageEntry e)=>Encode(new{e.Id,e.RecordId,e.Sequence,e.PreviousEntryId,e.TargetEntryId,e.Kind,e.FormJson,e.SnapshotJson,e.EvidenceJson,e.Reason,Ticks=e.RecordedUtc.Ticks,e.RecordedByUserId,e.RecordedByName});
    private static Task<bool> Admin(QmsDbContext db,Guid id)=>(from m in db.UserRoles join r in db.Roles on m.RoleId equals r.Id where m.UserId==id&&r.Name=="Administrador" select r.Id).AnyAsync();
    private static async Task<ApplicationUser> Require(QmsDbContext db,ClaimsPrincipal p,Func<RolePermission,bool> permission,bool print=false)
    {
        if(p.Identity?.IsAuthenticated!=true||!Guid.TryParse(p.FindFirstValue(ClaimTypes.NameIdentifier),out var id))throw new UnauthorizedAccessException("Identifíquese.");
        var u=await DocumentControlSupport.PermissionAsync(db,id,"Quality",permission);await DocumentControlSupport.PermissionAsync(db,id,"Documents",x=>print?x.CanPrint:x.CanRead);
        if(u.LockoutEnabled&&u.LockoutEnd>DateTimeOffset.UtcNow)throw new UnauthorizedAccessException("Cuenta bloqueada.");return u;
    }
    private static async Task<bool> Has(QmsDbContext db,ClaimsPrincipal p,Func<RolePermission,bool> permission,bool print=false){try{await Require(db,p,permission,print);return true;}catch(DocumentWorkflowException){return false;}catch(UnauthorizedAccessException){return false;}}
    public static CapaCoverageEntry? Active(IReadOnlyCollection<CapaCoverageEntry> entries)
    {
        CapaCoverageEntry? active=null;Guid? previous=null;var sequence=0;
        foreach(var e in entries.OrderBy(e=>e.Sequence))
        {
            if(e.Sequence!=++sequence||e.PreviousEntryId!=previous||!Enum.IsDefined(e.Kind))throw new DocumentWorkflowException("Secuencia de revisión CAPA incoherente.");
            if(e.Kind==CapaCoverageKind.REVIEW_RECORDED){if(e.TargetEntryId.HasValue)throw new DocumentWorkflowException("Revisión con destino inesperado.");active=e;}
            else{if(active==null||e.TargetEntryId!=active.Id)throw new DocumentWorkflowException("Retirada sin revisión activa.");active=null;}
            previous=e.Id;
        }
        return active;
    }
    private async Task<List<CapaCoverageRecord>> History(QmsDbContext db)
    {
        var roots=await db.CapaCoverageRecords.Include(r=>r.Entries).AsSplitQuery().ToListAsync();
        var logs=await db.AuditLogs.AsNoTracking().Where(a=>a.Action=="CREATE_CAPA_COVERAGE"&&a.EntityType==nameof(CapaCoverageRecord)||a.Action=="APPEND_CAPA_COVERAGE"&&a.EntityType==nameof(CapaCoverageEntry)).ToListAsync();
        if(roots.Count==0&&logs.Count==0&&!await db.AuditLogs.AnyAsync())return roots;
        var check=await AuditChainIntegrityService.VerifyAsync(db,keys);if(!check.IsValid||!check.UsesAuthenticatedSequence)throw new DocumentWorkflowException("Auditoría de revisión CAPA no autenticable.");
        var creates=logs.Where(a=>a.Action=="CREATE_CAPA_COVERAGE").ToArray();var entries=logs.Where(a=>a.Action=="APPEND_CAPA_COVERAGE").ToArray();
        if(creates.Length!=roots.Count||entries.Length!=roots.Sum(r=>r.Entries.Count))throw new DocumentWorkflowException("Faltan revisiones CAPA autenticadas.");
        foreach(var r in roots)
        {
            if(creates.Count(a=>a.EntityId==r.Id&&a.Reason==RootStamp(r))!=1)throw new DocumentWorkflowException("Identidad de revisión alterada.");
            foreach(var e in r.Entries)
            {
                if(e.RecordId!=r.Id||entries.Count(a=>a.EntityId==e.Id&&a.UserId==e.RecordedByUserId&&a.Reason==Stamp(e))!=1)throw new DocumentWorkflowException("Revisión CAPA distinta de su auditoría.");
                var s=Snapshot(e);if(s.From!=r.PeriodFrom||s.To!=r.PeriodTo||s.IncludeArchived!=r.IncludeArchived)throw new DocumentWorkflowException("Ámbito de instantánea incoherente.");
            }
            Active(r.Entries);
            // Bind the mutable concurrency head to the last HMAC-authenticated entry.
            // Otherwise a disk attacker could replay an old token without editing history.
            if(r.Entries.Count==0||r.RevisionToken!=r.Entries.MaxBy(e=>e.Sequence)!.Id)throw new DocumentWorkflowException("Cabecera de revisión CAPA distinta de su última entrada autenticada.");
        }
        return roots;
    }
    internal static CapaCoverageSnapshot Capture(CapaPlanView source,DateTime from,DateTime to)
    {
        // Period selectors are civil dates, never UTC instants. Normalize before persistence/fingerprinting.
        from=DateTime.SpecifyKind(from.Date,DateTimeKind.Unspecified);to=DateTime.SpecifyKind(to.Date,DateTimeKind.Unspecified);
        var v=CapaFollowupService.Build(source,from,to);
        var rows=v.Rows.Select(r=>new CapaCoverageRow(r.Card.CapaId,r.Card.NCId,r.Card.NCTitle,r.Card.Token,r.Card.PrimaryHash,r.Card.SourceHash,r.Card.ParentClosed,r.Card.IncomingDigest,r.Card.SourceMatches,r.Card.Archived,r.Card.State.OriginalFinal,CapaFollowupService.Describe(r))).OrderBy(r=>r.CapaId).ToArray();
        return new(v.From,v.To,source.IncludeArchived,v.Source.Laboratory,v.Source.CaptureUtc,v.Source.LocalDay,rows);
    }
    private async Task<CapaCoverageSnapshot> Capture(QmsDbContext db,ClaimsPrincipal p,DateTime from,DateTime to,bool archived)=>Capture(await plans.ReadInTransactionAsync(db,p,archived),from,to);
    public async Task<CapaCoverageView> ReadAsync(ClaimsPrincipal p,DateTime from,DateTime to,bool archived=false)
    {
        await using var db=await contexts.CreateDbContextAsync();await using var tx=await db.Database.BeginTransactionAsync();var view=await ReadInTransactionAsync(db,p,from,to,archived);await tx.CommitAsync();await using(var fresh=await contexts.CreateDbContextAsync()){var actor=await Require(fresh,p,x=>x.CanRead);if(archived&&!await Admin(fresh,actor.Id))throw new UnauthorizedAccessException();}return view;
    }
    internal async Task<CapaCoverageView> ReadInTransactionAsync(QmsDbContext db,ClaimsPrincipal p,DateTime from,DateTime to,bool archived,CapaPlanView? source=null)
    {
        var actor=await Require(db,p,x=>x.CanRead);if(archived&&!await Admin(db,actor.Id))throw new UnauthorizedAccessException();
        if(source!=null&&source.IncludeArchived!=archived)throw new InvalidOperationException("Ámbitos de fuente incompatibles.");
        var current=source==null?await Capture(db,p,from,to,archived):Capture(source,from,to);var r=(await History(db)).SingleOrDefault(r=>r.PeriodFrom==current.From&&r.PeriodTo==current.To&&r.IncludeArchived==archived);var active=Active(r?.Entries??[]);
        var choices=await(from v in db.DocumentVersions.AsNoTracking() join d in db.Documents.AsNoTracking() on v.DocumentId equals d.Id where !d.IsDeleted&&d.Status==DocumentStatus.APPROVED&&v.IsCurrent&&!v.IsCandidate select new CoverageChoice(v.Id,d.DocCode+" · "+d.Title+" · v"+v.VersionLabel,null)).ToListAsync();
        var admin=await Admin(db,actor.Id);var can=await Has(db,p,x=>x.CanEdit&&x.CanApprove);var print=await Has(db,p,x=>x.CanPrint,true);
        return new(current,r?.Id,r?.RevisionToken??Guid.Empty,Array.AsReadOnly(r?.Entries.OrderBy(e=>e.Sequence).ToArray()??[]),active,active!=null&&Snapshot(active).Fingerprint==current.Fingerprint,choices.AsReadOnly(),can,can&&admin,print,admin);
    }
    private void Validate(CapaCoverageForm f,CapaCoverageSnapshot s)
    {
        if(!f.Conclusion.HasValue||!Enum.IsDefined(f.Conclusion.Value))throw new DocumentWorkflowException("Seleccione conclusión expresa.");
        DocumentReviewPolicy.Required(f.MasterReference,"referencia del inventario maestro",1500);DocumentReviewPolicy.Required(f.ScopeAndSources,"ámbito y fuentes cotejadas",6000);DocumentReviewPolicy.Required(f.Findings,"hallazgos del cotejo",6000);DocumentReviewPolicy.Required(f.FollowUpAndOwner,"responsable y seguimiento",6000);
        if(f.MasterCount<0||f.MissingExternalCount<0||f.MasterCount.HasValue&&f.MissingExternalCount>f.MasterCount)throw new DocumentWorkflowException("Recuentos declarados incoherentes.");
        if(f.NoActivityChecked&&(f.MasterCount!=0||s.Rows.Count!=0))throw new DocumentWorkflowException("No declare ausencia de actividad con casos en inventario.");
        if(f.Conclusion==CapaCoverageConclusion.GAPS_IDENTIFIED){DocumentReviewPolicy.Required(f.Differences,"brechas y casos pendientes de conciliar",6000);return;}
        if(!s.IncludeArchived||s.Rows.Any(r=>!r.OriginalDue.HasValue||!r.SourceMatches||!r.NCId.HasValue)||f.MasterCount!=s.Rows.Count||f.MissingExternalCount!=0||!string.IsNullOrWhiteSpace(f.Differences)||!f.OriginalsChecked||!f.EarlierPendingChecked||!f.RecurrencesChecked||!f.ArchivedCancelledChecked||!f.DuplicatesChecked||s.Rows.Count==0&&!f.NoActivityChecked)throw new DocumentWorkflowException("Para declarar inventario conciliado incluya archivo, resuelva originales/ámbito y brechas, coteje recuentos y confirme todas las comprobaciones; cero casos requiere evidencia expresa de ausencia de actividad.");
    }
    private async Task<string> Evidence(QmsDbContext db,Guid? versionId)
    {
        var v=await db.DocumentVersions.AsNoTracking().SingleOrDefaultAsync(v=>v.Id==versionId)??throw new DocumentWorkflowException("Seleccione evidencia documental.");var d=await db.Documents.AsNoTracking().SingleOrDefaultAsync(d=>d.Id==v.DocumentId)??throw new DocumentWorkflowException("Documento no disponible.");
        if(d.IsDeleted||d.Status!=DocumentStatus.APPROVED||!v.IsCurrent||v.IsCandidate||v.ApprovedByUserId==null||v.ApprovalDate==null||v.ApprovalDate>Now||v.EffectiveFrom==null||v.EffectiveFrom>Now||v.UrgentValidUntil.HasValue||d.NextReviewDue?.Date<Day||v.Sha256?.Length!=64||!v.Sha256.All(Uri.IsHexDigit))throw new DocumentWorkflowException("Se exige evidencia actual/aprobada/en vigor, huella y revisión vigente, sin autorización urgente.");
        await DocumentControlSupport.VerifyFileAsync(storage,v);return Encode(new CapaCoverageEvidence(d.DocCode,d.Title,v.Id,v.VersionLabel,v.Sha256));
    }
    public async Task RecordAsync(ClaimsPrincipal p,DateTime from,DateTime to,bool archived,Guid token,string expectedSource,CapaCoverageKind kind,CapaCoverageForm input,string password,string reason)
    {
        if(!Enum.IsDefined(kind))throw new DocumentWorkflowException("Operación no reconocida.");var f=JsonSerializer.Deserialize<CapaCoverageForm>(Encode(input))!;DocumentReviewPolicy.Required(reason,"motivo",2000);
        foreach(var text in new[]{f.MasterReference,f.ScopeAndSources,f.Findings,f.Differences,f.FollowUpAndOwner})if(text==null||text.Length>6000)throw new DocumentWorkflowException("Textos de hasta 6000 caracteres.");
        await using var db=await contexts.CreateDbContextAsync();var actor=await Require(db,p,x=>x.CanEdit&&x.CanApprove);if(kind==CapaCoverageKind.REVIEW_WITHDRAWN&&!await Admin(db,actor.Id))throw new UnauthorizedAccessException("Retirada solo para administrador.");await DocumentControlSupport.ConfirmAsync(db,users,actor.Id,password);
        await using var tx=await db.Database.BeginTransactionAsync();actor=await Require(db,p,x=>x.CanEdit&&x.CanApprove);if(kind==CapaCoverageKind.REVIEW_WITHDRAWN&&!await Admin(db,actor.Id))throw new UnauthorizedAccessException();
        var current=await Capture(db,p,from,to,archived);if(current.Fingerprint!=expectedSource)throw new DbUpdateConcurrencyException("El inventario cambió; revise de nuevo.");var r=(await History(db)).SingleOrDefault(r=>r.PeriodFrom==current.From&&r.PeriodTo==current.To&&r.IncludeArchived==archived);if(r!=null&&r.RevisionToken!=token||r==null&&token!=Guid.Empty)throw new DbUpdateConcurrencyException();
        var active=Active(r?.Entries??[]);Guid? target=null;var snapshot=current;
        if(kind==CapaCoverageKind.REVIEW_RECORDED)Validate(f,current);
        else
        {
            if(active==null)throw new DocumentWorkflowException("No hay revisión activa que retirar; no se reactiva otra anterior.");
            if(f.Conclusion.HasValue||f.MasterCount.HasValue||f.MissingExternalCount.HasValue||f.OriginalsChecked||f.EarlierPendingChecked||f.RecurrencesChecked||f.ArchivedCancelledChecked||f.DuplicatesChecked||f.NoActivityChecked)throw new DocumentWorkflowException("La retirada no reescribe la conclusión ni el cotejo.");
            DocumentReviewPolicy.Required(f.Findings,"error factual y evidencia para retirar",6000);DocumentReviewPolicy.Required(f.FollowUpAndOwner,"seguimiento de la corrección",6000);target=active.Id;snapshot=Snapshot(active);
        }
        var evidence=await Evidence(db,f.EvidenceVersionId);await Require(db,p,x=>x.CanEdit&&x.CanApprove);if((archived||kind==CapaCoverageKind.REVIEW_WITHDRAWN)&&!await Admin(db,actor.Id))throw new UnauthorizedAccessException();
        if(r==null){r=new(){Id=Guid.NewGuid(),PeriodFrom=current.From,PeriodTo=current.To,IncludeArchived=archived,RevisionToken=Guid.NewGuid()};db.CapaCoverageRecords.Add(r);DocumentControlSupport.Audit(db,actor.Id,DocumentControlSupport.Name(actor),"CREATE_CAPA_COVERAGE",nameof(CapaCoverageRecord),r.Id,RootStamp(r));}
        var previous=r.Entries.MaxBy(e=>e.Sequence);var e=new CapaCoverageEntry{Id=Guid.NewGuid(),RecordId=r.Id,Sequence=(previous?.Sequence??0)+1,PreviousEntryId=previous?.Id,TargetEntryId=target,Kind=kind,FormJson=Encode(f),SnapshotJson=Encode(snapshot),EvidenceJson=evidence,Reason=reason,RecordedUtc=Now,RecordedByUserId=actor.Id,RecordedByName=DocumentControlSupport.Name(actor)};
        r.Entries.Add(e);db.CapaCoverageEntries.Add(e);r.RevisionToken=e.Id;DocumentControlSupport.Audit(db,actor.Id,DocumentControlSupport.Name(actor),"APPEND_CAPA_COVERAGE",nameof(CapaCoverageEntry),e.Id,Stamp(e));await db.SaveChangesAsync();await tx.CommitAsync();
    }
    public async Task<CapaCoveragePdf> ExportAsync(ClaimsPrincipal p,Guid recordId,Guid entryId)
    {
        CapaCoverageRecord r;CapaCoverageEntry entry;ApplicationUser actor;string status;
        await using(var db=await contexts.CreateDbContextAsync())
        {
            await using var tx=await db.Database.BeginTransactionAsync();actor=await Require(db,p,x=>x.CanPrint,true);r=(await History(db)).SingleOrDefault(r=>r.Id==recordId)??throw new DocumentWorkflowException("Revisión no disponible.");if(r.IncludeArchived&&!await Admin(db,actor.Id))throw new UnauthorizedAccessException("Contenido con archivo reservado a administrador.");entry=r.Entries.SingleOrDefault(e=>e.Id==entryId)??throw new DocumentWorkflowException("Entrada no disponible.");var active=Active(r.Entries);var current=await Capture(db,p,r.PeriodFrom,r.PeriodTo,r.IncludeArchived);status=active?.Id==entry.Id?(Snapshot(entry).Fingerprint==current.Fingerprint?"Última revisión, fuente coincidente":"Última revisión, fuente modificada"):"Entrada histórica / no vigente";await tx.CommitAsync();
        }
        var s=Snapshot(entry);var f=Form(entry);var history=r.Entries.OrderBy(e=>e.Sequence).Select(e=>new ControlledRecordField($"Entrada {e.Sequence} · {Kind(e.Kind)}",$"ID {e.Id}; destino {e.TargetEntryId}\nRegistro {e.RecordedUtc:O}; {e.RecordedByName} ({e.RecordedByUserId})\nMotivo {e.Reason}\nConclusión {Conclusion(Form(e).Conclusion)}; huella de fuente {Snapshot(e).Fingerprint}",true)).ToArray();
        var report=new ControlledRecordReport(s.Laboratory,"CAPA-COB / "+r.Id.ToString("N")[..12],"Revisión documental del inventario CAPA",status,Version,entry.Id.ToString("N"),new[]{
            new ControlledRecordSection("REVISIÓN",Kind(entry.Kind),new ControlledRecordField[]{new("Identificación",$"Periodo {s.From:dd/MM/yyyy} a {s.To:dd/MM/yyyy}; archivo incluido {Yes(s.IncludeArchived)}\nCaptura de fuente {s.CaptureUtc:O}; día local {s.LocalDay:dd/MM/yyyy}\nEntrada {entry.Id}; registro {entry.RecordedUtc:O}; autor {entry.RecordedByName} ({entry.RecordedByUserId})\nEmisor de copia {DocumentControlSupport.Name(actor)} ({actor.Id})\nHuella del inventario {s.Fingerprint}"),new("Límites",Scope),new("Cotejo declarado",Describe(f),true),new("Evidencia fijada",DescribeEvidence(entry)),new("Motivo",entry.Reason)}),
            new ControlledRecordSection("INSTANTÁNEA","Inventario conservado en esta entrada",s.Rows.Select(row=>new ControlledRecordField($"CAPA {row.CapaId} · {row.Title}",row.Text,true)).DefaultIfEmpty(new("Cero filas en la fuente","No acredita ausencia institucional salvo declaración y evidencia explícitas; revise la conclusión y los límites.")).ToArray()),
            new ControlledRecordSection("HISTORIA","Todas las revisiones y retiradas conservadas",history)});
        var bytes=renderer.Render(report);await using(var db=await contexts.CreateDbContextAsync())
        {
            await using var tx=await db.Database.BeginTransactionAsync();var u=await Require(db,p,x=>x.CanPrint,true);if(r.IncludeArchived&&!await Admin(db,u.Id))throw new UnauthorizedAccessException();var fresh=(await History(db)).SingleOrDefault(x=>x.Id==recordId);if(fresh?.RevisionToken!=r.RevisionToken)throw new DbUpdateConcurrencyException("La revisión cambió durante la exportación.");
            // Do not deliver a stale claim of current-source coincidence after rendering.
            var current=await Capture(db,p,r.PeriodFrom,r.PeriodTo,r.IncludeArchived);if(status=="Última revisión, fuente coincidente"&&current.Fingerprint!=s.Fingerprint)throw new DbUpdateConcurrencyException("La fuente cambió durante la exportación.");
            DocumentControlSupport.Audit(db,u.Id,DocumentControlSupport.Name(u),"EXPORT_CAPA_COVERAGE_PDF","CapaCoverageExport",entry.Id,$"Entrada {entry.Id}; inventario {s.Fingerprint}; SHA-256 PDF {Convert.ToHexString(SHA256.HashData(bytes))}");await db.SaveChangesAsync();await tx.CommitAsync();
        }
        return new(bytes,$"CAPA_revision_inventario_{s.From:yyyyMMdd}_{s.To:yyyyMMdd}_{entry.Id:N}.pdf",report);
    }
    public static string Describe(CapaCoverageForm f)=>$"Conclusión: {Conclusion(f.Conclusion)}\nInventario maestro: {f.MasterReference}\nÁmbito/fuentes: {f.ScopeAndSources}\nCAPA declaradas en maestro: {f.MasterCount?.ToString()??"No consta"}; faltantes externos declarados: {f.MissingExternalCount?.ToString()??"No consta"}\nComprobaciones declaradas: originales {Yes(f.OriginalsChecked)}; anteriores {Yes(f.EarlierPendingChecked)}; recurrencias {Yes(f.RecurrencesChecked)}; archivo/canceladas {Yes(f.ArchivedCancelledChecked)}; duplicados {Yes(f.DuplicatesChecked)}; ausencia de actividad {Yes(f.NoActivityChecked)}\nHallazgos: {f.Findings}\nBrechas: {f.Differences}\nResponsable/seguimiento: {f.FollowUpAndOwner}";
}

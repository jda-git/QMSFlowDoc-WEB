using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using QMSFlowDoc.Domain.Entities;
using QMSFlowDoc.Domain.Identity;
using QMSFlowDoc.Infrastructure.Persistence;
using QMSFlowDoc.Infrastructure.Services.Documents;

namespace QMSFlowDoc.Web.Services;

public sealed record CapaFollowupRow(CapaPlanCard Card,string Group,bool NeedsAttention,bool OriginalOverdue);
public sealed record CapaFollowupView(CapaPlanView Source,DateTime From,DateTime To,IReadOnlyList<CapaFollowupRow> Rows);
public sealed record CapaFollowupPdf(byte[] Bytes,string FileName,ControlledRecordReport Report);

/// <summary>Current documentary follow-up grouped by ORIGINAL deadline, not an official I-08 cohort or historical reconstruction.</summary>
public sealed class CapaFollowupService(CapaPlanService plans,IDbContextFactory<QmsDbContext> contexts,IQualityPdfRenderer renderer)
{
    public const string Scope="Situación documental ACTUAL de las CAPA visibles, agrupada por objetivo ORIGINAL de cierre con eficacia. Conserva anteriores, del periodo, posteriores y sin original contrastado; no copia DueDate ni sustituye el original por una prórroga. Atención pendiente y vencimiento original son avisos de revisión, no declaración automática de cierre/incumplimiento ni porcentaje I-08. No reconstruye cómo estaban los casos al final del periodo; puede incluir hechos/altas posteriores. No acredita población completa del laboratorio. Papelera oculta salvo consulta administrativa explícita. Sin cambios en fuentes ni datos de pacientes.";
    public static (DateTime From,DateTime To) Quarter(DateTime day){var start=new DateTime(day.Year,((day.Month-1)/3)*3+1,1);return(start,start.AddMonths(3).AddDays(-1));}
    public static CapaFollowupView Build(CapaPlanView view,DateTime from,DateTime to)
    {
        from=from.Date;to=to.Date;if(from==DateTime.MinValue.Date||to<from)throw new QMSFlowDoc.Application.Services.Documents.DocumentWorkflowException("Seleccione inicio y fin de periodo coherentes.");
        var rows=view.Rows.Select(c=>
        {
            var original=c.State.OriginalFinal?.Date;
            var group=!original.HasValue?"Sin original contrastado":original.Value<from?"Anteriores al periodo":original.Value<=to?"Objetivo original en el periodo":"Posteriores al periodo";
            var attention=c.Archived||c.State.Plan==null||!c.SourceMatches||!c.PrimaryCurrent||c.NeedsRecurrenceReview||c.SourceStatus!=CAPAStatus.VERIFIED||c.State.Verification==null||CapaPlanService.Form(c.State.Verification).EffectivenessResult!=CapaEffectivenessResult.EFFECTIVE;
            return new CapaFollowupRow(c,group,attention,original.HasValue&&original.Value<view.LocalDay.Date&&attention);
        }).OrderBy(r=>r.Card.State.OriginalFinal??DateTime.MinValue).ThenBy(r=>r.Card.CapaId).ToArray();
        return new(view,from,to,rows);
    }
    public async Task<CapaFollowupView> ReadAsync(ClaimsPrincipal user,DateTime from,DateTime to,bool archived=false)=>Build(await plans.ReadAsync(user,archived),from,to);
    public static string Fingerprint(CapaFollowupView v)=>Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new{v.From,v.To,v.Source.Laboratory,v.Source.LocalDay,v.Source.IncludeArchived,Rows=v.Rows.Select(r=>new{r.Card.CapaId,r.Card.NCTitle,r.Card.Token,r.Card.PrimaryHash,r.Card.ParentClosed,r.Card.IncomingDigest,r.Card.SourceMatches,r.Card.Archived})})));
    private static async Task<ApplicationUser> PrintActor(QmsDbContext db,ClaimsPrincipal p)
    {
        if(p.Identity?.IsAuthenticated!=true||!Guid.TryParse(p.FindFirstValue(ClaimTypes.NameIdentifier),out var id))throw new UnauthorizedAccessException("Identifíquese.");
        var u=await DocumentControlSupport.PermissionAsync(db,id,"Quality",x=>x.CanPrint);await DocumentControlSupport.PermissionAsync(db,id,"Documents",x=>x.CanPrint);
        if(u.LockoutEnabled&&u.LockoutEnd>DateTimeOffset.UtcNow)throw new UnauthorizedAccessException("Cuenta bloqueada.");return u;
    }
    public async Task<CapaFollowupPdf> ExportAsync(ClaimsPrincipal p,DateTime from,DateTime to,bool archived=false,string? expectedFingerprint=null)
    {
        ApplicationUser actor;await using(var db=await contexts.CreateDbContextAsync())actor=await PrintActor(db,p);
        var v=await ReadAsync(p,from,to,archived);var signature=Fingerprint(v);var emission=Guid.NewGuid();
        if(expectedFingerprint!=null&&expectedFingerprint!=signature)throw new DbUpdateConcurrencyException("Cambió la consulta mostrada; actualice antes de exportar.");
        var groups=new[]{"Anteriores al periodo","Objetivo original en el periodo","Sin original contrastado","Posteriores al periodo"};
        var sections=new List<ControlledRecordSection>{new("ALCANCE","Seguimiento actual, no indicador formal",new ControlledRecordField[]{new("Identificación",$"Centro {v.Source.Laboratory}; emisor {DocumentControlSupport.Name(actor)} ({actor.Id})\nCaptura {v.Source.CaptureUtc:O}; fecha local actual {v.Source.LocalDay:dd/MM/yyyy}\nPeriodo de objetivos originales {v.From:dd/MM/yyyy} a {v.To:dd/MM/yyyy} inclusivos\nPapelera incluida: {(archived?"Sí, solo consulta":"No")}; filas visibles {v.Rows.Count}\nHuella de la consulta SHA-256 {signature}"),new("Reglas y límites",Scope)})};
        foreach(var group in groups)
        {
            var fields=v.Rows.Where(r=>r.Group==group).Select(r=>new ControlledRecordField($"CAPA {r.Card.CapaId} · {r.Card.NCTitle}",Describe(r),true)).DefaultIfEmpty(new("Sin filas visibles","No equivale a ausencia de casos ni a cobertura institucional completa.")).ToArray();
            sections.Add(new("GRUPO",group,fields));
        }
        var report=new ControlledRecordReport(v.Source.Laboratory,"CAPA-SEG / "+emission.ToString("N")[..12],"Seguimiento de CAPA y objetivos originales","Situación actual, pendiente de validación",CapaPlanService.Version,emission.ToString("N"),sections);
        var bytes=renderer.Render(report);
        // Re-read permissions, authenticated histories and source states in one delivery transaction.
        await using(var db=await contexts.CreateDbContextAsync())
        {
            await using var tx=await db.Database.BeginTransactionAsync();var current=await PrintActor(db,p);
            var check=Build(await plans.ReadInTransactionAsync(db,p,archived),from,to);if(Fingerprint(check)!=signature)throw new DbUpdateConcurrencyException("Cambió el seguimiento durante la exportación.");
            DocumentControlSupport.Audit(db,current.Id,DocumentControlSupport.Name(current),"EXPORT_CAPA_FOLLOWUP_PDF","CapaFollowup",emission,$"Consulta {signature}; captura {v.Source.CaptureUtc:O}; periodo {v.From:yyyy-MM-dd}/{v.To:yyyy-MM-dd}; SHA-256 PDF {Convert.ToHexString(SHA256.HashData(bytes))}");await db.SaveChangesAsync();await tx.CommitAsync();
        }
        return new(bytes,$"CAPA_seguimiento_{v.From:yyyyMMdd}_{v.To:yyyyMMdd}.pdf",report);
    }
    public static string Describe(CapaFollowupRow r)
    {
        var c=r.Card;return $"NC {c.NCId}; CAPA {c.CapaId}; descripción {c.Description}\nGrupo {r.Group}; fuente principal {c.SourceStatus}; NC cerrada {(c.ParentClosed?"Sí":"No")}\nOriginal cierre CON eficacia {CapaPlanService.Date(c.State.OriginalFinal)}; operativo {CapaPlanService.Date(c.State.CurrentFinal)}; DueDate heredado {CapaPlanService.Date(c.SourceDue)}\n{CapaPlanService.DisplayProgress(c)}\nAtención documental pendiente {(r.NeedsAttention?"Sí":"No según estos controles; validar fuentes/cierre")}; objetivo original vencido y pendiente al corte actual {(r.OriginalOverdue?"Sí":"No / sin fecha contrastada")}\nConciliación actual {(c.PrimaryCurrent?"Sí":"No")}; alcance coincide {(c.SourceMatches?"Sí":"No")}; papelera {(c.Archived?"Sí":"No")}\nRecurrencias activas recibidas {c.Incoming.Count}; valoración específica pendiente {(c.NeedsRecurrenceReview?"Sí":"No / no declaradas")}\nRevisión control {c.Token}; no es resultado ni denominador I-08.";
    }
}

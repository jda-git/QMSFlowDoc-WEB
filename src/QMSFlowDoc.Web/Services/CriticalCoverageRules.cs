using QMSFlowDoc.Application.Services.Documents;
using QMSFlowDoc.Domain.Entities;
namespace QMSFlowDoc.Web.Services;

public sealed record I09Rules(string Version,string Specification,string SourceSha256,string Formula,string Membership,string People,string Timing,string Publication);
public sealed record I09ActivitySource(Guid Id,string Code,string Name,Guid Token,Guid RequirementEntryId,DateTime RequirementSignedUtc,bool Retired,bool DefinitionCurrent,int MinimumPeople,bool DistinctBackupRequired,Guid? PrimaryStaffId,Guid? BackupStaffId,DateTime? EffectiveFrom,DateTime? ReviewDue,IReadOnlyList<CriticalPersonCheck> People,IReadOnlyList<string> Gaps);
public sealed record I09Source(DateTime CapturedUtc,DateTime LocalDay,string Laboratory,string NativeFingerprint,IReadOnlyList<I09ActivitySource> Activities);
public sealed record I09ActivityResult(I09ActivitySource Source,I09RequirementDecision Requirement,bool InDenominator,int EligiblePeople,bool PrimaryEligible,bool BackupEligible,bool NominalCovered,I09ActualCoverage ActualCoverage,bool InNumerator,IReadOnlyList<string> Reasons);
public sealed record I09Result(I09Rules Rules,DateTime CapturedUtc,int Numerator,int Denominator,int NominallyCovered,decimal? ProvisionalPercent,int PendingMembership,int ExplicitlyNotRequired,IReadOnlyList<string> Blocks,IReadOnlyList<I09ActivityResult> Activities);

public static class CriticalCoverageRules
{
    public static I09Rules Active { get; }=new("I09-TEC-1.0","IND-CIT-EVAL-001 2.1 BORRADOR, especificación aportada; no aprobación institucional","23CF7A55632F76F8748BE41229D36AB933F5C96871D91BCCC7AFEB8D42201D9A",
        "N: actividades requeridas con requisito actual, mínimo de personas DISTINTAS con autorización/evaluación vigentes, titular y suplencia según requisito y cobertura REAL declarada al corte, contrastadas. D: actividades requeridas conocidas al corte. Cada actividad una vez; N/D ×100 PROVISIONAL. No dividir personas entre actividades ni sumar/compensar sus dotaciones.",
        "Activas con efecto no futuro siguen requeridas, incluso con brechas: no excluir para mejorar tasa. Retiradas/futuras/sin efecto quedan pendientes de decisión, nunca desaparecen automáticamente. Solo retiradas/futuras pueden declararse no requeridas, con contraste y motivo; si una activa está mal dada de alta, corregir inventario mediante circuito autorizado. Pendientes bloquean porcentaje. La exclusión local no acredita población institucional.",
        "Usa evidencia nominal de Personal, no cargos organizativos ni número bruto de perfiles. Cuentas distintas, sin doble perfil favorable; titular elegible obligatorio y suplente distinto/elegible si se exige. Última evaluación y autorización vigentes según controles del registro, sin elegir antiguas favorables. Una actividad sin dotación suficiente no se compensa con otra sobredotada. La declaración de cobertura real no sustituye evidencia nominal y no concede autorización.",
        "Corte es el instante UTC ACTUAL de lectura, no selección/reconstrucción histórica. Vigencia nominal hasta instante exacto, no fin del día; requisitos por día civil Madrid. Al guardar se reconsulta y recalcula: cambios o caducidad invalidan la vista. Capturas anteriores fijadas, no recalculadas ni revalidadas al abrirlas.",
        "SIEMPRE PROVISIONAL sobre inventario conocido. Sin contraste declarado de maestro/todos los casos, pertenencia resuelta, requisito vigente y cobertura real valorada no se publica tasa. D=0 no es 100%. Faltante conocido es falta de cobertura demostrada, no persona/tarea autorizada. No aprueba metas, ISO, población completa, turnos, custodia ni libera tareas. Comprobación real/aceptación reservadas al laboratorio.");
    public static I09Source Snapshot(CriticalActivityView v)=>new(v.CaptureUtc,v.LocalDay,v.Laboratory,v.NativeFingerprint,v.Activities.Select(c=>new I09ActivitySource(c.Id,c.Code,c.Requirement.Name,c.Token,c.History.Last(e=>e.Kind==CriticalActivityKind.REQUIREMENT_RECORDED).Id,c.History.Last(e=>e.Kind==CriticalActivityKind.REQUIREMENT_RECORDED).RecordedUtc,c.Retired,c.DefinitionCurrent,c.Requirement.MinimumPeople,c.Requirement.DistinctBackupRequired,c.Requirement.PrimaryStaffId,c.Requirement.BackupStaffId,c.Requirement.EffectiveFrom,c.Requirement.ReviewDue,c.People,c.Gaps)).OrderBy(c=>c.Code,StringComparer.Ordinal).ThenBy(c=>c.Id).ToArray());
    public static bool MayDeclareNotRequired(I09ActivitySource s,DateTime day)=>s.Retired||s.EffectiveFrom?.Date>day.Date;
    public static I09ReviewForm Draft(I09Source s)=>new(){Activities=s.Activities.Select(c=>new I09ActivityReview{ActivityId=c.Id,Requirement=!c.Retired&&c.EffectiveFrom.HasValue&&c.EffectiveFrom.Value.Date<=s.LocalDay?I09RequirementDecision.REQUIRED:I09RequirementDecision.PENDING}).ToList()};
    public static I09Result Evaluate(I09Source s,I09ReviewForm review)
    {
        if(s.Activities.Select(c=>c.Id).Distinct().Count()!=s.Activities.Count||s.Activities.Select(c=>c.Code).Distinct(StringComparer.OrdinalIgnoreCase).Count()!=s.Activities.Count)throw new DocumentWorkflowException("Actividades duplicadas: no doble cómputo.");
        if(review.Activities==null||review.Activities.Count!=s.Activities.Count||review.Activities.Select(c=>c.ActivityId).Distinct().Count()!=review.Activities.Count||review.Activities.Any(c=>s.Activities.All(s=>s.Id!=c.ActivityId)))throw new DocumentWorkflowException("Contraste todas las actividades conocidas, sin omisiones/duplicados/ajenas.");
        var rows=new List<I09ActivityResult>();var blocks=new List<string>();if(!review.MasterCompared)blocks.Add("Contraste declarado de maestro/población pendiente");
        foreach(var c in s.Activities)
        {
            var r=review.Activities.Single(r=>r.ActivityId==c.Id);if(!Enum.IsDefined(r.Requirement)||!Enum.IsDefined(r.ActualCoverage))throw new DocumentWorkflowException("Decisión de pertenencia/cobertura inválida.");
            if(r.Requirement==I09RequirementDecision.NOT_REQUIRED&&!MayDeclareNotRequired(c,s.LocalDay))throw new DocumentWorkflowException("Actividad activa no se excluye del cálculo: corrija el inventario si hubo error factual.");
            var reasons=new List<string>();if(!r.SourceCompared){reasons.Add("Contraste individual pendiente");blocks.Add($"{c.Code}: contraste individual pendiente");}
            if(r.Requirement==I09RequirementDecision.PENDING){reasons.Add("Pertenencia al maestro sin resolver");blocks.Add($"{c.Code}: pertenencia pendiente; no exclusión automática");}
            var eligible=c.People.Where(p=>p.NominalEvidence&&p.UserId.HasValue&&p.UserId!=Guid.Empty).ToArray();var ambiguous=eligible.GroupBy(p=>p.UserId).Where(g=>g.Select(p=>p.StaffId).Distinct().Count()>1).Select(g=>g.Key).ToHashSet();eligible=eligible.Where(p=>!ambiguous.Contains(p.UserId)).ToArray();
            var count=eligible.Select(p=>p.UserId).Distinct().Count();var primary=eligible.SingleOrDefault(p=>p.StaffId==c.PrimaryStaffId);var backup=eligible.SingleOrDefault(p=>p.StaffId==c.BackupStaffId);var primaryOk=primary!=null;var backupOk=backup!=null&&primary!=null&&backup.UserId!=primary.UserId;
            var nominal=c.DefinitionCurrent&&!c.Retired&&count>=c.MinimumPeople&&c.MinimumPeople>=1&&primaryOk&&(!c.DistinctBackupRequired||backupOk);
            var included=r.Requirement==I09RequirementDecision.REQUIRED;
            if(included)
            {
                if(!c.DefinitionCurrent||c.Retired){reasons.Add("Requisito/fuente no actual: no acredita cobertura contra configuración pendiente");blocks.Add($"{c.Code}: requisito/fuente no actual");}
                if(count<c.MinimumPeople)reasons.Add($"Dotación nominal insuficiente: {count} cuentas distintas / mínimo {c.MinimumPeople}");if(!primaryOk)reasons.Add("Titular no elegible/ausente");if(c.DistinctBackupRequired&&!backupOk)reasons.Add("Suplencia distinta/elegible no demostrada");if(ambiguous.Count>0)reasons.Add("Perfiles favorables duplicados de una cuenta: no se cuentan");
                if(r.ActualCoverage==I09ActualCoverage.NOT_ASSESSED){reasons.Add("Cobertura real no valorada");blocks.Add($"{c.Code}: cobertura real pendiente");}else if(r.ActualCoverage==I09ActualCoverage.NOT_COVERED)reasons.Add("Cobertura real declarada NO cubierta; no éxito inferido desde candidatos nominales");
            }
            else if(r.Requirement==I09RequirementDecision.NOT_REQUIRED)reasons.Add("No requerida DECLARADA tras retirada/efecto futuro: motivo/contraste fijados, no exclusión institucional aprobada automáticamente");
            rows.Add(new(c,r.Requirement,included,count,primaryOk,backupOk,nominal,r.ActualCoverage,included&&nominal&&r.SourceCompared&&r.ActualCoverage==I09ActualCoverage.COVERED,reasons));
        }
        var d=rows.Count(c=>c.InDenominator);var n=rows.Count(c=>c.InNumerator);if(d==0)blocks.Add("Sin denominador requerido conocido: no 100% ni cero conforme");
        return new(Active,s.CapturedUtc,n,d,rows.Count(c=>c.InDenominator&&c.NominalCovered),blocks.Count==0?decimal.Round(n*100m/d,2,MidpointRounding.AwayFromZero):null,rows.Count(c=>c.Requirement==I09RequirementDecision.PENDING),rows.Count(c=>c.Requirement==I09RequirementDecision.NOT_REQUIRED),blocks,rows);
    }
    public static string Decision(I09RequirementDecision d)=>d switch{I09RequirementDecision.REQUIRED=>"Requerida",I09RequirementDecision.NOT_REQUIRED=>"No requerida (declaración explícita)",_=>"Pertenencia pendiente"};
    public static string Coverage(I09ActualCoverage c)=>c switch{I09ActualCoverage.COVERED=>"Cubierta (declarado, no concede autoridad)",I09ActualCoverage.NOT_COVERED=>"NO cubierta",_=>"Sin valorar"};
}

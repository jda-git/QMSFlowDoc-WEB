using System.Text.Json;

namespace QMSFlowDoc.Domain.Entities;

/// <summary>Read-only operational summary; historical scores never authorize a new scope.</summary>
public static class SupplierQualificationSummary
{
    public static void Apply(Supplier supplier,IEnumerable<SupplierQualificationScope> source,DateTime today)
    {
        var scopes=source.Where(s=>s.SupplierId==supplier.Id).ToList();
        supplier.QualityStatus=SupplierQualityStatus.PENDIENTE;supplier.LastEvaluationDate=null;supplier.NextEvaluationDate=null;
        if(scopes.Count==0)return;
        var results=new List<SupplierQualityStatus>();var dates=new List<DateTime>();var next=new List<DateTime>();
        foreach(var s in scopes)
        {
            if(s.Suspended){results.Add(SupplierQualityStatus.NO_APTO);continue;}
            var r=s.Assessments.SingleOrDefault(r=>r.Id==s.CurrentAssessmentId&&r.Status==SupplierQualificationStatus.DECIDED);
            if(r==null){results.Add(SupplierQualityStatus.PENDIENTE);continue;}
            var p=JsonSerializer.Deserialize<SupplierQualificationData>(r.DataJson)!;
            // Corrupt/unrecognized definition must not present an approved operational badge.
            var actual=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(r.DataJson)));
            if(actual!=r.DefinitionHash){results.Add(SupplierQualityStatus.NO_APTO);continue;}
            dates.Add(r.ConfirmedAt!.Value.Date);next.Add(p.NextReviewOn.Date);
            if(p.Decision==SupplierQualificationDecision.CONDITIONAL&&p.ActionDueOn.HasValue)next.Add(p.ActionDueOn.Value.Date);
            results.Add(p.Decision switch {
                SupplierQualificationDecision.NOT_APPROVED or SupplierQualificationDecision.SUSPENDED or SupplierQualificationDecision.WITHDRAWN=>SupplierQualityStatus.NO_APTO,
                SupplierQualificationDecision.PENDING=>SupplierQualityStatus.PENDIENTE,
                _ when p.NextReviewOn.Date<today.Date||p.Decision==SupplierQualificationDecision.CONDITIONAL&&p.ActionDueOn?.Date<today.Date=>SupplierQualityStatus.EVALUACION_CADUCADA,
                SupplierQualificationDecision.CONDITIONAL=>SupplierQualityStatus.EN_OBSERVACION,
                SupplierQualificationDecision.APPROVED=>SupplierQualityStatus.APTO,
                _=>SupplierQualityStatus.PENDIENTE });
        }
        var priority=new[]{SupplierQualityStatus.NO_APTO,SupplierQualityStatus.EVALUACION_CADUCADA,SupplierQualityStatus.PENDIENTE,SupplierQualityStatus.EN_OBSERVACION,SupplierQualityStatus.APTO};
        supplier.QualityStatus=priority.First(results.Contains);supplier.LastEvaluationDate=dates.Count==0?null:dates.Max();supplier.NextEvaluationDate=next.Count==0?null:next.Min();
    }
}

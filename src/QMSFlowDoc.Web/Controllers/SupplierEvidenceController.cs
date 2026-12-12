using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QMSFlowDoc.Application.Services.Documents;
using QMSFlowDoc.Web.Services;

namespace QMSFlowDoc.Web.Controllers;

[Authorize]
[ApiController]
[Route("api/supplier-assessments")]
public sealed class SupplierEvidenceController(
    SupplierQualificationService records, IPdfWatermarkService watermark, ILogger<SupplierEvidenceController> logger) : ControllerBase
{
    [HttpGet("{id:guid}/evidence/{slot}")]
    public async Task<IActionResult> ViewEvidence(Guid id, string slot)
    {
        Response.Headers.CacheControl = "no-store";
        try
        {
            var evidence = await records.OpenDocumentEvidenceAsync(User, id, slot);
            // The stored original is unchanged. The visual copy follows the document viewer policy.
            var display = await watermark.PrepareForScreenViewAsync(evidence.Bytes, evidence.Code, evidence.Version,
                evidence.Historical ? "OBSOLETE" : "APPROVED", null);
            Response.Headers.ContentDisposition = "inline; filename=\"evidencia-proveedor.pdf\"";
            return File(display, "application/pdf");
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (DocumentWorkflowException ex) { return Conflict(ex.Message); }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error al consultar evidencia de proveedor. Incidencia {Incident}", HttpContext.TraceIdentifier);
            return StatusCode(500, "No se pudo mostrar la evidencia. Incidencia: " + HttpContext.TraceIdentifier);
        }
    }
}

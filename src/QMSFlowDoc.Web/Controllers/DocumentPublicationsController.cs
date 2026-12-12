using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QMSFlowDoc.Application.Services.Documents;
using QMSFlowDoc.Web.Services;
namespace QMSFlowDoc.Web.Controllers;

[Authorize]
[ApiController]
[Route("api/document-publications")]
public sealed class DocumentPublicationsController(DocumentPublicationService records, ILogger<DocumentPublicationsController> logger) : ControllerBase
{
    [HttpGet("{id:guid}/candidate-view")]
    public async Task<IActionResult> CandidateView(Guid id)
    {
        Response.Headers.CacheControl = "no-store";
        try { var bytes = await records.CandidateFileAsync(User, id); Response.Headers.ContentDisposition = "inline; filename=\"CANDIDATA-NO-VIGENTE.pdf\""; return File(bytes, "application/pdf"); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (DocumentWorkflowException ex) { return BadRequest(ex.Message); }
        catch (Exception ex) { logger.LogError(ex, "Error de candidata documental. Incidencia {Incident}", HttpContext.TraceIdentifier); return StatusCode(500, "No se pudo completar la consulta. Incidencia: " + HttpContext.TraceIdentifier); }
    }
}

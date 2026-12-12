using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QMSFlowDoc.Application.Services.Documents;
using QMSFlowDoc.Web.Services;

namespace QMSFlowDoc.Web.Controllers;

[Authorize]
[ApiController]
[Route("api/document-readings")]
public sealed class DocumentReadingsController(DocumentReadingService records, ILogger<DocumentReadingsController> logger) : ControllerBase
{
    [HttpGet("{id:guid}/view")]
    public async Task<IActionResult> ViewSource(Guid id)
    {
        Response.Headers.CacheControl = "no-store";
        try
        {
            var bytes = await records.SourceFileAsync(User, id);
            Response.Headers.ContentDisposition = "inline; filename=\"version-lectura.pdf\"";
            return File(bytes, "application/pdf");
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (DocumentWorkflowException ex) { return BadRequest(ex.Message); }
        catch (Exception ex) { logger.LogError(ex, "Error al consultar fuente de lectura. Incidencia {Incident}", HttpContext.TraceIdentifier); return StatusCode(500, "No se pudo consultar el documento. Incidencia: " + HttpContext.TraceIdentifier); }
    }
}

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QMSFlowDoc.Application.Services.Documents;
using QMSFlowDoc.Web.Services;

namespace QMSFlowDoc.Web.Controllers;

[Authorize]
[ApiController]
[Route("api/retention")]
public sealed class RetentionController(RetentionService records,ILogger<RetentionController> logger):ControllerBase
{
    [HttpGet("{id:guid}/historical-view")]
    public async Task<IActionResult> HistoricalView(Guid id)
    {
        Response.Headers.CacheControl="no-store";
        try{var bytes=await records.HistoricalFileAsync(User,id);Response.Headers.ContentDisposition="inline; filename=\"HISTORICO_NO_OPERATIVO.pdf\"";return File(bytes,"application/pdf");}
        catch(UnauthorizedAccessException){return Forbid();}
        catch(DocumentWorkflowException ex){return Conflict(ex.Message);}
        catch(Exception ex){var incident=HttpContext.TraceIdentifier;logger.LogError(ex,"Fallo de consulta histórica de conservación. Incidencia {Incident}",incident);return StatusCode(500,"No se pudo completar la consulta. Incidencia: "+incident);}
    }
}

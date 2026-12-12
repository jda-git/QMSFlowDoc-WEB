using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QMSFlowDoc.Domain.Entities;
using QMSFlowDoc.Infrastructure.Persistence;
using QMSFlowDoc.Web.Services;
using QMSFlowDoc.Infrastructure.Services.Documents;
using QMSFlowDoc.Application.Services.Documents;

namespace QMSFlowDoc.Web.Controllers
{
    [Authorize]
    [Route("api/exports")]
    [ApiController]
    public class ExportsController : ControllerBase
    {
        private readonly IConfiguration _configuration;
        private readonly IWebHostEnvironment _environment;
        private readonly QmsDbContext _context;
        private readonly ControlledRecordAccessService _access;

        public ExportsController(
            IConfiguration configuration,
            IWebHostEnvironment environment,
            QmsDbContext context,
            ControlledRecordAccessService access)
        {
            _configuration = configuration;
            _environment = environment;
            _context = context;
            _access = access;
        }

        [HttpGet("{fileName}")]
        public async Task<IActionResult> Download(string fileName)
        {
            ControlledRecordActor actor;
            try
            {
                actor = await _access.RequireAsync(User, "Quality", p => p.CanPrint);
                var user = await DocumentControlSupport.PermissionAsync(_context, actor.UserId, "Quality", p => p.CanPrint);
                if (user.LockoutEnabled && user.LockoutEnd > DateTimeOffset.UtcNow) return Forbid();
            }
            catch (UnauthorizedAccessException) { return Forbid(); }
            catch (DocumentWorkflowException) { return Forbid(); }

            if (string.IsNullOrWhiteSpace(fileName) ||
                Path.GetFileName(fileName) != fileName ||
                !IsAllowedExportExtension(fileName))
            {
                return BadRequest("Nombre de informe no valido.");
            }

            var exportDirectory = GetExportDirectory();
            var fullPath = Path.Combine(exportDirectory, fileName);
            var resolvedDirectory = Path.GetFullPath(exportDirectory);
            if (!resolvedDirectory.EndsWith(Path.DirectorySeparatorChar))
            {
                resolvedDirectory += Path.DirectorySeparatorChar;
            }

            var resolvedPath = Path.GetFullPath(fullPath);

            if (!resolvedPath.StartsWith(resolvedDirectory, StringComparison.OrdinalIgnoreCase) ||
                !System.IO.File.Exists(resolvedPath))
            {
                return NotFound("Informe no encontrado.");
            }

            try
            {
                var user = await DocumentControlSupport.PermissionAsync(_context, actor.UserId, "Quality", p => p.CanPrint);
                if (user.LockoutEnabled && user.LockoutEnd > DateTimeOffset.UtcNow) return Forbid();
                await LogExportAccessAsync(fileName, user.Id, DocumentControlSupport.Name(user));
            }
            catch (DocumentWorkflowException) { return Forbid(); }
            return PhysicalFile(resolvedPath, GetContentType(fileName), fileName);
        }

        private static bool IsAllowedExportExtension(string fileName)
        {
            return fileName.EndsWith(".html", StringComparison.OrdinalIgnoreCase) ||
                   fileName.EndsWith(".doc", StringComparison.OrdinalIgnoreCase);
        }

        private static string GetContentType(string fileName)
        {
            return fileName.EndsWith(".doc", StringComparison.OrdinalIgnoreCase)
                ? "application/msword"
                : "text/html; charset=utf-8";
        }

        private string GetExportDirectory()
        {
            var configured = _configuration["ImprovementExports:Path"];
            if (!string.IsNullOrWhiteSpace(configured))
            {
                return configured;
            }

            var documentRoot = _configuration["DocumentStorage:RootPath"];
            if (!string.IsNullOrWhiteSpace(documentRoot))
            {
                return Path.Combine(documentRoot, "Exports");
            }

            return Path.Combine(_environment.ContentRootPath, "App_Data", "Exports");
        }

        private async Task LogExportAccessAsync(string fileName, Guid userId, string userName)
        {
            _context.AuditLogs.Add(new AuditLog
            {
                Id = Guid.NewGuid(),
                Timestamp = DateTime.UtcNow,
                UserId = userId,
                UserName = userName,
                Action = "DOWNLOAD",
                EntityType = "ImprovementExport",
                Details = $"Descarga de informe de mejora continua: {fileName}",
                Result = "Success",
                MachineName = Environment.MachineName
            });

            await _context.SaveChangesAsync();
        }
    }
}

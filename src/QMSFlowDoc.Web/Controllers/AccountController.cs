using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using QMSFlowDoc.Domain.Identity;
using QMSFlowDoc.Domain.Entities;
using QMSFlowDoc.Infrastructure.Persistence;
using QMSFlowDoc.Shared.Validation;
using System.ComponentModel.DataAnnotations;
using System.Threading.Tasks;

namespace QMSFlowDoc.Web.Controllers
{
    [Route("account")]
    public class AccountController : Controller
    {
        private readonly SignInManager<ApplicationUser> _signInManager;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly RoleManager<ApplicationRole> _roleManager;
        private readonly QmsDbContext _context;

        public AccountController(
            SignInManager<ApplicationUser> signInManager,
            UserManager<ApplicationUser> userManager,
            RoleManager<ApplicationRole> roleManager,
            QmsDbContext context)
        {
            _signInManager = signInManager;
            _userManager = userManager;
            _roleManager = roleManager;
            _context = context;
        }

        [HttpPost("setup")]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Setup([FromForm] SetupViewModel model)
        {
            if (await _context.Users.AnyAsync())
                return Redirect("/login");

            if (!ModelState.IsValid)
                return SetupError("Revise los campos obligatorios del formulario.");

            if (!string.Equals(model.Password, model.ConfirmPassword, StringComparison.Ordinal))
                return SetupError("Las contraseñas no coinciden.");

            var passwordPolicy = PasswordPolicy.Validate(model.Password);
            if (!passwordPolicy.IsValid)
                return SetupError(passwordPolicy.ErrorMessage ?? "La contraseña no cumple la política de seguridad.");

            var admin = new ApplicationUser
            {
                Id = Guid.NewGuid(),
                UserName = model.Username.Trim(),
                Email = model.Email.Trim(),
                FullName = model.FullName.Trim(),
                EmailConfirmed = true,
                IsActive = true,
                CreatedAt = DateTime.UtcNow
            };

            var createResult = await _userManager.CreateAsync(admin, model.Password);
            if (!createResult.Succeeded)
                return SetupError(string.Join(" ", createResult.Errors.Select(error => error.Description)));

            if (!await _roleManager.RoleExistsAsync("Administrador"))
            {
                var roleResult = await _roleManager.CreateAsync(new ApplicationRole("Administrador")
                {
                    Description = "Administrador del Sistema"
                });
                if (!roleResult.Succeeded)
                {
                    await _userManager.DeleteAsync(admin);
                    return SetupError("No se pudo preparar el rol de administrador. Inténtelo de nuevo.");
                }
            }

            var assignmentResult = await _userManager.AddToRoleAsync(admin, "Administrador");
            if (!assignmentResult.Succeeded)
            {
                await _userManager.DeleteAsync(admin);
                return SetupError("No se pudo asignar el rol de administrador. Inténtelo de nuevo.");
            }

            await LogAuditAsync("SETUP_ADMIN_CREATED", "ApplicationUser", admin.Id,
                "Se creó el primer usuario administrador del sistema.", "OK", admin.Id, admin.UserName ?? "Administrador");
            return Redirect("/login?setup=completed");
        }

        [HttpPost("login")]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        [EnableRateLimiting("login")]
        public async Task<IActionResult> Login([FromForm] LoginViewModel model)
        {
            if (ModelState.IsValid)
            {
                var user = await _userManager.FindByNameAsync(model.Username);
                var result = await _signInManager.PasswordSignInAsync(model.Username, model.Password, model.RememberMe, lockoutOnFailure: true);
                
                if (result.Succeeded)
                {
                    await LogAuditAsync("LOGIN_SUCCESS", "ApplicationUser", user?.Id, $"Sesión iniciada correctamente para el usuario '{model.Username}'", "OK", user?.Id, model.Username);
                    return LocalRedirect(model.ReturnUrl ?? "/");
                }

                if (result.IsLockedOut)
                {
                    await LogAuditAsync("LOGIN_LOCKOUT", "ApplicationUser", user?.Id, $"Cuenta bloqueada por múltiples intentos fallidos para el usuario '{model.Username}'", "FAIL", user?.Id, model.Username);
                    return Redirect($"/login?error=Cuenta bloqueada temporalmente por múltiples intentos fallidos. Inténtelo en 15 minutos.");
                }
                
                await LogAuditAsync("LOGIN_FAILURE", "ApplicationUser", user?.Id, $"Intento de inicio de sesión fallido para el usuario '{model.Username}' (Credenciales incorrectas)", "FAIL", user?.Id, model.Username);
                return Redirect($"/login?error=Credenciales incorrectas");
            }

            return Redirect($"/login?error=Please provide username and password");
        }

        [HttpPost("logout")]
        [Authorize]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Logout()
        {
            var username = User.Identity?.Name ?? "Anónimo";
            Guid? userId = null;
            var userIdClaim = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier);
            if (userIdClaim != null && Guid.TryParse(userIdClaim.Value, out var uId))
                userId = uId;

            await _signInManager.SignOutAsync();
            await LogAuditAsync("LOGOUT", "ApplicationUser", userId, $"Sesión cerrada para el usuario '{username}'", "OK", userId, username);
            return LocalRedirect("/login");
        }

        private async Task LogAuditAsync(string action, string entityType, Guid? entityId, string details, string resultVal, Guid? userId, string userName)
        {
            var audit = new AuditLog
            {
                Action = action,
                EntityType = entityType,
                EntityId = entityId,
                Details = details,
                UserId = userId ?? Guid.Empty,
                UserName = userName,
                Timestamp = DateTime.UtcNow,
                MachineName = Environment.MachineName,
                Result = resultVal
            };
            _context.AuditLogs.Add(audit);
            await _context.SaveChangesAsync();
        }

        private static IActionResult SetupError(string message) =>
            new RedirectResult($"/setup?error={Uri.EscapeDataString(message)}");
    }

    public class LoginViewModel
    {
        [Required]
        public string Username { get; set; } = string.Empty;

        [Required]
        [DataType(DataType.Password)]
        public string Password { get; set; } = string.Empty;

        public bool RememberMe { get; set; }
        public string? ReturnUrl { get; set; }
    }

    public class SetupViewModel
    {
        [Required]
        public string FullName { get; set; } = string.Empty;

        [Required, EmailAddress]
        public string Email { get; set; } = string.Empty;

        [Required]
        public string Username { get; set; } = string.Empty;

        [Required, DataType(DataType.Password)]
        public string Password { get; set; } = string.Empty;

        [Required, DataType(DataType.Password)]
        public string ConfirmPassword { get; set; } = string.Empty;
    }
}

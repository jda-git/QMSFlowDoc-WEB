#if QMS_SERVER_RELEASE
using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using QMSFlowDoc.Domain.Entities;
using QMSFlowDoc.Domain.Identity;
using QMSFlowDoc.Infrastructure.Persistence;
using QMSFlowDoc.Shared.Services;
using QMSFlowDoc.Shared.Validation;

namespace QMSFlowDoc.Web.Services;

/// <summary>Installed web instances have explicit private paths and no public bootstrap route.</summary>
internal sealed record ManagedServerInstallation(string Root, string Host, int Port, string ServiceName, bool SharedHost, bool LoopbackOnly)
{
    public string State => Path.Combine(Root, "State");
    public string Data => Path.Combine(Root, "Data");
    public string Secrets => Path.Combine(Root, "Secrets");
    public string Backups => Path.Combine(Root, "Backups");
    public string Documents => Path.Combine(Data, "DocumentStorage");
    public string Database => Path.Combine(Data, "qmsflowdoc_web.db");
    public string RecoveryCertificate => Path.Combine(Secrets, "recovery-efs.cer");

    public static (ManagedServerInstallation? Installation, bool Initialize, string[] HostArguments) Parse(string[] args)
    {
        var arguments = args.ToList();
        var bootstrap = arguments.Remove("--qms-initialize");
        var index = arguments.IndexOf("--qms-instance");
        if (index < 0)
        {
            if (bootstrap) throw new InvalidOperationException("La inicialización requiere una instancia preparada por el instalador.");
            return (null, false, args);
        }
        if (index + 1 >= arguments.Count || !Path.IsPathFullyQualified(arguments[index + 1]))
            throw new InvalidOperationException("La ruta de la instancia debe ser absoluta.");
        var root = Path.GetFullPath(arguments[index + 1]);
        arguments.RemoveRange(index, 2);
        if (arguments.Count != 0 || new Uri(root).IsUnc)
            throw new InvalidOperationException("No se admiten otras opciones o rutas de red en una instancia instalada.");
        var options = JsonSerializer.Deserialize<ServerOptions>(File.ReadAllText(Path.Combine(root, "server.json")))
            ?? throw new InvalidOperationException("No se encontró configuración válida para la instancia.");
        if (options.Port is < 1024 or > 65535 || Uri.CheckHostName(options.Host) != UriHostNameType.Dns ||
            !System.Text.RegularExpressions.Regex.IsMatch(options.ServiceName, @"^QMSFlowDocWeb[A-Za-z0-9-]{0,32}$"))
            throw new InvalidOperationException("El nombre, puerto o servicio de la instancia no es válido.");
        var setup = new ManagedServerInstallation(root, options.Host, options.Port, options.ServiceName, options.SharedHost, options.LoopbackOnly);
        Environment.SetEnvironmentVariable(QmsInstancePaths.EnvironmentVariable, setup.State);
        return (setup, bootstrap, []);
    }

    public void Configure(WebApplicationBuilder builder, bool initialize)
    {
        if (!OperatingSystem.IsWindows())
            throw new PlatformNotSupportedException("La instalación gestionada requiere Windows.");
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:DefaultConnection"] = new SqliteConnectionStringBuilder { DataSource = Database }.ToString(),
            ["DocumentStorage:RootPath"] = Documents,
            ["DataProtection:KeysPath"] = Path.Combine(Data, "DataProtection-Keys"),
            ["AuditIntegrity:KeyPath"] = Path.Combine(Secrets, "audit-hmac.key"),
            ["AuditIntegrity:RecoveryAnchorPath"] = Path.Combine(Secrets, "audit-recovery-anchor.json"),
            ["BackupEncryption:Enabled"] = "true",
            ["BackupEncryption:RecoveryCertificatePath"] = RecoveryCertificate,
            ["AllowedHosts"] = Host + ";localhost"
        });
        if (!initialize)
        {
            var password = ProtectedData.Unprotect(File.ReadAllBytes(Path.Combine(Secrets, "https.dpapi")), null, DataProtectionScope.LocalMachine);
            try
            {
                var certificates = X509CertificateLoader.LoadPkcs12CollectionFromFile(
                    // Use a non-ephemeral key container in the Windows service profile for Schannel.
                    Path.Combine(Secrets, "https.pfx"), Encoding.UTF8.GetString(password), X509KeyStorageFlags.UserKeySet);
                var certificate = certificates.Cast<X509Certificate2>().Single(c => c.HasPrivateKey);
                if (!certificate.HasPrivateKey || !certificate.MatchesHostname(Host, allowWildcards: true, allowCommonName: false) ||
                    certificate.NotAfter.ToUniversalTime() <= DateTime.UtcNow || certificate.NotBefore.ToUniversalTime() > DateTime.UtcNow)
                    throw new InvalidOperationException("El certificado HTTPS no es válido para el nombre configurado.");
                var chain = new X509Certificate2Collection(certificates.Cast<X509Certificate2>()
                    .Where(c => !c.HasPrivateKey && c.SubjectName.RawData.AsSpan().SequenceEqual(c.IssuerName.RawData) == false).ToArray());
                builder.WebHost.ConfigureKestrel(options =>
                {
                    void UseTls(Microsoft.AspNetCore.Server.Kestrel.Core.ListenOptions endpoint) => endpoint.UseHttps(https =>
                    {
                        https.ServerCertificate = certificate;
                        if (chain.Count != 0) https.ServerCertificateChain = chain;
                    });
                    if (LoopbackOnly) options.ListenLocalhost(Port, UseTls);
                    else options.ListenAnyIP(Port, UseTls);
                });
            }
            finally { CryptographicOperations.ZeroMemory(password); }
        }
    }

    public static async Task CreateAdministratorAsync(IServiceProvider services)
    {
        if (!Console.IsInputRedirected)
            throw new InvalidOperationException("Las credenciales iniciales solo se aceptan por la entrada privada del instalador.");
        var input = await Console.In.ReadLineAsync();
        if (input is null || input.Length > 4096)
            throw new InvalidOperationException("No se recibieron credenciales iniciales válidas.");
        var credentials = JsonSerializer.Deserialize<AdministratorInput>(input);
        if (credentials is null || string.IsNullOrWhiteSpace(credentials.UserName) || credentials.UserName.Length > 64 ||
            string.IsNullOrWhiteSpace(credentials.FullName) || credentials.FullName.Length > 150 ||
            credentials.Email is null || credentials.Email.Length > 254 || !new EmailAddressAttribute().IsValid(credentials.Email) ||
            credentials.Password is null || credentials.Password.Length is < 12 or > 128 || !PasswordPolicy.Validate(credentials.Password).IsValid)
            throw new InvalidOperationException("Revise nombre, correo y contraseña inicial (al menos 12 caracteres y las cuatro clases).");

        var db = services.GetRequiredService<QmsDbContext>();
        var users = services.GetRequiredService<UserManager<ApplicationUser>>();
        await using var transaction = await db.Database.BeginTransactionAsync();
        if (await db.Users.AnyAsync())
            throw new InvalidOperationException("Ya existe una cuenta. El instalador no cambia usuarios ni contraseñas existentes.");
        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(), UserName = credentials.UserName.Trim(), FullName = credentials.FullName.Trim(),
            Email = credentials.Email.Trim(), EmailConfirmed = true, IsActive = true, CreatedAt = DateTime.UtcNow
        };
        if (!(await users.CreateAsync(user, credentials.Password)).Succeeded ||
            !(await users.AddToRoleAsync(user, "Administrador")).Succeeded)
            throw new InvalidOperationException("No se pudo crear el administrador con esos datos. Revise el nombre de usuario y la contraseña.");

        db.AuditLogs.Add(new AuditLog
        {
            UserId = user.Id, UserName = user.UserName!, EntityId = user.Id, EntityType = nameof(ApplicationUser),
            Action = "SETUP_ADMIN_CREATED", Details = "Administrador inicial creado localmente por el instalador.", Result = "OK"
        });
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
    }

    public async Task VerifyFirstRecoverySetAsync(IServiceProvider services)
    {
        var marker = Path.Combine(State, "recovery-provisioned");
        if (File.Exists(marker)) return;
        var settings = QMSFlowDoc.Shared.Models.ServerSettingsService.Load();
        if (!string.Equals(Path.GetFullPath(settings.BackupPath), Backups, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("La ruta inicial de copias no coincide con la carpeta protegida de la instancia.");
        await services.GetRequiredService<QMSFlowDoc.DocumentStorage.IDocumentStorageService>().CreateFolderStructureAsync();
        await services.GetRequiredService<IRecoveryBackupCoordinator>().CreateAsync(settings);
        await File.WriteAllTextAsync(marker, DateTime.UtcNow.ToString("O"));
    }

    private sealed record ServerOptions(string Host, int Port, string ServiceName, bool SharedHost, bool LoopbackOnly = false);
    private sealed record AdministratorInput(string UserName, string FullName, string Email, string Password);
}
#endif

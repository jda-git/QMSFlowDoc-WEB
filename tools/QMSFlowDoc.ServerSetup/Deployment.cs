using System.Diagnostics;
using System.IO.Compression;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Reflection;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Security.Principal;
using System.ServiceProcess;
using System.Text;
using System.Text.Json;

namespace QMSFlowDoc.ServerSetup;

internal sealed record InstallInput(string Host, int Port, bool SharedHost, string UserName, string FullName, string Email,
    string Password, string PfxPath, string PfxPassword, string CustodyParent, string RecoveryPassword)
{
    public void Validate()
    {
        if (Uri.CheckHostName(Host) != UriHostNameType.Dns || Host.Equals("localhost", StringComparison.OrdinalIgnoreCase) ||
            Host.Split('.').Any(part => part.Length is 0 or > 63 || part.StartsWith('-') || part.EndsWith('-') ||
                part.Any(c => !char.IsAsciiLetterOrDigit(c) && c != '-')))
            throw new ArgumentException("Indique el nombre DNS con el que accederán los usuarios, por ejemplo servidor o qms.red.interna.");
        if (Port is < 1024 or > 65535)
            throw new ArgumentException("Seleccione un puerto TCP entre 1024 y 65535.");
        if (UserName.Length == 0 || FullName.Length == 0)
            throw new ArgumentException("Indique el usuario y el nombre del primer administrador.");
        if (Password.Length < 12 || !Password.Any(char.IsUpper) || !Password.Any(char.IsLower) ||
            !Password.Any(char.IsDigit) || !Password.Any(c => !char.IsLetterOrDigit(c)))
            throw new ArgumentException("La contraseña de QMS debe tener al menos 12 caracteres, con mayúsculas, minúsculas, números y símbolos.");
        if (RecoveryPassword.Length < 16 || string.IsNullOrWhiteSpace(RecoveryPassword) || RecoveryPassword == Password)
            throw new ArgumentException("Use una contraseña de custodia de al menos 16 caracteres, distinta de la de QMS.");
        if (string.IsNullOrWhiteSpace(CustodyParent))
            throw new ArgumentException("Seleccione la carpeta de custodia de las claves.");
    }
}

internal static class Deployment
{
    internal const string ServiceName = "QMSFlowDocWeb";
    internal const string FirewallRule = "QMSFlowDoc Web HTTPS (red local)";
    private static readonly SecurityIdentifier Admin = new(WellKnownSidType.BuiltinAdministratorsSid, null);
    private static readonly SecurityIdentifier SystemAccount = new(WellKnownSidType.LocalSystemSid, null);

    internal static int FindPort()
    {
        foreach (var candidate in Enumerable.Range(7130, 70).Concat(Enumerable.Range(8140, 60)))
            if (IsPortFree(candidate)) return candidate;
        throw new InvalidOperationException("No se encontró un puerto libre en los intervalos de propuesta. Introduzca otro puerto.");
    }

    internal static bool IsPortFree(int port)
    {
        if (IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners().Any(endpoint => endpoint.Port == port))
            return false;
        var listener = new TcpListener(Socket.OSSupportsIPv6 ? IPAddress.IPv6Any : IPAddress.Any, port);
        if (Socket.OSSupportsIPv6) listener.Server.DualMode = true;
        listener.ExclusiveAddressUse = true;
        try { listener.Start(); return true; }
        catch (SocketException) { return false; }
        finally { listener.Stop(); }
    }

    internal static (string Url, string Custody) Install(InstallInput input, IProgress<string> progress)
    {
        input.Validate();
        if (!IsPortFree(input.Port)) throw new InvalidOperationException("El puerto ya está ocupado o reservado. Seleccione otro.");
        var app = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "QMSFlowDoc Server");
        var instance = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "QMSFlowDoc-Web");
        var custodyParent = CheckExistingLocalNtfs(input.CustodyParent);
        var backupOfKeys = Path.Combine(custodyParent, $"QMS-Custodia-{DateTime.Now:yyyyMMdd}-{Guid.NewGuid():N}");
        var state = Path.Combine(instance, "State");
        var data = Path.Combine(instance, "Data");
        var secrets = Path.Combine(instance, "Secrets");
        var backups = Path.Combine(instance, "Backups");
        var executable = Path.Combine(app, "app", "QMSFlowDoc.Web.exe");
        CheckExistingLocalNtfs(Path.GetDirectoryName(app)!);
        CheckExistingLocalNtfs(Path.GetDirectoryName(instance)!);
        if (PathIsWithin(custodyParent, app) || PathIsWithin(custodyParent, instance))
            throw new InvalidOperationException("La custodia debe quedar fuera del programa, los datos y las copias de QMS.");
        if (ServiceController.GetServices().Any(service =>
            {
                using (service) return service.ServiceName.Equals(ServiceName, StringComparison.OrdinalIgnoreCase);
            }))
            throw new InvalidOperationException("QMS ya está instalado como servicio. Este instalador de alta inicial no cambia una instalación existente.");
        EnsureFresh(app);
        EnsureFresh(instance);
        using var tls = LoadTls(input);
        using var recovery = NewCertificate("QMSFlowDoc recuperacion EFS " + Environment.MachineName, null, true);
        var hmac = RandomNumberGenerator.GetBytes(32);
        var appCreated = false;
        var instanceCreated = false;
        var custodyCreated = false;
        var serviceCreated = false;
        var firewallCreated = false;
        try
        {
            progress.Report("Preparando archivos y permisos de QMS…");
            NewRestrictedDirectory(app); appCreated = true;
            NewRestrictedDirectory(instance); instanceCreated = true;
            foreach (var directory in new[] { state, data, secrets, backups }) NewRestrictedDirectory(directory);
            NewRestrictedDirectory(backupOfKeys); custodyCreated = true;
            using var payload = Assembly.GetExecutingAssembly().GetManifestResourceStream("QMSFlowDoc.ServerPayload.zip")
                ?? throw new InvalidOperationException("No se ha encontrado el paquete integrado.");
            using (var archive = new ZipArchive(payload, ZipArchiveMode.Read))
                archive.ExtractToDirectory(app, overwriteFiles: false);
            if (!File.Exists(executable) || !File.Exists(Path.Combine(app, "app", "coreclr.dll")) ||
                !File.Exists(Path.Combine(app, "recovery", "QMSFlowDoc.RecoveryTool.exe")))
                throw new InvalidOperationException("El paquete de servidor o recuperación está incompleto.");
            WriteNew(Path.Combine(instance, "server.json"), JsonSerializer.SerializeToUtf8Bytes(new
            {
                input.Host, input.Port, input.SharedHost, ServiceName
            }));
            WriteNew(Path.Combine(state, "serversettings.json"), JsonSerializer.SerializeToUtf8Bytes(new
            {
                BackupEnabled = true, BackupPath = backups, BackupTime1 = "02:00", BackupRetentionDays = 30, BackupMinimumCopies = 7
            }));
            WriteNew(Path.Combine(secrets, "audit-hmac.key"), Encoding.ASCII.GetBytes(Convert.ToBase64String(hmac)));
            File.Copy(Path.Combine(secrets, "audit-hmac.key"), Path.Combine(backupOfKeys, "audit-hmac.key"));
            WriteNew(Path.Combine(secrets, "recovery-efs.cer"), recovery.Export(X509ContentType.Cert));
            WriteNew(Path.Combine(backupOfKeys, "recuperacion-EFS.pfx"), recovery.ExportPkcs12(Pkcs12ExportPbeParameters.Pbes2Aes256Sha256, input.RecoveryPassword));
            WriteNew(Path.Combine(backupOfKeys, "QMS-HTTPS-publico.cer"), tls.Leaf.Export(X509ContentType.Cert));
            var tlsPassword = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
            // Windows 10's native PFX importer may reject AES-PBES2. This local PFX uses a
            // random 256-bit password sealed with DPAPI and stays inside the restricted folder.
            // The portable EFS custody PFX above remains AES-256 for recovery on Windows 11.
            var tlsPbe = OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000)
                ? Pkcs12ExportPbeParameters.Pbes2Aes256Sha256
                : Pkcs12ExportPbeParameters.Pkcs12TripleDesSha1;
            WriteNew(Path.Combine(secrets, "https.pfx"), tls.Certificates.ExportPkcs12(tlsPbe, tlsPassword));
            var passwordBytes = Encoding.UTF8.GetBytes(tlsPassword);
            try { WriteNew(Path.Combine(secrets, "https.dpapi"), ProtectedData.Protect(passwordBytes, null, DataProtectionScope.LocalMachine)); }
            finally { CryptographicOperations.ZeroMemory(passwordBytes); }
            WriteNew(Path.Combine(backupOfKeys, "LEEME.txt"), Encoding.UTF8.GetBytes(
                "Custodia de QMSFlowDoc: NO compartir ni dejar junto a las copias.\r\n" +
                "audit-hmac.key verifica la auditoría y los manifiestos. No descifra EFS.\r\n" +
                "recuperacion-EFS.pfx contiene la clave privada de recuperación. Conserve su contraseña por separado.\r\n" +
                "QMS-HTTPS-publico.cer es la parte pública, no sirve para recuperar copias.\r\n" +
                $"HTTPS: https://{input.Host}:{input.Port}/ · SHA-256: {tls.Leaf.GetCertHashString(HashAlgorithmName.SHA256)}\r\n"));

            progress.Report("Creando la base y el primer administrador sin abrir la web…");
            var credentials = JsonSerializer.Serialize(new { input.UserName, input.FullName, input.Email, input.Password });
            Run(executable, ["--qms-instance", instance, "--qms-initialize"], credentials, Path.Combine(state, "instalacion.log"), 240_000);
            if (!IsPortFree(input.Port)) throw new InvalidOperationException("El puerto se ocupó durante la preparación. Vuelva a seleccionar un puerto.");

            progress.Report("Registrando el servicio y comprobando HTTPS y la primera copia EFS…");
            var image = $"\"{executable}\" --qms-instance \"{instance}\"";
            RunSystem("sc.exe", "create", ServiceName, "binPath=", image, "start=", "demand",
                "obj=", @"NT SERVICE\QMSFlowDocWeb", "DisplayName=", "QMSFlowDoc Web");
            serviceCreated = true;
            RunSystem("sc.exe", "sidtype", ServiceName, "unrestricted");
            var serviceSid = (SecurityIdentifier)new NTAccount(@"NT SERVICE\QMSFlowDocWeb").Translate(typeof(SecurityIdentifier));
            foreach (var directory in new[] { app, instance, secrets }) Grant(directory, serviceSid, FileSystemRights.ReadAndExecute);
            foreach (var directory in new[] { state, data, backups }) Grant(directory, serviceSid, FileSystemRights.Modify);
            RunSystem("sc.exe", "description", ServiceName, "Servicio web HTTPS de QMSFlowDoc. Independiente de MiniLIS.");
            RunSystem("sc.exe", "start", ServiceName);
            WaitForHttps(input.Port, tls.Leaf, TimeSpan.FromSeconds(90));
            if (!File.Exists(Path.Combine(state, "recovery-provisioned")))
                throw new InvalidOperationException("El servicio no confirmó la primera copia cifrada.");
            RunSystem("sc.exe", "config", ServiceName, "start=", "delayed-auto");
            RunSystem("sc.exe", "failure", ServiceName, "reset=", "86400", "actions=", "restart/5000/restart/15000/restart/60000");
            RunSystem("netsh.exe", "advfirewall", "firewall", "add", "rule", "name=" + FirewallRule, "dir=in", "action=allow",
                "protocol=TCP", "localport=" + input.Port, "program=" + executable, "remoteip=localsubnet", "profile=private,domain");
            firewallCreated = true;
            return ($"https://{input.Host}:{input.Port}/", backupOfKeys);
        }
        catch (Exception ex)
        {
            if (firewallCreated)
                Try(() => RunSystem("netsh.exe", "advfirewall", "firewall", "delete", "rule", "name=" + FirewallRule, "program=" + executable));
            var stopped = !serviceCreated || RemoveNewService();
            if (stopped)
            {
                if (appCreated) Try(() => ArchiveFailedDirectory(app));
                if (instanceCreated) Try(() => ArchiveFailedDirectory(instance));
            }
            var hint = stopped ? "No quedó un servicio activo; los archivos protegidos de diagnóstico se conservan." :
                "No se pudo retirar el servicio creado. Consulte Servicios de Windows antes de repetir.";
            if (custodyCreated) hint += $" Carpeta de custodia creada: {backupOfKeys}.";
            throw new InvalidOperationException(ex.Message + " " + hint, ex);
        }
        finally { CryptographicOperations.ZeroMemory(hmac); }
    }

    private static void WaitForHttps(int port, X509Certificate2 expected, TimeSpan timeout)
    {
        var thumbprint = expected.GetCertHash(HashAlgorithmName.SHA256);
        using var handler = new HttpClientHandler
        {
            AllowAutoRedirect = false, UseProxy = false,
            // Solo la comprobación local del instalador: se exige el certificado exacto del paquete.
            ServerCertificateCustomValidationCallback = (_, certificate, _, _) =>
                certificate is not null && CryptographicOperations.FixedTimeEquals(thumbprint, certificate.GetCertHash(HashAlgorithmName.SHA256))
        };
        using var client = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(3) };
        using var service = new ServiceController(ServiceName);
        var watch = Stopwatch.StartNew();
        while (watch.Elapsed < timeout)
        {
            try
            {
                service.Refresh();
                if (service.Status == ServiceControllerStatus.Stopped) break;
                if (service.Status == ServiceControllerStatus.Running &&
                    client.GetStringAsync($"https://localhost:{port}/health/installation").GetAwaiter().GetResult() == "QMSFlowDoc/ready")
                    return;
            }
            catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException) { }
            Thread.Sleep(650);
        }
        throw new InvalidOperationException("El servicio no respondió con el certificado esperado. Compruebe el Visor de eventos, el puerto y EFS.");
    }

    private static bool RemoveNewService()
    {
        try
        {
            using var service = new ServiceController(ServiceName);
            if (service.Status is not ServiceControllerStatus.Stopped and not ServiceControllerStatus.StopPending) service.Stop();
            service.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(20));
            RunSystem("sc.exe", "delete", ServiceName);
            return true;
        }
        catch { return false; }
    }

    private static (X509Certificate2 Leaf, X509Certificate2Collection Certificates) CertificateParts(InstallInput input)
    {
        if (input.PfxPath.Length == 0)
        {
            var generated = NewCertificate(input.Host, input.Host, false);
            return (generated, new X509Certificate2Collection(generated));
        }
        var certificates = X509CertificateLoader.LoadPkcs12CollectionFromFile(input.PfxPath, input.PfxPassword,
            X509KeyStorageFlags.EphemeralKeySet | X509KeyStorageFlags.Exportable);
        var keys = certificates.Cast<X509Certificate2>().Where(c => c.HasPrivateKey).ToArray();
        if (keys.Length != 1 || !keys[0].MatchesHostname(input.Host, allowWildcards: true, allowCommonName: false) ||
            keys[0].NotBefore.ToUniversalTime() > DateTime.UtcNow || keys[0].NotAfter.ToUniversalTime() <= DateTime.UtcNow ||
            !keys[0].Extensions.OfType<X509EnhancedKeyUsageExtension>()
                .Any(e => e.EnhancedKeyUsages.Cast<Oid>().Any(oid => oid.Value == "1.3.6.1.5.5.7.3.1")))
        {
            foreach (var item in certificates) item.Dispose();
            throw new ArgumentException("El PFX debe contener una sola clave privada y un certificado vigente de servidor HTTPS cuyo SAN cubra el nombre indicado.");
        }
        return (keys[0], certificates);
    }

    private static TlsMaterial LoadTls(InstallInput input)
    {
        var (leaf, certificates) = CertificateParts(input);
        return new(leaf, certificates);
    }

    private sealed record TlsMaterial(X509Certificate2 Leaf, X509Certificate2Collection Certificates) : IDisposable
    {
        public void Dispose() { foreach (var certificate in Certificates) certificate.Dispose(); }
    }

    private static X509Certificate2 NewCertificate(string subject, string? host, bool efs)
    {
        using var rsa = RSA.Create(efs ? 2048 : 3072);
        var request = new CertificateRequest("CN=" + subject, rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(false, false, 0, true));
        request.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.KeyEncipherment |
            (efs ? X509KeyUsageFlags.DataEncipherment : X509KeyUsageFlags.DigitalSignature), true));
        request.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension(
            new OidCollection { new(efs ? "1.3.6.1.4.1.311.10.3.4" : "1.3.6.1.5.5.7.3.1") }, false));
        request.CertificateExtensions.Add(new X509SubjectKeyIdentifierExtension(request.PublicKey, false));
        if (host is not null)
        {
            var san = new SubjectAlternativeNameBuilder();
            san.AddDnsName(host);
            request.CertificateExtensions.Add(san.Build());
        }
        var now = DateTimeOffset.UtcNow;
        return request.CreateSelfSigned(now.AddMinutes(-10), efs ? now.AddYears(5) : now.AddDays(365));
    }

    private static void RunSystem(string exe, params string[] args) =>
        Run(Path.Combine(Environment.SystemDirectory, exe), args);

    private static void Run(string exe, string[] args, string? input = null, string? log = null, int timeout = 45_000)
    {
        var start = new ProcessStartInfo(exe) { UseShellExecute = false, CreateNoWindow = true,
            WorkingDirectory = Path.GetDirectoryName(exe)!, RedirectStandardInput = input is not null,
            RedirectStandardOutput = true, RedirectStandardError = true };
        if (input is not null) start.StandardInputEncoding = new UTF8Encoding(false);
        foreach (var arg in args) start.ArgumentList.Add(arg);
        using var process = Process.Start(start) ?? throw new IOException("No se pudo iniciar " + Path.GetFileName(exe));
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        if (input is not null) { process.StandardInput.WriteLine(input); process.StandardInput.Close(); }
        if (!process.WaitForExit(timeout))
        {
            process.Kill();
            throw new IOException("Se agotó el tiempo de " + Path.GetFileName(exe));
        }
        var output = stdout.GetAwaiter().GetResult() + Environment.NewLine + stderr.GetAwaiter().GetResult();
        if (log is not null) WriteNew(log, Encoding.UTF8.GetBytes(output));
        if (process.ExitCode != 0)
            throw new IOException($"{Path.GetFileName(exe)} no pudo completar {args[0]} (código {process.ExitCode}). " +
                (log is null ? output.Trim() : "Consulte el registro de instalación protegido."));
    }

    private static void WriteNew(string path, byte[] data)
    {
        using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        stream.Write(data);
    }

    private static string CheckExistingLocalNtfs(string path)
    {
        var full = Path.GetFullPath(path);
        if (new Uri(full).IsUnc || !Directory.Exists(full) || new DriveInfo(Path.GetPathRoot(full)!).DriveFormat.Equals("NTFS", StringComparison.OrdinalIgnoreCase) == false)
            throw new InvalidOperationException("Los directorios de instalación y custodia deben estar en un volumen NTFS local.");
        for (var part = new DirectoryInfo(full); part is not null; part = part.Parent)
            if (part.Attributes.HasFlag(FileAttributes.ReparsePoint))
                throw new InvalidOperationException("No se admiten enlaces ni puntos de montaje en las rutas de instalación y custodia.");
        return full;
    }

    private static bool PathIsWithin(string path, string root) =>
        string.Equals(path.TrimEnd('\\'), root, StringComparison.OrdinalIgnoreCase) ||
        path.StartsWith(root + "\\", StringComparison.OrdinalIgnoreCase);

    private static void EnsureFresh(string path)
    {
        if (Directory.Exists(path) || File.Exists(path))
            throw new InvalidOperationException($"Ya existe {path}. No se sobrescriben archivos, datos ni claves.");
    }

    private static FileSystemAccessRule Access(SecurityIdentifier identity, FileSystemRights rights) =>
        new(identity, rights, InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit,
            PropagationFlags.None, AccessControlType.Allow);

    private static void NewRestrictedDirectory(string path)
    {
        EnsureFresh(path);
        var security = new DirectorySecurity();
        security.SetAccessRuleProtection(true, false);
        security.AddAccessRule(Access(Admin, FileSystemRights.FullControl));
        security.AddAccessRule(Access(SystemAccount, FileSystemRights.FullControl));
        new DirectoryInfo(path).Create(security);
    }

    private static void Grant(string directory, SecurityIdentifier sid, FileSystemRights rights)
    {
        var target = new DirectoryInfo(directory);
        var acl = target.GetAccessControl();
        acl.AddAccessRule(Access(sid, rights));
        target.SetAccessControl(acl);
    }

    private static void ArchiveFailedDirectory(string path)
    {
        CheckExistingLocalNtfs(path);
        var destination = path + "-fallido-" + Guid.NewGuid().ToString("N");
        EnsureFresh(destination);
        Directory.Move(path, destination);
    }

    private static void Try(Action action)
    {
        try { action(); }
        catch { /* Los datos se conservan si falla una reversión. */ }
    }
}

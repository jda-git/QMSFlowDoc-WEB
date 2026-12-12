# Isolated, non-elevated HTTPS/bootstrap smoke. This does not install a service or run EFS.
param([Parameter(Mandatory)][string]$PublishDirectory, [Parameter(Mandatory)][string]$ScratchDirectory)
$ErrorActionPreference = 'Stop'
$qmsPublish = (Resolve-Path -LiteralPath $PublishDirectory).Path
$qmsScratch = (Resolve-Path -LiteralPath $ScratchDirectory).Path
$qmsExe = Join-Path $qmsPublish 'QMSFlowDoc.Web.exe'
$qmsRoot = Join-Path $qmsScratch ('smoke-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $qmsRoot | Out-Null
foreach ($qmsPart in @('State','Data','Secrets','Backups')) {
    New-Item -ItemType Directory -Path (Join-Path $qmsRoot $qmsPart) | Out-Null
}
$qmsListener = [Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback, 0)
$qmsListener.Start()
try { $qmsPort = $qmsListener.LocalEndpoint.Port }
finally { $qmsListener.Stop() }
$qmsUrl = "https://localhost:$qmsPort"
$qmsTls = [Convert]::ToBase64String([Security.Cryptography.RandomNumberGenerator]::GetBytes(32))
$qmsPassword = 'Qa!3-' + [Convert]::ToBase64String([Security.Cryptography.RandomNumberGenerator]::GetBytes(28))
$qmsKey = [Security.Cryptography.RandomNumberGenerator]::GetBytes(32)
$qmsRsa = [Security.Cryptography.RSA]::Create(3072)
$qmsRequest = [Security.Cryptography.X509Certificates.CertificateRequest]::new('CN=localhost', $qmsRsa, [Security.Cryptography.HashAlgorithmName]::SHA256, [Security.Cryptography.RSASignaturePadding]::Pkcs1)
$qmsOid = [Security.Cryptography.OidCollection]::new()
$null = $qmsOid.Add([Security.Cryptography.Oid]::new('1.3.6.1.5.5.7.3.1'))
$qmsRequest.CertificateExtensions.Add([Security.Cryptography.X509Certificates.X509EnhancedKeyUsageExtension]::new($qmsOid, $false))
$qmsRequest.CertificateExtensions.Add([Security.Cryptography.X509Certificates.X509BasicConstraintsExtension]::new($false, $false, 0, $true))
$qmsUsage = [Security.Cryptography.X509Certificates.X509KeyUsageFlags]::DigitalSignature -bor [Security.Cryptography.X509Certificates.X509KeyUsageFlags]::KeyEncipherment
$qmsRequest.CertificateExtensions.Add([Security.Cryptography.X509Certificates.X509KeyUsageExtension]::new($qmsUsage, $true))
$qmsSan = [Security.Cryptography.X509Certificates.SubjectAlternativeNameBuilder]::new()
$qmsSan.AddDnsName('localhost')
$qmsRequest.CertificateExtensions.Add($qmsSan.Build())
$qmsCertificate = $qmsRequest.CreateSelfSigned([DateTimeOffset]::UtcNow.AddMinutes(-5), [DateTimeOffset]::UtcNow.AddDays(2))
try {
    [IO.File]::WriteAllBytes((Join-Path $qmsRoot 'Secrets/https.pfx'), $qmsCertificate.ExportPkcs12(
        [Security.Cryptography.X509Certificates.Pkcs12ExportPbeParameters]::Pkcs12TripleDesSha1, $qmsTls))
    $qmsExpected = $qmsCertificate.GetCertHashString([Security.Cryptography.HashAlgorithmName]::SHA256)
} finally { $qmsCertificate.Dispose(); $qmsRsa.Dispose() }
Add-Type -AssemblyName System.Security.Cryptography.ProtectedData
[IO.File]::WriteAllBytes((Join-Path $qmsRoot 'Secrets/https.dpapi'), [Security.Cryptography.ProtectedData]::Protect(
    [Text.Encoding]::UTF8.GetBytes($qmsTls), $null, [Security.Cryptography.DataProtectionScope]::LocalMachine))
[IO.File]::WriteAllText((Join-Path $qmsRoot 'Secrets/audit-hmac.key'), [Convert]::ToBase64String($qmsKey))
[IO.File]::WriteAllText((Join-Path $qmsRoot 'server.json'), (@{Host='localhost';Port=$qmsPort;ServiceName='QMSFlowDocWebQA';SharedHost=$true;LoopbackOnly=$true}|ConvertTo-Json))
[IO.File]::WriteAllText((Join-Path $qmsRoot 'State/serversettings.json'), (@{BackupEnabled=$false;BackupPath=(Join-Path $qmsRoot 'Backups')}|ConvertTo-Json))
# This is a deliberate fixture. The real installer never creates this marker or bypasses EFS.
[IO.File]::WriteAllText((Join-Path $qmsRoot 'State/recovery-provisioned'), 'QA only; Windows service and EFS not tested by this script.')
$env:DOTNET_ROOT = Join-Path $qmsRoot 'no-global-runtime'
$env:DOTNET_ROOT_X64 = $env:DOTNET_ROOT
$env:Logging__LogLevel__Default = 'Warning'

function Initialize-QmsFixture {
    param([string]$Account)
    $qmsInit = [Diagnostics.ProcessStartInfo]::new($qmsExe)
    $qmsInit.WorkingDirectory = $qmsPublish
    $qmsInit.UseShellExecute = $false
    $qmsInit.CreateNoWindow = $true
    $qmsInit.RedirectStandardInput = $true
    $qmsInit.RedirectStandardOutput = $true
    $qmsInit.RedirectStandardError = $true
    foreach ($qmsArg in @('--qms-instance',$qmsRoot,'--qms-initialize')) { $qmsInit.ArgumentList.Add($qmsArg) }
    $qmsProcess = [Diagnostics.Process]::Start($qmsInit)
    try {
        $qmsStdout = $qmsProcess.StandardOutput.ReadToEndAsync()
        $qmsStderr = $qmsProcess.StandardError.ReadToEndAsync()
        $qmsProcess.StandardInput.WriteLine((@{UserName=$Account;FullName='Administrador QA';Email='qa@example.invalid';Password=$qmsPassword}|ConvertTo-Json -Compress))
        $qmsProcess.StandardInput.Close()
        if (-not $qmsProcess.WaitForExit(90000)) { $qmsProcess.Kill(); throw 'Tiempo agotado en el inicializador.' }
        $qmsLogs = $qmsStdout.GetAwaiter().GetResult() + $qmsStderr.GetAwaiter().GetResult()
        if ($qmsLogs.Contains($qmsPassword)) { throw 'La contraseña QA apareció en los logs.' }
        [IO.File]::WriteAllText((Join-Path $qmsRoot ("bootstrap-$Account.log")), $qmsLogs)
        return $qmsProcess.ExitCode
    } finally { $qmsProcess.Dispose() }
}
if ((Initialize-QmsFixture -Account 'qmsqa') -ne 0) { throw "Fallo en la inicialización: $qmsRoot" }
if ((Initialize-QmsFixture -Account 'noDebeCrearse') -eq 0) { throw 'Se aceptó una segunda inicialización.' }
Write-Output 'Inicialización local por stdin y rechazo de segunda alta: OK.'

$qmsProcess = Start-Process $qmsExe -ArgumentList @('--qms-instance',('"' + $qmsRoot + '"')) -WorkingDirectory $qmsPublish -WindowStyle Hidden -PassThru -RedirectStandardOutput (Join-Path $qmsRoot 'web.log') -RedirectStandardError (Join-Path $qmsRoot 'web.error.log')
try {
    $qmsHealth = $null
    for ($qmsTry=0; $qmsTry -lt 45; $qmsTry++) {
        if ($qmsProcess.HasExited) { break }
        try {
            $qmsHealth = Invoke-WebRequest "$qmsUrl/health/installation" -SkipCertificateCheck -TimeoutSec 2
            if ($qmsHealth.Content -eq 'QMSFlowDoc/ready') { break }
        } catch { Start-Sleep -Milliseconds 650 }
    }
    if ($null -eq $qmsHealth -or $qmsHealth.Content -ne 'QMSFlowDoc/ready') { throw "Fallo en HTTPS aislado: $qmsRoot" }
    if (-not ('QmsSmokeTls' -as [type])) {
        Add-Type -TypeDefinition @'
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography;
public static class QmsSmokeTls
{
    public static string ReadThumbprint(int port)
    {
        using var tcp = new TcpClient("localhost", port);
        using var tls = new SslStream(tcp.GetStream(), false, (_, _, _, _) => true);
        tls.AuthenticateAsClient("localhost");
        return tls.RemoteCertificate.GetCertHashString(HashAlgorithmName.SHA256);
    }
}
'@
    }
    if ([QmsSmokeTls]::ReadThumbprint($qmsPort) -ne $qmsExpected) { throw 'Certificado distinto al generado.' }
    $qmsLogin = Invoke-WebRequest "$qmsUrl/login" -SkipCertificateCheck -SessionVariable qmsSession -TimeoutSec 6
    $qmsToken = [regex]::Match($qmsLogin.Content,'name="__RequestVerificationToken"[^>]*value="([^"]+)"')
    if (-not $qmsToken.Success) { throw 'No se encontró el formulario de inicio de sesión.' }
    $qmsFields = @{Username='qmsqa'; Password=$qmsPassword; __RequestVerificationToken=$qmsToken.Groups[1].Value}
    $null = Invoke-WebRequest "$qmsUrl/account/login" -Method Post -SkipCertificateCheck -WebSession $qmsSession -TimeoutSec 12 -Body $qmsFields
    $qmsInventory = Invoke-WebRequest "$qmsUrl/inventory?tab=cocktails" -SkipCertificateCheck -WebSession $qmsSession -TimeoutSec 8
    if ($qmsInventory.Content -notmatch 'cocktails-heading') { throw 'No se confirmó acceso administrativo a Inventario.' }
    $qmsLocal = @(Get-Process -Id $qmsProcess.Id -Module | Where-Object {
        $_.ModuleName -in @('coreclr.dll','e_sqlite3.dll') -and $_.FileName.StartsWith($qmsPublish + '\', [StringComparison]::OrdinalIgnoreCase)
    })
    if ($qmsLocal.Count -ne 2) { throw 'No se confirmó runtime/SQLite propios del paquete.' }
    Write-Output 'HTTPS con certificado generado, autenticación, Inventario, .NET y SQLite autocontenidos: OK.'
} finally {
    if (-not $qmsProcess.HasExited) { Stop-Process -Id $qmsProcess.Id }
}
Write-Output "Prueba aislada: $qmsRoot"

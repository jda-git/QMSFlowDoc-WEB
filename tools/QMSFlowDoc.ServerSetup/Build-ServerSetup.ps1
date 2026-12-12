param(
    [string]$Dotnet = 'dotnet',
    [string]$OutputDirectory,
    [switch]$VerifyLocal
)

$ErrorActionPreference = 'Stop'
$qmsRoot = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
if (-not $OutputDirectory) { $OutputDirectory = Join-Path $qmsRoot 'output/installer' }
$qmsOutput = [IO.Path]::GetFullPath($OutputDirectory)
$qmsBuild = Join-Path $qmsRoot ("scratch/server-setup-build-" + [Guid]::NewGuid().ToString('N'))
$qmsPayload = Join-Path $qmsBuild 'payload'
$qmsZip = Join-Path $qmsBuild 'qms-payload.zip'
$qmsExe = Join-Path $qmsOutput 'QMSFlowDoc-Setup-win-x64.exe'
if (Test-Path -LiteralPath $qmsExe) { throw "Ya existe $qmsExe. Elija un directorio de salida distinto." }
$qmsDotnet = (Get-Command $Dotnet -CommandType Application).Source
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_NOLOGO = '1'
$env:DOTNET_GENERATE_ASPNET_CERTIFICATE = 'false'
New-Item -ItemType Directory -Path $qmsBuild -Force | Out-Null

function Publish-Qms {
    param([string]$Project, [string]$Artifacts, [string]$Destination, [string[]]$Extra)
    & $qmsDotnet publish $Project -c Release -r win-x64 --self-contained true --artifacts-path $Artifacts -o $Destination -m:1 -v:minimal @Extra
    if ($LASTEXITCODE -ne 0) { throw "Fallo al publicar $Project" }
}

Push-Location $PSScriptRoot
try {
    $qmsSdk = & $qmsDotnet --version
    if ($LASTEXITCODE -ne 0 -or $qmsSdk -ne '10.0.404') { throw 'El generador requiere el SDK oficial 10.0.404 en el equipo de compilación.' }
    Publish-Qms (Join-Path $qmsRoot 'src/QMSFlowDoc.Web/QMSFlowDoc.Web.csproj') (Join-Path $qmsBuild 'web') (Join-Path $qmsPayload 'app') @(
        '-p:QmsServerRelease=true', '-p:IsTransformWebConfigDisabled=true', '-p:DebugType=none', '-p:DebugSymbols=false')
    Publish-Qms (Join-Path $qmsRoot 'src/QMSFlowDoc.RecoveryTool/QMSFlowDoc.RecoveryTool.csproj') (Join-Path $qmsBuild 'recovery') (Join-Path $qmsPayload 'recovery') @(
        '-p:QmsServerRelease=true', '-p:DebugType=none', '-p:DebugSymbols=false')
    $qmsUnexpected = Get-ChildItem -LiteralPath $qmsPayload -File -Recurse | Where-Object {
        $_.Extension -in @('.db','.key','.pfx','.p12','.pem','.log') -or
        ($_.Name -like 'appsettings*.json' -and $_.Name -ne 'appsettings.json')
    }
    if ($qmsUnexpected) { throw 'El contenido de distribución incluye datos o configuración específicos de un equipo.' }
    [IO.Compression.ZipFile]::CreateFromDirectory($qmsPayload, $qmsZip, [IO.Compression.CompressionLevel]::Optimal, $false)
    Publish-Qms (Join-Path $PSScriptRoot 'QMSFlowDoc.ServerSetup.csproj') (Join-Path $qmsBuild 'setup') (Join-Path $qmsBuild 'package') @(
        "-p:QmsServerPayload=$qmsZip", '-p:PublishSingleFile=true', '-p:EnableCompressionInSingleFile=true',
        '-p:IncludeNativeLibrariesForSelfExtract=true', '-p:DebugType=none', '-p:DebugSymbols=false')
    if ($VerifyLocal) {
        & (Join-Path $PSScriptRoot 'Test-PublishedServer.ps1') -PublishDirectory (Join-Path $qmsPayload 'app') -ScratchDirectory $qmsBuild
    }
    New-Item -ItemType Directory -Path $qmsOutput -Force | Out-Null
    [IO.File]::Copy((Join-Path $qmsBuild 'package/QMSFlowDoc-Setup-win-x64.exe'), $qmsExe, $false)
    $qmsFile = Get-Item -LiteralPath $qmsExe
    $qmsHash = Get-FileHash -LiteralPath $qmsExe -Algorithm SHA256
    [pscustomobject]@{ Archivo = $qmsFile.FullName; Bytes = $qmsFile.Length; SHA256 = $qmsHash.Hash } | Format-List
    Write-Output "Árbol de comprobación: $qmsBuild"
}
finally { Pop-Location }

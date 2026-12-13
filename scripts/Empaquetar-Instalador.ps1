# Genera el instalador de Voca para Windows: artifacts\installer\Voca-Setup-<versión>-x64.exe y SHA256SUMS.txt.
#
#   .\scripts\Empaquetar-Instalador.ps1                       autocontenido (modalidad publicada)
#   .\scripts\Empaquetar-Instalador.ps1 -Runtime FrameworkDependent   solo para evaluación, en artifacts\installer\evaluation
#
# Requiere .NET SDK 10 e Inno Setup 6.7 o posterior ya instalados: no descarga ni instala herramientas.
# Firma solo si están configuradas las variables VOCA_SIGN_* (ver installer\README.md); si no, el instalador
# queda marcado como SIN FIRMA, apto solo para pruebas.
[CmdletBinding()]
param(
    [ValidateSet('SelfContained', 'FrameworkDependent')][string]$Runtime = 'SelfContained',
    [string]$InnoSetup,
    # Uso interno de tests\installer\Probar-Instalador.ps1. Nunca genera el instalador público.
    [switch]$TestVariant,
    [string]$TestRegistryRoot,
    [string]$TestDataRoot,
    [string]$TestVersion,
    [string]$TestName,
    [switch]$TestFailAfterRegistry,
    [switch]$SkipPublish
)
$ErrorActionPreference = 'Stop'
Import-Module (Join-Path (Split-Path -Parent $PSScriptRoot) 'installer\scripts\VocaInstaller.psm1') -Force
$root = Get-VocaRoot
$artifacts = Join-Path $root 'artifacts'
$watch = [Diagnostics.Stopwatch]::StartNew()

# 1. Versiones e identidad, desde sus fuentes.
$version = Get-VocaVersion
$identity = Get-StoreIdentity
$publisher = Get-VocaPublisher
$storeUrl = Get-StoreUrl $identity.ItemId
$chromeZip = Join-Path $artifacts 'chrome\voca-chrome-extension.zip'
$chromeVersion = $null
if (Test-Path -LiteralPath $chromeZip -PathType Leaf) {
    Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
    $zip = [IO.Compression.ZipFile]::OpenRead($chromeZip)
    try {
        $entry = $zip.GetEntry('manifest.json')
        $reader = [IO.StreamReader]::new($entry.Open())
        try { $chromeVersion = ($reader.ReadToEnd() | ConvertFrom-Json).version } finally { $reader.Dispose() }
    } finally { $zip.Dispose() }
    if ($chromeVersion -cne $version) {
        throw "artifacts\chrome\voca-chrome-extension.zip es la versión $chromeVersion y Voca Desktop $version. Ejecutá Empaquetar-Chrome.ps1."
    }
}

# 2. Herramientas ya instaladas.
$sdk = (& dotnet --version 2>$null)
if ($LASTEXITCODE -ne 0 -or $sdk -notmatch '^(\d+)\.' -or [int]$Matches[1] -lt 10) { throw "Se requiere .NET SDK 10 o posterior (encontrado: '$sdk')." }
$inno = Find-InnoSetup $InnoSetup
$signing = Get-SigningConfig

$mode = if ($Runtime -eq 'SelfContained') { 'self-contained' } else { 'framework-dependent' }
$appVersion = $version
if ($TestVariant) {
    if (!$TestRegistryRoot -or $TestRegistryRoot -notmatch '^Software\\VocaInstallerTests\\') { throw 'La variante de prueba necesita -TestRegistryRoot bajo Software\VocaInstallerTests.' }
    if (!$TestDataRoot -or ![IO.Path]::IsPathRooted($TestDataRoot)) { throw 'La variante de prueba necesita -TestDataRoot absoluto.' }
    if ($TestVersion) { $appVersion = $TestVersion }
    $output = Join-Path $artifacts 'installer\test'
    $name = if ($TestName) { $TestName } else { "Voca-Setup-$appVersion-x64-PRUEBA" }
} elseif ($TestVersion -or $TestRegistryRoot -or $TestDataRoot -or $TestFailAfterRegistry -or $TestName) {
    throw 'Los parámetros de prueba requieren -TestVariant.'
} elseif ($mode -eq 'self-contained') {
    $output = Join-Path $artifacts 'installer'
    $name = "Voca-Setup-$version-x64"
} else {
    $output = Join-Path $artifacts 'installer\evaluation\framework-dependent'
    $name = "Voca-Setup-$version-x64"
}

# 3. Publicación de Voca Desktop. Sin trimming ni archivo único: WPF no admite trimming de forma segura.
$payload = Join-Path $artifacts "installer\payload\$mode"
if (!$SkipPublish) {
    if (Test-Path -LiteralPath $payload) { Remove-Item -LiteralPath $payload -Recurse -Force }
    $selfContained = if ($mode -eq 'self-contained') { 'true' } else { 'false' }
    & dotnet publish (Join-Path $root 'desktop\Voca.Desktop.csproj') -c Release -r win-x64 --self-contained $selfContained `
        -p:PublishTrimmed=false -p:PublishSingleFile=false -p:PublishReadyToRun=false `
        '-p:SatelliteResourceLanguages=en%3Bes' -p:DebugType=none -p:DebugSymbols=false `
        -p:ContinuousIntegrationBuild=true -p:Deterministic=true -p:NuGetAudit=false -o $payload --nologo -v quiet
    if ($LASTEXITCODE -ne 0) { throw 'Falló la publicación de Voca Desktop.' }
} elseif (!(Test-Path -LiteralPath $payload)) { throw "No existe $payload." }
$content = Test-Payload $payload $version $mode

# 4. Firma de los ejecutables propios (solo con configuración de firma).
if ($signing) {
    foreach ($own in 'Voca.exe', 'Voca.dll') { Invoke-Sign $signing (Join-Path $payload $own) }
}

# 5. Compilación del instalador.
[void][IO.Directory]::CreateDirectory($output)
$installer = Join-Path $output "$name.exe"
if (Test-Path -LiteralPath $installer) { Remove-Item -LiteralPath $installer -Force }
# Fecha de los archivos dentro del instalador: la del último commit, en UTC. Sin Git, una fecha fija.
$stamp = (& git -C $root log -1 --format=%ct 2>$null)
$stamp = if ($LASTEXITCODE -eq 0 -and $stamp -match '^\d+$') { [DateTimeOffset]::FromUnixTimeSeconds([long]$stamp).UtcDateTime } else { [datetime]'2000-01-01' }
$defines = @(
    "/DBuildDate=$($stamp.ToString('yyyy-MM-dd'))", "/DBuildTime=$($stamp.ToString('HH:mm:ss'))",
    "/DAppVersion=$appVersion", "/DExtensionId=$($identity.ItemId)", "/DPayloadDir=$payload", "/DPublisher=$publisher",
    "/DRuntimeMode=$mode", "/DRuntimeVersion=$($content.Runtime)", "/DStoreUrl=$storeUrl", "/DOutputDir=$output",
    "/DOutputName=$name"
)
if ($TestVariant) {
    $defines += '/DTestVariant=1', "/DTestRegistryRoot=$TestRegistryRoot", "/DTestDataRoot=$TestDataRoot"
    if ($TestFailAfterRegistry) { $defines += '/DTestFailAfterRegistry=1' }
}
if ($signing) {
    $q = { param($value) '$q' + $value + '$q' }
    $command = (& $q $signing.SignTool) + ' ' + (($signing.Arguments | ForEach-Object { if ($_ -match '\s') { & $q $_ } else { $_ } }) -join ' ') + ' $f'
    $defines += "/SVocaSign=$command", '/DSignToolName=VocaSign'
}
& $inno.Path /Q @defines (Join-Path $root 'installer\Voca.iss')
if ($LASTEXITCODE -ne 0) { throw "Inno Setup no pudo compilar el instalador (código $LASTEXITCODE)." }

# 6. Verificación del resultado.
if (!(Test-Path -LiteralPath $installer -PathType Leaf)) { throw "No se generó $installer." }
$file = Get-Item -LiteralPath $installer
$declared = "$($file.VersionInfo.ProductVersion)".Trim([char]0, ' ')
if ($declared -cne $appVersion) { throw "El instalador declara la versión '$declared'." }
$signature = Get-AuthenticodeSignature -LiteralPath $installer
if ($signing) { Assert-Signed $installer; $signed = 'firmado' }
elseif ($signature.Status -ne 'NotSigned') { throw "Estado de firma inesperado: $($signature.Status)." }
else { $signed = 'SIN FIRMA (solo pruebas: Windows SmartScreen va a advertir al ejecutarlo)' }
$hash = (Get-FileHash -LiteralPath $installer -Algorithm SHA256).Hash.ToLowerInvariant()
$utf8 = [Text.UTF8Encoding]::new($false)
[IO.File]::WriteAllText((Join-Path $output 'SHA256SUMS.txt'), "$hash  $name.exe`n", $utf8)
$installedSize = ($content.Files | Measure-Object Size -Sum).Sum
$info = [ordered]@{
    product = 'Voca'
    version = $appVersion
    installer = "$name.exe"
    size = $file.Length
    sha256 = $hash
    signed = [bool]$signing
    runtime = [ordered]@{ mode = $mode; windowsDesktop = $content.Runtime }
    extension = [ordered]@{ itemId = $identity.ItemId; allowedOrigin = $identity.Origin; storeUrl = $(if ($storeUrl) { $storeUrl } else { $null }) }
    publisher = $publisher
    testVariant = [bool]$TestVariant
    tools = [ordered]@{ dotnetSdk = $sdk; innoSetup = $inno.Version }
    payload = [ordered]@{ files = $content.Files.Count; bytes = $installedSize; list = $content.Files }
}
[IO.File]::WriteAllText((Join-Path $output "$name.json"), ($info | ConvertTo-Json -Depth 6), $utf8)

$mb = { param($bytes) '{0:N1} MB' -f ($bytes / 1MB) }
Write-Host ''
Write-Host "Voca $appVersion$(if ($TestVariant) { ' · VARIANTE DE PRUEBA, no distribuir' })"
Write-Host "  Instalador     $installer"
Write-Host "  Tamaño         $(& $mb $file.Length) ($($file.Length) bytes)"
Write-Host "  SHA-256        $hash"
Write-Host "  .NET           $mode, Microsoft.WindowsDesktop.App $($content.Runtime)"
Write-Host "  Instalado      $(& $mb $installedSize) en $($content.Files.Count) archivos"
Write-Host "  Extensión      $($identity.Origin)$(if ($storeUrl) { " · $storeUrl" } else { ' · ficha pública pendiente' })"
Write-Host "  Firma          $signed"
Write-Host "  Validaciones   versión de Desktop y extensión$(if ($chromeVersion) { ' y ZIP de Chrome' }), identidad de tienda, contenido sin secretos ni ID de desarrollo, versión del instalador"
Write-Host "  Herramientas   .NET SDK $sdk · Inno Setup $($inno.Version) · $([math]::Round($watch.Elapsed.TotalSeconds)) s"
[pscustomobject]@{ Path = $installer; Size = $file.Length; Sha256 = $hash; Runtime = $mode; Signed = [bool]$signing; Version = $appVersion }

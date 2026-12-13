# Funciones compartidas por scripts\Empaquetar-Instalador.ps1 y las pruebas del instalador.
# No descargan ni instalan nada: solo detectan herramientas ya presentes y leen las fuentes del repositorio.
Set-StrictMode -Version 3.0

$script:Root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$script:DevelopmentId = 'jpopblnfnakijaigpjeleoibppebpegi'

function Get-VocaRoot { $script:Root }

# Siempre UTF-8: Windows PowerShell 5.1 lee los archivos sin BOM como ANSI.
function Read-Text([string]$Path) { [IO.File]::ReadAllText($Path, [Text.Encoding]::UTF8) }

# Versión del producto: única fuente en desktop\Voca.Desktop.csproj. La extensión tiene que coincidir.
function Get-VocaVersion {
    [xml]$project = Read-Text (Join-Path $script:Root 'desktop\Voca.Desktop.csproj')
    $version = @($project.Project.PropertyGroup | ForEach-Object { $_.Version } | Where-Object { $_ })[0]
    if ($version -notmatch '^\d+\.\d+\.\d+$') { throw "Versión de Voca Desktop inválida: '$version'." }
    $manifest = Read-Text (Join-Path $script:Root 'browser\manifest.json') | ConvertFrom-Json
    if ($manifest.version -cne $version) {
        throw "La extensión ($($manifest.version)) y Voca Desktop ($version) tienen versiones distintas."
    }
    $version
}

# Chromium usa los primeros 128 bits de SHA-256 de la clave pública DER, con los dígitos hexadecimales
# convertidos a las letras a-p. Mismo cálculo que scripts\Registrar-Voca.ps1 (se verifica en las pruebas).
function Get-ExtensionId([string]$PublicKey) {
    if ([string]::IsNullOrWhiteSpace($PublicKey)) { throw 'Falta la clave pública de la extensión.' }
    $sha = [Security.Cryptography.SHA256]::Create()
    try { $digest = $sha.ComputeHash([Convert]::FromBase64String($PublicKey)) } finally { $sha.Dispose() }
    $alphabet = 'abcdefghijklmnop'
    -join $(foreach ($b in $digest[0..15]) { $alphabet[$b -shr 4]; $alphabet[$b -band 15] })
}

# Identidad oficial de Chrome Web Store, verificada contra su clave pública y distinta de la de desarrollo.
function Get-StoreIdentity {
    $store = Read-Text (Join-Path $script:Root 'scripts\chrome-web-store.json') | ConvertFrom-Json
    $id = Get-ExtensionId $store.publicKey
    if ($id -cne $store.itemId) { throw 'La clave pública de scripts\chrome-web-store.json no corresponde a su Item ID.' }
    $local = Read-Text (Join-Path $script:Root 'browser\manifest.json') | ConvertFrom-Json
    $developmentId = Get-ExtensionId $local.key
    if ($developmentId -cne $script:DevelopmentId) { throw 'La clave de desarrollo cambió: revisar las pruebas.' }
    if ($id -ceq $developmentId) { throw 'El ID de tienda coincide con el de desarrollo.' }
    [pscustomobject]@{ ItemId = $id; Origin = "chrome-extension://$id/"; DevelopmentId = $developmentId }
}

# Responsable verificado (web\src\config\legal.ts). Sin un nombre confirmado no se compila: no se inventa.
function Get-VocaPublisher {
    $legal = Read-Text (Join-Path $script:Root 'web\src\config\legal.ts')
    $match = [regex]::Match($legal, "operator[^=]*=\s*\{\s*name:\s*'([^']+)'")
    if (!$match.Success) { throw 'web\src\config\legal.ts no tiene un responsable confirmado (operator.name).' }
    $match.Groups[1].Value
}

# Enlace público de la extensión (web\src\config\distribution.ts). null mientras no exista la ficha.
# Solo se acepta la ficha de Chrome Web Store con el Item ID oficial.
function Get-StoreUrl([string]$ItemId) {
    $distribution = Read-Text (Join-Path $script:Root 'web\src\config\distribution.ts')
    $match = [regex]::Match($distribution, "chromeWebStore:\s*\{\s*url:\s*(null|'([^']*)')")
    if (!$match.Success) { throw 'No se encontró extension.chromeWebStore.url en distribution.ts.' }
    if ($match.Groups[1].Value -eq 'null') { return '' }
    $url = $match.Groups[2].Value
    if ($url -notmatch "^https://chromewebstore\.google\.com/detail/[^/?#]+/$ItemId$") {
        throw "El enlace de Chrome Web Store no corresponde al Item ID oficial: $url"
    }
    $url
}

# Inno Setup 6.7 o posterior, ya instalado. No se descarga ni se instala nada.
function Find-InnoSetup([string]$Path) {
    $candidates = @()
    if ($Path) { $candidates += $Path }
    if ($env:VOCA_ISCC) { $candidates += $env:VOCA_ISCC }
    $keys = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\Inno Setup 6_is1',
        'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Inno Setup 6_is1',
        'HKLM:\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\Inno Setup 6_is1'
    $version = $null
    foreach ($key in $keys) {
        $entry = Get-ItemProperty -LiteralPath $key -ErrorAction SilentlyContinue
        if ($entry -and $entry.InstallLocation) {
            $candidates += Join-Path $entry.InstallLocation 'ISCC.exe'
            if (!$version) { $version = $entry.DisplayVersion }
        }
    }
    $candidates += "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe", "$env:ProgramFiles\Inno Setup 6\ISCC.exe",
        "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe"
    $iscc = $candidates | Where-Object { $_ -and (Test-Path -LiteralPath $_ -PathType Leaf) } | Select-Object -First 1
    if (!$iscc) {
        throw 'No se encontró Inno Setup 6.7 o posterior. Instalalo desde https://jrsoftware.org/isdl.php o indicá ISCC.exe con -InnoSetup o VOCA_ISCC.'
    }
    # Voca.iss vuelve a exigir 6.7.0 con #if Ver: si la versión del registro no está, decide el compilador.
    if ($version -and [version]$version -lt [version]'6.7.0') { throw "Inno Setup $version es anterior a 6.7.0." }
    [pscustomobject]@{ Path = (Resolve-Path -LiteralPath $iscc).Path; Version = $version }
}

function Find-SignTool {
    if ($env:VOCA_SIGNTOOL) {
        if (!(Test-Path -LiteralPath $env:VOCA_SIGNTOOL -PathType Leaf)) { throw "VOCA_SIGNTOOL no existe: $env:VOCA_SIGNTOOL" }
        return $env:VOCA_SIGNTOOL
    }
    $kits = Join-Path ${env:ProgramFiles(x86)} 'Windows Kits\10\bin'
    Get-ChildItem -LiteralPath $kits -Directory -ErrorAction SilentlyContinue |
        Where-Object { $_.Name -match '^\d+\.\d+\.\d+\.\d+$' } | Sort-Object { [version]$_.Name } -Descending |
        ForEach-Object { Join-Path $_.FullName 'x64\signtool.exe' } |
        Where-Object { Test-Path -LiteralPath $_ -PathType Leaf } | Select-Object -First 1
}

# Configuración de firma Authenticode desde variables de entorno. Nada se guarda en el repositorio.
#   VOCA_SIGN_TIMESTAMP_URL  sello de tiempo RFC 3161 (obligatorio para firmar).
#   VOCA_SIGN_CERT_SHA1      huella de un certificado del almacén del usuario (la clave puede estar en un token).
#   VOCA_SIGN_DLIB + VOCA_SIGN_DLIB_METADATA  alternativa para un servicio de firma en la nube (signtool /dlib).
function Get-SigningConfig {
    $thumbprint = $env:VOCA_SIGN_CERT_SHA1
    $dlib = $env:VOCA_SIGN_DLIB
    if (!$thumbprint -and !$dlib) { return $null }
    if (!$env:VOCA_SIGN_TIMESTAMP_URL -or $env:VOCA_SIGN_TIMESTAMP_URL -notmatch '^https?://') {
        throw 'Para firmar hace falta VOCA_SIGN_TIMESTAMP_URL con el servicio de sello de tiempo.'
    }
    $signtool = Find-SignTool
    if (!$signtool) { throw 'No se encontró signtool.exe (Windows SDK). Indicá la ruta con VOCA_SIGNTOOL.' }
    $arguments = @('sign', '/fd', 'sha256', '/tr', $env:VOCA_SIGN_TIMESTAMP_URL, '/td', 'sha256', '/d', 'Voca')
    if ($thumbprint) {
        if ($thumbprint -notmatch '^[0-9A-Fa-f]{40}$') { throw 'VOCA_SIGN_CERT_SHA1 debe ser una huella SHA-1 de 40 dígitos.' }
        $arguments += '/sha1', $thumbprint
    } else {
        if (!(Test-Path -LiteralPath $dlib -PathType Leaf) -or !$env:VOCA_SIGN_DLIB_METADATA -or
            !(Test-Path -LiteralPath $env:VOCA_SIGN_DLIB_METADATA -PathType Leaf)) {
            throw 'VOCA_SIGN_DLIB y VOCA_SIGN_DLIB_METADATA deben apuntar a archivos existentes.'
        }
        $arguments += '/dlib', $dlib, '/dmdf', $env:VOCA_SIGN_DLIB_METADATA
    }
    [pscustomobject]@{ SignTool = $signtool; Arguments = $arguments }
}

function Invoke-Sign($Config, [string]$File) {
    & $Config.SignTool @($Config.Arguments + $File)
    if ($LASTEXITCODE -ne 0) { throw "signtool no pudo firmar $File." }
    Assert-Signed $File
}

function Assert-Signed([string]$File) {
    $signature = Get-AuthenticodeSignature -LiteralPath $File
    if ($signature.Status -ne 'Valid') { throw "Firma inválida en ${File}: $($signature.Status) $($signature.StatusMessage)" }
    if ($null -eq $signature.TimeStamperCertificate) { throw "La firma de $File no tiene sello de tiempo." }
}

# Contenido que nunca puede viajar en el instalador.
$script:ForbiddenNames = '*.pdb', '*.pfx', '*.p12', '*.pem', '*.key', '*.snk', '*.cer', '*.env', '.env', '*.user',
    'appsettings.*.json', 'account.bin', 'privacy.json', 'privacy.invalid.json', 'appearance.json', 'window.txt',
    'ar.voca.desktop*.json', '*.lrc', '*.offset', '*.log', 'secrets.json', '*.publishsettings'
$script:SecretPatterns = '-----BEGIN [A-Z ]*PRIVATE KEY-----', 'AccountKey=', 'SharedAccessSignature=',
    'client_secret', 'refresh_token"\s*:\s*"[A-Za-z0-9]', 'ghp_[A-Za-z0-9]{20,}', 'AKIA[0-9A-Z]{16}', 'xox[baprs]-'

# Valida la publicación que va dentro del instalador. Devuelve la lista de archivos con su SHA-256.
function Test-Payload([string]$Payload, [string]$Version, [string]$RuntimeMode) {
    $exe = Join-Path $Payload 'Voca.exe'
    $dll = Join-Path $Payload 'Voca.dll'
    foreach ($required in $exe, $dll, (Join-Path $Payload 'appsettings.json'), (Join-Path $Payload 'Voca.runtimeconfig.json')) {
        if (!(Test-Path -LiteralPath $required -PathType Leaf)) { throw "Falta $required en la publicación." }
    }
    $product = (Get-Item -LiteralPath $dll).VersionInfo.ProductVersion -replace '\+.*$', ''
    if ($product -cne $Version) { throw "Voca.dll es la versión '$product' y se esperaba $Version." }
    $expected = Read-Text (Join-Path $script:Root 'desktop\appsettings.json')
    $actual = Read-Text (Join-Path $Payload 'appsettings.json')
    if ($expected -cne $actual) { throw 'appsettings.json de la publicación no coincide con desktop\appsettings.json.' }
    $config = Read-Text (Join-Path $Payload 'Voca.runtimeconfig.json') | ConvertFrom-Json
    $included = $config.runtimeOptions.PSObject.Properties.Name -contains 'includedFrameworks'
    if (($RuntimeMode -eq 'self-contained') -ne $included) { throw "La publicación no es $RuntimeMode." }
    $runtime = if ($included) {
        ($config.runtimeOptions.includedFrameworks | Where-Object name -eq 'Microsoft.WindowsDesktop.App').version
    } else {
        ($config.runtimeOptions.frameworks | Where-Object name -eq 'Microsoft.WindowsDesktop.App').version
    }
    if ($runtime -notmatch '^10\.') { throw "La publicación no usa .NET 10 Desktop Runtime ($runtime)." }

    $files = Get-ChildItem -LiteralPath $Payload -Recurse -File -Force
    foreach ($file in $files) {
        foreach ($pattern in $script:ForbiddenNames) {
            if ($file.Name -like $pattern) { throw "Archivo no permitido en la publicación: $($file.FullName)" }
        }
        if ($file.Attributes -band [IO.FileAttributes]::ReparsePoint) { throw "Enlace no permitido: $($file.FullName)" }
    }
    # Textos propios: ni la identidad de desarrollo ni indicios de secretos. Los binarios del runtime de
    # Microsoft se excluyen de la búsqueda de patrones de texto (contienen cadenas de ejemplo de sus API).
    $own = $files | Where-Object { $_.Name -like 'Voca*' -or $_.Extension -in '.json', '.config', '.txt', '.xml' }
    foreach ($file in $own) {
        $text = [Text.Encoding]::UTF8.GetString([IO.File]::ReadAllBytes($file.FullName))
        if ($text.Contains($script:DevelopmentId)) { throw "La publicación contiene el ID de desarrollo: $($file.FullName)" }
        foreach ($pattern in $script:SecretPatterns) {
            if ($text -match $pattern) { throw "Posible secreto ($pattern) en $($file.FullName)" }
        }
    }
    [pscustomobject]@{
        Runtime = $runtime
        Files = @($files | Sort-Object FullName | ForEach-Object {
            [pscustomobject]@{
                Path = $_.FullName.Substring($Payload.Length).TrimStart('\')
                Size = $_.Length
                Sha256 = (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
            }
        })
    }
}

Export-ModuleMember -Function Get-VocaRoot, Get-VocaVersion, Get-ExtensionId, Get-StoreIdentity, Get-VocaPublisher,
    Get-StoreUrl, Find-InnoSetup, Find-SignTool, Get-SigningConfig, Invoke-Sign, Assert-Signed, Test-Payload

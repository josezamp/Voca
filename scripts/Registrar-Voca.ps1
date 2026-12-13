[CmdletBinding(SupportsShouldProcess)]
param(
    [ValidateSet('Chrome','Edge','Ambos')][string]$Browser = 'Ambos',
    [switch]$ChromeWebStore
)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$exe = Join-Path $root 'artifacts\desktop\Voca.exe'
if (!(Test-Path -LiteralPath $exe -PathType Leaf)) { throw 'Falta artifacts\desktop\Voca.exe. Prepará o extraé el paquete de escritorio.' }

if ($ChromeWebStore) {
    if ($PSBoundParameters.ContainsKey('Browser') -and $Browser -ne 'Chrome') {
        throw 'El registro de Chrome Web Store solo admite -Browser Chrome.'
    }
    $Browser = 'Chrome'
    $store = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'chrome-web-store.json') -Raw | ConvertFrom-Json
    $key = $store.publicKey
    # Edge puede seguir usando el manifiesto local aunque se registre la tienda en Chrome.
    $manifest = Join-Path $root 'artifacts\desktop\ar.voca.desktop.chrome-store.json'
} else {
    $extension = Join-Path $root 'artifacts\extension\manifest.json'
    if (!(Test-Path -LiteralPath $extension -PathType Leaf)) { throw 'Falta la extensión local. Ejecutá Preparar-Voca.ps1.' }
    $key = (Get-Content -LiteralPath $extension -Raw | ConvertFrom-Json).key
    $manifest = Join-Path $root 'artifacts\desktop\ar.voca.desktop.json'
}

# Chromium usa los primeros 128 bits de SHA-256 de la clave pública DER.
if ([string]::IsNullOrWhiteSpace($key)) { throw 'Falta la clave pública de la extensión.' }
$sha = [System.Security.Cryptography.SHA256]::Create()
try { $digest = $sha.ComputeHash([Convert]::FromBase64String($key)) } finally { $sha.Dispose() }
$alphabet = 'abcdefghijklmnop'
$id = -join $(foreach ($b in $digest[0..15]) { $alphabet[$b -shr 4]; $alphabet[$b -band 15] })
if ($ChromeWebStore -and $id -cne $store.itemId) {
    throw 'La clave pública no corresponde al Item ID de Chrome Web Store.'
}
$config = [ordered]@{ name = 'ar.voca.desktop'; description = 'Voca Desktop'; path = $exe; type = 'stdio'; allowed_origins = @("chrome-extension://$id/") }
if ($PSCmdlet.ShouldProcess($manifest, "Guardar manifiesto nativo para $id")) {
    [IO.File]::WriteAllText($manifest, ($config | ConvertTo-Json), [Text.UTF8Encoding]::new($false))
} elseif (!$WhatIfPreference) {
    return
}
$vendors = @()
if ($Browser -ne 'Edge') { $vendors += 'Google\Chrome' }
if ($Browser -ne 'Chrome') { $vendors += 'Microsoft\Edge' }
foreach ($vendor in $vendors) {
    $registryPath = "HKCU:\Software\$vendor\NativeMessagingHosts\ar.voca.desktop"
    if ($PSCmdlet.ShouldProcess($registryPath, 'Registrar Voca para el usuario actual')) {
        New-Item -Path $registryPath -Force | Out-Null
        Set-Item -LiteralPath $registryPath -Value $manifest
    }
}
if ($ChromeWebStore) {
    Write-Output "Chrome Web Store: $id"
} else {
    Write-Output "Carpeta para Cargar descomprimida: $root\artifacts\extension"
}

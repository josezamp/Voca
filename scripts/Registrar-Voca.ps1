[CmdletBinding(SupportsShouldProcess)]
param([ValidateSet('Chrome','Edge','Ambos')][string]$Browser = 'Ambos')
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$exe = Join-Path $root 'artifacts\desktop\Voca.exe'
$extension = Join-Path $root 'artifacts\extension\manifest.json'
if (!(Test-Path -LiteralPath $exe) -or !(Test-Path -LiteralPath $extension)) { throw 'Primero ejecutá Preparar-Voca.ps1 o extraé el paquete compilado completo.' }

# Chromium derives the unpacked extension ID from its public manifest key.
$key = (Get-Content -LiteralPath $extension -Raw | ConvertFrom-Json).key
$sha = [System.Security.Cryptography.SHA256]::Create()
try { $digest = $sha.ComputeHash([Convert]::FromBase64String($key)) } finally { $sha.Dispose() }
$alphabet = 'abcdefghijklmnop'
$id = -join $(foreach ($b in $digest[0..15]) { $alphabet[$b -shr 4]; $alphabet[$b -band 15] })
$manifest = Join-Path $root 'artifacts\desktop\ar.voca.desktop.json'
$config = [ordered]@{ name = 'ar.voca.desktop'; description = 'Voca Desktop'; path = $exe; type = 'stdio'; allowed_origins = @("chrome-extension://$id/") }
if ($PSCmdlet.ShouldProcess($manifest, 'Guardar manifiesto nativo')) {
    [IO.File]::WriteAllText($manifest, ($config | ConvertTo-Json), [Text.UTF8Encoding]::new($false))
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
Write-Output "Carpeta para Cargar descomprimida: $root\artifacts\extension"

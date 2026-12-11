[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
node (Join-Path $root 'browser\build.mjs')
if ($LASTEXITCODE -ne 0) { throw 'No se pudo preparar la extensión. Se requiere Node.js 24 o posterior.' }
dotnet publish (Join-Path $root 'desktop\Voca.Desktop.csproj') -c Release -r win-x64 --self-contained false -p:NuGetAudit=false -o (Join-Path $root 'artifacts\desktop')
if ($LASTEXITCODE -ne 0) { throw 'Falló la publicación del escritorio.' }
Write-Output "Extensión y escritorio listos en $root\artifacts."

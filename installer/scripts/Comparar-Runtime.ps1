# Compara las dos modalidades de distribución de .NET 10 para el instalador de Voca:
# autocontenida (self-contained) y dependiente del runtime (framework-dependent).
#
#   .\installer\scripts\Comparar-Runtime.ps1
#
# Genera las dos publicaciones y sus instaladores de prueba (variante aislada, como Probar-Instalador.ps1),
# instala cada uno en %TEMP% en modo silencioso, mide tamaños, tiempo de instalación y tiempo hasta que Voca
# muestra su ventana, y desinstala. No toca las claves reales de Chrome y Edge ni %LOCALAPPDATA%\Voca.
# La modalidad dependiente necesita .NET Desktop Runtime 10 x64 instalado en el equipo para medir el inicio.
[CmdletBinding()]
param([int]$Runs = 5)
$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$build = Join-Path $repo 'scripts\Empaquetar-Instalador.ps1'
$run = [Guid]::NewGuid().ToString('N').Substring(0, 12)
$regRoot = "Software\VocaInstallerTests\$run"
$base = Join-Path ([IO.Path]::GetTempPath()) "VocaRuntime-$run"
$data = Join-Path $base 'datos'
[void][IO.Directory]::CreateDirectory($data)

function Measure-Start([string]$Exe) {
    $times = foreach ($i in 1..$Runs) {
        $lyrics = Join-Path $base "inicio-$i"
        [void][IO.Directory]::CreateDirectory($lyrics)
        # Elección ya hecha y todo desactivado: mide el arranque sin el asistente y sin red.
        [IO.File]::WriteAllText((Join-Path $lyrics 'privacy.json'), '{"version":1,"origin":"new","vocaCloud":false,"autoSearch":false,"lrclib":false,"confirmedAtUtc":"2026-12-13T00:00:00Z","disclosure":2}')
        $info = [Diagnostics.ProcessStartInfo]::new($Exe)
        $info.UseShellExecute = $false
        $info.RedirectStandardInput = $true
        $info.EnvironmentVariables['VOCA_LYRICS_DIRECTORY'] = $lyrics
        $info.EnvironmentVariables['VOCA_CLOUD'] = 'off'
        $watch = [Diagnostics.Stopwatch]::StartNew()
        $process = [Diagnostics.Process]::Start($info)
        while ($process.MainWindowHandle -eq [IntPtr]::Zero -and $watch.Elapsed.TotalSeconds -lt 30) {
            Start-Sleep -Milliseconds 10; $process.Refresh()
            if ($process.HasExited) { throw "Voca terminó al iniciar desde $Exe." }
        }
        $elapsed = $watch.Elapsed.TotalMilliseconds
        & taskkill.exe /PID $process.Id | Out-Null
        [void]$process.WaitForExit(10000)
        $elapsed
    }
    $sorted = @($times | Sort-Object)
    [pscustomobject]@{ First = [math]::Round($times[0]); Median = [math]::Round($sorted[[int][math]::Floor($sorted.Count / 2)]) }
}

$rows = @()
try {
    foreach ($mode in 'SelfContained', 'FrameworkDependent') {
        $public = & $build -Runtime $mode 6>$null
        $test = & $build -Runtime $mode -SkipPublish -TestVariant -TestRegistryRoot $regRoot -TestDataRoot $data -TestName "Voca-Runtime-$mode" 6>$null
        $dir = Join-Path $base "instalado-$mode"
        $watch = [Diagnostics.Stopwatch]::StartNew()
        $setup = Start-Process -FilePath $test.Path -ArgumentList '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', "/DIR=`"$dir`"" -PassThru -Wait
        $install = $watch.Elapsed.TotalSeconds
        if ($setup.ExitCode -ne 0) { throw "La instalación $mode terminó con código $($setup.ExitCode)." }
        $files = Get-ChildItem -LiteralPath $dir -Recurse -File
        $start = Measure-Start (Join-Path $dir 'Voca.exe')
        Start-Process -FilePath (Join-Path $dir 'unins000.exe') -ArgumentList '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART' -Wait
        $watch = [Diagnostics.Stopwatch]::StartNew()
        while ((Test-Path -LiteralPath (Join-Path $dir 'unins000.exe')) -and $watch.Elapsed.TotalSeconds -lt 60) { Start-Sleep -Milliseconds 200 }
        $rows += [pscustomobject]@{
            Modalidad = $(if ($mode -eq 'SelfContained') { 'Autocontenida' } else { 'Dependiente del runtime' })
            'Instalador (MB)' = [math]::Round($public.Size / 1MB, 1)
            'Instalado (MB)' = [math]::Round(($files | Measure-Object Length -Sum).Sum / 1MB, 1)
            Archivos = $files.Count
            'Instalación (s)' = [math]::Round($install, 1)
            'Inicio, 1.ª vez (ms)' = $start.First
            'Inicio, mediana (ms)' = $start.Median
            'SHA-256' = $public.Sha256
        }
    }
} finally {
    [Microsoft.Win32.Registry]::CurrentUser.DeleteSubKeyTree($regRoot, $false)
    [Microsoft.Win32.Registry]::CurrentUser.DeleteSubKeyTree('Software\Microsoft\Windows\CurrentVersion\Uninstall\{92D7E71A-6071-4F1D-A0E7-39B719A381F3}_is1', $false)
    $parent = [Microsoft.Win32.Registry]::CurrentUser.OpenSubKey('Software\VocaInstallerTests')
    if ($parent) { $empty = $parent.SubKeyCount -eq 0; $parent.Dispose(); if ($empty) { [Microsoft.Win32.Registry]::CurrentUser.DeleteSubKey('Software\VocaInstallerTests', $false) } }
    Remove-Item -LiteralPath $base -Recurse -Force -ErrorAction SilentlyContinue
}
$rows | Format-Table -AutoSize | Out-String -Width 200
$rows

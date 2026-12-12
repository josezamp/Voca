# Windows PowerShell on an interactive Windows desktop, after Preparar-Voca.ps1.
[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
$root = Split-Path -Parent $PSScriptRoot
$fixture = Join-Path ([IO.Path]::GetTempPath()) ('VocaWindow-' + [Guid]::NewGuid().ToString('N'))
[void][IO.Directory]::CreateDirectory($fixture)
$first = 'aaaaaaaaaaa'
$second = 'bbbbbbbbbbb'
$lyricsPath = Join-Path $fixture "$first.lrc"
[IO.File]::WriteAllText($lyricsPath, "[00:00.00]Uno`n[00:01.00]Dos`n[00:02.00]Tres")
$info = New-Object Diagnostics.ProcessStartInfo
$info.FileName = Join-Path $root 'artifacts\desktop\Voca.exe'
$info.UseShellExecute = $false
$info.RedirectStandardInput = $true
$info.CreateNoWindow = $true
$info.EnvironmentVariables['VOCA_LYRICS_DIRECTORY'] = $fixture
# La prueba usa temas inventados: no deben llegar al catálogo real de Voca Cloud.
$info.EnvironmentVariables['VOCA_CLOUD'] = 'off'
$process = $null

function Send-Frame($state, $id, $position) {
    $data = @{version=1;source='youtube-music';state=$state;id=$id;title=$id;artist='Voca';positionMs=$position;rate=1}
    $bytes = [Text.Encoding]::UTF8.GetBytes(($data | ConvertTo-Json -Compress))
    $header = [BitConverter]::GetBytes([int]$bytes.Length)
    $stream = $process.StandardInput.BaseStream
    $stream.Write($header, 0, 4)
    $stream.Write($bytes, 0, $bytes.Length)
    $stream.Flush()
}

function Assert-Visible($id, $expected) {
    $condition = New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::AutomationIdProperty, $id)
    $watch = [Diagnostics.Stopwatch]::StartNew()
    $value = $null
    do {
        $control = $window.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $condition)
        if ($null -ne $control) { $value = $control.Current.Name }
        if ($value -eq $expected) { return }
        Start-Sleep -Milliseconds 50
    } while ($watch.Elapsed.TotalSeconds -lt 4)
    throw "Esperaba '$expected' en $id y vi '$value'."
}

try {
    $process = [Diagnostics.Process]::Start($info)
    $watch = [Diagnostics.Stopwatch]::StartNew()
    do {
        $process.Refresh()
        if ($process.HasExited) { throw 'El host se cerro al iniciar.' }
        $handle = $process.MainWindowHandle
        if ($handle -ne [IntPtr]::Zero) { break }
        Start-Sleep -Milliseconds 50
    } while ($watch.Elapsed.TotalSeconds -lt 10)
    if ($handle -eq [IntPtr]::Zero) { throw 'No se encontro el HWND de Voca.' }
    $window = [System.Windows.Automation.AutomationElement]::FromHandle($handle)
    Send-Frame 'paused' $first 0
    Assert-Visible 'Current' 'Uno'
    Assert-Visible 'NextLine' 'Dos'
    Start-Sleep -Milliseconds 1100
    Assert-Visible 'Current' 'Uno'
    Send-Frame 'playing' $first 900
    Assert-Visible 'Current' 'Dos'
    Send-Frame 'paused' $first 2200
    Assert-Visible 'Current' 'Tres'
    Send-Frame 'paused' $first 0
    Assert-Visible 'Current' 'Uno'
    Send-Frame 'paused' $second 0
    Assert-Visible 'Track' "$second · Voca"
    Assert-Visible 'Current' 'Buscá una letra o vinculá un .lrc'
    Send-Frame 'paused' $first 1000
    Assert-Visible 'Current' 'Dos'
    $process.StandardInput.Close()
    if (!$process.WaitForExit(4000) -or $process.ExitCode -ne 0) { throw 'El host no termino correctamente al cerrar el canal.' }
    Write-Output 'OK ventana WPF, mensajes nativos, pausa, avance, saltos y cambio de tema.'
}
finally {
    if ($null -ne $process) {
        if (!$process.HasExited) { $process.Kill(); $process.WaitForExit() }
        $process.Dispose()
    }
    if ([IO.File]::Exists($lyricsPath)) { [IO.File]::Delete($lyricsPath) }
    [IO.File]::Delete((Join-Path $fixture 'window.txt'))
    [IO.Directory]::Delete($fixture)
}

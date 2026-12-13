# Pruebas de instalación, actualización y desinstalación del instalador de Voca, en un entorno aislado.
#
#   .\tests\installer\Probar-Instalador.ps1
#
# Compila la variante de prueba de installer\Voca.iss con el mismo código y la misma publicación que el
# instalador público, pero con otro AppId, otra raíz del registro (HKCU\Software\VocaInstallerTests\<id>) y otra
# carpeta de datos, todo en %TEMP%. No toca las claves reales de Chrome y Edge, ni %LOCALAPPDATA%\Voca, ni la
# entrada de Voca en Aplicaciones instaladas: lo comprueba al principio y al final. Durante la ejecución aparece
# por unos segundos «Voca (prueba del instalador)» en Aplicaciones instaladas; la prueba la desinstala.
# Ejecutar sin permisos de administrador, después de .\scripts\Empaquetar-Instalador.ps1.
[CmdletBinding()]
param([switch]$KeepFiles)
$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
Import-Module (Join-Path $repo 'installer\scripts\VocaInstaller.psm1') -Force
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes

$version = Get-VocaVersion
$identity = Get-StoreIdentity
$run = [Guid]::NewGuid().ToString('N').Substring(0, 12)
$regRoot = "Software\VocaInstallerTests\$run"
$base = Join-Path ([IO.Path]::GetTempPath()) "VocaInstallerTests-$run"
$data = Join-Path $base 'Datos de Voca'
$dir = Join-Path $base 'Programas con espacios\Voca ñandú 音楽 (prueba)'
$logs = Join-Path $base 'logs'
$testUninstallKey = 'Software\Microsoft\Windows\CurrentVersion\Uninstall\{92D7E71A-6071-4F1D-A0E7-39B719A381F3}_is1'
$publicUninstallKey = 'Software\Microsoft\Windows\CurrentVersion\Uninstall\{96BB10F7-DA26-4987-9DE0-F491FF523756}_is1'
$results = [Collections.Generic.List[object]]::new()
[void][IO.Directory]::CreateDirectory($logs)
[void][IO.Directory]::CreateDirectory($data)

function Check([string]$Group, [string]$Name, [scriptblock]$Test) {
    $ok = $false; $detail = ''
    try { $value = & $Test; $ok = $value -ne $false; if ($value -is [string]) { $detail = $value } }
    catch { $detail = $_.Exception.Message }
    $results.Add([pscustomobject]@{ Grupo = $Group; Prueba = $Name; Resultado = $(if ($ok) { 'OK' } else { 'FALLA' }); Detalle = $detail })
    Write-Host ("[{0}] {1} · {2} {3}" -f $(if ($ok) { 'OK' } else { 'FALLA' }), $Group, $Name, $detail)
}

function Open-Key([string]$Path, [Microsoft.Win32.RegistryView]$View) {
    [Microsoft.Win32.RegistryKey]::OpenBaseKey('CurrentUser', $View).OpenSubKey($Path)
}
function Get-Default([string]$Path, [Microsoft.Win32.RegistryView]$View = 'Registry64') {
    $key = Open-Key $Path $View
    if ($null -eq $key) { return $null }
    try { $key.GetValue('') } finally { $key.Dispose() }
}
function Set-Default([string]$Path, [string]$Value) {
    $key = [Microsoft.Win32.Registry]::CurrentUser.CreateSubKey($Path)
    try { $key.SetValue('', $Value) } finally { $key.Dispose() }
}
function HostKey([string]$Vendor) { "$regRoot\$Vendor\NativeMessagingHosts\ar.voca.desktop" }
$chrome = HostKey 'Google\Chrome'
$edge = HostKey 'Microsoft\Edge'
function Both([string]$Path) { @((Get-Default $Path 'Registry32'), (Get-Default $Path 'Registry64')) }

function Get-Hashes([string]$Folder) {
    if (!(Test-Path -LiteralPath $Folder)) { return '' }
    (Get-ChildItem -LiteralPath $Folder -Recurse -File -Force | Sort-Object FullName | ForEach-Object {
        $_.FullName.Substring($Folder.Length) + '=' + (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash
    }) -join "`n"
}

# Estado real del usuario. Si su propio Voca está abierto durante la prueba puede guardar letras nuevas o el
# tamaño de la ventana: eso se tolera. Lo que se exige es que no desaparezca ningún archivo y que la
# configuración (privacidad, apariencia, sesión) quede idéntica.
function Get-RealState {
    $folder = Join-Path $env:LOCALAPPDATA 'Voca'
    $files = @{}
    if (Test-Path -LiteralPath $folder) {
        Get-ChildItem -LiteralPath $folder -Recurse -File -Force | ForEach-Object {
            $files[$_.FullName.Substring($folder.Length)] = (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash
        }
    }
    [pscustomobject]@{
        Chrome = Get-Default 'Software\Google\Chrome\NativeMessagingHosts\ar.voca.desktop'
        Edge = Get-Default 'Software\Microsoft\Edge\NativeMessagingHosts\ar.voca.desktop'
        Files = $files
        Public = $null -ne (Open-Key $publicUninstallKey 'Registry64')
    }
}

function Compare-RealState($Before, $After) {
    if ($After.Chrome -ne $Before.Chrome -or $After.Edge -ne $Before.Edge) { throw 'cambió el registro real de Chrome o Edge' }
    if ($After.Public -ne $Before.Public) { throw 'cambió la entrada pública de Voca' }
    foreach ($name in $Before.Files.Keys) {
        if (!$After.Files.ContainsKey($name)) { throw "desapareció $name" }
        if ($name -match '^\\(privacy|privacy\.invalid|appearance)\.json$|^\\account\.bin$' -and $After.Files[$name] -ne $Before.Files[$name]) { throw "cambió $name" }
    }
    $changed = @($Before.Files.Keys | Where-Object { $After.Files[$_] -ne $Before.Files[$_] }).Count
    $added = @($After.Files.Keys | Where-Object { !$Before.Files.ContainsKey($_) }).Count
    "configuración intacta; actividad del Voca propio del usuario: $added archivos nuevos, $changed modificados"
}

$script:step = 0
function Invoke-Installer([string]$Exe, [string[]]$Arguments = @(), [switch]$WatchNetwork) {
    $script:step++
    $log = Join-Path $logs ("{0:D2}-setup.log" -f $script:step)
    $all = @('/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', "/LOG=`"$log`"") + $Arguments
    $process = Start-Process -FilePath $Exe -ArgumentList $all -PassThru
    $connections = @()
    while (!$process.HasExited) {
        if ($WatchNetwork) {
            # Setup se extrae en %TEMP%\is-*.tmp: se vigilan sus conexiones TCP y las del propio instalador.
            $ids = @(Get-Process | Where-Object { try { $_.Path -eq $Exe -or $_.Path -like (Join-Path $env:TEMP 'is-*') } catch { $false } } | ForEach-Object Id)
            if ($ids) { $connections += @(Get-NetTCPConnection -ErrorAction SilentlyContinue | Where-Object { $ids -contains $_.OwningProcess }) }
        }
        Start-Sleep -Milliseconds 100
    }
    $process.WaitForExit()
    [pscustomobject]@{ ExitCode = $process.ExitCode; Log = $log; Connections = $connections.Count }
}

function Invoke-Uninstaller([string]$Folder, [string[]]$Arguments = @(), [hashtable]$Environment = @{}) {
    $script:step++
    $log = Join-Path $logs ("{0:D2}-uninstall.log" -f $script:step)
    $exe = Join-Path $Folder 'unins000.exe'
    $saved = @{}
    foreach ($name in $Environment.Keys) { $saved[$name] = [Environment]::GetEnvironmentVariable($name); [Environment]::SetEnvironmentVariable($name, $Environment[$name]) }
    try {
        $process = Start-Process -FilePath $exe -ArgumentList (@('/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', "/LOG=`"$log`"") + $Arguments) -PassThru -Wait
    } finally {
        foreach ($name in $saved.Keys) { [Environment]::SetEnvironmentVariable($name, $saved[$name]) }
    }
    # El desinstalador se copia a %TEMP% y termina desde ahí: se espera a que borre unins000.exe.
    $watch = [Diagnostics.Stopwatch]::StartNew()
    while ((Test-Path -LiteralPath $exe) -and $watch.Elapsed.TotalSeconds -lt 60) { Start-Sleep -Milliseconds 200 }
    Start-Sleep -Milliseconds 500
    [pscustomobject]@{ ExitCode = $process.ExitCode; Log = $log }
}

function Read-Manifest([string]$Folder) {
    $file = Join-Path $Folder 'ar.voca.desktop.json'
    $bytes = [IO.File]::ReadAllBytes($file)
    [pscustomobject]@{ File = $file; Bytes = $bytes; Json = ([Text.Encoding]::UTF8.GetString($bytes) | ConvertFrom-Json) }
}

function Start-Voca([string]$Exe, [string]$Lyrics) {
    $info = [Diagnostics.ProcessStartInfo]::new($Exe)
    $info.UseShellExecute = $false
    # Como lo abre el navegador: con la entrada estándar como canal nativo, abierto mientras dure la prueba.
    $info.RedirectStandardInput = $true
    $info.EnvironmentVariables['VOCA_LYRICS_DIRECTORY'] = $Lyrics
    $info.EnvironmentVariables['VOCA_CLOUD'] = 'off'
    $process = [Diagnostics.Process]::Start($info)
    $watch = [Diagnostics.Stopwatch]::StartNew()
    while ($watch.Elapsed.TotalSeconds -lt 20) {
        $process.Refresh()
        if ($process.HasExited) { throw "Voca terminó al iniciar (código $($process.ExitCode))." }
        if ($process.MainWindowHandle -ne [IntPtr]::Zero) { return $process }
        Start-Sleep -Milliseconds 100
    }
    throw 'Voca no mostró su ventana.'
}

function Get-WindowTitles([int]$ProcessId) {
    $condition = [Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::ProcessIdProperty, $ProcessId)
    $found = [Windows.Automation.AutomationElement]::RootElement.FindAll([Windows.Automation.TreeScope]::Children, $condition)
    # Las ventanas con dueño (el asistente de primera ejecución) cuelgan de la ventana principal.
    $window = [Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::ControlTypeProperty, [Windows.Automation.ControlType]::Window)
    @($found | ForEach-Object { $_.Current.Name; $_.FindAll([Windows.Automation.TreeScope]::Children, $window) | ForEach-Object { $_.Current.Name } })
}

function Stop-Voca($Process) {
    if (!$Process.HasExited) { & taskkill.exe /PID $Process.Id | Out-Null; [void]$Process.WaitForExit(10000) }
    if (!$Process.HasExited) { $Process.Kill(); throw 'Voca no cerró con WM_CLOSE.' }
}

function New-Data([string]$Root) {
    $songs = Join-Path $Root 'Lyrics\youtube-music'
    [void][IO.Directory]::CreateDirectory($songs)
    $id = '616161616161616161616161'
    [IO.File]::WriteAllText((Join-Path $songs "$id.lrc"), "[00:01.00]Letra de prueba")
    [IO.File]::WriteAllText((Join-Path $songs "$id.offset"), '-500')
    [IO.File]::WriteAllText((Join-Path $songs "$id.json"), '{"schemaVersion":1,"source":"local"}')
    [IO.File]::WriteAllText((Join-Path $Root 'privacy.json'), '{"version":1,"origin":"new","vocaCloud":false,"autoSearch":false,"lrclib":false,"confirmedAtUtc":"2026-12-13T00:00:00Z","disclosure":2}')
    [IO.File]::WriteAllText((Join-Path $Root 'appearance.json'), '{"version":1,"theme":"classic"}')
    [IO.File]::WriteAllBytes((Join-Path $Root 'account.bin'), [byte[]](1..64))
    [IO.File]::WriteAllText((Join-Path $Root 'window.txt'), '100;100;528;206;0')
}

$adminRole = [Security.Principal.WindowsBuiltInRole]::Administrator
$isAdmin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole($adminRole)
$real = Get-RealState
$built = @{}
try {
    Check 'Entorno' 'Se ejecuta sin privilegios de administrador' { if ($isAdmin) { throw 'la sesión está elevada' }; 'token sin elevar' }

    # Instaladores de prueba: mismo .iss y misma publicación que el público.
    $build = Join-Path $repo 'scripts\Empaquetar-Instalador.ps1'
    $common = @{ TestVariant = $true; TestRegistryRoot = $regRoot; TestDataRoot = $data; SkipPublish = $true }
    $built.Old = (& $build @common -TestVersion '0.3.9' -TestName 'Voca-Test-anterior' 6>$null).Path
    $built.Current = (& $build @common -TestName 'Voca-Test-actual' 6>$null).Path
    $built.Fail = (& $build @common -TestFailAfterRegistry -TestName 'Voca-Test-falla' 6>$null).Path

    New-Data $data
    $dataBefore = Get-Hashes $data

    # ------------------------------------------------------------ instalación limpia
    $r = Invoke-Installer $built.Old @("/DIR=`"$dir`"") -WatchNetwork
    Check 'Instalación' 'Instalación limpia en ruta con espacios y Unicode, sin elevación' { $r.ExitCode -eq 0 -and (Test-Path -LiteralPath (Join-Path $dir 'Voca.exe')) }
    Check 'Privacidad' 'El instalador no abre conexiones de red' { $r.Connections -eq 0 }
    $m = Read-Manifest $dir
    Check 'Native Messaging' 'Manifiesto: nombre, descripción, ruta absoluta, tipo y origen exacto' {
        $m.Json.name -ceq 'ar.voca.desktop' -and $m.Json.description -ceq 'Voca Desktop' -and
        $m.Json.path -ceq (Join-Path $dir 'Voca.exe') -and $m.Json.type -ceq 'stdio' -and
        @($m.Json.allowed_origins).Count -eq 1 -and $m.Json.allowed_origins[0] -ceq $identity.Origin
    }
    Check 'Native Messaging' 'Manifiesto en ASCII, sin BOM (Unicode escapado)' { @($m.Bytes | Where-Object { $_ -gt 126 }).Count -eq 0 -and $m.Bytes[0] -eq [byte][char]'{' }
    Check 'Native Messaging' 'Sin el ID de desarrollo' { -not ([Text.Encoding]::ASCII.GetString($m.Bytes)).Contains($identity.DevelopmentId) }
    Check 'Native Messaging' 'Chrome y Edge registrados en las vistas de 32 y 64 bits' {
        @((Both $chrome) + (Both $edge) | Where-Object { $_ -ne $m.File }).Count -eq 0
    }
    Check 'Instalación' 'Entrada en Aplicaciones instaladas (HKCU) con su versión' {
        $key = Open-Key $testUninstallKey 'Registry64'; try { $key.GetValue('DisplayVersion') -eq '0.3.9' -and $key.GetValue('Publisher') } finally { $key.Dispose() }
    }
    Check 'Datos' 'La instalación no modifica los datos ni crea privacy.json' { (Get-Hashes $data) -eq $dataBefore }

    # ------------------------------------------------------------ primera ejecución
    $fresh = Join-Path $base 'primera-ejecucion'
    [void][IO.Directory]::CreateDirectory($fresh)
    $voca = Start-Voca (Join-Path $dir 'Voca.exe') $fresh
    Start-Sleep -Seconds 2
    $titles = Get-WindowTitles $voca.Id
    Check 'Privacidad' 'First Run Experience aparece al abrir la versión instalada' { $titles -contains 'Privacidad · Voca' }
    $tcp = @(Get-NetTCPConnection -OwningProcess $voca.Id -ErrorAction SilentlyContinue)
    Stop-Voca $voca
    # Voca deja constancia del origen (instalación nueva) al primer arranque, sin ninguna elección.
    Check 'Privacidad' 'Cerrar sin elegir no autoriza nada y no hay conexiones' {
        $saved = Get-Content -LiteralPath (Join-Path $fresh 'privacy.json') -Raw | ConvertFrom-Json
        $saved.origin -eq 'new' -and $null -eq $saved.vocaCloud -and $null -eq $saved.autoSearch -and $null -eq $saved.lrclib -and $tcp.Count -eq 0
    }

    $local = Join-Path $base 'modo-local'
    New-Data $local
    $voca = Start-Voca (Join-Path $dir 'Voca.exe') $local
    Start-Sleep -Seconds 5
    $tcp = @(Get-NetTCPConnection -OwningProcess $voca.Id -ErrorAction SilentlyContinue)
    $titles = Get-WindowTitles $voca.Id
    Stop-Voca $voca
    Check 'Privacidad' 'Modo local (todo desactivado) sin conexiones durante 5 s' { $tcp.Count -eq 0 -and $titles -notcontains 'Privacidad · Voca' }

    # ------------------------------------------------------------ actualización con Voca abierta y restricciones
    $settings = Join-Path $dir 'appsettings.json'
    $restricted = "{`n  // Restricción administrativa de prueba`n  `"VocaCloud`": { `"Enabled`": false },`n  `"Lrclib`": { `"Enabled`": false },`n  `"Privacy`": { `"AutoSearch`": false }`n}`n"
    [IO.File]::WriteAllText($settings, $restricted)
    $running = Join-Path $base 'en-uso'
    [void][IO.Directory]::CreateDirectory($running)
    $voca = Start-Voca (Join-Path $dir 'Voca.exe') $running
    $r = Invoke-Installer $built.Current
    Check 'Actualización' 'Actualiza 0.3.9 a la versión actual con Voca abierta' { $r.ExitCode -eq 0 }
    Check 'Actualización' 'Cierra Voca de forma ordenada (WM_CLOSE) antes de reemplazar' { $voca.HasExited -and (Test-Path (Join-Path $running 'window.txt')) }
    Check 'Actualización' 'Mantiene la carpeta de instalación' { (Read-Manifest $dir).Json.path -ceq (Join-Path $dir 'Voca.exe') }
    Check 'Actualización' 'Una sola entrada de desinstalación con la versión nueva' {
        $key = Open-Key $testUninstallKey 'Registry64'; try { $key.GetValue('DisplayVersion') -eq $version } finally { $key.Dispose() }
    }
    Check 'Actualización' 'Conserva appsettings.json con restricciones administrativas' { [IO.File]::ReadAllText($settings) -ceq $restricted }
    Check 'Actualización' 'Regenera el manifiesto y verifica las claves' { @((Both $chrome) + (Both $edge) | Where-Object { $_ -ne $m.File }).Count -eq 0 }
    Check 'Datos' 'Conserva letras, ajustes, preferencias, privacidad y sesión' { (Get-Hashes $data) -eq $dataBefore }

    # ------------------------------------------------------------ versión anterior sobre una más nueva
    $key = [Microsoft.Win32.Registry]::CurrentUser.OpenSubKey($testUninstallKey, $true)
    $key.SetValue('DisplayVersion', '9.9.9'); $key.Dispose()
    $before = Get-Hashes $dir
    $r = Invoke-Installer $built.Current
    Check 'Actualización' 'Bloquea instalar una versión anterior sobre una más nueva' { $r.ExitCode -ne 0 -and (Get-Hashes $dir) -eq $before }
    $r = Invoke-Installer $built.Current @('/ALLOWDOWNGRADE')
    Check 'Actualización' '/ALLOWDOWNGRADE permite volver a una versión anterior de forma explícita' { $r.ExitCode -eq 0 }

    # ------------------------------------------------------------ instalaciones anteriores
    Set-Default $chrome 'C:\Voca-no-existe\ar.voca.desktop.json'
    $other = Join-Path $base 'Instalación ZIP\artifacts\desktop'
    [void][IO.Directory]::CreateDirectory($other)
    Copy-Item -LiteralPath (Join-Path $dir 'voca.ico') -Destination (Join-Path $other 'Voca.exe')
    $otherManifest = Join-Path $other 'ar.voca.desktop.json'
    [IO.File]::WriteAllText($otherManifest, (@{ name = 'ar.voca.desktop'; description = 'Voca Desktop'; path = (Join-Path $other 'Voca.exe'); type = 'stdio'; allowed_origins = @('chrome-extension://jpopblnfnakijaigpjeleoibppebpegi/') } | ConvertTo-Json))
    Set-Default $edge $otherManifest
    $r = Invoke-Installer $built.Current
    Check 'Instalaciones previas' 'Reemplaza un registro huérfano (archivo inexistente)' { $r.ExitCode -eq 0 -and (Get-Default $chrome) -eq $m.File }
    Check 'Instalaciones previas' 'Conserva sin confirmación el registro de otra instalación válida' { (Get-Default $edge) -eq $otherManifest -and (Test-Path -LiteralPath $other) }
    Check 'Instalaciones previas' 'Informa la decisión en el registro de Setup' { (Get-Content -LiteralPath $r.Log -Raw) -match 'Microsoft Edge: reemplazar=0' }

    $before = @((Get-Default $chrome), (Get-Default $edge))
    $manifestBefore = [IO.File]::ReadAllBytes($m.File)
    $r = Invoke-Installer $built.Fail @('/REPLACENATIVEHOST')
    Check 'Recuperación' 'Una falla después de escribir el registro cancela la instalación' { $r.ExitCode -ne 0 -and (Get-Content -LiteralPath $r.Log -Raw) -match 'falla simulada' }
    Check 'Recuperación' 'Voca.exe sigue en su lugar después de cancelar' { Test-Path -LiteralPath (Join-Path $dir 'Voca.exe') }
    Check 'Recuperación' 'Restaura las claves anteriores (incluida la de otra instalación)' { (Get-Default $chrome) -eq $before[0] -and (Get-Default $edge) -eq $before[1] }
    Check 'Recuperación' 'Restaura el manifiesto anterior' { [Convert]::ToBase64String([IO.File]::ReadAllBytes($m.File)) -ceq [Convert]::ToBase64String($manifestBefore) }

    $r = Invoke-Installer $built.Current @('/REPLACENATIVEHOST')
    Check 'Instalaciones previas' 'Con confirmación (/REPLACENATIVEHOST) reemplaza la otra instalación sin borrarla' { $r.ExitCode -eq 0 -and (Get-Default $edge) -eq $m.File -and (Test-Path -LiteralPath $otherManifest) }


    # ------------------------------------------------------------ validación de la carpeta
    $r = Invoke-Installer $built.Current @("/DIR=`"$data`"")
    Check 'Seguridad' 'Rechaza instalar en la carpeta de datos' { $r.ExitCode -ne 0 -and -not (Test-Path (Join-Path $data 'Voca.exe')) }
    $r = Invoke-Installer $built.Current @("/DIR=`"$(Join-Path $data 'Programa')`"")
    Check 'Seguridad' 'Rechaza instalar dentro de la carpeta de datos' { $r.ExitCode -ne 0 -and -not (Test-Path (Join-Path $data 'Programa')) }

    # ------------------------------------------------------------ desinstalación
    Set-Default $edge $otherManifest
    Set-Default $chrome $m.File
    $r = Invoke-Uninstaller $dir
    Check 'Desinstalación' 'Elimina el programa y su carpeta' { -not (Test-Path -LiteralPath $dir) }
    Check 'Desinstalación' 'Elimina la entrada de Aplicaciones instaladas' { $null -eq (Open-Key $testUninstallKey 'Registry64') }
    Check 'Desinstalación' 'Elimina solo el registro que apunta a esta instalación' { $null -eq (Get-Default $chrome) -and $null -eq (Get-Default $chrome 'Registry32') }
    Check 'Desinstalación' 'Conserva el registro de otra instalación' { (Get-Default $edge) -eq $otherManifest }
    Check 'Desinstalación' 'Conserva los datos por defecto' { (Get-Hashes $data) -eq $dataBefore }

    # Borrado explícito de datos: solo lo propio de Voca, sin seguir enlaces ni tocar VOCA_LYRICS_DIRECTORY.
    $r = Invoke-Installer $built.Current @("/DIR=`"$dir`"")
    $songs = Join-Path $data 'Lyrics\youtube-music'
    $outside = Join-Path $base 'Fuera de Voca'
    [void][IO.Directory]::CreateDirectory($outside)
    [IO.File]::WriteAllText((Join-Path $outside 'original.lrc'), '[00:01.00]No borrar')
    New-Item -ItemType Junction -Path (Join-Path $songs 'enlace') -Target $outside | Out-Null
    [void][IO.Directory]::CreateDirectory((Join-Path $songs 'carpeta-ajena'))
    [IO.File]::WriteAllText((Join-Path $data 'notas.txt'), 'No es de Voca')
    [IO.File]::WriteAllText((Join-Path $data ('0123456789abcdef0123456789abcdef.tmp')), '')
    $custom = Join-Path $base 'Letras personalizadas'
    [void][IO.Directory]::CreateDirectory($custom)
    [IO.File]::WriteAllText((Join-Path $custom 'privacy.json'), '{}')
    $r = Invoke-Uninstaller $dir @('/DELETEUSERDATA') @{ VOCA_LYRICS_DIRECTORY = $custom }
    Check 'Desinstalación' 'Con /DELETEUSERDATA borra letras, ajustes, preferencias y sesión' {
        @('privacy.json', 'appearance.json', 'account.bin', 'window.txt', '0123456789abcdef0123456789abcdef.tmp',
          'Lyrics\youtube-music\616161616161616161616161.lrc', 'Lyrics\youtube-music\616161616161616161616161.offset',
          'Lyrics\youtube-music\616161616161616161616161.json') | Where-Object { Test-Path -LiteralPath (Join-Path $data $_) } | ForEach-Object { throw "sigue $_" }
        $true
    }
    Check 'Desinstalación' 'No sigue enlaces: el .lrc original de otra carpeta sigue intacto' { Test-Path -LiteralPath (Join-Path $outside 'original.lrc') }
    Check 'Desinstalación' 'Conserva archivos y carpetas que Voca no creó' { (Test-Path (Join-Path $data 'notas.txt')) -and (Test-Path (Join-Path $songs 'carpeta-ajena')) }
    Check 'Desinstalación' 'No toca VOCA_LYRICS_DIRECTORY' { Test-Path -LiteralPath (Join-Path $custom 'privacy.json') }

    # ------------------------------------------------------------ falla en una instalación limpia
    $failDir = Join-Path $base 'Falla limpia'
    $r = Invoke-Installer $built.Fail @("/DIR=`"$failDir`"")
    Check 'Recuperación' 'Falla en instalación limpia: no quedan archivos ni registro' {
        $r.ExitCode -ne 0 -and -not (Test-Path -LiteralPath (Join-Path $failDir 'Voca.exe')) -and $null -eq (Get-Default $chrome) -and
            $null -eq (Open-Key $testUninstallKey 'Registry64')
    }
}
catch {
    $results.Add([pscustomobject]@{ Grupo = 'Arnés'; Prueba = 'Ejecución'; Resultado = 'FALLA'; Detalle = $_.Exception.Message + ' ' + $_.InvocationInfo.PositionMessage })
    Write-Host "[FALLA] $($_.Exception.Message)"
}
finally {
    # Limpieza: desinstalar si quedó algo, borrar la raíz de prueba del registro y los temporales.
    if (Test-Path -LiteralPath (Join-Path $dir 'unins000.exe')) { Invoke-Uninstaller $dir | Out-Null }
    $key = Open-Key $testUninstallKey 'Registry64'
    if ($key) { $key.Dispose(); [Microsoft.Win32.Registry]::CurrentUser.DeleteSubKeyTree($testUninstallKey, $false) }
    [Microsoft.Win32.Registry]::CurrentUser.DeleteSubKeyTree($regRoot, $false)
    $parent = [Microsoft.Win32.Registry]::CurrentUser.OpenSubKey('Software\VocaInstallerTests')
    if ($parent) { $empty = $parent.SubKeyCount -eq 0; $parent.Dispose(); if ($empty) { [Microsoft.Win32.Registry]::CurrentUser.DeleteSubKey('Software\VocaInstallerTests', $false) } }
    $link = Join-Path $data 'Lyrics\youtube-music\enlace'
    if (Test-Path -LiteralPath $link) { [IO.Directory]::Delete($link) }
    $after = Get-RealState
    Check 'Entorno' 'No modificó Chrome, Edge, %LOCALAPPDATA%\Voca ni la instalación pública' { Compare-RealState $real $after }
    if (!$KeepFiles) { Remove-Item -LiteralPath $base -Recurse -Force -ErrorAction SilentlyContinue }
    else { Write-Host "Archivos y registros de Setup en $base" }
}

$failed = @($results | Where-Object Resultado -ne 'OK')
$summary = Join-Path $repo 'artifacts\installer\test\resultados.json'
[void][IO.Directory]::CreateDirectory((Split-Path -Parent $summary))
[IO.File]::WriteAllText($summary, (@{ fecha = (Get-Date).ToString('s'); version = $version; pruebas = $results } | ConvertTo-Json -Depth 4), [Text.UTF8Encoding]::new($false))
Write-Host ''
Write-Host ("{0} pruebas, {1} con falla. Detalle en {2}" -f $results.Count, $failed.Count, $summary)
if ($failed.Count) { exit 1 }

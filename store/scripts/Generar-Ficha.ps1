# Genera las imágenes de la ficha de Chrome Web Store a partir de la aplicación real:
#   store/images/<es|en>/0N-*.png   capturas de 1280 x 800, PNG de 24 bits sin transparencia
#   store/images/promo-440x280.png  mosaico pequeño (no se localiza)
#   store/images/marquee-1400x560.png  marquesina (no se localiza)
#
# Las ventanas son las de Voca Desktop (la compilación de artifacts/installer/payload, de la versión del repositorio)
# con una canción de demostración original (store/demo) y una carpeta de datos temporal: no toca %LOCALAPPDATA%\Voca,
# no lee el registro ni consulta servicios en línea. La pantalla de divulgación es la del paquete de tienda, cargado en
# un Chromium con perfil temporal (capturar-divulgacion.mjs). No descarga nada: si falta Chromium, lo indica.
#
# Necesita el escritorio de Windows desbloqueado: cada ventana se fotografía sobre un fondo negro y otro blanco para
# recuperar su transparencia. Durante unos segundos aparecen ventanas de Voca arriba a la izquierda. No muevas el
# puntero sobre ellas.
#
# Uso (PowerShell 7, STA):  pwsh -STA -File store\scripts\Generar-Ficha.ps1 [-Chromium <chrome.exe>] [-Desktop <Voca.exe>] [-PrivacyOnly]
[CmdletBinding()]
param(
    [string]$Chromium = $env:VOCA_CHROMIUM,
    [string]$Desktop,
    [switch]$PrivacyOnly,
    [switch]$KeepCaptures
)
$ErrorActionPreference = 'Stop'
if ([Threading.Thread]::CurrentThread.ApartmentState -ne 'STA') { throw 'Ejecutá este script en un hilo STA (pwsh -STA).' }

$store = Split-Path -Parent $PSScriptRoot
$root = Split-Path -Parent $store
Import-Module (Join-Path $root 'installer\scripts\VocaInstaller.psm1') -Force
$version = Get-VocaVersion

Add-Type -AssemblyName PresentationCore, PresentationFramework, WindowsBase, System.Windows.Forms, UIAutomationClient, UIAutomationTypes
Add-Type -TypeDefinition @"
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

public static class VocaShot {
    [DllImport("user32.dll")] static extern IntPtr SetProcessDpiAwarenessContext(IntPtr value);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc proc, IntPtr data);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder text, int max);
    [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
    [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h, IntPtr dc);
    [DllImport("user32.dll")] static extern bool GetCursorPos(out POINT p);
    [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleBitmap(IntPtr dc, int w, int h);
    [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern bool BitBlt(IntPtr dst, int x, int y, int w, int h, IntPtr src, int sx, int sy, uint rop);
    [DllImport("gdi32.dll")] static extern int GetDIBits(IntPtr dc, IntPtr bmp, uint start, uint lines, byte[] bits, ref BITMAPINFOHEADER info, uint usage);
    delegate bool EnumProc(IntPtr h, IntPtr data);
    struct RECT { public int L, T, R, B; }
    struct POINT { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] struct BITMAPINFOHEADER {
        public int Size, Width, Height; public short Planes, BitCount; public int Compression, SizeImage, XPels, YPels, ClrUsed, ClrImportant;
    }

    // Coordenadas en píxeles físicos en todo el proceso, igual que las ventanas de Voca.
    public static void PerMonitorDpi() { SetProcessDpiAwarenessContext(new IntPtr(-4)); }

    // [izquierda, arriba, ancho, alto]
    public static int[] Bounds(IntPtr h) { RECT r; GetWindowRect(h, out r); return new[] { r.L, r.T, r.R - r.L, r.B - r.T }; }

    public static IntPtr[] Windows(int pid) {
        var found = new List<IntPtr>();
        EnumWindows((h, d) => {
            uint owner; GetWindowThreadProcessId(h, out owner);
            if (owner == pid && IsWindowVisible(h) && Bounds(h)[2] > 0) found.Add(h);
            return true;
        }, IntPtr.Zero);
        return found.ToArray();
    }

    public static string Title(IntPtr h) { var t = new StringBuilder(256); GetWindowText(h, t, 256); return t.ToString(); }

    public static void Away(IntPtr h) { SetWindowPos(h, IntPtr.Zero, -6000, -6000, 0, 0, 0x0001 | 0x0004 | 0x0010); }

    public static void Topmost(IntPtr h) { SetWindowPos(h, new IntPtr(-1), 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010); }

    public static void Place(IntPtr h, int x, int y, int w, int hgt) { SetWindowPos(h, new IntPtr(-1), x, y, w, hgt, 0x0010); }

    public static bool CursorInside(int x, int y, int w, int h) { POINT p; GetCursorPos(out p); return p.X >= x && p.X < x + w && p.Y >= y && p.Y < y + h; }

    // Copia BGRA de la pantalla compuesta, ventanas en capas incluidas (CAPTUREBLT).
    public static byte[] Screen(int x, int y, int w, int h) {
        IntPtr screen = GetDC(IntPtr.Zero), memory = CreateCompatibleDC(screen), bitmap = CreateCompatibleBitmap(screen, w, h);
        IntPtr old = SelectObject(memory, bitmap);
        BitBlt(memory, 0, 0, w, h, screen, x, y, 0x00CC0020 | 0x40000000);
        SelectObject(memory, old);
        var info = new BITMAPINFOHEADER { Size = 40, Width = w, Height = -h, Planes = 1, BitCount = 32 };
        var bits = new byte[w * h * 4];
        GetDIBits(memory, bitmap, 0, (uint)h, bits, ref info, 0);
        DeleteObject(bitmap); DeleteDC(memory); ReleaseDC(IntPtr.Zero, screen);
        return bits;
    }

    // La misma escena sobre negro y sobre blanco: alfa = 1 - (blanco - negro); color premultiplicado = negro.
    public static byte[] Transparent(byte[] black, byte[] white) {
        var result = new byte[black.Length];
        for (int i = 0; i < black.Length; i += 4) {
            int diff = ((white[i] - black[i]) + (white[i + 1] - black[i + 1]) + (white[i + 2] - black[i + 2])) / 3;
            int alpha = Math.Max(0, Math.Min(255, 255 - diff));
            for (int c = 0; c < 3; c++) result[i + c] = (byte)Math.Min(alpha, (int)black[i + c]);
            result[i + 3] = (byte)alpha;
        }
        return result;
    }
}
"@
[VocaShot]::PerMonitorDpi()
$dpi = [Windows.Forms.Screen]::PrimaryScreen.Bounds.Width / [Windows.SystemParameters]::PrimaryScreenWidth

# --- Entradas --------------------------------------------------------------------------------------------------
if (!$Desktop) { $Desktop = Join-Path $root 'artifacts\installer\payload\self-contained\Voca.exe' }
if (![IO.File]::Exists($Desktop)) { throw "No encontré Voca.exe en $Desktop. Generalo con scripts\Empaquetar-Instalador.ps1 o indicá -Desktop." }
$desktopVersion = ((Get-Item -LiteralPath $Desktop).VersionInfo.ProductVersion -split '\+')[0].Trim([char]0, ' ')
if ($desktopVersion -ne $version) { throw "Voca.exe es $desktopVersion y el repositorio es $version. Volvé a compilarlo." }
if (!$Chromium) {
    $Chromium = Get-ChildItem (Join-Path $env:LOCALAPPDATA 'ms-playwright') -Directory -Filter 'chromium-*' -ErrorAction SilentlyContinue |
        Sort-Object { [int]($_.Name -replace '\D') } -Descending |
        ForEach-Object { Join-Path $_.FullName 'chrome-win64\chrome.exe' } | Where-Object { Test-Path $_ } | Select-Object -First 1
}
if (!$Chromium -or ![IO.File]::Exists($Chromium)) {
    throw 'Falta un Chromium sin marca que acepte --load-extension. Indicá su ruta con -Chromium o VOCA_CHROMIUM. Este script no descarga nada.'
}

$songs = @{
    es = @{ File = 'luz-en-la-ventana.lrc'; Title = 'Luz en la ventana' }
    en = @{ File = 'light-in-the-window.lrc'; Title = 'Light in the Window' }
}
$captions = @{
    es = @(
        'Letras sincronizadas para YouTube Music™, en una ventana aparte',
        'Modo solo letra: el verso actual y el siguiente, sobre lo que estés haciendo',
        'Seis temas, y la fuente, los colores y la transparencia a tu gusto',
        'Elegí dónde buscar letras',
        'La extensión espera tu permiso para leer el reproductor'
    )
    en = @(
        'Synchronized lyrics for YouTube Music™ in a separate window',
        'Lyrics-only mode: the current and next line, over whatever you are doing',
        'Six themes, plus your own font, colors and transparency',
        'Choose where to look for lyrics',
        'The extension asks before reading the player'
    )
}
$details = @{
    es = 'Voca Cloud, la búsqueda automática y LRCLIB vienen desactivados. Podés usar tus archivos .lrc sin activar ningún servicio.'
    en = 'Voca Cloud, automatic search and LRCLIB are off by default. You can use your own .lrc files with all services off.'
}
$notes = @{ es = $null; en = 'The Voca Desktop interface is in Spanish.' }
$names = '01-letras', '02-solo-letra', '03-apariencia', '04-privacidad', '05-divulgacion'

$work = Join-Path ([IO.Path]::GetTempPath()) ('VocaFicha-' + [Guid]::NewGuid().ToString('N'))
[void][IO.Directory]::CreateDirectory($work)
$images = Join-Path $store 'images'

# --- Ventanas reales de Voca Desktop ---------------------------------------------------------------------------
$demoId = 'VocaDemo001'
$demoHex = -join ([Text.Encoding]::ASCII.GetBytes($demoId) | ForEach-Object { $_.ToString('X2') })
$utf8 = New-Object Text.UTF8Encoding $false

function Start-Voca([string]$language, [hashtable]$scene) {
    $fixture = Join-Path $work ("datos-$language-" + $scene.Name)
    [void][IO.Directory]::CreateDirectory($fixture)
    # Sin preferencias de privacidad la carpeta queda vacía: así Voca la trata como instalación nueva.
    if ($scene.Privacy) {
        [IO.File]::Copy((Join-Path $store ('demo\' + $songs[$language].File)), (Join-Path $fixture "$demoHex.lrc"))
        # window.txt: izquierda;arriba;ancho;alto;solo letra, en unidades de WPF.
        [IO.File]::WriteAllText((Join-Path $fixture 'window.txt'), $scene.Window, $utf8)
    }
    if ($scene.Privacy) {
        # Preferencias ya elegidas: LRCLIB disponible a pedido, sin búsqueda automática ni Voca Cloud.
        [IO.File]::WriteAllText((Join-Path $fixture 'privacy.json'),
            '{"version":1,"origin":"new","vocaCloud":false,"autoSearch":false,"lrclib":true,"confirmedAtUtc":"2026-12-14T12:00:00Z","disclosure":2}', $utf8)
    }
    if ($scene.Theme) {
        $extra = if ($scene.Appearance) { ',' + $scene.Appearance } else { '' }
        [IO.File]::WriteAllText((Join-Path $fixture 'appearance.json'), ('{"version":1,"themeId":"' + $scene.Theme + '"' + $extra + '}'), $utf8)
    }
    $info = New-Object Diagnostics.ProcessStartInfo
    $info.FileName = $Desktop
    $info.UseShellExecute = $false
    $info.RedirectStandardInput = $true
    $info.CreateNoWindow = $true
    $info.EnvironmentVariables['VOCA_LYRICS_DIRECTORY'] = $fixture
    $process = [Diagnostics.Process]::Start($info)
    $watch = [Diagnostics.Stopwatch]::StartNew()
    do {
        Start-Sleep -Milliseconds 100
        $process.Refresh()
        if ($process.HasExited) { throw 'Voca se cerró al iniciar.' }
    } while ($process.MainWindowHandle -eq 0 -and $watch.Elapsed.TotalSeconds -lt 20)
    if ($process.MainWindowHandle -eq 0) { throw 'No apareció la ventana de Voca.' }
    $frame = @{ version = 1; source = 'youtube-music'; state = 'paused'; id = $demoId; title = $songs[$language].Title
        artist = 'Voca Demo'; positionMs = $scene.Position; rate = 1; durationSeconds = 40 } | ConvertTo-Json -Compress
    $bytes = [Text.Encoding]::UTF8.GetBytes($frame)
    $stream = $process.StandardInput.BaseStream
    $stream.Write([BitConverter]::GetBytes([int]$bytes.Length), 0, 4)
    $stream.Write($bytes, 0, $bytes.Length)
    $stream.Flush()
    Start-Sleep -Milliseconds 1500
    return $process
}

function Stop-Voca($process) {
    if ($null -eq $process) { return }
    try { $process.StandardInput.Close() } catch { }
    if (!$process.WaitForExit(5000)) { $process.Kill(); $process.WaitForExit() }
    $process.Dispose()
}

function Invoke-Named([int]$processId, [string]$name) {
    $A = [Windows.Automation.AutomationElement]
    $condition = [Windows.Automation.PropertyCondition]::new($A::NameProperty, $name)
    $watch = [Diagnostics.Stopwatch]::StartNew()
    do {
        foreach ($handle in [VocaShot]::Windows($processId)) {
            $element = $A::FromHandle($handle).FindFirst('Descendants', $condition)
            if ($element) {
                $element.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke()
                return
            }
        }
        Start-Sleep -Milliseconds 150
    } while ($watch.Elapsed.TotalSeconds -lt 10)
    throw "No encontré «$name» en Voca."
}

function Wait-Window([int]$processId, [string]$title) {
    $watch = [Diagnostics.Stopwatch]::StartNew()
    do {
        $handle = [VocaShot]::Windows($processId) | Where-Object { [VocaShot]::Title($_) -eq $title } | Select-Object -First 1
        if ($handle) { return $handle }
        Start-Sleep -Milliseconds 150
    } while ($watch.Elapsed.TotalSeconds -lt 15)
    throw "No apareció la ventana «$title»."
}

# Fotografía las ventanas indicadas, con su transparencia, sobre un fondo propio que solo cubre esa zona.
function Save-Windows([IntPtr[]]$handles, [string]$file) {
    $l = [int]::MaxValue; $t = [int]::MaxValue; $r = [int]::MinValue; $b = [int]::MinValue
    foreach ($h in $handles) {
        $box = [VocaShot]::Bounds($h)
        $l = [Math]::Min($l, $box[0]); $t = [Math]::Min($t, $box[1]); $r = [Math]::Max($r, $box[0] + $box[2]); $b = [Math]::Max($b, $box[1] + $box[3])
    }
    $w = $r - $l; $hgt = $b - $t
    if ([VocaShot]::CursorInside($l, $t, $w, $hgt)) { throw 'El puntero está sobre las ventanas de Voca: movelo y volvé a ejecutar el script.' }
    $backdrop = [Windows.Forms.Form]::new()
    $backdrop.FormBorderStyle = 'None'; $backdrop.ShowInTaskbar = $false; $backdrop.StartPosition = 'Manual'
    $shots = @{}
    try {
        $backdrop.Show()
        foreach ($color in 'Black', 'White') {
            $backdrop.BackColor = [Drawing.Color]::$color
            [VocaShot]::Place($backdrop.Handle, $l, $t, $w, $hgt)
            foreach ($h in $handles) { [VocaShot]::Topmost($h) }
            [Windows.Forms.Application]::DoEvents()
            Start-Sleep -Milliseconds 700
            [Windows.Forms.Application]::DoEvents()
            $shots[$color] = [VocaShot]::Screen($l, $t, $w, $hgt)
        }
    } finally { $backdrop.Close(); $backdrop.Dispose() }
    $pixels = [VocaShot]::Transparent($shots.Black, $shots.White)
    $image = [Windows.Media.Imaging.BitmapSource]::Create($w, $hgt, 96, 96, [Windows.Media.PixelFormats]::Pbgra32, $null, $pixels, $w * 4)
    $encoder = [Windows.Media.Imaging.PngBitmapEncoder]::new()
    $encoder.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($image))
    $stream = [IO.File]::Create($file)
    try { $encoder.Save($stream) } finally { $stream.Dispose() }
}
$scenes = @(
    @{ Name = 'letras'; Window = '120;110;820;330'; Position = 25000; Privacy = $true; Theme = $null },
    @{ Name = 'solo-letra'; Window = '120;110;980;240;1'; Position = 29000; Privacy = $true; Theme = 'classic'; Appearance = '"fontSize":34,"textAlignment":"center"' },
    @{ Name = 'apariencia'; Window = '120;110;700;300'; Position = 33000; Privacy = $true; Theme = 'lavender'; Open = 'Apariencia' },
    @{ Name = 'privacidad'; Window = '120;110;700;300'; Position = 1000; Privacy = $false; Theme = $null; Wait = 'Privacidad · Voca' }
)

$raw = @{}
foreach ($language in 'es', 'en') {
    foreach ($scene in $scenes) {
        if ($PrivacyOnly -and $scene.Name -ne 'privacidad') { continue }
        $file = Join-Path $work "$language-$($scene.Name).png"
        $process = $null
        try {
            $process = Start-Voca $language $scene
            $handles = @([IntPtr]$process.MainWindowHandle)
            if ($scene.Open) {
                Invoke-Named $process.Id 'Menú de Voca'
                Start-Sleep -Milliseconds 400
                Invoke-Named $process.Id $scene.Open
                Start-Sleep -Milliseconds 1200
                $handles = @([VocaShot]::Windows($process.Id) | Where-Object { [VocaShot]::Title($_) })
            }
            if ($scene.Wait) {
                $handles = @(Wait-Window $process.Id $scene.Wait)
                # La ventana principal, vacía en una instalación nueva, queda detrás: se aparta para que no asome.
                [VocaShot]::Away([IntPtr]$process.MainWindowHandle)
                Start-Sleep -Milliseconds 800
            }
            Save-Windows $handles $file
        } finally { Stop-Voca $process }
        $raw["$language-$($scene.Name)"] = $file
        Write-Host "Voca Desktop · $language · $($scene.Name)"
    }
}

# --- Pantalla de divulgación del paquete de tienda -------------------------------------------------------------
$extension = Join-Path $work 'extension'
$packaged = & node (Join-Path $root 'browser\build.mjs') --store 2>$null
if ($LASTEXITCODE) { throw 'No se pudo generar el paquete de tienda.' }
foreach ($entry in ($packaged | ConvertFrom-Json)) {
    $target = Join-Path $extension $entry.name
    [void][IO.Directory]::CreateDirectory((Split-Path -Parent $target))
    [IO.File]::WriteAllBytes($target, [Convert]::FromBase64String($entry.data))
}
foreach ($language in 'es', 'en') {
    $file = Join-Path $work "$language-divulgacion.png"
    & node (Join-Path $PSScriptRoot 'capturar-divulgacion.mjs') $Chromium $extension $language $file | Write-Host
    if ($LASTEXITCODE) { throw "No se pudo capturar la divulgación en $language." }
    $raw["$language-divulgacion"] = $file
}

# --- Composición -----------------------------------------------------------------------------------------------
[xml]$svg = Get-Content -LiteralPath (Join-Path $root 'web\public\favicon.svg') -Raw
$ns = @{ s = 'http://www.w3.org/2000/svg' }
$logoRect = (Select-Xml -Xml $svg -XPath '//s:rect' -Namespace $ns).Node
$logoPath = (Select-Xml -Xml $svg -XPath '//s:path' -Namespace $ns).Node
function Color([string]$hex) { [Windows.Media.Color][Windows.Media.ColorConverter]::ConvertFromString($hex) }
function Brush([string]$hex, [double]$opacity = 1) { $b = [Windows.Media.SolidColorBrush]::new((Color $hex)); $b.Opacity = $opacity; $b.Freeze(); $b }
$font = [Windows.Media.FontFamily]::new('Segoe UI')

function Draw-Logo([Windows.Media.DrawingContext]$dc, [double]$x, [double]$y, [double]$size) {
    $scale = $size / 24
    $dc.PushTransform([Windows.Media.TranslateTransform]::new($x, $y))
    $dc.PushTransform([Windows.Media.ScaleTransform]::new($scale, $scale))
    $dc.DrawRoundedRectangle((Brush $logoRect.fill), $null, [Windows.Rect]::new(0, 0, 24, 24), [double]$logoRect.rx, [double]$logoRect.rx)
    $pen = [Windows.Media.Pen]::new((Brush $logoPath.stroke), [double]$logoPath.'stroke-width')
    $pen.StartLineCap = 'Round'; $pen.EndLineCap = 'Round'; $pen.LineJoin = 'Round'
    $dc.DrawGeometry($null, $pen, [Windows.Media.Geometry]::Parse($logoPath.d))
    $dc.Pop(); $dc.Pop()
}

function Draw-Background([Windows.Media.DrawingContext]$dc, [double]$w, [double]$h) {
    $gradient = [Windows.Media.LinearGradientBrush]::new((Color '#2A2640'), (Color '#14131C'), [Windows.Point]::new(0, 0), [Windows.Point]::new(0.55, 1))
    $dc.DrawRectangle($gradient, $null, [Windows.Rect]::new(0, 0, $w, $h))
    $glow = [Windows.Media.RadialGradientBrush]::new((Color '#40CDB8FA'), (Color '#00CDB8FA'))
    $dc.DrawEllipse($glow, $null, [Windows.Point]::new($w * 0.86, $h * 0.08), $w * 0.42, $h * 0.62)
}

function Text([string]$value, [double]$size, [string]$color, [string]$weight, [double]$width) {
    $text = [Windows.Media.FormattedText]::new($value, [Globalization.CultureInfo]::InvariantCulture, 'LeftToRight',
        [Windows.Media.Typeface]::new($font, 'Normal', $weight, 'Normal'), $size, (Brush $color), 1.0)
    if ($width) { $text.MaxTextWidth = $width }
    $text
}

function Save-Opaque([Windows.Media.Visual]$visual, [int]$w, [int]$h, [string]$file) {
    $bitmap = [Windows.Media.Imaging.RenderTargetBitmap]::new($w, $h, 96, 96, [Windows.Media.PixelFormats]::Pbgra32)
    $bitmap.Render($visual)
    # PNG de 24 bits: sin canal alfa, como pide la tienda para capturas y mosaicos.
    $rgb = [Windows.Media.Imaging.FormatConvertedBitmap]::new($bitmap, [Windows.Media.PixelFormats]::Bgr24, $null, 0)
    $encoder = [Windows.Media.Imaging.PngBitmapEncoder]::new()
    $encoder.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($rgb))
    [void][IO.Directory]::CreateDirectory((Split-Path -Parent $file))
    $stream = [IO.File]::Create($file)
    try { $encoder.Save($stream) } finally { $stream.Dispose() }
}

function Read-Image([string]$file) {
    $image = [Windows.Media.Imaging.BitmapImage]::new()
    $image.BeginInit(); $image.CacheOption = 'OnLoad'; $image.UriSource = [Uri]::new($file); $image.EndInit(); $image.Freeze()
    $image
}

# $radius: radio de las esquinas en píxeles de la imagen; $clip recorta la imagen con ese radio.
function Save-Slide([string]$caption, [string]$note, [string]$source, [string]$file, [double]$radius, [bool]$clip, [bool]$shadow, [string]$detail) {
    $w = 1280; $h = 800; $margin = 72
    $visual = [Windows.Media.ContainerVisual]::new()
    $back = [Windows.Media.DrawingVisual]::new()
    [void]$visual.Children.Add($back)
    $dc = $back.RenderOpen()
    Draw-Background $dc $w $h
    $image = Read-Image $source
    if ($detail) {
        # El asistente es vertical. Dejarle todo el alto y explicar la elección al lado.
        $left = 648; $top = 30; $areaW = $w - $left - 36; $areaH = $h - 2 * $top
        Draw-Logo $dc $margin 122 58
        $dc.DrawText((Text 'Voca Desktop' 33 '#CDB8FA' 'SemiBold' 0), [Windows.Point]::new(($margin + 78), 127))
        $title = Text $caption 60 '#FAF7FF' 'SemiBold' 474
        $dc.DrawText($title, [Windows.Point]::new($margin, 225))
        $body = Text $detail 31 '#E0D9EF' 'Normal' 532
        $y = 225 + $title.Height + 30
        $dc.DrawText($body, [Windows.Point]::new($margin, $y))
        if ($note) {
            $small = Text $note 23 '#CDB8FA' 'Normal' 540
            $dc.DrawText($small, [Windows.Point]::new($margin, ($y + $body.Height + 38)))
        }
    } else {
        $title = Text $caption 38 '#FAF7FF' 'SemiBold' ($w - 2 * $margin)
        $dc.DrawText($title, [Windows.Point]::new($margin, 50))
        $top = 50 + $title.Height + 18
        if ($note) {
            $small = Text $note 21 '#B9B0CC' 'Normal' ($w - 2 * $margin)
            $dc.DrawText($small, [Windows.Point]::new($margin, $top - 6))
            $top += $small.Height + 10
        }
        $top += 14
        $left = $margin; $areaW = $w - 2 * $margin; $areaH = $h - $top - 48
    }
    $scale = [Math]::Min(1.0, [Math]::Min($areaW / $image.PixelWidth, $areaH / $image.PixelHeight))
    $iw = $image.PixelWidth * $scale; $ih = $image.PixelHeight * $scale
    $box = [Windows.Rect]::new(($left + ($areaW - $iw) / 2), $top + ($areaH - $ih) / 2, $iw, $ih)
    $r = $radius * $scale
    $dc.Close()
    $front = [Windows.Media.DrawingVisual]::new()
    if ($shadow) {
        $effect = [Windows.Media.Effects.DropShadowEffect]::new()
        $effect.BlurRadius = 46; $effect.ShadowDepth = 14; $effect.Direction = 270; $effect.Opacity = 0.55; $effect.Color = (Color '#000000')
        $front.Effect = $effect
    }
    [void]$visual.Children.Add($front)
    $dc = $front.RenderOpen()
    if ($clip) { $dc.PushClip([Windows.Media.RectangleGeometry]::new($box, $r, $r)) }
    $dc.DrawImage($image, $box)
    if ($clip) { $dc.Pop() }
    $dc.Close()
    Save-Opaque $visual $w $h $file
}

# Barras que evocan versos: la segunda es la línea activa.
function Draw-Lines([Windows.Media.DrawingContext]$dc, [double]$x, [double]$y, [double]$width, [double]$height, [double]$gap) {
    $widths = 0.72, 0.94, 0.80, 0.58
    for ($i = 0; $i -lt $widths.Count; $i++) {
        $color = if ($i -eq 1) { '#CDB8FA' } else { '#5E5775' }
        $opacity = if ($i -eq 1) { 1 } elseif ($i -eq 0) { 0.55 } else { 0.8 }
        $dc.DrawRoundedRectangle((Brush $color $opacity), $null, [Windows.Rect]::new($x, $y + $i * ($height + $gap), $width * $widths[$i], $height), $height / 2, $height / 2)
    }
}

# $layout: logo (x, y, tamaño), texto (x, y, tamaño) y tarjeta (x, y, ancho, alto), en píxeles del mosaico.
function Save-Promo([int]$w, [int]$h, [hashtable]$layout, [string]$file) {
    $visual = [Windows.Media.DrawingVisual]::new()
    $dc = $visual.RenderOpen()
    Draw-Background $dc $w $h
    $u = $layout.Unit
    Draw-Logo $dc $layout.Logo[0] $layout.Logo[1] $layout.Logo[2]
    $word = Text 'Voca' $layout.Word[2] '#FAF7FF' 'SemiBold' 0
    $dc.DrawText($word, [Windows.Point]::new($layout.Word[0], $layout.Word[1]))
    $card = [Windows.Rect]::new($layout.Card[0], $layout.Card[1], $layout.Card[2], $layout.Card[3])
    $dc.DrawRoundedRectangle((Brush '#000000' 0.25), $null, [Windows.Rect]::new($card.X - 4 * $u, $card.Y + 6 * $u, $card.Width + 8 * $u, $card.Height + 8 * $u), 18 * $u, 18 * $u)
    $dc.DrawRoundedRectangle((Brush '#1E1C2A'), [Windows.Media.Pen]::new((Brush '#514C63'), 1.2 * $u), $card, 14 * $u, 14 * $u)
    $bar = 14 * $u; $gap = 17 * $u
    $first = $card.Y + ($card.Height - (4 * $bar + 3 * $gap)) / 2
    Draw-Lines $dc ($card.X + 24 * $u) $first ($card.Width - 48 * $u) $bar $gap
    $dc.Close()
    Save-Opaque $visual $w $h $file
}
foreach ($language in 'es', 'en') {
    $folder = Join-Path $images $language
    for ($i = 0; $i -lt 5; $i++) {
        if ($PrivacyOnly -and $i -lt 3) { continue }
        $detail = if ($i -eq 3) { $details[$language] } else { $null }
        $key = "$language-" + $names[$i].Substring(3)
        # La divulgación se captura al doble (radio CSS de 16 px); las ventanas de Voca, en píxeles de pantalla.
        $radius = if ($i -eq 4) { 32 } else { 16 * $dpi }
        # El aviso de idioma vale para las ventanas de Voca Desktop, no para la pantalla de la extensión.
        $note = if ($i -lt 4) { $notes[$language] } else { $null }
        Save-Slide $captions[$language][$i] $note $raw[$key] (Join-Path $folder ($names[$i] + '.png')) $radius ($i -eq 4) ($i -ne 1) $detail
    }
}
if (!$PrivacyOnly) {
    Save-Promo 440 280 @{ Unit = 1; Logo = 44, 58, 92; Word = 42, 160, 60; Card = 210, 52, 196, 176 } (Join-Path $images 'promo-440x280.png')
    Save-Promo 1400 560 @{ Unit = 2; Logo = 150, 120, 200; Word = 140, 330, 120; Card = 640, 112, 610, 336 } (Join-Path $images 'marquee-1400x560.png')
}

if ($KeepCaptures) { Write-Host "Capturas sin componer en $work" } else { Remove-Item -Recurse -Force $work }
Get-ChildItem $images -Recurse -Filter '*.png' | ForEach-Object {
    $frame = [Windows.Media.Imaging.BitmapDecoder]::Create([Uri]::new($_.FullName), 'IgnoreImageCache', 'OnLoad').Frames[0]
    '{0,-36} {1} x {2}  {3}' -f $_.FullName.Substring($store.Length + 1), $frame.PixelWidth, $frame.PixelHeight, $frame.Format
}

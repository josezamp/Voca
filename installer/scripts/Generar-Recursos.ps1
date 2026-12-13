# Genera los recursos gráficos del instalador a partir del logotipo oficial (web/public/favicon.svg).
# Ejecutar con Windows PowerShell 5.1 o con `pwsh -STA`: WPF necesita un hilo STA para dibujar.
# Los archivos generados se versionan en installer/assets; Empaquetar-Instalador.ps1 no los regenera.
[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
if ([Threading.Thread]::CurrentThread.ApartmentState -ne 'STA') { throw 'Ejecutá este script en un hilo STA (powershell.exe o pwsh -STA).' }
Add-Type -AssemblyName PresentationCore, PresentationFramework, WindowsBase

$installer = Split-Path -Parent $PSScriptRoot
$root = Split-Path -Parent $installer
$assets = Join-Path $installer 'assets'
[void][IO.Directory]::CreateDirectory($assets)

# Única fuente del dibujo: se leen el color de fondo, el trazo y su color del SVG oficial.
[xml]$svg = Get-Content -LiteralPath (Join-Path $root 'web\public\favicon.svg') -Raw
$ns = @{ s = 'http://www.w3.org/2000/svg' }
$rect = (Select-Xml -Xml $svg -XPath '//s:rect' -Namespace $ns).Node
$path = (Select-Xml -Xml $svg -XPath '//s:path' -Namespace $ns).Node
if ($null -eq $rect -or $null -eq $path) { throw 'favicon.svg no tiene la forma esperada.' }
$tile = [Windows.Media.ColorConverter]::ConvertFromString($rect.fill)
$stroke = [Windows.Media.ColorConverter]::ConvertFromString($path.stroke)
$geometry = [Windows.Media.Geometry]::Parse($path.d)
$radius = [double]$rect.rx
$width = [double]$path.'stroke-width'

# Paleta de Voca Desktop (AppearanceResources.cs y ventanas de privacidad).
$top = [Windows.Media.ColorConverter]::ConvertFromString('#242231')
$bottom = [Windows.Media.ColorConverter]::ConvertFromString('#16151F')
$accent = [Windows.Media.ColorConverter]::ConvertFromString('#CDB8FA')

function Draw-Logo([Windows.Media.DrawingContext]$dc, [double]$x, [double]$y, [double]$size) {
    $scale = $size / 24
    $dc.PushTransform([Windows.Media.TranslateTransform]::new($x, $y))
    $dc.PushTransform([Windows.Media.ScaleTransform]::new($scale, $scale))
    $dc.DrawRoundedRectangle([Windows.Media.SolidColorBrush]::new($tile), $null, [Windows.Rect]::new(0, 0, 24, 24), $radius, $radius)
    $pen = [Windows.Media.Pen]::new([Windows.Media.SolidColorBrush]::new($stroke), $width)
    $pen.StartLineCap = 'Round'; $pen.EndLineCap = 'Round'; $pen.LineJoin = 'Round'
    $dc.DrawGeometry($null, $pen, $geometry)
    $dc.Pop(); $dc.Pop()
}

function Save-Png([Windows.Media.DrawingVisual]$visual, [int]$w, [int]$h, [string]$file) {
    $bitmap = [Windows.Media.Imaging.RenderTargetBitmap]::new($w, $h, 96, 96, [Windows.Media.PixelFormats]::Pbgra32)
    $bitmap.Render($visual)
    $encoder = [Windows.Media.Imaging.PngBitmapEncoder]::new()
    $encoder.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bitmap))
    $stream = [IO.MemoryStream]::new()
    try { $encoder.Save($stream); return ,$stream.ToArray() } finally { $stream.Dispose() }
}

function New-Logo([int]$size) {
    $visual = [Windows.Media.DrawingVisual]::new()
    $dc = $visual.RenderOpen()
    Draw-Logo $dc 0 0 $size
    $dc.Close()
    return Save-Png $visual $size $size
}

# Imagen lateral de Bienvenida y Finalización: proporción 164:314, tamaños recomendados por Inno Setup 6.7.
$sideSizes = @(@(202, 386), @(269, 515), @(336, 643), @(430, 824))
foreach ($s in $sideSizes) {
    $w = $s[0]; $h = $s[1]
    $visual = [Windows.Media.DrawingVisual]::new()
    $dc = $visual.RenderOpen()
    $gradient = [Windows.Media.LinearGradientBrush]::new($top, $bottom, [Windows.Point]::new(0, 0), [Windows.Point]::new(0.4, 1))
    $dc.DrawRectangle($gradient, $null, [Windows.Rect]::new(0, 0, $w, $h))
    $logo = [Math]::Round($w * 0.42)
    Draw-Logo $dc (($w - $logo) / 2) ($h * 0.30) $logo
    $typeface = [Windows.Media.Typeface]::new([Windows.Media.FontFamily]::new('Segoe UI'), 'Normal', 'SemiBold', 'Normal')
    $text = [Windows.Media.FormattedText]::new('Voca', [Globalization.CultureInfo]::InvariantCulture, 'LeftToRight',
        $typeface, $w * 0.16, [Windows.Media.SolidColorBrush]::new($accent), 1.0)
    $dc.DrawText($text, [Windows.Point]::new(($w - $text.Width) / 2, $h * 0.30 + $logo + $h * 0.035))
    $dc.Close()
    [IO.File]::WriteAllBytes((Join-Path $assets "wizard-$w.png"), (Save-Png $visual $w $h))
}

# Imagen chica de la esquina superior: cuadrada, fondo transparente.
foreach ($size in 58, 77, 97, 124) {
    [IO.File]::WriteAllBytes((Join-Path $assets "wizard-small-$size.png"), (New-Logo $size))
}

# Icono de Setup, del desinstalador y de Aplicaciones instaladas: ICO con entradas PNG.
$iconSizes = 16, 20, 24, 32, 40, 48, 64, 256
$images = foreach ($size in $iconSizes) { ,(New-Logo $size) }
$ico = [IO.MemoryStream]::new()
$writer = [IO.BinaryWriter]::new($ico)
$writer.Write([uint16]0); $writer.Write([uint16]1); $writer.Write([uint16]$iconSizes.Count)
$offset = 6 + 16 * $iconSizes.Count
for ($i = 0; $i -lt $iconSizes.Count; $i++) {
    $size = $iconSizes[$i]
    $dim = if ($size -ge 256) { 0 } else { $size }
    $writer.Write([byte]$dim); $writer.Write([byte]$dim); $writer.Write([byte]0); $writer.Write([byte]0)
    $writer.Write([uint16]1); $writer.Write([uint16]32)
    $writer.Write([uint32]$images[$i].Length); $writer.Write([uint32]$offset)
    $offset += $images[$i].Length
}
foreach ($image in $images) { $writer.Write([byte[]]$image) }
$writer.Flush()
[IO.File]::WriteAllBytes((Join-Path $assets 'voca.ico'), $ico.ToArray())
$writer.Dispose()
Get-ChildItem -LiteralPath $assets | Select-Object Name, Length

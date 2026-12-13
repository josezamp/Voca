[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
$root = Split-Path -Parent $PSScriptRoot
$payload = node (Join-Path $root 'browser\build.mjs') --store
if ($LASTEXITCODE -ne 0) { throw 'Fallo el build para Chrome Web Store. Se requiere Node.js 24 o posterior.' }
$files = $payload | ConvertFrom-Json
if (!$files.Count) { throw 'El build no produjo archivos.' }

$folder = Join-Path $root 'artifacts\chrome'
[void][IO.Directory]::CreateDirectory($folder)
$output = Join-Path $folder 'voca-chrome-extension.zip'
$temp = Join-Path $folder ([IO.Path]::GetRandomFileName())
try {
    $zip = [IO.Compression.ZipFile]::Open($temp, [IO.Compression.ZipArchiveMode]::Create)
    try {
        foreach ($file in $files) {
            $entry = $zip.CreateEntry($file.name, [IO.Compression.CompressionLevel]::NoCompression)
            $entry.LastWriteTime = [DateTimeOffset]::new(2000, 1, 1, 0, 0, 0, [TimeSpan]::Zero)
            $bytes = [Convert]::FromBase64String($file.data)
            $stream = $entry.Open()
            try { $stream.Write($bytes, 0, $bytes.Length) } finally { $stream.Dispose() }
        }
    } finally { $zip.Dispose() }

    # Reabrir y comparar cada ruta y cada byte con el build validado antes de entregar el ZIP.
    $zip = [IO.Compression.ZipFile]::OpenRead($temp)
    try {
        if ($zip.Entries.Count -ne $files.Count) { throw 'Cantidad de archivos inesperada.' }
        for ($i = 0; $i -lt $files.Count; $i++) {
            $entry = $zip.Entries[$i]
            $stream = $entry.Open()
            $buffer = [IO.MemoryStream]::new()
            try {
                $stream.CopyTo($buffer)
                if ($entry.FullName -cne $files[$i].name -or [Convert]::ToBase64String($buffer.ToArray()) -cne $files[$i].data) {
                    throw "Entrada de ZIP incorrecta: $($entry.FullName)"
                }
            } finally { $stream.Dispose(); $buffer.Dispose() }
        }
    } finally { $zip.Dispose() }
    Move-Item -LiteralPath $temp -Destination $output -Force
    Get-FileHash -LiteralPath $output -Algorithm SHA256
} finally {
    if (Test-Path -LiteralPath $temp) { Remove-Item -LiteralPath $temp }
}

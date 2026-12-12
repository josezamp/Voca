using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Voca.Api.Common;

public static class TextNormalizer
{
    // Minúsculas, sin diacríticos ni signos repetidos y con espacios simples. Sirve para buscar, no para identificar.
    public static string Normalize(string value)
    {
        var decomposed = value.Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);
        bool space = false;
        foreach (var c in decomposed)
        {
            var category = CharUnicodeInfo.GetUnicodeCategory(c);
            if (category == UnicodeCategory.NonSpacingMark) continue;
            if (char.IsLetterOrDigit(c))
            {
                if (space && builder.Length > 0) builder.Append(' ');
                builder.Append(char.ToLowerInvariant(c));
                space = false;
            }
            else space = true;
        }
        return builder.ToString().Normalize(NormalizationForm.FormC);
    }

    // Quita caracteres de control y espacios sobrantes de un texto enviado por un cliente o un proveedor.
    public static string Clean(string value)
    {
        var builder = new StringBuilder(value.Length);
        foreach (var c in value) builder.Append(char.IsControl(c) ? ' ' : c);
        return string.Join(' ', builder.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }
}

// Caché en memoria con tope de entradas: cada una declara su tamaño.
public sealed class BoundedCache() : Microsoft.Extensions.Caching.Memory.MemoryCache(
    new Microsoft.Extensions.Caching.Memory.MemoryCacheOptions { SizeLimit = 10_000 });

public static class ContentHash
{
    // Hash del contenido tal como lo entregó el proveedor, con finales de línea unificados.
    // Permite detectar cambios sin conservar ni redistribuir el texto.
    public static string Compute(string content)
    {
        var normalized = content.TrimStart('﻿').Replace("\r\n", "\n").Replace('\r', '\n').TrimEnd();
        return "sha256:" + Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(normalized)));
    }
}

// Identificadores UUID v7 estrictamente crecientes dentro del proceso. Guid.CreateVersion7 solo ordena por
// milisegundo: dos creados en el mismo instante quedan en orden aleatorio. Sirve cuando el orden de creación
// tiene significado, como el de las candidatas que devuelve un proveedor.
public static class SequentialIds
{
    private static readonly Lock Gate = new();
    private static long last;

    public static Guid Next()
    {
        long now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        lock (Gate) now = last = Math.Max(now, last + 1);
        return Guid.CreateVersion7(DateTimeOffset.FromUnixTimeMilliseconds(now));
    }

    // Milisegundos del identificador: los primeros 48 bits de un UUID v7.
    public static long Timestamp(Guid id)
    {
        Span<byte> bytes = stackalloc byte[16];
        id.TryWriteBytes(bytes, bigEndian: true, out _);
        return (long)(System.Buffers.Binary.BinaryPrimitives.ReadUInt64BigEndian(bytes) >> 16);
    }
}

// Consultas a probar en orden contra un proveedor que exige que el artista coincida con el suyo: la literal,
// con el artista principal («A, B y C» → «A») y con el título sin agregados entre paréntesis o corchetes.
// Es la misma regla que usa el escritorio en su búsqueda directa.
public static partial class SearchVariants
{
    public static (string Title, string Artist)[] For(string title, string artist)
    {
        title = title.Trim();
        artist = artist.Trim();
        var primary = Separators().Split(artist).FirstOrDefault(part => part.Trim().Length > 0)?.Trim() ?? artist;
        var clean = Extras().Replace(title, " ").Trim();
        if (clean.Length == 0) clean = title;
        return new[] { (title, artist), (title, primary), (clean, primary) }.Distinct().ToArray();
    }

    [System.Text.RegularExpressions.GeneratedRegex(@"\s*[,;/&+]\s*|\s+(?:feat\.?|ft\.?|featuring|y|and|x|con|with)\s+",
        System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant)]
    private static partial System.Text.RegularExpressions.Regex Separators();

    [System.Text.RegularExpressions.GeneratedRegex(@"\s*[\(\[][^\)\]]*[\)\]]")]
    private static partial System.Text.RegularExpressions.Regex Extras();
}

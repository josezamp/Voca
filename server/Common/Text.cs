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

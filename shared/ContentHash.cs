using System.Security.Cryptography;
using System.Text;

namespace Voca.Shared;

// Identidad de una versión de letra. Este archivo se compila tal cual en Voca.Api y en Voca Desktop: el servidor
// lo aplica al contenido que recibe del proveedor y el escritorio al que descarga, y solo si ambos hashes
// coinciden una valoración corresponde a esa versión. Cambiar la normalización invalida todas las identidades.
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

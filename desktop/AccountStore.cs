using System.IO;
using System.Security.Cryptography;
using System.Text.Json;

namespace Voca;

// Guarda el refresh token cifrado con DPAPI para el usuario actual de Windows: otro usuario del equipo, u otro
// equipo con una copia del archivo, no puede leerlo. Nunca se escribe en texto plano, en la configuración ni
// en registros, y la extensión del navegador no lo recibe.
internal sealed class ProtectedAccountStore(string file) : IAccountStore
{
    private static readonly byte[] Entropy = "Voca.Account.v1"u8.ToArray();

    public StoredAccount? Read()
    {
        try
        {
            if (!File.Exists(file)) return null;
            var plain = ProtectedData.Unprotect(File.ReadAllBytes(file), Entropy, DataProtectionScope.CurrentUser);
            return JsonSerializer.Deserialize<StoredAccount>(plain) is { RefreshToken.Length: > 0 } stored ? stored : null;
        }
        // Un archivo dañado, de otro usuario o ilegible equivale a no tener sesión.
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or CryptographicException or JsonException)
        {
            return null;
        }
    }

    public void Write(StoredAccount account)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            var data = ProtectedData.Protect(JsonSerializer.SerializeToUtf8Bytes(account), Entropy, DataProtectionScope.CurrentUser);
            // Se reemplaza de una vez: un corte a mitad de la escritura no deja un archivo a medias.
            string temp = file + ".tmp";
            File.WriteAllBytes(temp, data);
            File.Move(temp, file, overwrite: true);
        }
        // Sin poder guardar, la sesión dura mientras Voca siga abierta.
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or CryptographicException) { }
    }

    public void Clear()
    {
        try
        {
            File.Delete(file);
            File.Delete(file + ".tmp");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }
}

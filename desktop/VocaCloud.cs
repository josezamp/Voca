using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

namespace Voca;

// Configuración de Voca Cloud en un solo lugar. La dirección viene de appsettings.json, junto a Voca.exe:
// { "VocaCloud": { "Enabled": true, "Url": "https://..." } }. Las variables de entorno tienen prioridad:
// VOCA_CLOUD_URL reemplaza la dirección y VOCA_CLOUD=off lo desactiva. Sin dirección válida, Voca funciona sin él.
internal sealed record CloudSettings(Uri? BaseAddress)
{
    public bool Enabled => BaseAddress is not null;

    public static CloudSettings FromEnvironment(Func<string, string?> read) => Load(null, read);

    public static CloudSettings Load(string? file, Func<string, string?> read)
    {
        bool enabled = true;
        string? value = null;
        try
        {
            if (file is not null && File.Exists(file))
            {
                using var json = JsonDocument.Parse(File.ReadAllBytes(file),
                    new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
                if (json.RootElement.ValueKind == JsonValueKind.Object &&
                    json.RootElement.TryGetProperty("VocaCloud", out var cloud) && cloud.ValueKind == JsonValueKind.Object)
                {
                    if (cloud.TryGetProperty("Enabled", out var flag) && flag.ValueKind == JsonValueKind.False) enabled = false;
                    if (cloud.TryGetProperty("Url", out var url) && url.ValueKind == JsonValueKind.String) value = url.GetString();
                }
            }
        }
        // Un archivo dañado no impide abrir Voca: se sigue sin Voca Cloud, salvo que el entorno lo configure.
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { }
        if (read("VOCA_CLOUD")?.Trim().ToLowerInvariant() is "0" or "off" or "false" or "no") enabled = false;
        if (read("VOCA_CLOUD_URL") is { } custom && !string.IsNullOrWhiteSpace(custom)) value = custom;
        return new(enabled ? Validate(value) : null);
    }

    private static Uri? Validate(string? value)
    {
        value = value?.Trim();
        if (string.IsNullOrEmpty(value) || !Uri.TryCreate(value.EndsWith('/') ? value : value + "/", UriKind.Absolute, out var uri))
            return null;
        // HTTPS obligatorio salvo para un servidor de desarrollo en el mismo equipo.
        bool allowed = uri.Scheme == Uri.UriSchemeHttps || (uri.Scheme == Uri.UriSchemeHttp && uri.IsLoopback);
        return allowed && string.IsNullOrEmpty(uri.Query) && string.IsNullOrEmpty(uri.UserInfo) ? uri : null;
    }
}

// Pide al catálogo las letras conocidas para un video. Solo envía el identificador del video, título, artista
// y duración: nunca archivos locales, desfases ni historial. Devuelve null si el servicio no sirve ahora,
// para que el llamador use LRCLIB directamente.
internal sealed class VocaCloudClient(HttpClient http)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static readonly TimeSpan Pause = TimeSpan.FromMinutes(2);
    private DateTimeOffset pausedUntil;

    public async Task<LrclibTrack[]?> FindAsync(PlaybackFrame track, CancellationToken token)
    {
        if (track.Id is null || DateTimeOffset.UtcNow < pausedUntil) return null;
        long? durationMs = track.DurationSeconds is > 0 and < 86400 ? (long)Math.Round(track.DurationSeconds.Value * 1000) : null;
        var body = new ResolveBody("youtube", track.Id, track.Title, track.Artist, durationMs);
        try
        {
            using var response = await http.PostAsJsonAsync("api/v1/catalog/resolve", body, Json, token);
            if (!response.IsSuccessStatusCode)
            {
                // Tras un 429 o una falla del servidor se espera antes de volver a consultarlo.
                var retry = response.Headers.RetryAfter?.Delta;
                if (response.StatusCode == HttpStatusCode.TooManyRequests || (int)response.StatusCode >= 500)
                    pausedUntil = DateTimeOffset.UtcNow + (retry is { } r && r > TimeSpan.Zero && r < TimeSpan.FromHours(1) ? r : Pause);
                return null;
            }
            var result = await response.Content.ReadFromJsonAsync<ResolveResult>(Json, token);
            // El catálogo guarda el título y el artista que envió el primer cliente. Si no son los de esta
            // canción, sus candidatas pueden ser de otra: se descartan y se busca directamente en LRCLIB.
            if (result?.Track is not { } known || !SameSong(known, track)) return null;
            var found = (result.Candidates ?? [])
                .Where(c => c is not null && c.Provider == "lrclib" && c.IsSynchronized &&
                    long.TryParse(c.ExternalId, NumberStyles.None, null, out long id) && id > 0)
                .Select(c => new LrclibTrack(long.Parse(c!.ExternalId!), c.Title, c.Artist, c.Album,
                    c.DurationMs is > 0 ? c.DurationMs / 1000d : null, false, SyncedLyrics: null)
                {
                    // Sin identidad completa (un servidor anterior, o una versión sin hash) no hay valoraciones.
                    Cloud = c.Identity(known.Id), Rating = c.PublicRating, RatingsExpected = true
                })
                .DistinctBy(c => c.Id).ToArray();
            // Si el servidor no pudo consultar a LRCLIB, una lista vacía no significa que no haya letras.
            if (found.Length == 0 && result.LyricsLookup is "unavailable" or "deferred" or "disabled" or "metadataMismatch") return null;
            return found;
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { throw; }
        // Desactivado en Privacidad: no es una falla del servidor y no hay nada que esperar al reactivarlo.
        catch (PrivacyBlockedException) { return null; }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or IOException or OperationCanceledException or NotSupportedException)
        {
            pausedUntil = DateTimeOffset.UtcNow + Pause;
            return null;
        }
    }

    private static bool SameSong(TrackResult known, PlaybackFrame track)
    {
        string artist = Normalize(track.Artist), knownArtist = Normalize(known.Artist ?? "");
        return Normalize(known.Title ?? "") == Normalize(track.Title) &&
            (artist.Length == 0 || knownArtist.Length == 0 || artist == knownArtist);
    }

    // Misma comparación que usa el servidor: minúsculas, sin diacríticos ni signos, espacios simples.
    internal static string Normalize(string value)
    {
        var builder = new StringBuilder(value.Length);
        bool space = false;
        foreach (var c in value.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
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

    private sealed record ResolveBody(string Provider, string ExternalId, string Title, string Artist, long? DurationMs);
    private sealed record ResolveResult(TrackResult? Track, string? LyricsLookup, CloudCandidate?[]? Candidates);
    private sealed record TrackResult(Guid? Id, string? Title, string? Artist);
}

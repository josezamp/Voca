using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;

namespace Voca;

// Configuración de Voca Cloud en un solo lugar. Sin VOCA_CLOUD_URL el servicio queda desactivado y Voca
// funciona como antes; VOCA_CLOUD=off lo desactiva aunque haya una dirección configurada.
internal sealed record CloudSettings(Uri? BaseAddress)
{
    public bool Enabled => BaseAddress is not null;

    public static CloudSettings FromEnvironment(Func<string, string?> read)
    {
        if (read("VOCA_CLOUD")?.Trim().ToLowerInvariant() is "0" or "off" or "false" or "no") return new((Uri?)null);
        var value = read("VOCA_CLOUD_URL")?.Trim();
        if (string.IsNullOrEmpty(value) || !Uri.TryCreate(value.EndsWith('/') ? value : value + "/", UriKind.Absolute, out var uri))
            return new((Uri?)null);
        // HTTPS obligatorio salvo para un servidor de desarrollo en el mismo equipo.
        bool allowed = uri.Scheme == Uri.UriSchemeHttps || (uri.Scheme == Uri.UriSchemeHttp && uri.IsLoopback);
        return new(allowed && string.IsNullOrEmpty(uri.Query) && string.IsNullOrEmpty(uri.UserInfo) ? uri : null);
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
            var found = (result?.Candidates ?? [])
                .Where(c => c is not null && c.Provider == "lrclib" && c.IsSynchronized &&
                    long.TryParse(c.ExternalId, System.Globalization.NumberStyles.None, null, out long id) && id > 0)
                .Select(c => new LrclibTrack(long.Parse(c!.ExternalId!), c.Title, c.Artist, c.Album,
                    c.DurationMs is > 0 ? c.DurationMs / 1000d : null, false, SyncedLyrics: null))
                .DistinctBy(c => c.Id).ToArray();
            // Si el servidor no pudo consultar a LRCLIB, una lista vacía no significa que no haya letras.
            if (found.Length == 0 && result?.LyricsLookup is "unavailable" or "deferred" or "disabled") return null;
            return found;
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { throw; }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or IOException or OperationCanceledException or NotSupportedException)
        {
            pausedUntil = DateTimeOffset.UtcNow + Pause;
            return null;
        }
    }

    private sealed record ResolveBody(string Provider, string ExternalId, string Title, string Artist, long? DurationMs);
    private sealed record ResolveResult(string? LyricsLookup, CandidateResult?[]? Candidates);
    private sealed record CandidateResult(string? Provider, string? ExternalId, bool IsSynchronized, string? Title,
        string? Artist, string? Album, long? DurationMs);
}

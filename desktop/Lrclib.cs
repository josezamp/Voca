using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;

namespace Voca;

internal sealed record LrclibTrack(long Id, string? TrackName, string? ArtistName, string? AlbumName,
    double? Duration, bool Instrumental, string? SyncedLyrics)
{
    public static string FormatDuration(double? seconds) => seconds is > 0 and < int.MaxValue
        ? $"{(int)seconds / 60}:{(int)seconds % 60:00}" : "—";
    public string Detail => string.Join(" · ", new[] { ArtistName, AlbumName, FormatDuration(Duration) }
        .Where(s => !string.IsNullOrWhiteSpace(s)));
}

internal sealed class LrclibClient(HttpClient http)
{
    private DateTimeOffset retryAfter;

    public async Task<LrclibTrack[]> FindAsync(string title, string artist, double? duration, CancellationToken token)
    {
        if (DateTimeOffset.UtcNow < retryAfter) throw BackoffMessage();
        string query = "search?track_name=" + Uri.EscapeDataString(title.Trim());
        if (!string.IsNullOrWhiteSpace(artist)) query += "&artist_name=" + Uri.EscapeDataString(artist.Trim());
        using var response = await http.GetAsync(query, token);
        if (response.StatusCode == HttpStatusCode.TooManyRequests)
        {
            var retry = response.Headers.RetryAfter;
            retryAfter = retry?.Date ?? DateTimeOffset.UtcNow.Add(retry?.Delta ?? TimeSpan.FromSeconds(60));
            throw BackoffMessage();
        }
        if (response.StatusCode == HttpStatusCode.NotFound) return [];
        response.EnsureSuccessStatusCode();
        var rows = await response.Content.ReadFromJsonAsync<LrclibTrack?[]>(token) ?? [];
        return rows.OfType<LrclibTrack>()
            .Where(row => row.Id > 0 && !row.Instrumental && !string.IsNullOrWhiteSpace(row.SyncedLyrics))
            .OrderByDescending(row => string.Equals(title.Trim(), row.TrackName, StringComparison.OrdinalIgnoreCase))
            .ThenBy(row => duration.HasValue && row.Duration is > 0 ? Math.Abs(duration.Value - row.Duration.Value) : double.MaxValue)
            .DistinctBy(row => row.Id).ToArray();
    }

    // Descarga una letra elegida a partir de su identificador estable, por ejemplo una candidata de Voca Cloud.
    public async Task<LrclibTrack?> GetAsync(long id, CancellationToken token)
    {
        if (DateTimeOffset.UtcNow < retryAfter) throw BackoffMessage();
        using var response = await http.GetAsync("get/" + id.ToString(System.Globalization.CultureInfo.InvariantCulture), token);
        if (response.StatusCode == HttpStatusCode.TooManyRequests)
        {
            var retry = response.Headers.RetryAfter;
            retryAfter = retry?.Date ?? DateTimeOffset.UtcNow.Add(retry?.Delta ?? TimeSpan.FromSeconds(60));
            throw BackoffMessage();
        }
        if (response.StatusCode == HttpStatusCode.NotFound) return null;
        response.EnsureSuccessStatusCode();
        var row = await response.Content.ReadFromJsonAsync<LrclibTrack>(token);
        return row is not null && row.Id == id ? row : null;
    }

    private HttpRequestException BackoffMessage() => new(
        $"LRCLIB pidió esperar. Reintentá en {Math.Max(1, Math.Ceiling((retryAfter - DateTimeOffset.UtcNow).TotalSeconds))} s.",
        null, HttpStatusCode.TooManyRequests);
}

// One session per video. A new query supersedes the preceding request even if the transport finishes late.
// Con Voca Cloud activo, la búsqueda automática consulta primero el catálogo y recurre a LRCLIB si no hay respuesta útil.
internal sealed class LyricsSearch(LrclibClient client, VocaCloudClient? cloud = null) : IDisposable
{
    private CancellationTokenSource? pending;
    public event Action? Changed;
    public LrclibTrack[] Results { get; private set; } = [];
    public string Message { get; private set; } = "";
    public bool Started { get; private set; }

    public async Task RunAsync(string title, string artist, double? duration, bool debounce = false, PlaybackFrame? track = null)
    {
        pending?.Cancel();
        using var request = new CancellationTokenSource();
        pending = request;
        Started = true;
        Results = [];
        Message = "Buscando en LRCLIB…";
        Changed?.Invoke();
        try
        {
            if (debounce) await Task.Delay(700, request.Token);
            LrclibTrack[]? found = null;
            if (cloud is not null && track is not null)
            {
                found = await cloud.FindAsync(track, request.Token);
                if (found is { Length: 0 }) found = null;
            }
            bool fromCloud = found is not null;
            found ??= await client.FindAsync(title, artist, duration, request.Token);
            request.Token.ThrowIfCancellationRequested();
            Results = found;
            Message = found.Length switch {
                0 => "Sin letras sincronizadas. Probá con otro título o artista.",
                1 => "Una versión sincronizada", _ => $"{found.Length} versiones sincronizadas"
            } + (fromCloud ? " · Voca Cloud" : "");
        }
        catch (OperationCanceledException) when (request.IsCancellationRequested) { }
        catch (Exception ex) when (ex is HttpRequestException or IOException or JsonException or OperationCanceledException)
        {
            if (!request.IsCancellationRequested)
                Message = ex is HttpRequestException { StatusCode: HttpStatusCode.TooManyRequests } ? ex.Message :
                    "No se pudo consultar LRCLIB. Revisá la conexión y reintentá.";
        }
        finally
        {
            if (ReferenceEquals(pending, request))
            {
                pending = null;
                Changed?.Invoke();
            }
        }
    }

    public void Dispose()
    {
        pending?.Cancel();
        pending = null;
    }
}

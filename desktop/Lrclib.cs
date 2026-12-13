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

    // Lo que sigue no viene de LRCLIB: lo agrega Voca al armar la lista y no participa del JSON del proveedor.
    // Cloud: identidad en Voca Cloud; null en los resultados directos de LRCLIB, que no admiten valoraciones.
    [System.Text.Json.Serialization.JsonIgnore] public CloudIdentity? Cloud { get; init; }
    [System.Text.Json.Serialization.JsonIgnore] public CandidateRating? Rating { get; init; }
    // Con Voca Cloud activo, un resultado sin identidad dice «Valoraciones no disponibles» en vez de «Sin valoraciones».
    [System.Text.Json.Serialization.JsonIgnore] public bool RatingsExpected { get; init; }
    // Es la versión guardada para el tema que suena.
    [System.Text.Json.Serialization.JsonIgnore] public bool InUse { get; init; }

    // Tercera línea del selector: proveedor, valoración pública y si es la versión en uso.
    [System.Text.Json.Serialization.JsonIgnore]
    public string Source => string.Join(" · ", new[]
    {
        "LRCLIB", Rating is not null && Cloud is not null ? Rating.Text : RatingsExpected ? "Valoraciones no disponibles" : null,
        InUse ? "En uso" : null
    }.Where(s => s is not null));
}

internal sealed class LrclibClient(HttpClient http)
{
    private DateTimeOffset retryAfter;

    // LRCLIB no encuentra nada si el artista no coincide con el suyo, por ejemplo «A, B y C» frente a «A».
    // Si la búsqueda literal queda vacía se reintenta con el artista principal y luego sin los agregados del título.
    public async Task<LrclibTrack[]> FindAsync(string title, string artist, double? duration, CancellationToken token)
    {
        foreach (var (t, a) in AutoMatch.SearchVariants(title, artist))
        {
            var found = await SearchAsync(t, a, duration, token);
            if (found.Length > 0) return found;
        }
        return [];
    }

    private async Task<LrclibTrack[]> SearchAsync(string title, string artist, double? duration, CancellationToken token)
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

// Decide si una candidata es lo bastante segura para mostrarla sin preguntar: mismo título, artista compatible
// y duración casi idéntica. Ante la duda no elige nada y la persona decide en Buscar letra.
internal static class AutoMatch
{
    public const double ToleranceSeconds = 2;

    public static LrclibTrack? Pick(IEnumerable<LrclibTrack> candidates, string title, string artist, double? duration)
    {
        string wantedTitle = Normalize(title), wantedArtist = Normalize(artist);
        if (duration is not > 0 || wantedTitle.Length == 0 || wantedArtist.Length == 0) return null;
        // MinBy conserva el orden de la búsqueda cuando dos candidatas quedan a la misma distancia.
        return candidates
            .Where(c => c.Duration is > 0 && Math.Abs(c.Duration.Value - duration.Value) <= ToleranceSeconds &&
                Normalize(c.TrackName) == wantedTitle && SameArtist(c.ArtistName ?? "", artist))
            .MinBy(c => Math.Abs(c.Duration!.Value - duration.Value));
    }

    // Consultas a probar en orden: la literal, con el artista principal y sin los agregados del título.
    public static (string Title, string Artist)[] SearchVariants(string title, string artist)
    {
        title = title.Trim();
        artist = artist.Trim();
        string primary = PrimaryArtist(artist), clean = Extras.Replace(title, " ").Trim();
        if (clean.Length == 0) clean = title;
        return new[] { (title, artist), (title, primary), (clean, primary) }.Distinct().ToArray();
    }

    private static readonly System.Text.RegularExpressions.Regex
        Separators = new(@"\s*[,;/&+]\s*|\s+(?:feat\.?|ft\.?|featuring|y|and|x|con|with)\s+",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant),
        Extras = new(@"\s*[\(\[][^\)\]]*[\)\]]");

    // «Maria Becerra, El Alfa y XROSS» → «Maria Becerra».
    private static string PrimaryArtist(string artist) =>
        Separators.Split(artist).FirstOrDefault(part => part.Trim().Length > 0)?.Trim() ?? artist;

    // «Banda» coincide con «Banda, Invitada»: alcanza con que un nombre contenga al otro en palabras completas
    // o con que el artista principal sea el mismo, porque cada fuente escribe distinto a los invitados.
    private static bool SameArtist(string candidate, string wanted)
    {
        string a = Normalize(candidate), b = Normalize(wanted);
        if (a.Length == 0 || b.Length == 0) return false;
        string first = Normalize(PrimaryArtist(candidate));
        return $" {a} ".Contains($" {b} ", StringComparison.Ordinal) || $" {b} ".Contains($" {a} ", StringComparison.Ordinal) ||
            (first.Length > 0 && first == Normalize(PrimaryArtist(wanted)));
    }

    // Minúsculas, sin diacríticos y con los signos convertidos en espacios simples.
    private static string Normalize(string? value)
    {
        var builder = new System.Text.StringBuilder();
        bool space = false;
        foreach (var c in (value ?? "").Normalize(System.Text.NormalizationForm.FormD))
        {
            if (System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) == System.Globalization.UnicodeCategory.NonSpacingMark) continue;
            if (!char.IsLetterOrDigit(c)) { space = true; continue; }
            if (space && builder.Length > 0) builder.Append(' ');
            builder.Append(char.ToLowerInvariant(c));
            space = false;
        }
        return builder.ToString();
    }
}

// One session per video. A new query supersedes the preceding request even if the transport finishes late.
// Con Voca Cloud activo, la búsqueda automática consulta primero el catálogo y recurre a LRCLIB si no hay respuesta útil.
// La configuración de privacidad decide en cada búsqueda qué servicios se consultan.
internal sealed class LyricsSearch(LrclibClient client, VocaCloudClient? cloud = null, PrivacyService? privacy = null) : IDisposable
{
    public const string Disabled = "Las búsquedas en línea están desactivadas en Privacidad.",
        Pending = "Todavía no elegiste qué puede consultar Voca. Abrí Privacidad en el menú.";

    private CancellationTokenSource? pending;
    public event Action? Changed;
    public LrclibTrack[] Results { get; private set; } = [];
    public string Message { get; private set; } = "";
    public bool Started { get; private set; }

    // Cuánto se espera, como máximo, el cuadro que trae la duración del tema.
    private static readonly TimeSpan DurationWait = TimeSpan.FromSeconds(2);

    // latest devuelve el cuadro más reciente del reproductor. El primer cuadro de un tema suele llegar sin
    // duración: la búsqueda automática espera un momento el que la trae, para que Voca Cloud la reciba y las
    // candidatas se ordenen por cercanía. Si no llega, se busca igual.
    public async Task RunAsync(string title, string artist, double? duration, bool debounce = false, PlaybackFrame? track = null,
        Func<PlaybackFrame>? latest = null)
    {
        pending?.Cancel();
        using var request = new CancellationTokenSource();
        pending = request;
        Started = true;
        Results = [];
        // Sin LRCLIB no hay búsqueda posible: ni directa ni a través del catálogo.
        bool lrclib = privacy?.Lrclib ?? true;
        Message = lrclib ? "Buscando en LRCLIB…" : Disabled;
        Changed?.Invoke();
        try
        {
            if (!lrclib) return;
            if (debounce) await Task.Delay(700, request.Token);
            if (latest is not null && track is not null)
            {
                bool SameTrack(PlaybackFrame now) => now.Id == track.Id && now.Title.Length > 0 && now.Title != now.Id;
                var deadline = DateTime.UtcNow + DurationWait;
                while (latest() is { DurationSeconds: null } waiting && SameTrack(waiting) && DateTime.UtcNow < deadline)
                    await Task.Delay(100, request.Token);
                if (latest() is { } now && SameTrack(now))
                    (track, title, artist, duration) = (now, now.Title, now.Artist, now.DurationSeconds ?? duration);
            }
            LrclibTrack[]? found = null;
            bool community = cloud is not null && (privacy?.Community ?? true);
            if (cloud is not null && track is not null && (privacy?.Catalog ?? true))
            {
                found = await cloud.FindAsync(track, request.Token);
                if (found is { Length: 0 }) found = null;
            }
            bool fromCloud = found is not null;
            found ??= await client.FindAsync(title, artist, duration, request.Token);
            request.Token.ThrowIfCancellationRequested();
            // Los resultados directos de LRCLIB no tienen asociación ni versión en Voca Cloud: no llevan valoraciones.
            if (!fromCloud && community) found = Array.ConvertAll(found, r => r with { RatingsExpected = true });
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
                Message = ex is PrivacyBlockedException ? Disabled :
                    ex is HttpRequestException { StatusCode: HttpStatusCode.TooManyRequests } ? ex.Message :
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

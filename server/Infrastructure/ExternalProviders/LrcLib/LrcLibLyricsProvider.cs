using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Threading.RateLimiting;
using Microsoft.Extensions.Options;
using Polly.CircuitBreaker;
using Polly.Timeout;
using Voca.Api.Common;
using Voca.Api.Configuration;
using Voca.Api.Domain;
using Voca.Api.Features.Providers;
using Voca.Shared;

namespace Voca.Api.Infrastructure.ExternalProviders.LrcLib;

// Búsqueda en LRCLIB. Usa /api/search, que devuelve el contenido: se calcula el hash y se descarta el texto.
// LRCLIB no publica una licencia para las letras, así que el servidor no las guarda ni las redistribuye.
public sealed class LrcLibLyricsProvider(HttpClient http, LrcLibGate gate, IOptions<LrcLibOptions> options,
    ILogger<LrcLibLyricsProvider> logger) : ILyricsProvider
{
    public const string ProviderName = "lrclib";
    public const string HttpClientName = "lrclib";
    private const int MaxRows = 50, MaxContentChars = 512 * 1024;

    public string Name => ProviderName;

    public async Task<IReadOnlyList<LyricsCandidate>> SearchAsync(TrackSearchRequest request, CancellationToken cancellationToken)
    {
        using var lease = await gate.AcquireAsync(cancellationToken);
        var query = "search?track_name=" + Uri.EscapeDataString(request.Title);
        if (!string.IsNullOrWhiteSpace(request.Artist)) query += "&artist_name=" + Uri.EscapeDataString(request.Artist);

        HttpResponseMessage response;
        try
        {
            response = await http.GetAsync(query, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch (Exception ex) when (ex is TimeoutRejectedException or TaskCanceledException)
        { throw Fail(ProviderFailure.Timeout, ex); }
        catch (Exception ex) when (ex is BrokenCircuitException or HttpRequestException)
        { throw Fail(ProviderFailure.Unavailable, ex); }

        using (response)
        {
            if (response.StatusCode == HttpStatusCode.TooManyRequests)
            {
                var retry = response.Headers.RetryAfter;
                gate.BackOff(retry?.Delta ?? (retry?.Date is { } date ? date - DateTimeOffset.UtcNow : null));
                throw Fail(ProviderFailure.RateLimited);
            }
            if (response.StatusCode == HttpStatusCode.NotFound) return [];
            if (!response.IsSuccessStatusCode) throw Fail(ProviderFailure.Unavailable);
            if (response.Content.Headers.ContentLength > options.Value.MaxResponseBytes) throw Fail(ProviderFailure.InvalidResponse);
            try
            {
                await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
                using var document = await JsonDocument.ParseAsync(stream, default, cancellationToken);
                return Parse(document.RootElement, request);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
            catch (Exception ex) when (ex is JsonException or HttpRequestException or IOException or TimeoutRejectedException or TaskCanceledException)
            { throw Fail(ex is JsonException ? ProviderFailure.InvalidResponse : ProviderFailure.Timeout, ex); }
        }
    }

    private LyricsProviderException Fail(ProviderFailure failure, Exception? inner = null)
    {
        // Solo el tipo de falla: las consultas incluyen títulos que no hace falta registrar.
        logger.LogWarning("LRCLIB falló con {Failure}", failure);
        return new(ProviderName, failure, inner);
    }

    internal IReadOnlyList<LyricsCandidate> Parse(JsonElement root, TrackSearchRequest request)
    {
        if (root.ValueKind != JsonValueKind.Array) throw Fail(ProviderFailure.InvalidResponse);
        var candidates = new List<LyricsCandidate>();
        int skipped = 0;
        foreach (var row in root.EnumerateArray().Take(MaxRows))
        {
            if (TryRead(row) is { } candidate) candidates.Add(candidate);
            else skipped++;
        }
        if (skipped > 0) logger.LogInformation("LRCLIB devolvió {Skipped} registros descartados", skipped);
        return candidates
            .DistinctBy(c => c.ExternalId)
            .OrderByDescending(c => c.IsSynchronized)
            .ThenBy(c => request.DurationMs is { } d && c.DurationMs is { } m ? Math.Abs(d - m) : int.MaxValue)
            .ToArray();
    }

    // Registros con campos fuera de rango o sin letra se descartan sin invalidar el resto.
    private static LyricsCandidate? TryRead(JsonElement row)
    {
        if (row.ValueKind != JsonValueKind.Object ||
            !row.TryGetProperty("id", out var idField) || idField.ValueKind != JsonValueKind.Number ||
            !idField.TryGetInt64(out long id) || id <= 0) return null;
        if (row.TryGetProperty("instrumental", out var instrumental) && instrumental.ValueKind == JsonValueKind.True) return null;
        string? title = Text(row, "trackName"), artist = Text(row, "artistName"), album = Text(row, "albumName");
        if (title is null && Text(row, "name") is { } name) title = name;
        if (new[] { title, artist, album }.Any(v => v is { Length: > FieldLimitsText })) return null;
        int? duration = null;
        if (row.TryGetProperty("duration", out var field) && field.ValueKind == JsonValueKind.Number &&
            field.TryGetDouble(out double seconds))
        {
            if (!double.IsFinite(seconds) || seconds < 0 || seconds > 24 * 3600) return null;
            duration = seconds > 0 ? (int)Math.Round(seconds * 1000) : null;
        }
        string? synced = Content(row, "syncedLyrics"), plain = Content(row, "plainLyrics");
        if (synced == string.Empty || plain == string.Empty) return null;
        var content = synced ?? plain;
        if (content is null) return null;
        return new(ProviderName, id.ToString(CultureInfo.InvariantCulture),
            title is null ? null : TextNormalizer.Clean(title), artist is null ? null : TextNormalizer.Clean(artist),
            album is null ? null : TextNormalizer.Clean(album), duration,
            synced is not null ? LyricsFormat.Lrc : LyricsFormat.PlainText, synced is not null,
            ContentHash.Compute(content), ExternalRevision: null);
    }

    private const int FieldLimitsText = Persistence.FieldLimits.Text;

    private static string? Text(JsonElement row, string key) =>
        row.TryGetProperty(key, out var field) && field.ValueKind == JsonValueKind.String &&
        field.GetString() is { } value && !string.IsNullOrWhiteSpace(value) ? value : null;

    // null: el registro no tiene ese contenido. Vacío: contenido presente pero inválido (demasiado largo).
    private static string? Content(JsonElement row, string key)
    {
        var value = Text(row, key);
        return value is { Length: > MaxContentChars } ? string.Empty : value;
    }
}

// Protege a LRCLIB de ráfagas: presupuesto por minuto, concurrencia limitada y espera tras un 429.
public sealed class LrcLibGate : IDisposable
{
    private readonly FixedWindowRateLimiter budget;
    private readonly SemaphoreSlim concurrency;
    private readonly TimeProvider time;
    private readonly int defaultBackoffSeconds;
    private long blockedUntilTicks;

    public LrcLibGate(IOptions<LrcLibOptions> options, TimeProvider time)
    {
        var value = options.Value;
        this.time = time;
        defaultBackoffSeconds = Math.Max(1, value.DefaultBackoffSeconds);
        budget = new(new FixedWindowRateLimiterOptions
        {
            PermitLimit = Math.Max(1, value.OutboundRequestsPerMinute), Window = TimeSpan.FromMinutes(1), QueueLimit = 0
        });
        concurrency = new(Math.Max(1, value.MaxConcurrentRequests));
    }

    public async Task<IDisposable> AcquireAsync(CancellationToken cancellationToken)
    {
        if (time.GetUtcNow().UtcTicks < Interlocked.Read(ref blockedUntilTicks))
            throw new LyricsProviderException(LrcLibLyricsProvider.ProviderName, ProviderFailure.RateLimited);
        using (var lease = budget.AttemptAcquire())
            if (!lease.IsAcquired) throw new LyricsProviderException(LrcLibLyricsProvider.ProviderName, ProviderFailure.Throttled);
        if (!await concurrency.WaitAsync(TimeSpan.FromSeconds(3), cancellationToken))
            throw new LyricsProviderException(LrcLibLyricsProvider.ProviderName, ProviderFailure.Throttled);
        return new Release(concurrency);
    }

    // LRCLIB pide respetar Retry-After y sumar hasta un 30 % de variación aleatoria.
    public void BackOff(TimeSpan? retryAfter)
    {
        var wait = retryAfter is { } r && r > TimeSpan.Zero ? r : TimeSpan.FromSeconds(defaultBackoffSeconds);
        wait *= 1 + Random.Shared.NextDouble() * 0.3;
        Interlocked.Exchange(ref blockedUntilTicks, (time.GetUtcNow() + wait).UtcTicks);
    }

    public void Dispose()
    {
        budget.Dispose();
        concurrency.Dispose();
    }

    private sealed class Release(SemaphoreSlim semaphore) : IDisposable
    {
        private int released;
        public void Dispose()
        {
            if (Interlocked.Exchange(ref released, 1) == 0) semaphore.Release();
        }
    }
}

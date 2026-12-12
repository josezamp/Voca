using System.Collections.Concurrent;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using Voca.Api.Common;
using Voca.Api.Configuration;

namespace Voca.Api.Features.Providers;

// Une búsquedas iguales en curso y guarda un rato el resultado: varios videos de la misma canción,
// o muchos usuarios escuchándola a la vez, generan una sola consulta externa.
public sealed class ProviderSearch(BoundedCache cache, IOptions<CatalogOptions> options, TimeProvider time)
{
    private readonly ConcurrentDictionary<string, Lazy<Task<IReadOnlyList<LyricsCandidate>>>> inFlight = new();

    public async Task<IReadOnlyList<LyricsCandidate>> SearchAsync(ILyricsProvider provider, TrackSearchRequest request,
        CancellationToken cancellationToken)
    {
        // La duración no participa de la búsqueda en el proveedor; solo ordena los resultados.
        var key = string.Join('|', provider.Name, TextNormalizer.Normalize(request.Title), TextNormalizer.Normalize(request.Artist));
        // La vigencia se mide con el TimeProvider del servicio, el mismo que decide cuándo refrescar una pista.
        if (cache.TryGetValue(key, out Entry? cached) && cached is not null && time.GetUtcNow() < cached.ExpiresAt) return cached.Result;
        var shared = inFlight.GetOrAdd(key, _ => new(() => RunAsync(provider, request, key)));
        // Cada llamador puede cancelar su espera sin cancelar la búsqueda que comparten los demás.
        return await shared.Value.WaitAsync(cancellationToken);
    }

    private async Task<IReadOnlyList<LyricsCandidate>> RunAsync(ILyricsProvider provider, TrackSearchRequest request, string key)
    {
        try
        {
            await Task.Yield();
            // El proveedor aplica sus propios timeouts; aquí no se ata a la solicitud que la inició.
            var result = await provider.SearchAsync(request, CancellationToken.None);
            var lifetime = TimeSpan.FromMinutes(Math.Max(1, options.Value.SearchCacheMinutes));
            cache.Set(key, new Entry(result, time.GetUtcNow() + lifetime),
                new MemoryCacheEntryOptions { AbsoluteExpirationRelativeToNow = lifetime, Size = 1 });
            return result;
        }
        finally { inFlight.TryRemove(key, out _); }
    }

    private sealed record Entry(IReadOnlyList<LyricsCandidate> Result, DateTimeOffset ExpiresAt);
}

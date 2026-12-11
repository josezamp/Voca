using Voca.Api.Domain;

namespace Voca.Api.Features.Providers;

// Contrato común de los proveedores de letras. Un proveedor devuelve referencias y metadatos;
// el texto solo se usa para calcular el hash y no sale de la implementación.
public interface ILyricsProvider
{
    string Name { get; }

    Task<IReadOnlyList<LyricsCandidate>> SearchAsync(TrackSearchRequest request, CancellationToken cancellationToken);
}

public sealed record TrackSearchRequest(string Title, string Artist, string? Album, int? DurationMs);

public sealed record LyricsCandidate(
    string Provider,
    string ExternalId,
    string? Title,
    string? Artist,
    string? Album,
    int? DurationMs,
    LyricsFormat Format,
    bool IsSynchronized,
    string? ContentHash,
    string? ExternalRevision);

public enum ProviderFailure
{
    // Presupuesto local de llamadas agotado: se reintenta en una resolución posterior.
    Throttled,
    // El proveedor pidió esperar (HTTP 429).
    RateLimited,
    Timeout,
    Unavailable,
    InvalidResponse
}

public sealed class LyricsProviderException(string provider, ProviderFailure failure, Exception? inner = null)
    : Exception($"El proveedor {provider} no respondió: {failure}.", inner)
{
    public string Provider { get; } = provider;
    public ProviderFailure Failure { get; } = failure;
}

// Identificadores de grabaciones que acepta el catálogo. Agregar Spotify o Apple Music es sumar una entrada.
public static class TrackSourceProviders
{
    public const string YouTube = "youtube";

    private static readonly Dictionary<string, Func<string, bool>> Validators = new(StringComparer.Ordinal)
    {
        // Mismo formato que valida el escritorio para los videos de YouTube Music.
        [YouTube] = id => id.Length == 11 && id.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_')
    };

    public static bool IsSupported(string provider) => Validators.ContainsKey(provider);

    public static bool IsValidExternalId(string provider, string externalId) =>
        Validators.TryGetValue(provider, out var validate) && validate(externalId);
}

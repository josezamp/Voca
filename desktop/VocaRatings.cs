using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace Voca;

// Candidata tal como la devuelve el catálogo. Los campos de Voca Ratings son opcionales: un servidor anterior
// no los envía y la candidata queda sin identidad, es decir, sin valoraciones.
internal sealed record CloudCandidate(Guid? LyricsId, Guid? VersionId, string? Provider, string? ExternalId, bool IsSynchronized,
    string? RevisionStatus, string? Title, string? Artist, string? Album, long? DurationMs, CloudCandidate.Link? Association,
    Guid? TrackLyricsId, string? ContentHash, CloudCandidate.Stars? Rating)
{
    internal sealed record Link(string? Status);
    internal sealed record Stars(double? Average, int Count, bool Recommended);

    // null si falta algún dato: sin asociación, versión y hash verificables no se habilitan las valoraciones.
    public CloudIdentity? Identity(Guid? trackId) =>
        trackId is { } track && TrackLyricsId is { } link && LyricsId is { } lyrics && VersionId is { } version &&
        !string.IsNullOrEmpty(Provider) && !string.IsNullOrEmpty(ExternalId) && ContentHash is { Length: > 0 } hash
            ? new(track, link, lyrics, version, Provider, ExternalId, hash, RevisionStatus, Association?.Status) : null;

    public CandidateRating? PublicRating => Rating is null ? null : new(Rating.Average, Math.Max(0, Rating.Count), Rating.Recommended);
}

internal enum RatingOutcome
{
    Ok,
    // No hay sesión utilizable (invitado, sesión vencida o rechazada por el servidor).
    SignedOut,
    Forbidden,
    NotFound,
    // La versión ya no es la asociada o el contenido local no coincide: Reason dice cuál.
    Conflict,
    RateLimited,
    Unavailable,
    Invalid,
    // La cuenta cambió mientras la operación estaba en curso: el resultado no se aplica a nadie.
    AccountChanged
}

internal sealed record RatingSummary(double? Average, int Count, int[] Distribution, bool Recommended, bool IsCurrentVersion)
{
    public CandidateRating Rating => new(Average, Count, Recommended);
}

internal readonly record struct RatingReply<T>(RatingOutcome Outcome, T? Value = default, string? Reason = null)
{
    public bool Ok => Outcome == RatingOutcome.Ok;
}

internal static class ReportCategories
{
    // Clave que entiende la API y texto que ve la persona.
    public static readonly (string Key, string Label)[] All =
    [
        ("wrongLyrics", "Letra incorrecta"), ("syncEarly", "Sincronización adelantada"), ("syncLate", "Sincronización atrasada"),
        ("incomplete", "Letra incompleta"), ("wrongRecording", "Grabación incorrecta"), ("other", "Otro")
    ];
}

// Valoraciones y reportes de Voca Cloud. Recibe un HttpClient que apunta únicamente a Voca.Api: el access token
// se agrega por solicitud y nunca pasa por el cliente de LRCLIB. Las consultas públicas van sin token.
// No hay cola sin conexión: una operación se da por hecha solo cuando el servidor la confirma.
internal sealed class VocaRatingsClient(HttpClient http, AccountSession? account = null)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    public static readonly string[] StarNames = ["Incorrecta", "Necesita muchas correcciones", "Aceptable", "Buena", "Excelente"];

    public AccountSession? Account => account;
    public bool SignedIn => account?.State == AccountState.Authenticated;

    private static string Path(CloudIdentity identity, string tail) =>
        $"api/v1/track-lyrics/{identity.TrackLyricsId:D}/versions/{identity.VersionId:D}/{tail}";

    // Pública: promedio, cantidad y distribución. No envía token aunque haya sesión.
    public async Task<RatingReply<RatingSummary>> GetSummaryAsync(CloudIdentity identity, CancellationToken token)
    {
        var (outcome, body, reason) = await SendAsync<SummaryBody>(HttpMethod.Get, Path(identity, "ratings"), null, personal: false, token);
        return body is null ? new(outcome == RatingOutcome.Ok ? RatingOutcome.Unavailable : outcome, null, reason)
            : new(outcome, new(body.Average, Math.Max(0, body.Count), body.Distribution ?? [], body.Recommended, body.IsCurrentVersion));
    }

    // Value: estrellas de la cuenta, o null si todavía no valoró.
    public async Task<RatingReply<int?>> GetMineAsync(CloudIdentity identity, CancellationToken token)
    {
        var (outcome, body, reason) = await SendAsync<MineBody>(HttpMethod.Get, Path(identity, "ratings/me"), null, personal: true, token);
        return new(outcome, body?.Stars, reason);
    }

    // Envía los identificadores y el hash del contenido local, nunca el texto. El servidor los compara con su registro.
    public async Task<RatingReply<int?>> RateAsync(CloudIdentity identity, int stars, CancellationToken token)
    {
        if (stars is < 1 or > 5) return new(RatingOutcome.Invalid);
        var (outcome, body, reason) = await SendAsync<MineBody>(HttpMethod.Put, Path(identity, "ratings/me"),
            new { stars, contentHash = identity.ContentHash }, personal: true, token);
        // Sin el cuerpo que confirma las estrellas guardadas no se informa éxito.
        if (outcome == RatingOutcome.Ok && body?.Stars != stars) return new(RatingOutcome.Unavailable);
        return new(outcome, body?.Stars, reason);
    }

    public async Task<RatingReply<bool>> DeleteAsync(CloudIdentity identity, CancellationToken token)
    {
        var (outcome, _, reason) = await SendAsync<object>(HttpMethod.Delete, Path(identity, "ratings/me"), null, personal: true, token);
        return new(outcome, outcome == RatingOutcome.Ok, reason);
    }

    public async Task<RatingReply<bool>> ReportAsync(CloudIdentity identity, string category, string? description, CancellationToken token)
    {
        description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        var (outcome, _, reason) = await SendAsync<object>(HttpMethod.Post, Path(identity, "reports"),
            new { category, description }, personal: true, token);
        return new(outcome, outcome == RatingOutcome.Ok, reason);
    }

    // Pide al servidor que vuelva a consultar al proveedor las letras de una grabación. Lo hace el servidor,
    // con su presupuesto de llamadas: el escritorio nunca le envía el texto que descargó.
    public async Task<RatingReply<CloudIdentity[]>> RefreshAsync(Guid trackId, CancellationToken token)
    {
        var (outcome, body, reason) = await SendAsync<RefreshBody>(HttpMethod.Post, $"api/v1/tracks/{trackId:D}/lyrics/refresh", null, personal: true, token);
        return new(outcome, (body?.Candidates ?? []).Select(c => c?.Identity(trackId)).OfType<CloudIdentity>().ToArray(), reason);
    }

    private async Task<(RatingOutcome, T?, string?)> SendAsync<T>(HttpMethod method, string path, object? body, bool personal,
        CancellationToken token) where T : class
    {
        string? owner = null, access = null;
        if (personal)
        {
            if (account is null) return (RatingOutcome.SignedOut, null, null);
            owner = account.Profile?.Id;
            access = await account.GetAccessTokenAsync(token);
            if (token.IsCancellationRequested) throw new OperationCanceledException(token);
            // Con una sesión guardada que el servidor no pudo confirmar no se la da por vencida: es un problema de conexión.
            if (access is null) return (account.State == AccountState.Offline ? RatingOutcome.Unavailable : RatingOutcome.SignedOut, null, null);
            // La cuenta pudo cambiar mientras se renovaba el token.
            if (owner is null || account.Profile?.Id != owner) return (RatingOutcome.AccountChanged, null, null);
        }
        try
        {
            // Dirección relativa: la solicitud solo puede salir hacia la base del cliente, que es Voca.Api.
            using var request = new HttpRequestMessage(method, new Uri(path, UriKind.Relative));
            if (access is not null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", access);
            if (body is not null) request.Content = JsonContent.Create(body, body.GetType(), options: Json);
            using var response = await http.SendAsync(request, token);
            // Si mientras tanto se cerró la sesión o entró otra cuenta, la respuesta no le corresponde a quien mira ahora.
            if (personal && account!.Profile?.Id != owner)
                return (account.State is AccountState.Guest or AccountState.SessionExpired ? RatingOutcome.SignedOut : RatingOutcome.AccountChanged, null, null);
            if (response.IsSuccessStatusCode)
            {
                if (response.StatusCode == HttpStatusCode.NoContent || typeof(T) == typeof(object)) return (RatingOutcome.Ok, null, null);
                return (RatingOutcome.Ok, await response.Content.ReadFromJsonAsync<T>(Json, token), null);
            }
            if (response.StatusCode == HttpStatusCode.Unauthorized && personal)
                // El servidor ya no acepta la sesión (vencida, cerrada en otro dispositivo o cuenta eliminada):
                // se vuelve a consultar el perfil para que el estado de la cuenta se actualice solo.
                _ = account!.RefreshProfileAsync();
            return (response.StatusCode switch
            {
                HttpStatusCode.Unauthorized => RatingOutcome.SignedOut,
                HttpStatusCode.Forbidden => RatingOutcome.Forbidden,
                HttpStatusCode.NotFound => RatingOutcome.NotFound,
                HttpStatusCode.Conflict => RatingOutcome.Conflict,
                HttpStatusCode.TooManyRequests => RatingOutcome.RateLimited,
                HttpStatusCode.BadRequest or HttpStatusCode.UnprocessableEntity => RatingOutcome.Invalid,
                _ => RatingOutcome.Unavailable
            }, null, response.StatusCode == HttpStatusCode.Conflict ? await ReasonAsync(response, token) : null);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { throw; }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or IOException or OperationCanceledException or NotSupportedException)
        {
            return (RatingOutcome.Unavailable, null, null);
        }
    }

    // Problem Details de un 409: reason es outdatedVersion, unidentifiableVersion o contentMismatch.
    private static async Task<string?> ReasonAsync(HttpResponseMessage response, CancellationToken token)
    {
        try
        {
            using var problem = JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(token));
            return problem.RootElement.ValueKind == JsonValueKind.Object && problem.RootElement.TryGetProperty("reason", out var reason) &&
                reason.ValueKind == JsonValueKind.String ? reason.GetString() : null;
        }
        catch (JsonException) { return null; }
    }

    private sealed record SummaryBody(double? Average, int Count, int[]? Distribution, bool Recommended, bool IsCurrentVersion);
    private sealed record MineBody(int? Stars);
    private sealed record RefreshBody(CloudCandidate?[]? Candidates);
}

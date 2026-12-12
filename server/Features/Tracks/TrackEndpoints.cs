using System.Security.Claims;
using Microsoft.AspNetCore.Http.HttpResults;
using Voca.Api.Common;
using Voca.Api.Features.Accounts;
using Voca.Api.Features.Catalog;
using Voca.Api.Infrastructure.Authentication;

namespace Voca.Api.Features.Tracks;

public static class TrackEndpoints
{
    public static void MapTracks(this IEndpointRouteBuilder v1)
    {
        v1.MapGet("/tracks/{trackId:guid}/lyrics", GetLyricsAsync)
            .WithName("GetTrackLyrics")
            .WithTags("Tracks")
            .WithSummary("Lista las letras candidatas de una grabación, sin su contenido.")
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .RequireRateLimiting(ApiSecurity.ReadPolicy);
        v1.MapPost("/tracks/{trackId:guid}/lyrics/refresh", RefreshAsync)
            .WithName("RefreshTrackLyrics")
            .WithTags("Tracks")
            .WithSummary("Vuelve a consultar a los proveedores las letras de una grabación. Requiere cuenta.")
            .WithDescription("Para cuando la letra descargada ya no coincide con la versión registrada. Respeta el presupuesto de " +
                "llamadas al proveedor y, por pista, no consulta más de una vez por hora: si es pronto responde `cached`.")
            .RequireAuthorization(VocaAuth.UserPolicy)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .RequireRateLimiting(ApiSecurity.RefreshPolicy);
    }

    private static async Task<Results<Ok<TrackRefreshResponse>, UnauthorizedHttpResult, ProblemHttpResult>> RefreshAsync(Guid trackId,
        ClaimsPrincipal principal, AccountService accounts, CatalogService catalog, CatalogQueries queries, CancellationToken cancellationToken)
    {
        if (await accounts.FindActiveAsync(principal) is null) return TypedResults.Unauthorized();
        if (await catalog.RefreshAsync(trackId, cancellationToken) is not { } lookup)
            return TypedResults.Problem(title: "La pista no existe.", statusCode: StatusCodes.Status404NotFound);
        return TypedResults.Ok(new TrackRefreshResponse(trackId, lookup, await queries.GetCandidatesAsync(trackId, cancellationToken)));
    }

    private static async Task<Results<Ok<TrackLyricsResponse>, ProblemHttpResult>> GetLyricsAsync(Guid trackId,
        CatalogQueries queries, CancellationToken cancellationToken)
    {
        if (await queries.GetTrackAsync(trackId, cancellationToken) is null)
            return TypedResults.Problem(title: "La pista no existe.", statusCode: StatusCodes.Status404NotFound);
        return TypedResults.Ok(new TrackLyricsResponse(trackId, await queries.GetCandidatesAsync(trackId, cancellationToken)));
    }
}

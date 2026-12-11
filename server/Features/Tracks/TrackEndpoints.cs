using Microsoft.AspNetCore.Http.HttpResults;
using Voca.Api.Common;
using Voca.Api.Features.Catalog;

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
    }

    private static async Task<Results<Ok<TrackLyricsResponse>, ProblemHttpResult>> GetLyricsAsync(Guid trackId,
        CatalogQueries queries, CancellationToken cancellationToken)
    {
        if (await queries.GetTrackAsync(trackId, cancellationToken) is null)
            return TypedResults.Problem(title: "La pista no existe.", statusCode: StatusCodes.Status404NotFound);
        return TypedResults.Ok(new TrackLyricsResponse(trackId, await queries.GetCandidatesAsync(trackId, cancellationToken)));
    }
}

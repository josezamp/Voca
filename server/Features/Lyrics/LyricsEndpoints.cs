using Microsoft.AspNetCore.Http.HttpResults;
using Voca.Api.Common;
using Voca.Api.Features.Catalog;

namespace Voca.Api.Features.LyricsMetadata;

public static class LyricsEndpoints
{
    public static void MapLyrics(this IEndpointRouteBuilder v1)
    {
        v1.MapGet("/lyrics/{lyricsId:guid}", GetAsync)
            .WithName("GetLyrics")
            .WithTags("Lyrics")
            .WithSummary("Devuelve los metadatos de una letra y sus versiones. No incluye el texto.")
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .RequireRateLimiting(ApiSecurity.ReadPolicy);
    }

    private static async Task<Results<Ok<LyricsResponse>, ProblemHttpResult>> GetAsync(Guid lyricsId,
        CatalogQueries queries, CancellationToken cancellationToken) =>
        await queries.GetLyricsAsync(lyricsId, cancellationToken) is { } lyrics
            ? TypedResults.Ok(lyrics)
            : TypedResults.Problem(title: "La letra no existe.", statusCode: StatusCodes.Status404NotFound);
}

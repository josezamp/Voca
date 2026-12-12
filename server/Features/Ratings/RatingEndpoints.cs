using System.Security.Claims;
using Microsoft.AspNetCore.Http.HttpResults;
using Voca.Api.Common;
using Voca.Api.Features.Accounts;
using Voca.Api.Features.Catalog;
using Voca.Api.Infrastructure.Authentication;

namespace Voca.Api.Features.Ratings;

public static class RatingEndpoints
{
    public const string Route = "/track-lyrics/{associationId:guid}/versions/{versionId:guid}";
    private const string Missing = "La asociación o la versión no existen.";

    public static void MapRatings(this IEndpointRouteBuilder v1)
    {
        v1.MapGet(Route + "/ratings", GetSummaryAsync).WithName("GetRatingSummary").WithTags("Ratings")
            .WithSummary("Valoraciones públicas de una versión para una grabación: promedio, cantidad y distribución.")
            .WithDescription("No requiere cuenta y no incluye votos individuales. `average` es null cuando no hay valoraciones.")
            .ProducesProblem(StatusCodes.Status404NotFound).ProducesProblem(StatusCodes.Status429TooManyRequests)
            .RequireRateLimiting(ApiSecurity.ReadPolicy);

        var mine = v1.MapGroup(Route + "/ratings/me").WithTags("Ratings").RequireAuthorization(VocaAuth.UserPolicy)
            .ProducesProblem(StatusCodes.Status401Unauthorized).ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status429TooManyRequests);
        mine.MapGet("", GetMineAsync).WithName("GetMyRating").RequireRateLimiting(ApiSecurity.ReadPolicy)
            .WithSummary("Valoración de la cuenta autenticada para esa versión. `stars` es null si todavía no valoró.");
        mine.MapPut("", RateAsync).WithName("PutMyRating").RequireRateLimiting(ApiSecurity.RatingsPolicy)
            .WithSummary("Crea o modifica la valoración de la cuenta autenticada (1 a 5 estrellas). Idempotente.")
            .WithDescription("Solo sobre la versión actualmente asociada. `contentHash` es el hash del contenido que tiene el " +
                "cliente: si no coincide con el registrado, o la asociación ya apunta a otra versión, responde 409 y no guarda nada.")
            .ProducesValidationProblem().ProducesProblem(StatusCodes.Status409Conflict);
        mine.MapDelete("", DeleteAsync).WithName("DeleteMyRating").RequireRateLimiting(ApiSecurity.RatingsPolicy)
            .WithSummary("Quita la valoración de la cuenta autenticada. Responde 204 aunque no hubiera ninguna.");
    }

    private static async Task<Results<Ok<RatingSummaryResponse>, ProblemHttpResult>> GetSummaryAsync(Guid associationId, Guid versionId,
        RatingService ratings, CatalogQueries queries, CancellationToken cancellationToken)
    {
        if (await ratings.FindAsync(associationId, versionId, cancellationToken) is not { } target) return NotFound();
        // La recomendación depende de las demás candidatas de la grabación: se calcula igual que en el catálogo.
        bool recommended = target.Link.LyricsVersionId == versionId &&
            (await queries.GetCandidatesAsync(target.Link.TrackId, cancellationToken)).Any(c => c.TrackLyricsId == associationId && c.Rating.Recommended);
        return await ratings.GetSummaryAsync(associationId, versionId, recommended, cancellationToken) is { } summary
            ? TypedResults.Ok(summary) : NotFound();
    }

    // La cuenta siempre sale del token validado: ningún identificador de usuario llega desde el cliente.
    private static async Task<Results<Ok<MyRatingResponse>, UnauthorizedHttpResult, ProblemHttpResult>> GetMineAsync(Guid associationId,
        Guid versionId, ClaimsPrincipal principal, AccountService accounts, RatingService ratings, CancellationToken cancellationToken)
    {
        if (await accounts.FindActiveAsync(principal) is not { } user) return TypedResults.Unauthorized();
        return await ratings.GetMineAsync(user.Id, associationId, versionId, cancellationToken) is { } mine ? TypedResults.Ok(mine) : NotFound();
    }

    private static async Task<Results<Ok<MyRatingResponse>, ValidationProblem, UnauthorizedHttpResult, ProblemHttpResult>> RateAsync(
        Guid associationId, Guid versionId, RatingRequest? request, ClaimsPrincipal principal, AccountService accounts,
        RatingService ratings, CancellationToken cancellationToken)
    {
        if (await accounts.FindActiveAsync(principal) is not { } user) return TypedResults.Unauthorized();
        var errors = new Dictionary<string, string[]>();
        if (request?.Stars is not (>= 1 and <= 5)) errors["stars"] = ["La valoración va de 1 a 5 estrellas."];
        if (!IsHash(request?.ContentHash)) errors["contentHash"] = ["Se requiere el hash del contenido valorado (sha256:…)."];
        if (errors.Count > 0) return TypedResults.ValidationProblem(errors, title: "Valoración inválida.");
        var (failure, rating) = await ratings.RateAsync(user.Id, associationId, versionId, request!.Stars!.Value, request.ContentHash!, cancellationToken);
        return failure switch
        {
            RatingFailure.None => TypedResults.Ok(rating!),
            RatingFailure.NotFound => NotFound(),
            _ => Conflict(failure)
        };
    }

    private static async Task<Results<NoContent, UnauthorizedHttpResult, ProblemHttpResult>> DeleteAsync(Guid associationId, Guid versionId,
        ClaimsPrincipal principal, AccountService accounts, RatingService ratings, CancellationToken cancellationToken)
    {
        if (await accounts.FindActiveAsync(principal) is not { } user) return TypedResults.Unauthorized();
        return await ratings.DeleteAsync(user.Id, associationId, versionId, cancellationToken) is null ? NotFound() : TypedResults.NoContent();
    }

    internal static bool IsHash(string? value) => value is { Length: 71 } && value.StartsWith("sha256:", StringComparison.Ordinal) &&
        value.AsSpan(7).IndexOfAnyExcept("0123456789abcdef") < 0;

    internal static ProblemHttpResult NotFound() => TypedResults.Problem(title: Missing, statusCode: StatusCodes.Status404NotFound);

    // `reason` le dice al cliente qué hacer: actualizar la versión o volver a descargar la letra.
    internal static ProblemHttpResult Conflict(RatingFailure failure) => TypedResults.Problem(statusCode: StatusCodes.Status409Conflict,
        title: failure switch
        {
            RatingFailure.OutdatedVersion => "La letra tiene una versión más nueva. Actualizala para valorarla.",
            RatingFailure.Unidentifiable => "Esa versión no se puede identificar y no admite valoraciones.",
            _ => "El contenido no coincide con la versión registrada. Actualizá la letra para valorarla."
        },
        extensions: new Dictionary<string, object?>
        {
            ["reason"] = failure switch
            {
                RatingFailure.OutdatedVersion => "outdatedVersion",
                RatingFailure.Unidentifiable => "unidentifiableVersion",
                _ => "contentMismatch"
            }
        });
}

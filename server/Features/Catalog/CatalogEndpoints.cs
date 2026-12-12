using Microsoft.AspNetCore.Http.HttpResults;
using Voca.Api.Common;
using Voca.Api.Features.Accounts;
using Voca.Api.Features.LyricsMetadata;
using Voca.Api.Features.Moderation;
using Voca.Api.Features.Ratings;
using Voca.Api.Features.Reports;
using Voca.Api.Features.Tracks;

namespace Voca.Api.Features.Catalog;

public static class CatalogEndpoints
{
    public static IEndpointRouteBuilder MapVocaApi(this IEndpointRouteBuilder app)
    {
        var v1 = app.MapGroup("/api/v1");
        v1.MapPost("/catalog/resolve", ResolveAsync)
            .WithName("ResolveTrack")
            .WithTags("Catalog")
            .WithSummary("Resuelve una grabación por su identificador externo y devuelve las letras candidatas.")
            .WithDescription("Registra la grabación si no existe. Solo consulta a los proveedores de letras cuando la " +
                "información guardada venció. El cliente no puede registrar letras ni modificar datos existentes.")
            .Accepts<ResolveRequest>("application/json")
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status413PayloadTooLarge)
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .RequireRateLimiting(ApiSecurity.ResolvePolicy);
        v1.MapTracks();
        v1.MapLyrics();
        v1.MapAccounts();
        v1.MapRatings();
        v1.MapReports();
        v1.MapModeration();
        return app;
    }

    private static async Task<Results<Ok<ResolveResponse>, ValidationProblem>> ResolveAsync(ResolveRequest? request,
        CatalogService catalog, CatalogQueries queries, CancellationToken cancellationToken)
    {
        var (command, errors) = ResolveValidation.Validate(request);
        if (command is null) return TypedResults.ValidationProblem(errors, title: "Datos de la canción inválidos.");
        var (track, lookup) = await catalog.ResolveAsync(command, cancellationToken);
        var response = await queries.GetTrackAsync(track.Id, cancellationToken)
            ?? throw new InvalidOperationException("La pista resuelta no existe.");
        IReadOnlyList<LyricsCandidateResponse> candidates = lookup == LookupStatus.MetadataMismatch ? []
            : await queries.GetCandidatesAsync(track.Id, cancellationToken);
        return TypedResults.Ok(new ResolveResponse(response, lookup, candidates));
    }
}

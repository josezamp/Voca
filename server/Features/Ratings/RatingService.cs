using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Voca.Api.Configuration;
using Voca.Api.Domain;
using Voca.Api.Infrastructure.Persistence;

namespace Voca.Api.Features.Ratings;

public sealed record RatingRequest(int? Stars, string? ContentHash);

// Valoración personal: solo la ve su dueño. `stars` vacío significa que todavía no valoró esa versión.
public sealed record MyRatingResponse(int? Stars, DateTime? CreatedAtUtc, DateTime? UpdatedAtUtc);

// Datos públicos de una candidata dentro del catálogo. `average` vacío: sin valoraciones.
// `score` es el promedio bayesiano: sirve para ordenar y recomendar, no para mostrarlo como estrellas.
public sealed record CandidateRatingResponse(double? Average, int Count, double Score, bool Recommended);

// `distribution` tiene cinco posiciones: cantidad de votos de 1 a 5 estrellas.
public sealed record RatingSummaryResponse(Guid TrackLyricsId, Guid VersionId, bool IsCurrentVersion, double? Average, int Count,
    IReadOnlyList<int> Distribution, double Score, bool Recommended);

public enum RatingFailure
{
    None,
    // La asociación no existe o la versión no es de esa letra.
    NotFound,
    // La asociación ya apunta a otra versión: el voto no se traslada.
    OutdatedVersion,
    // No hay un hash con el que comprobar qué contenido se está valorando.
    Unidentifiable,
    // El contenido que tiene el cliente no es el de la versión registrada.
    ContentMismatch
}

// Puntuación para ordenar y recomendar candidatas. El promedio bayesiano acerca al promedio de referencia a las
// candidatas con pocos votos: un único voto de 5 estrellas no supera a cien votos con 4,7 de promedio.
public sealed class RatingRanking(IOptions<RatingsOptions> options)
{
    private RatingsOptions Options => options.Value;

    public double Score(int count, long sum)
    {
        double weight = Math.Max(0, Options.PriorWeight), prior = Math.Clamp(Options.PriorMean, 1, 5);
        return count + weight <= 0 ? prior : (sum + weight * prior) / (count + weight);
    }

    public static double? Average(int count, long sum) => count == 0 ? null : Math.Round((double)sum / count, 2);

    // Sincronizada y con una duración casi igual a la de la grabación. Las estrellas no reemplazan esta condición.
    public bool DurationCompatible(TrackLyrics link) => link.LyricsVersion?.IsSynchronized == true &&
        link.DurationDifferenceMs is { } difference && difference <= Options.MaxRecommendationDurationDifferenceMs;

    public bool Eligible(TrackLyrics link, int count, long sum) =>
        (link.Status == AssociationStatus.Verified || DurationCompatible(link)) &&
        link.LyricsVersion is { RevisionStatus: RevisionStatus.ContentHashed, ContentHash: not null } &&
        count > 0 && count >= Options.MinimumRecommendationVotes && (double)sum / count >= Options.MinimumRecommendationAverage;
}

public sealed class RatingService(VocaDbContext db, RatingRanking ranking, TimeProvider time, ILogger<RatingService> logger)
{
    // La asociación con la versión pedida, solo si esa versión pertenece a la misma letra.
    public async Task<(TrackLyrics Link, LyricsVersion Version)?> FindAsync(Guid associationId, Guid versionId, CancellationToken cancellationToken)
    {
        var link = await db.TrackLyrics.AsNoTracking().FirstOrDefaultAsync(l => l.Id == associationId, cancellationToken);
        if (link is null) return null;
        var version = await db.LyricsVersions.AsNoTracking()
            .FirstOrDefaultAsync(v => v.Id == versionId && v.LyricsId == link.LyricsId, cancellationToken);
        return version is null ? null : (link, version);
    }

    public async Task<RatingSummaryResponse?> GetSummaryAsync(Guid associationId, Guid versionId, bool recommended, CancellationToken cancellationToken)
    {
        if (await FindAsync(associationId, versionId, cancellationToken) is not { } target) return null;
        var groups = await db.LyricsRatings.Where(r => r.TrackLyricsId == associationId && r.LyricsVersionId == versionId)
            .GroupBy(r => r.Stars).Select(g => new { Stars = g.Key, Count = g.Count() }).ToListAsync(cancellationToken);
        var distribution = new int[5];
        foreach (var group in groups.Where(g => g.Stars is >= 1 and <= 5)) distribution[group.Stars - 1] = group.Count;
        int count = distribution.Sum();
        long sum = distribution.Select((votes, index) => (long)votes * (index + 1)).Sum();
        bool current = target.Link.LyricsVersionId == versionId;
        return new(associationId, versionId, current, RatingRanking.Average(count, sum), count, distribution,
            Math.Round(ranking.Score(count, sum), 4), current && recommended);
    }

    public async Task<MyRatingResponse?> GetMineAsync(Guid userId, Guid associationId, Guid versionId, CancellationToken cancellationToken)
    {
        if (await FindAsync(associationId, versionId, cancellationToken) is null) return null;
        var mine = await db.LyricsRatings.AsNoTracking().FirstOrDefaultAsync(
            r => r.UserId == userId && r.TrackLyricsId == associationId && r.LyricsVersionId == versionId, cancellationToken);
        return mine is null ? new(null, null, null) : new(mine.Stars, mine.CreatedAtUtc, mine.UpdatedAtUtc);
    }

    // Crea o modifica el voto. Solo sobre la versión actualmente asociada y con el hash que el servidor registró:
    // el hash del cliente se compara, nunca se guarda ni crea versiones.
    public async Task<(RatingFailure Failure, MyRatingResponse? Rating)> RateAsync(Guid userId, Guid associationId, Guid versionId,
        int stars, string contentHash, CancellationToken cancellationToken)
    {
        if (await FindAsync(associationId, versionId, cancellationToken) is not { } target) return (RatingFailure.NotFound, null);
        if (target.Link.LyricsVersionId != versionId) return (RatingFailure.OutdatedVersion, null);
        if (target.Version is not { RevisionStatus: RevisionStatus.ContentHashed, ContentHash: { } known }) return (RatingFailure.Unidentifiable, null);
        if (!string.Equals(known, contentHash, StringComparison.Ordinal)) return (RatingFailure.ContentMismatch, null);

        for (int attempt = 0; ; attempt++)
        {
            var now = time.GetUtcNow().UtcDateTime;
            var rating = await db.LyricsRatings.FirstOrDefaultAsync(
                r => r.UserId == userId && r.TrackLyricsId == associationId && r.LyricsVersionId == versionId, cancellationToken);
            bool created = rating is null;
            if (rating is null)
            {
                rating = new LyricsRating
                {
                    Id = Guid.CreateVersion7(), UserId = userId, TrackLyricsId = associationId, LyricsVersionId = versionId,
                    Stars = stars, CreatedAtUtc = now, UpdatedAtUtc = now
                };
                db.LyricsRatings.Add(rating);
            }
            else if (rating.Stars != stars)
            {
                rating.Stars = stars;
                rating.UpdatedAtUtc = now;
            }
            try
            {
                await db.SaveChangesAsync(cancellationToken);
                if (created) logger.LogInformation("Valoración registrada para la asociación {TrackLyricsId}", associationId);
                return (RatingFailure.None, new(rating.Stars, rating.CreatedAtUtc, rating.UpdatedAtUtc));
            }
            catch (DbUpdateException) when (created && attempt < 2)
            {
                // Dos solicitudes de la misma persona crearon el voto a la vez: la restricción única dejó uno.
                // Se relee y se aplica este valor sobre el que quedó.
                db.Entry(rating).State = EntityState.Detached;
            }
        }
    }

    // true: se quitó. false: no había voto. null: la asociación o la versión no existen.
    public async Task<bool?> DeleteAsync(Guid userId, Guid associationId, Guid versionId, CancellationToken cancellationToken)
    {
        if (await FindAsync(associationId, versionId, cancellationToken) is null) return null;
        return await db.LyricsRatings.Where(r => r.UserId == userId && r.TrackLyricsId == associationId && r.LyricsVersionId == versionId)
            .ExecuteDeleteAsync(cancellationToken) > 0;
    }
}

using Microsoft.EntityFrameworkCore;
using Voca.Api.Common;
using Voca.Api.Domain;
using Voca.Api.Features.Providers;
using Voca.Api.Features.Ratings;
using Voca.Api.Infrastructure.Persistence;

namespace Voca.Api.Features.Catalog;

public sealed record ResolveRequest(string? Provider, string? ExternalId, string? Title, string? Artist, string? Album, long? DurationMs);

public sealed record TrackSourceResponse(string Provider, string ExternalId);

public sealed record TrackResponse(Guid Id, string Title, string Artist, string? Album, int? DurationMs,
    IReadOnlyList<TrackSourceResponse> Sources);

public sealed record AssociationResponse(AssociationStatus Status, string MatchMethod, int? DurationDifferenceMs);

public sealed record LyricsCandidateResponse(
    Guid LyricsId,
    Guid? VersionId,
    int? VersionNumber,
    LyricsSourceType SourceType,
    string? Provider,
    string? ExternalId,
    LyricsFormat? Format,
    bool IsSynchronized,
    RevisionStatus? RevisionStatus,
    string? Title,
    string? Artist,
    string? Album,
    int? DurationMs,
    AssociationResponse Association,
    // Desde Voca Ratings. Los clientes anteriores ignoran estos campos.
    Guid TrackLyricsId,
    string? ContentHash,
    CandidateRatingResponse Rating);

public sealed record ResolveResponse(TrackResponse Track, LookupStatus LyricsLookup, IReadOnlyList<LyricsCandidateResponse> Candidates);

public sealed record TrackLyricsResponse(Guid TrackId, IReadOnlyList<LyricsCandidateResponse> Candidates);

public sealed record TrackRefreshResponse(Guid TrackId, LookupStatus LyricsLookup, IReadOnlyList<LyricsCandidateResponse> Candidates);

public sealed record LyricsVersionResponse(Guid Id, int VersionNumber, LyricsFormat Format, string? Language,
    bool IsSynchronized, RevisionStatus RevisionStatus, string? ContentHash, string? ExternalRevision,
    DateTime CreatedAtUtc, DateTime? LastSeenAtUtc);

public sealed record LyricsResponse(Guid Id, LyricsSourceType SourceType, string? Provider, string? ExternalId,
    string? Title, string? Artist, string? Album, int? DurationMs, DateTime CreatedAtUtc, DateTime UpdatedAtUtc,
    IReadOnlyList<LyricsVersionResponse> Versions);

public static class ResolveValidation
{
    public const int MaxTextLength = FieldLimits.Text, MaxDurationMs = 24 * 3600 * 1000;

    // Los datos del cliente no son confiables: se validan, se limpian y se rechaza lo que no encaja.
    public static (ResolveCommand? Command, Dictionary<string, string[]> Errors) Validate(ResolveRequest? request)
    {
        var errors = new Dictionary<string, string[]>();
        if (request is null)
        {
            errors["body"] = ["Se requiere un cuerpo JSON."];
            return (null, errors);
        }
        var provider = request.Provider?.Trim().ToLowerInvariant() ?? "";
        var externalId = request.ExternalId?.Trim() ?? "";
        if (provider.Length is 0 or > FieldLimits.Provider || !TrackSourceProviders.IsSupported(provider))
            errors["provider"] = ["Proveedor no admitido."];
        else if (externalId.Length is 0 or > FieldLimits.ExternalId || !TrackSourceProviders.IsValidExternalId(provider, externalId))
            errors["externalId"] = ["Identificador externo inválido."];
        var title = CleanText(request.Title, "title", required: true, errors);
        var artist = CleanText(request.Artist, "artist", required: false, errors) ?? "";
        var album = CleanText(request.Album, "album", required: false, errors);
        if (request.DurationMs is { } duration && duration is <= 0 or > MaxDurationMs)
            errors["durationMs"] = ["La duración debe estar entre 1 ms y 24 h."];
        if (errors.Count > 0) return (null, errors);
        return (new ResolveCommand(provider, externalId, title!, artist, album, (int?)request.DurationMs), errors);
    }

    private static string? CleanText(string? value, string field, bool required, Dictionary<string, string[]> errors)
    {
        if (value is not null && value.Length > MaxTextLength * 4)
        {
            errors[field] = [$"Máximo {MaxTextLength} caracteres."];
            return null;
        }
        var clean = value is null ? null : TextNormalizer.Clean(value);
        if (string.IsNullOrEmpty(clean))
        {
            if (required) errors[field] = ["Campo obligatorio."];
            return null;
        }
        if (clean.Length > MaxTextLength) errors[field] = [$"Máximo {MaxTextLength} caracteres."];
        return clean;
    }
}

public sealed class CatalogQueries(VocaDbContext db, RatingRanking ranking)
{
    public async Task<TrackResponse?> GetTrackAsync(Guid trackId, CancellationToken cancellationToken)
    {
        var track = await db.Tracks.AsNoTracking().Include(t => t.Sources)
            .FirstOrDefaultAsync(t => t.Id == trackId, cancellationToken);
        return track is null ? null : new TrackResponse(track.Id, track.Title, track.Artist, track.Album, track.DurationMs,
            track.Sources.OrderBy(s => s.CreatedAtUtc).Select(s => new TrackSourceResponse(s.Provider, s.ExternalId)).ToArray());
    }

    public async Task<IReadOnlyList<LyricsCandidateResponse>> GetCandidatesAsync(Guid trackId, CancellationToken cancellationToken)
    {
        var links = await db.TrackLyrics.AsNoTracking().Where(l => l.TrackId == trackId)
            .Include(l => l.Lyrics).Include(l => l.LyricsVersion).ToListAsync(cancellationToken);
        // Una sola consulta agrupada para todas las candidatas. Solo cuentan los votos de la versión asociada hoy:
        // los de versiones anteriores quedan con su versión.
        var votes = await (from link in db.TrackLyrics
                where link.TrackId == trackId
                join rating in db.LyricsRatings
                    on new { Association = link.Id, Version = link.LyricsVersionId }
                    equals new { Association = rating.TrackLyricsId, Version = (Guid?)rating.LyricsVersionId }
                group rating by rating.TrackLyricsId into perLink
                select new { TrackLyricsId = perLink.Key, Count = perLink.Count(), Sum = perLink.Sum(r => r.Stars) })
            .ToDictionaryAsync(v => v.TrackLyricsId, cancellationToken);
        var rows = links.Select(l =>
        {
            votes.TryGetValue(l.Id, out var v);
            int count = v?.Count ?? 0;
            long sum = v?.Sum ?? 0;
            return (Link: l, Count: count, Sum: sum, Score: ranking.Score(count, sum));
        })
            // Primero las verificadas, luego las sincronizadas y las de duración compatible con la grabación. Dentro
            // de cada grupo decide la puntuación bayesiana; sin votos todas valen lo mismo y sigue el orden anterior.
            .OrderByDescending(r => r.Link.Status == AssociationStatus.Verified)
            .ThenByDescending(r => r.Link.LyricsVersion?.IsSynchronized == true)
            .ThenByDescending(r => ranking.DurationCompatible(r.Link))
            .ThenByDescending(r => r.Score)
            .ThenBy(r => r.Link.DurationDifferenceMs ?? int.MaxValue)
            .ThenBy(r => r.Link.CreatedAtUtc)
            // Las candidatas de una misma búsqueda empatan en todo lo anterior: sin este desempate el orden dependía
            // de cómo la base devolviera las filas. El identificador conserva el orden del proveedor.
            .ThenBy(r => SequentialIds.Timestamp(r.Link.Id)).ThenBy(r => r.Link.Id)
            .ToList();
        // A lo sumo una recomendada por grabación: la mejor entre las elegibles. El orden estable resuelve los empates.
        Guid? recommended = rows.Where(r => ranking.Eligible(r.Link, r.Count, r.Sum))
            .OrderByDescending(r => r.Score).ThenByDescending(r => r.Count).Select(r => (Guid?)r.Link.Id).FirstOrDefault();
        return rows.Select(r =>
        {
            var l = r.Link;
            return new LyricsCandidateResponse(l.LyricsId, l.LyricsVersionId, l.LyricsVersion?.VersionNumber,
                l.Lyrics!.SourceType, l.Lyrics.Provider, l.Lyrics.ExternalId, l.LyricsVersion?.Format,
                l.LyricsVersion?.IsSynchronized == true, l.LyricsVersion?.RevisionStatus, l.Lyrics.Title, l.Lyrics.Artist,
                l.Lyrics.Album, l.Lyrics.DurationMs, new AssociationResponse(l.Status, l.MatchMethod, l.DurationDifferenceMs),
                l.Id, l.LyricsVersion?.ContentHash,
                new CandidateRatingResponse(RatingRanking.Average(r.Count, r.Sum), r.Count, Math.Round(r.Score, 4), l.Id == recommended));
        }).ToArray();
    }

    public async Task<LyricsResponse?> GetLyricsAsync(Guid lyricsId, CancellationToken cancellationToken)
    {
        var lyrics = await db.Lyrics.AsNoTracking().Include(l => l.Versions)
            .FirstOrDefaultAsync(l => l.Id == lyricsId, cancellationToken);
        return lyrics is null ? null : new LyricsResponse(lyrics.Id, lyrics.SourceType, lyrics.Provider, lyrics.ExternalId,
            lyrics.Title, lyrics.Artist, lyrics.Album, lyrics.DurationMs, lyrics.CreatedAtUtc, lyrics.UpdatedAtUtc,
            lyrics.Versions.OrderBy(v => v.VersionNumber).Select(v => new LyricsVersionResponse(v.Id, v.VersionNumber, v.Format,
                v.Language, v.IsSynchronized, v.RevisionStatus, v.ContentHash, v.ExternalRevision, v.CreatedAtUtc,
                v.LastSeenAtUtc)).ToArray());
    }
}

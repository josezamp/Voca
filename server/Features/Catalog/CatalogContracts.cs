using Microsoft.EntityFrameworkCore;
using Voca.Api.Common;
using Voca.Api.Domain;
using Voca.Api.Features.Providers;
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
    AssociationResponse Association);

public sealed record ResolveResponse(TrackResponse Track, LookupStatus LyricsLookup, IReadOnlyList<LyricsCandidateResponse> Candidates);

public sealed record TrackLyricsResponse(Guid TrackId, IReadOnlyList<LyricsCandidateResponse> Candidates);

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

public sealed class CatalogQueries(VocaDbContext db)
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
        // Primero las verificadas, luego las sincronizadas y las de duración más cercana.
        return links
            .OrderByDescending(l => l.Status == AssociationStatus.Verified)
            .ThenByDescending(l => l.LyricsVersion?.IsSynchronized == true)
            .ThenBy(l => l.DurationDifferenceMs ?? int.MaxValue)
            .ThenBy(l => l.CreatedAtUtc)
            // Las candidatas de una misma búsqueda empatan en todo lo anterior: sin este desempate el orden dependía
            // de cómo la base devolviera las filas. El identificador conserva el orden del proveedor.
            .ThenBy(l => SequentialIds.Timestamp(l.Id)).ThenBy(l => l.Id)
            .Select(l => new LyricsCandidateResponse(l.LyricsId, l.LyricsVersionId, l.LyricsVersion?.VersionNumber,
                l.Lyrics!.SourceType, l.Lyrics.Provider, l.Lyrics.ExternalId, l.LyricsVersion?.Format,
                l.LyricsVersion?.IsSynchronized == true, l.LyricsVersion?.RevisionStatus, l.Lyrics.Title, l.Lyrics.Artist,
                l.Lyrics.Album, l.Lyrics.DurationMs, new AssociationResponse(l.Status, l.MatchMethod, l.DurationDifferenceMs)))
            .ToArray();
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

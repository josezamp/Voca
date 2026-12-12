using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Voca.Api.Common;
using Voca.Api.Configuration;
using Voca.Api.Domain;
using Voca.Api.Features.Providers;
using Voca.Api.Infrastructure.Persistence;

namespace Voca.Api.Features.Catalog;

public enum LookupStatus
{
    // Se consultó a los proveedores en esta resolución.
    Fresh,
    // La consulta reciente sigue vigente; no hubo llamadas externas.
    Cached,
    // Se pospuso por el presupuesto de llamadas o por un pedido de espera del proveedor.
    Deferred,
    // El proveedor falló o no respondió a tiempo.
    Unavailable,
    // No hay proveedores habilitados.
    Disabled,
    // El título o el artista enviados no coinciden con los registrados para ese identificador:
    // no se devuelven candidatas, porque podrían ser de otra canción.
    MetadataMismatch
}

public sealed record ResolveCommand(string Provider, string ExternalId, string Title, string Artist, string? Album, int? DurationMs);

public sealed class CatalogService(VocaDbContext db, IEnumerable<ILyricsProvider> providers, ProviderSearch search,
    IOptions<CatalogOptions> options, TimeProvider time, ILogger<CatalogService> logger)
{
    public const string TitleArtistSearch = "title-artist-search";
    private const int MaxConflictCount = 1_000_000;

    public async Task<(Track Track, LookupStatus Lookup)> ResolveAsync(ResolveCommand command, CancellationToken cancellationToken)
    {
        var track = await GetOrCreateTrackAsync(command, cancellationToken);
        // El primer cliente fijó los metadatos de la pista y no se pueden verificar todavía. Quien llega con
        // otros datos no recibe candidatas buscadas con los ajenos; su app sigue con su propio proveedor.
        if (!MatchesStoredMetadata(track, command))
        {
            await db.Tracks.Where(t => t.Id == track.Id && t.MetadataConflictCount < MaxConflictCount)
                .ExecuteUpdateAsync(s => s.SetProperty(t => t.MetadataConflictCount, t => t.MetadataConflictCount + 1), cancellationToken);
            return (track, LookupStatus.MetadataMismatch);
        }
        var lookup = await RefreshCandidatesAsync(track, null, cancellationToken);
        return (track, lookup);
    }

    // Actualización pedida a mano, por ejemplo cuando la letra descargada ya no coincide con la versión registrada.
    // Consulta al proveedor con el mismo presupuesto de siempre y, como mucho, una vez cada ManualRefreshMinutes por pista.
    public async Task<LookupStatus?> RefreshAsync(Guid trackId, CancellationToken cancellationToken)
    {
        var track = await db.Tracks.AsNoTracking().FirstOrDefaultAsync(t => t.Id == trackId, cancellationToken);
        return track is null ? null
            : await RefreshCandidatesAsync(track, TimeSpan.FromMinutes(Math.Max(1, options.Value.ManualRefreshMinutes)), cancellationToken);
    }

    private async Task<Track> GetOrCreateTrackAsync(ResolveCommand command, CancellationToken cancellationToken)
    {
        if (await FindTrackAsync(command, cancellationToken) is { } existing) return existing;
        var now = time.GetUtcNow().UtcDateTime;
        // Los metadatos del primer cliente describen la grabación. Resoluciones posteriores no los modifican.
        var track = new Track
        {
            Id = Guid.CreateVersion7(), Title = command.Title, Artist = command.Artist, Album = command.Album,
            DurationMs = command.DurationMs, NormalizedTitle = Truncate(TextNormalizer.Normalize(command.Title))!,
            NormalizedArtist = Truncate(TextNormalizer.Normalize(command.Artist))!, CreatedAtUtc = now, UpdatedAtUtc = now
        };
        track.Sources.Add(new TrackSource
        {
            Id = Guid.CreateVersion7(), Provider = command.Provider, ExternalId = command.ExternalId, CreatedAtUtc = now
        });
        db.Tracks.Add(track);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            logger.LogInformation("Pista {TrackId} registrada", track.Id);
            return track;
        }
        catch (DbUpdateException)
        {
            // Otra solicitud registró el mismo identificador al mismo tiempo: la restricción única decide.
            db.ChangeTracker.Clear();
            return await FindTrackAsync(command, cancellationToken) ?? throw new InvalidOperationException("No se pudo registrar la pista.");
        }
    }

    // Un artista vacío en cualquiera de los dos lados no cuenta como conflicto: la búsqueda fue solo por título.
    private static bool MatchesStoredMetadata(Track track, ResolveCommand command)
    {
        var artist = Truncate(TextNormalizer.Normalize(command.Artist))!;
        return track.NormalizedTitle == Truncate(TextNormalizer.Normalize(command.Title)) &&
            (artist.Length == 0 || track.NormalizedArtist.Length == 0 || track.NormalizedArtist == artist);
    }

    private Task<Track?> FindTrackAsync(ResolveCommand command, CancellationToken cancellationToken) =>
        db.TrackSources.Where(s => s.Provider == command.Provider && s.ExternalId == command.ExternalId)
            .Select(s => s.Track!).FirstOrDefaultAsync(cancellationToken);

    private async Task<LookupStatus> RefreshCandidatesAsync(Track track, TimeSpan? minimumAge, CancellationToken cancellationToken)
    {
        var active = providers.ToArray();
        if (active.Length == 0) return LookupStatus.Disabled;
        var now = time.GetUtcNow().UtcDateTime;
        if (track.LyricsCheckedAtUtc is { } checkedAt)
        {
            bool hasCandidates = await db.TrackLyrics.AnyAsync(l => l.TrackId == track.Id, cancellationToken);
            var maxAge = minimumAge ?? (hasCandidates ? TimeSpan.FromDays(options.Value.RefreshAfterDays) : TimeSpan.FromHours(options.Value.EmptyRetryAfterHours));
            if (now - checkedAt < maxAge) return LookupStatus.Cached;
        }

        var request = new TrackSearchRequest(track.Title, track.Artist, track.Album, track.DurationMs);
        var status = LookupStatus.Fresh;
        foreach (var provider in active)
        {
            IReadOnlyList<LyricsCandidate> found = [];
            try
            {
                // Si la consulta literal no trae nada se reintenta con el artista principal y el título sin agregados.
                foreach (var (title, artist) in SearchVariants.For(track.Title, track.Artist))
                {
                    found = await search.SearchAsync(provider, request with { Title = title, Artist = artist }, cancellationToken);
                    if (found.Count > 0) break;
                }
            }
            catch (LyricsProviderException ex)
            {
                status = ex.Failure is ProviderFailure.Throttled or ProviderFailure.RateLimited ? LookupStatus.Deferred : LookupStatus.Unavailable;
                continue;
            }
            foreach (var candidate in found.Take(Math.Max(1, options.Value.MaxCandidatesPerProvider)))
            {
                if (!string.Equals(candidate.Provider, provider.Name, StringComparison.Ordinal)) continue;
                await RegisterAsync(track, candidate, cancellationToken);
            }
        }
        // Una falla no marca la pista como consultada: la próxima resolución vuelve a intentarlo.
        if (status == LookupStatus.Fresh)
        {
            var tracked = await db.Tracks.FirstAsync(t => t.Id == track.Id, cancellationToken);
            tracked.LyricsCheckedAtUtc = tracked.UpdatedAtUtc = now;
            track.LyricsCheckedAtUtc = now;
            await db.SaveChangesAsync(cancellationToken);
        }
        return status;
    }

    private async Task RegisterAsync(Track track, LyricsCandidate candidate, CancellationToken cancellationToken)
    {
        var lyrics = await GetOrCreateLyricsAsync(candidate, cancellationToken);
        var version = await GetOrCreateVersionAsync(lyrics, candidate, cancellationToken);
        int? difference = track.DurationMs is { } d && candidate.DurationMs is { } c ? Math.Abs(d - c) : null;
        var now = time.GetUtcNow().UtcDateTime;
        var link = await db.TrackLyrics.AsNoTracking().Where(l => l.TrackId == track.Id && l.LyricsId == lyrics.Id)
            .Select(l => new { l.Id, l.LyricsVersionId }).FirstOrDefaultAsync(cancellationToken);
        if (link is not null)
        {
            if (link.LyricsVersionId == version.Id)
                await db.TrackLyrics.Where(l => l.Id == link.Id).ExecuteUpdateAsync(s => s
                    .SetProperty(l => l.DurationDifferenceMs, difference).SetProperty(l => l.UpdatedAtUtc, now), cancellationToken);
            else
            {
                // Versión nueva: las valoraciones quedan con la anterior y la verificación no se hereda. Va en una
                // sola sentencia para que una verificación simultánea de la versión vieja no sobreviva al cambio.
                await db.TrackLyrics.Where(l => l.Id == link.Id).ExecuteUpdateAsync(s => s
                    .SetProperty(l => l.LyricsVersionId, (Guid?)version.Id)
                    .SetProperty(l => l.Status, AssociationStatus.AutomaticMatch)
                    .SetProperty(l => l.VerifiedByUserId, (Guid?)null).SetProperty(l => l.VerifiedAtUtc, (DateTime?)null)
                    .SetProperty(l => l.DurationDifferenceMs, difference).SetProperty(l => l.UpdatedAtUtc, now), cancellationToken);
                logger.LogInformation("Asociación {TrackLyricsId}: pasa a la versión {VersionId}", link.Id, version.Id);
            }
            return;
        }
        await InsertOnceAsync(new TrackLyrics
        {
            // Creciente: conserva el orden en que el proveedor devolvió las candidatas (ver GetCandidatesAsync).
            Id = SequentialIds.Next(), TrackId = track.Id, LyricsId = lyrics.Id, LyricsVersionId = version.Id,
            Status = AssociationStatus.AutomaticMatch, MatchMethod = TitleArtistSearch, DurationDifferenceMs = difference,
            CreatedAtUtc = now, UpdatedAtUtc = now
        }, () => db.TrackLyrics.FirstOrDefaultAsync(l => l.TrackId == track.Id && l.LyricsId == lyrics.Id, cancellationToken),
            cancellationToken);
    }

    private async Task<Lyrics> GetOrCreateLyricsAsync(LyricsCandidate candidate, CancellationToken cancellationToken)
    {
        Task<Lyrics?> Find() => db.Lyrics.FirstOrDefaultAsync(l => l.SourceType == LyricsSourceType.External &&
            l.Provider == candidate.Provider && l.ExternalId == candidate.ExternalId, cancellationToken);
        var now = time.GetUtcNow().UtcDateTime;
        if (await Find() is { } existing)
        {
            // Los metadatos vienen del proveedor, no del cliente: se mantienen al día.
            if (existing.Title != candidate.Title || existing.Artist != candidate.Artist ||
                existing.Album != candidate.Album || existing.DurationMs != candidate.DurationMs)
            {
                (existing.Title, existing.Artist, existing.Album, existing.DurationMs, existing.UpdatedAtUtc) =
                    (Truncate(candidate.Title), Truncate(candidate.Artist), Truncate(candidate.Album), candidate.DurationMs, now);
                await db.SaveChangesAsync(cancellationToken);
            }
            return existing;
        }
        return await InsertOnceAsync(new Lyrics
        {
            Id = Guid.CreateVersion7(), SourceType = LyricsSourceType.External, Provider = candidate.Provider,
            ExternalId = candidate.ExternalId, Title = Truncate(candidate.Title), Artist = Truncate(candidate.Artist),
            Album = Truncate(candidate.Album), DurationMs = candidate.DurationMs, CreatedAtUtc = now, UpdatedAtUtc = now
        }, Find, cancellationToken);
    }

    // Una versión se identifica por el hash de su contenido. Si el proveedor no entrega contenido verificable,
    // se registra una única versión no verificada y no se inventan revisiones.
    private async Task<LyricsVersion> GetOrCreateVersionAsync(Lyrics lyrics, LyricsCandidate candidate, CancellationToken cancellationToken)
    {
        for (int attempt = 0; ; attempt++)
        {
            var now = time.GetUtcNow().UtcDateTime;
            var versions = await db.LyricsVersions.Where(v => v.LyricsId == lyrics.Id).ToListAsync(cancellationToken);
            var latest = versions.MaxBy(v => v.VersionNumber);
            var match = candidate.ContentHash is null ? latest : versions.FirstOrDefault(v => v.ContentHash == candidate.ContentHash);
            if (match is not null)
            {
                match.LastSeenAtUtc = now;
                await db.SaveChangesAsync(cancellationToken);
                return match;
            }
            var version = new LyricsVersion
            {
                Id = Guid.CreateVersion7(), LyricsId = lyrics.Id, VersionNumber = (latest?.VersionNumber ?? 0) + 1,
                Format = candidate.Format, IsSynchronized = candidate.IsSynchronized, ContentHash = candidate.ContentHash,
                ExternalRevision = candidate.ExternalRevision,
                RevisionStatus = candidate.ContentHash is null ? RevisionStatus.Unverified : RevisionStatus.ContentHashed,
                CreatedAtUtc = now, LastSeenAtUtc = now
            };
            db.LyricsVersions.Add(version);
            try
            {
                await db.SaveChangesAsync(cancellationToken);
                if (latest is not null) logger.LogInformation("Letra {LyricsId}: nueva versión {Version}", lyrics.Id, version.VersionNumber);
                return version;
            }
            catch (DbUpdateException) when (attempt < 3)
            {
                // Dos resoluciones crearon la misma versión a la vez. Se relee y se vuelve a decidir.
                db.Entry(version).State = EntityState.Detached;
            }
        }
    }

    private async Task<T> InsertOnceAsync<T>(T entity, Func<Task<T?>> find, CancellationToken cancellationToken) where T : class
    {
        db.Add(entity);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return entity;
        }
        catch (DbUpdateException)
        {
            db.Entry(entity).State = EntityState.Detached;
            return await find() ?? throw new InvalidOperationException("No se pudo registrar la referencia.");
        }
    }

    private static string? Truncate(string? value) => value is { Length: > FieldLimits.Text } ? value[..FieldLimits.Text] : value;
}

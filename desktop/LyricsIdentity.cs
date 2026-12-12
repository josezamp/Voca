namespace Voca;

// Identidad de una letra en Voca Cloud. Una valoración pertenece a la asociación (TrackLyricsId) y a la versión
// (VersionId): el identificador de LRCLIB solo no alcanza, porque la misma letra puede servir a otra grabación
// y su contenido puede cambiar. ContentHash es el hash que el servidor registró para esa versión.
internal sealed record CloudIdentity(Guid TrackId, Guid TrackLyricsId, Guid LyricsId, Guid VersionId, string Provider,
    string ExternalId, string ContentHash, string? RevisionStatus = null, string? AssociationStatus = null);

// Valoración pública de una candidata. Average es null cuando nadie la valoró.
internal sealed record CandidateRating(double? Average, int Count, bool Recommended)
{
    private static readonly System.Globalization.CultureInfo Spanish = System.Globalization.CultureInfo.GetCultureInfo("es-AR");

    // «★ 4,8 (128) · Recomendada», «★ 4,2 (14)» o «Sin valoraciones».
    public string Text => Count <= 0 || Average is not { } average ? "Sin valoraciones"
        : $"★ {average.ToString("0.0", Spanish)} ({Count.ToString("N0", Spanish)})" + (Recommended ? " · Recomendada" : "");
}

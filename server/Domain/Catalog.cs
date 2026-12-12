namespace Voca.Api.Domain;

// Grabación musical del catálogo. Dos pistas con el mismo título y artista pueden ser grabaciones distintas,
// por eso cada identificador externo nuevo crea su propia pista y nunca se fusiona por metadatos.
public sealed class Track
{
    public Guid Id { get; set; }
    public required string Title { get; set; }
    public required string Artist { get; set; }
    public string? Album { get; set; }
    public int? DurationMs { get; set; }
    public required string NormalizedTitle { get; set; }
    public required string NormalizedArtist { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
    // Última consulta completa a los proveedores de letras. Evita repetir búsquedas externas.
    public DateTime? LyricsCheckedAtUtc { get; set; }
    // Resoluciones que llegaron con un título o artista distinto al registrado. Es una señal para revisar
    // la pista más adelante: no guarda quién consultó ni qué metadatos envió.
    public int MetadataConflictCount { get; set; }
    public List<TrackSource> Sources { get; set; } = [];
    public List<TrackLyrics> Lyrics { get; set; } = [];
}

// Identificador de una grabación en un servicio musical (por ahora, el ID de video de YouTube Music).
public sealed class TrackSource
{
    public Guid Id { get; set; }
    public Guid TrackId { get; set; }
    public Track? Track { get; set; }
    public required string Provider { get; set; }
    public required string ExternalId { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}

public enum LyricsSourceType
{
    External = 1,
    Community = 2,
    Official = 3
}

public enum LyricsFormat
{
    PlainText = 1,
    Lrc = 2
}

public enum RevisionStatus
{
    // No hay forma fiable de saber qué contenido tenía el proveedor.
    Unverified = 0,
    // El hash se calculó sobre el contenido recibido del proveedor en ese momento.
    ContentHashed = 1
}

public enum AssociationStatus
{
    // Coincidencia por título y artista: no garantiza que la sincronización corresponda a la grabación.
    AutomaticMatch = 1,
    // Una persona con rol de moderación revisó esa versión para esa grabación. Nunca se asigna por votos.
    Verified = 2
}

// Identidad lógica de una letra. Para letras externas solo se guarda la referencia y metadatos, no el texto.
public sealed class Lyrics
{
    public Guid Id { get; set; }
    public LyricsSourceType SourceType { get; set; }
    public string? Provider { get; set; }
    public string? ExternalId { get; set; }
    public string? Title { get; set; }
    public string? Artist { get; set; }
    public string? Album { get; set; }
    public int? DurationMs { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
    public List<LyricsVersion> Versions { get; set; } = [];
}

// Revisión identificable de una letra. Las valoraciones se vinculan a este Id junto con la asociación.
// Una versión nunca se sobrescribe: un cambio de contenido verificable crea la siguiente.
public sealed class LyricsVersion
{
    public Guid Id { get; set; }
    public Guid LyricsId { get; set; }
    public Lyrics? Lyrics { get; set; }
    public int VersionNumber { get; set; }
    public LyricsFormat Format { get; set; }
    public string? Language { get; set; }
    public bool IsSynchronized { get; set; }
    public string? ContentHash { get; set; }
    public string? ExternalRevision { get; set; }
    public RevisionStatus RevisionStatus { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? LastSeenAtUtc { get; set; }
}

// Asociación entre una grabación y una letra candidata, con la versión observada al asociarlas.
public sealed class TrackLyrics
{
    public Guid Id { get; set; }
    public Guid TrackId { get; set; }
    public Track? Track { get; set; }
    public Guid LyricsId { get; set; }
    public Lyrics? Lyrics { get; set; }
    public Guid? LyricsVersionId { get; set; }
    public LyricsVersion? LyricsVersion { get; set; }
    public AssociationStatus Status { get; set; }
    // Quién verificó la versión asociada y cuándo. Se vacían si la asociación pasa a otra versión;
    // al eliminarse la cuenta de quien verificó queda solo la fecha.
    public Guid? VerifiedByUserId { get; set; }
    public DateTime? VerifiedAtUtc { get; set; }
    public required string MatchMethod { get; set; }
    public int? DurationDifferenceMs { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
}

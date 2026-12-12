namespace Voca.Api.Domain;

// Valoración de una persona sobre una versión concreta de una letra para una grabación concreta.
// La identidad es (usuario, asociación, versión): cuando el proveedor entrega una versión nueva la asociación
// pasa a apuntarla, y las valoraciones de la anterior quedan con la suya, sin trasladarse.
public sealed class LyricsRating
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public Guid TrackLyricsId { get; set; }
    public Guid LyricsVersionId { get; set; }
    // De 1 (incorrecta) a 5 (excelente). La base también lo exige.
    public int Stars { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
}

public enum ReportCategory
{
    WrongLyrics = 1,
    SyncEarly = 2,
    SyncLate = 3,
    Incomplete = 4,
    WrongRecording = 5,
    Other = 6
}

public enum ReportStatus
{
    Open = 1,
    // Reservado para la moderación de etapas futuras. Ningún endpoint lo asigna todavía.
    Closed = 2
}

// Aviso privado de un problema en una versión y grabación. No cambia la puntuación ni oculta la letra.
public sealed class LyricsReport
{
    public Guid Id { get; set; }
    // Vacío cuando la cuenta que lo envió se eliminó: queda la categoría, sin autor ni texto.
    public Guid? UserId { get; set; }
    public Guid TrackLyricsId { get; set; }
    public Guid LyricsVersionId { get; set; }
    public ReportCategory Category { get; set; }
    public string? Description { get; set; }
    public ReportStatus Status { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}

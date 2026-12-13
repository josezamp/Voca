using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Voca.Shared;

namespace Voca;

internal sealed record Line(long TimeMs, string Text);

internal sealed class Lyrics(Line[] lines, long? lrclibId = null)
{
    private static readonly Regex Stamps = new(@"\G\s*\[(\d{1,5}):([0-5]\d)(?:[.:](\d{1,3}))?\]", RegexOptions.Compiled);
    private static readonly Regex Offset = new(@"^\s*\[offset:\s*([+-]?\d+)\s*\]\s*$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    public static readonly Lyrics Empty = new([]);
    public int Count => lines.Length;
    public long? LrclibId => lrclibId;

    public static Lyrics Parse(string source)
    {
        var entries = new List<Line>();
        long offset = 0;
        long? sourceId = null;
        using var reader = new StringReader(source.TrimStart('\uFEFF'));
        while (reader.ReadLine() is { } row)
        {
            const string prefix = "[voca-lrclib-id:";
            if (row.StartsWith(prefix, StringComparison.Ordinal) && row.EndsWith(']') &&
                long.TryParse(row.AsSpan(prefix.Length, row.Length - prefix.Length - 1), out long value) && value > 0)
            {
                sourceId ??= value;
                continue;
            }
            var tag = Offset.Match(row);
            if (tag.Success && int.TryParse(tag.Groups[1].Value, CultureInfo.InvariantCulture, out var shift))
            {
                offset = shift;
                continue;
            }
            var times = Stamps.Matches(row);
            if (times.Count == 0) continue;
            var tail = times[^1];
            var text = row[(tail.Index + tail.Length)..].Trim();
            foreach (Match time in times)
            {
                long minutes = int.Parse(time.Groups[1].Value, CultureInfo.InvariantCulture);
                long seconds = int.Parse(time.Groups[2].Value, CultureInfo.InvariantCulture);
                long fraction = int.Parse(time.Groups[3].Value.PadRight(3, '0'), CultureInfo.InvariantCulture);
                entries.Add(new((minutes * 60 + seconds) * 1000 + fraction, text));
            }
        }
        var sorted = entries.GroupBy(line => line.TimeMs).OrderBy(group => group.Key)
            .Select(group => new Line(group.Key - offset, string.Join(" / ", group.Select(l => l.Text).Where(t => t.Length > 0))))
            .ToArray();
        return new(sorted, sourceId);
    }

    public (string Current, string Next) At(long positionMs)
    {
        int low = IndexAfter(positionMs);
        return (low == 0 ? "" : lines[low - 1].Text, low == lines.Length ? "" : lines[low].Text);
    }

    public Line this[int index] => lines[index];

    // Índice de la línea que suena en positionMs; -1 antes de la primera.
    public int IndexAt(long positionMs) => IndexAfter(positionMs) - 1;

    private int IndexAfter(long positionMs)
    {
        // Upper bound also handles backward seeks and the interval before the first line.
        int low = 0, high = lines.Length;
        while (low < high)
        {
            int mid = low + (high - low) / 2;
            if (lines[mid].TimeMs <= positionMs) low = mid + 1;
            else high = mid;
        }
        return low;
    }
}

// De dónde salió la letra guardada de un video, para saber si admite valoraciones.
internal enum LyricsOriginKind
{
    // No hay letra guardada.
    None,
    // Archivo vinculado a mano o sin datos de origen: no pertenece a ninguna versión de Voca Cloud.
    LocalFile,
    // Descargada de LRCLIB, pero sin asociación y versión de Voca Cloud confirmadas.
    Unidentified,
    // Asociación, versión y hash confirmados: Cloud dice cuáles.
    Identified
}

internal sealed record LyricsOrigin(LyricsOriginKind Kind, long? LrclibId = null, string? ContentHash = null, CloudIdentity? Cloud = null);

internal sealed class LocalLyrics(string folder)
{
    private const string IdPrefix = "[voca-lrclib-id:";
    private const int MetadataSchema = 1, MetadataLimit = 16 * 1024;
    private static readonly JsonSerializerOptions MetadataJson = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    public string Folder => folder;

    // Metadatos junto al .lrc, en <hex>.json. El .lrc sigue siendo legible por sí solo y conserva [voca-lrclib-id:N];
    // este archivo agrega la identidad de Voca Cloud y el hash del contenido original descargado.
    private sealed record Metadata(int SchemaVersion, string? Source, string? ExternalId, Guid? TrackId, Guid? TrackLyricsId,
        Guid? LyricsId, Guid? VersionId, string? ContentHash);

    private string PathFor(string id)
    {
        if (!PlaybackFrame.ValidId(id)) throw new InvalidDataException("Identificador de pista inválido.");
        // YouTube IDs are case-sensitive even when the Windows volume is not.
        return Path.Combine(folder, Convert.ToHexString(Encoding.ASCII.GetBytes(id)) + ".lrc");
    }

    public Lyrics Load(string id)
    {
        var path = PathFor(id);
        if (File.Exists(path)) return Decode(Read(path));
        // Version 0.1 and manually installed files used the original ID as the filename.
        var name = id + ".lrc";
        if (!File.Exists(Path.Combine(folder, name))) return Lyrics.Empty;
        var legacy = Directory.EnumerateFiles(folder, name).FirstOrDefault(file => Path.GetFileName(file) == name);
        return legacy is null ? Lyrics.Empty : Decode(Read(legacy));
    }

    // Un archivo vinculado a mano no pertenece a ninguna versión de Voca Cloud, aunque traiga una etiqueta de LRCLIB:
    // se descartan los metadatos anteriores. El desfase personal no se toca.
    public Lyrics Import(string id, string source)
    {
        var lyrics = SaveLyrics(id, Read(source));
        DeleteMetadata(id);
        return lyrics;
    }

    // cloud: identidad de la candidata elegida en Voca Cloud, si vino de ahí. Solo se guarda si el contenido
    // descargado es exactamente el que el servidor registró para esa versión.
    public Lyrics SelectResult(string id, long recordId, string syncedLyrics, CloudIdentity? cloud = null)
    {
        if (recordId <= 0) throw new InvalidDataException("El resultado de LRCLIB no tiene un identificador válido.");
        // El hash se calcula sobre el contenido tal como llegó, antes de agregarle la etiqueta propia.
        string hash = ContentHash.Compute(syncedLyrics), external = recordId.ToString(CultureInfo.InvariantCulture);
        var lyrics = SaveLyrics(id, Encoding.UTF8.GetBytes($"{IdPrefix}{recordId}]\n{syncedLyrics.TrimStart('\uFEFF')}"));
        bool known = cloud is not null && cloud.Provider == "lrclib" && cloud.ExternalId == external && cloud.ContentHash == hash;
        WriteMetadata(id, new(MetadataSchema, "lrclib", external, known ? cloud!.TrackId : null, known ? cloud!.TrackLyricsId : null,
            known ? cloud!.LyricsId : null, known ? cloud!.VersionId : null, hash));
        return lyrics;
    }

    // Lee el origen de la letra guardada. Los metadatos solo valen si describen el contenido actual del .lrc: si el
    // archivo cambió, falta o está dañado se ignoran y la letra se sigue usando igual. No consulta ningún servicio.
    public LyricsOrigin DescribeOrigin(string id)
    {
        try
        {
            var path = PathFor(id);
            if (!File.Exists(path)) return new(Load(id).Count > 0 ? LyricsOriginKind.LocalFile : LyricsOriginKind.None);
            var (tag, hash) = Fingerprint(Read(path));
            if (tag is null || hash is null) return new(LyricsOriginKind.LocalFile);
            string external = tag.Value.ToString(CultureInfo.InvariantCulture);
            if (ReadMetadata(id) is { SchemaVersion: MetadataSchema, Source: "lrclib" } saved && saved.ExternalId == external &&
                saved.ContentHash == hash && saved is { TrackId: { } track, TrackLyricsId: { } link, LyricsId: { } lyricsId, VersionId: { } version })
                return new(LyricsOriginKind.Identified, tag, hash, new(track, link, lyricsId, version, "lrclib", external, hash));
            // Con la etiqueta sola (descarga anterior a Voca Ratings, o un archivo importado que la trae) no hay prueba
            // de la versión: se puede resolver comparando este hash con el del catálogo, a pedido de la persona.
            return new(LyricsOriginKind.Unidentified, tag, hash);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            return new(LyricsOriginKind.LocalFile);
        }
    }

    // Confirma la identidad de la letra guardada cuando su contenido coincide con la versión del catálogo.
    // false: el contenido es otro (o no es una letra de LRCLIB) y no se guarda nada.
    public bool Identify(string id, CloudIdentity cloud)
    {
        var origin = DescribeOrigin(id);
        if (origin.LrclibId is not { } tag || origin.ContentHash is null || origin.ContentHash != cloud.ContentHash ||
            cloud.Provider != "lrclib" || cloud.ExternalId != tag.ToString(CultureInfo.InvariantCulture)) return false;
        return WriteMetadata(id, new(MetadataSchema, "lrclib", cloud.ExternalId, cloud.TrackId, cloud.TrackLyricsId,
            cloud.LyricsId, cloud.VersionId, cloud.ContentHash));
    }

    // Etiqueta de LRCLIB y hash del contenido sin esa línea propia. El desfase personal vive en otro archivo.
    private static (long? Tag, string? Hash) Fingerprint(byte[] bytes)
    {
        string text;
        try { text = new UTF8Encoding(false, true).GetString(bytes).TrimStart('\uFEFF'); }
        catch (DecoderFallbackException) { return (null, null); }
        int end = text.IndexOf('\n');
        if (end < 0 || !text.StartsWith(IdPrefix, StringComparison.Ordinal)) return (null, null);
        var row = text.AsSpan(0, end).TrimEnd('\r');
        if (!row.EndsWith("]") || !long.TryParse(row[IdPrefix.Length..^1], NumberStyles.None, CultureInfo.InvariantCulture, out long tag) || tag <= 0)
            return (null, null);
        return (tag, ContentHash.Compute(text[(end + 1)..]));
    }

    private string MetadataPath(string id) => Path.ChangeExtension(PathFor(id), ".json");

    private Metadata? ReadMetadata(string id)
    {
        try
        {
            var path = MetadataPath(id);
            if (!File.Exists(path) || new FileInfo(path).Length > MetadataLimit) return null;
            return JsonSerializer.Deserialize<Metadata>(Read(path), MetadataJson);
        }
        // Metadatos dañados o de otro formato: se ignoran. La letra no depende de ellos.
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidDataException) { return null; }
    }

    private bool WriteMetadata(string id, Metadata metadata)
    {
        try
        {
            WriteAtomic(MetadataPath(id), JsonSerializer.SerializeToUtf8Bytes(metadata, MetadataJson));
            return true;
        }
        // La letra ya quedó guardada: sin metadatos se reproduce igual, solo que sin valoraciones.
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            DeleteMetadata(id);
            return false;
        }
    }

    private void DeleteMetadata(string id)
    {
        try { File.Delete(MetadataPath(id)); }
        // Si no se pudo borrar, igual deja de valer: su hash no va a coincidir con el archivo nuevo.
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    private Lyrics SaveLyrics(string id, byte[] bytes)
    {
        var path = PathFor(id);
        if (bytes.Length > 2 * 1024 * 1024) throw new InvalidDataException("La letra supera los 2 MB.");
        var lyrics = Decode(bytes);
        if (lyrics.Count == 0) throw new InvalidDataException("El archivo necesita al menos una línea con tiempo, por ejemplo [00:05.00].");
        WriteAtomic(path, bytes);
        return lyrics;
    }

    public int ReadDelay(string id)
    {
        var path = Path.ChangeExtension(PathFor(id), ".offset");
        if (!File.Exists(path)) return 0;
        return int.TryParse(Encoding.ASCII.GetString(Read(path)), CultureInfo.InvariantCulture, out var value) ? value : 0;
    }

    public int AdjustDelay(string id, int deltaMs)
    {
        var path = Path.ChangeExtension(PathFor(id), ".offset");
        // Two browsers can host the same video concurrently. Serialize the read/add/replace.
        using var gate = new Mutex(false, "Voca.Lyrics.AdjustDelay");
        try { if (!gate.WaitOne(TimeSpan.FromSeconds(1))) throw new IOException("Volvé a intentar el ajuste."); }
        catch (AbandonedMutexException) { /* The caller now owns the mutex. */ }
        try
        {
            int value = (int)Math.Clamp((long)ReadDelay(id) + deltaMs, int.MinValue, int.MaxValue);
            WriteAtomic(path, Encoding.ASCII.GetBytes(value.ToString(CultureInfo.InvariantCulture)));
            return value;
        }
        finally { gate.ReleaseMutex(); }
    }

    private void WriteAtomic(string path, byte[] bytes)
    {
        Directory.CreateDirectory(folder);
        var temporary = Path.Combine(folder, Guid.NewGuid().ToString("N") + ".tmp");
        try
        {
            File.WriteAllBytes(temporary, bytes);
            File.Move(temporary, path, overwrite: true);
        }
        finally { File.Delete(temporary); }
    }

    private static byte[] Read(string path)
    {
        using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
        if (file.Length > 2 * 1024 * 1024) throw new InvalidDataException("El archivo supera los 2 MB.");
        var bytes = new byte[(int)file.Length];
        file.ReadExactly(bytes);
        return bytes;
    }

    private static Lyrics Decode(byte[] bytes)
    {
        try
        {
            using var reader = new StreamReader(new MemoryStream(bytes), new UTF8Encoding(false, true), true);
            return Lyrics.Parse(reader.ReadToEnd());
        }
        catch (DecoderFallbackException)
        {
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            return Lyrics.Parse(Encoding.GetEncoding(1252).GetString(bytes));
        }
    }
}

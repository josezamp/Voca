using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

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

internal sealed class LocalLyrics(string folder)
{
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

    public Lyrics Import(string id, string source)
    {
        return SaveLyrics(id, Read(source));
    }

    public Lyrics SelectResult(string id, long recordId, string syncedLyrics)
    {
        if (recordId <= 0) throw new InvalidDataException("El resultado de LRCLIB no tiene un identificador válido.");
        return SaveLyrics(id, Encoding.UTF8.GetBytes($"[voca-lrclib-id:{recordId}]\n{syncedLyrics.TrimStart('\uFEFF')}"));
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

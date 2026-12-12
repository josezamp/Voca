using System.Diagnostics;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Voca;

internal sealed record PlaybackFrame(string State, string? Id = null, string Title = "", string Artist = "",
    long PositionMs = 0, double Rate = 1, double? DurationSeconds = null)
{
    public static readonly PlaybackFrame Idle = new("idle");

    public static bool ValidId(string? id) => id is not null && Regex.IsMatch(id, @"\A[A-Za-z0-9_-]{11}\z");

    public static PlaybackFrame? Parse(JsonElement json)
    {
        if (json.ValueKind != JsonValueKind.Object || !json.TryGetProperty("version", out var version) ||
            version.ValueKind != JsonValueKind.Number || !version.TryGetInt32(out int v) || v != 1 ||
            Text(json, "source") != "youtube-music") return null;
        var state = Text(json, "state");
        if (state == "idle") return Idle;
        var id = Text(json, "id");
        if (state is not ("paused" or "playing" or "waiting") || !ValidId(id) ||
            !json.TryGetProperty("positionMs", out var position) || position.ValueKind != JsonValueKind.Number ||
            !position.TryGetInt64(out var ms) || ms < 0 || ms > TimeSpan.MaxValue.TotalMilliseconds ||
            !json.TryGetProperty("rate", out var rate) || rate.ValueKind != JsonValueKind.Number ||
            !rate.TryGetDouble(out var speed) || !double.IsFinite(speed) || speed is <= 0 or > 16) return null;
        double? duration = json.TryGetProperty("durationSeconds", out var field) && field.ValueKind == JsonValueKind.Number &&
            field.TryGetDouble(out double seconds) && double.IsFinite(seconds) && seconds > 0 ? seconds : null;
        return new(state, id, Text(json, "title") ?? id!, Text(json, "artist") ?? "", ms, speed, duration);
    }

    private static string? Text(JsonElement value, string key) =>
        value.TryGetProperty(key, out var field) && field.ValueKind == JsonValueKind.String ? field.GetString() : null;
}

internal sealed class PlaybackClock
{
    private long anchor;
    public PlaybackFrame Frame { get; private set; } = PlaybackFrame.Idle;
    public void Update(PlaybackFrame frame)
    {
        Frame = frame;
        anchor = Stopwatch.GetTimestamp();
    }
    public long PositionMs
    {
        get
        {
            long position = Frame.PositionMs + (Frame.State == "playing"
                ? (long)(Stopwatch.GetElapsedTime(anchor).TotalMilliseconds * Frame.Rate) : 0);
            // Sin cuadros nuevos (pestaña suspendida, fin del tema) el reloj no sigue más allá de la duración.
            return Frame.DurationSeconds is { } seconds ? Math.Min(position, (long)(seconds * 1000)) : position;
        }
    }
}

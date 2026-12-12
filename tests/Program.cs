using System.Buffers.Binary;
using System.Text;
using System.Text.Json;
using Voca;

static void Check(bool ok, string name)
{
    if (!ok) throw new InvalidOperationException(name);
    Console.WriteLine("OK " + name);
}

var lines = Lyrics.Parse("[offset:+200]\n[00:02.20][00:06.2]Verso\n[00:04.200]Puente\n[00:07.20]\n[00:09.20]Final");
Check(lines.At(1999) == ("", "Verso"), "antes de la primera línea");
Check(lines.At(2000) == ("Verso", "Puente") && lines.At(6000).Current == "Verso", "offset y marcas repetidas");
Check(lines.At(7000) == ("", "Final") && lines.At(9000) == ("Final", ""), "silencio y fin de letra");
Check(lines.At(4000).Current == "Puente", "salto hacia atrás");
Check(lines.IndexAt(1000) == -1 && lines.IndexAt(2500) == 0 && lines[lines.IndexAt(9500)].Text == "Final", "índice del verso actual");
var clock = new PlaybackClock();
clock.Update(new("paused", PositionMs: 6400));
await Task.Delay(100);
Check(clock.PositionMs == 6400, "pausa");
clock.Update(new("playing", PositionMs: 1000, Rate: 2));
await Task.Delay(100);
Check(clock.PositionMs >= 1160, "avance a doble velocidad");
clock.Update(new("waiting", PositionMs: 2600));
await Task.Delay(70);
Check(clock.PositionMs == 2600, "búfer congelado");
clock.Update(new("playing", PositionMs: 9950, DurationSeconds: 10));
await Task.Delay(100);
Check(clock.PositionMs == 10000, "tope en la duración del tema");

var folder = Directory.CreateTempSubdirectory("VocaTest-").FullName;
try
{
    var library = new LocalLyrics(folder);
    string first = "aaaaaaaaaaa", second = "bbbbbbbbbbb";
    var source = Path.Combine(folder, "entrada.lrc");
    File.WriteAllText(source, "[00:00.00]Primera");
    library.Import(first, source);
    File.WriteAllText(source, "[00:00.00]Segunda");
    Check(library.Load(second).Count == 0, "tema nuevo sin letra");
    library.Import(second, source);
    File.WriteAllText(source, "Sin tiempos");
    try { library.Import(first, source); throw new Exception("Se aceptó el LRC inválido."); }
    catch (InvalidDataException) { }
    var reloaded = new LocalLyrics(folder);
    Check(reloaded.Load(first).At(0).Current == "Primera" && reloaded.Load(second).At(0).Current == "Segunda",
        "persistencia independiente y recuperación después de una importación inválida");
    var mixedCase = "Aaaaaaaaaaa";
    File.WriteAllText(Path.Combine(folder, mixedCase + ".lrc"), "[00:00.00]Archivo anterior");
    Check(reloaded.Load(mixedCase).At(0).Current == "Archivo anterior", "lectura de Voca 0.1");
    reloaded.SelectResult(mixedCase, 37, "[00:00.00]Otra edición");
    reloaded.AdjustDelay(first, -500);
    reloaded.AdjustDelay(mixedCase, 500);
    var fresh = new LocalLyrics(folder);
    Check(fresh.Load(mixedCase).LrclibId == 37 && fresh.Load(first).LrclibId is null &&
        fresh.ReadDelay(mixedCase) == 500 && fresh.ReadDelay(first) == -500 && fresh.ReadDelay(second) == 0,
        "identidad exacta, selección y desfase por video");
    try { fresh.SelectResult(mixedCase, 42, "Texto plano"); throw new Exception("Se aceptó texto sin tiempos."); }
    catch (InvalidDataException) { }
    Check(fresh.Load(mixedCase).LrclibId == 37 && fresh.ReadDelay(mixedCase) == 500, "selección previa tras un fallo");
    foreach (var file in Directory.GetFiles(folder)) File.Delete(file);
}
finally { Directory.Delete(folder); }

using var stream = new MemoryStream();
void Send(object value)
{
    var payload = JsonSerializer.SerializeToUtf8Bytes(value);
    Span<byte> length = stackalloc byte[4];
    BinaryPrimitives.WriteInt32LittleEndian(length, payload.Length);
    stream.Write(length);
    stream.Write(payload);
}
Send(new { version = 1, source = "youtube-music", state = "playing", id = "abcdefghijk",
    title = "Canción", artist = "Voca", positionMs = 1234, rate = 1.5 });
Send(new { version = 1, source = "youtube-music", state = "paused", id = "../bad/path", positionMs = 0, rate = 1 });
Send(new { version = 1, source = "youtube-music", state = "idle" });
stream.Position = 0;
List<PlaybackFrame> frames = [];
await NativeInput.ReadAsync(stream, frame => { frames.Add(frame); return Task.CompletedTask; });
Check(frames.Count == 2 && frames[0].Title == "Canción" && frames[0].Rate == 1.5 && frames[1].State == "idle",
    "mensajes nativos, codificación e identidad de pista");
using var truncated = new MemoryStream(new byte[] { 4, 0, 0, 0, 1 });
try { await NativeInput.ReadAsync(truncated, _ => Task.CompletedTask); throw new Exception("Se aceptó una trama truncada."); }
catch (EndOfStreamException) { Check(true, "desconexión a mitad de mensaje"); }

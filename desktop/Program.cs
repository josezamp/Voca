using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Windows;

namespace Voca;

internal static class Program
{
    [STAThread]
    public static void Main()
    {
        var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
        var directory = Environment.GetEnvironmentVariable("VOCA_LYRICS_DIRECTORY") ??
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Voca", "Lyrics", "youtube-music");
        using var http = new HttpClient {
            BaseAddress = new Uri("https://lrclib.net/api/"), Timeout = TimeSpan.FromSeconds(12),
            MaxResponseContentBufferSize = 8 * 1024 * 1024
        };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("Voca/0.2.0");
        if (Environment.GetEnvironmentVariable("VOCA_LRCLIB_CONTACT") is { Length: > 0 } contact &&
            System.Net.Http.Headers.ProductInfoHeaderValue.TryParse($"({contact})", out var info))
            http.DefaultRequestHeaders.UserAgent.Add(info);
        var window = new LyricsWindow(new LocalLyrics(directory), new LrclibClient(http));
        app.MainWindow = window;
        if (Console.IsInputRedirected)
        {
            app.Startup += (_, _) => _ = Task.Run(async () =>
            {
                try
                {
                    using var input = Console.OpenStandardInput();
                    await NativeInput.ReadAsync(input, frame => app.Dispatcher.InvokeAsync(() => window.Receive(frame)).Task);
                }
                catch (Exception ex) when (ex is IOException or JsonException or OperationCanceledException or InvalidDataException)
                {
                    // Closing a tab/browser can interrupt a native frame.
                }
                finally
                {
                    if (!app.Dispatcher.HasShutdownStarted)
                        _ = app.Dispatcher.BeginInvoke(new Action(app.Shutdown));
                }
            });
        }
        app.Run(window);
    }
}

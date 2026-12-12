using System.Diagnostics;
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
        var appData = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Voca");
        var custom = Environment.GetEnvironmentVariable("VOCA_LYRICS_DIRECTORY");
        var directory = custom ?? Path.Combine(appData, "Lyrics", "youtube-music");
        // Con una carpeta portable o aislada, el tamaño de la ventana se guarda junto a sus letras.
        var bounds = Path.Combine(custom ?? appData, "window.txt");
        using var http = new HttpClient {
            BaseAddress = new Uri("https://lrclib.net/api/"), Timeout = TimeSpan.FromSeconds(12),
            MaxResponseContentBufferSize = 8 * 1024 * 1024
        };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("Voca/0.3.0");
        if (Environment.GetEnvironmentVariable("VOCA_LRCLIB_CONTACT") is { Length: > 0 } contact &&
            System.Net.Http.Headers.ProductInfoHeaderValue.TryParse($"({contact})", out var info))
            http.DefaultRequestHeaders.UserAgent.Add(info);
        var settings = CloudSettings.Load(Path.Combine(AppContext.BaseDirectory, "appsettings.json"), Environment.GetEnvironmentVariable);
        // Timeout corto: si Voca Cloud tarda, la búsqueda sigue enseguida con LRCLIB.
        using var cloudHttp = settings.Enabled ? new HttpClient {
            BaseAddress = settings.BaseAddress, Timeout = TimeSpan.FromSeconds(4), MaxResponseContentBufferSize = 1024 * 1024
        } : null;
        cloudHttp?.DefaultRequestHeaders.UserAgent.ParseAdd("Voca/0.3.0");
        // Las preferencias de apariencia son globales y viven junto a window.txt, aparte de las letras y sus desfases.
        var appearance = new AppearanceService(
            new AppearanceStore(Path.Combine(custom ?? appData, "appearance.json"), AppearanceFonts.Exists), AppearanceFonts.Exists);
        // La cuenta es opcional y solo existe con Voca Cloud. Usa su propio cliente HTTP, que apunta únicamente a Voca.Api:
        // los tokens no pasan por el cliente de LRCLIB. El refresh token se guarda cifrado con DPAPI junto a window.txt.
        using var accountHttp = settings.Enabled ? new HttpClient {
            BaseAddress = settings.BaseAddress, Timeout = TimeSpan.FromSeconds(10), MaxResponseContentBufferSize = 1024 * 1024
        } : null;
        accountHttp?.DefaultRequestHeaders.UserAgent.ParseAdd("Voca/0.3.0");
        static void Open(string url) => Process.Start(new ProcessStartInfo(url) { UseShellExecute = true })?.Dispose();
        using var account = accountHttp is null ? null : new AccountSession(
            new VocaAccountBackend(settings.BaseAddress!, accountHttp, Open),
            new ProtectedAccountStore(Path.Combine(custom ?? appData, "account.bin")),
            action => app.Dispatcher.BeginInvoke(action));
        var window = new LyricsWindow(new LocalLyrics(directory), new LrclibClient(http), bounds,
            cloudHttp is null ? null : new VocaCloudClient(cloudHttp), appearance, account,
            // Valoraciones y reportes usan el cliente de la cuenta: apunta solo a Voca.Api, igual que los tokens.
            ratings: accountHttp is null ? null : new VocaRatingsClient(accountHttp, account));
        app.MainWindow = window;
        // Restaurar la sesión no demora el arranque: corre aparte y, si falla, Voca sigue como invitado.
        if (account is not null) app.Startup += (_, _) => _ = Task.Run(account.RestoreAsync);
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

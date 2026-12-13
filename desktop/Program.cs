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
        var root = custom ?? appData;
        string settingsFile = Path.Combine(AppContext.BaseDirectory, "appsettings.json");
        var settings = CloudSettings.Load(settingsFile, Environment.GetEnvironmentVariable);
        // Antes de escribir nada: si ya hay archivos de Voca, es una instalación anterior a las preferencias de privacidad.
        bool previous = new[] { bounds, Path.Combine(root, "appearance.json"), Path.Combine(root, "account.bin") }.Any(File.Exists) ||
            (Directory.Exists(directory) && Directory.EnumerateFiles(directory).Any());
        // Las preferencias de privacidad viven junto a window.txt. Las restricciones del equipo (appsettings.json y
        // variables de entorno) solo pueden apagar servicios: ninguna preferencia las anula.
        var privacy = new PrivacyService(new PrivacyStore(Path.Combine(root, "privacy.json")),
            PrivacyLimits.Load(settingsFile, Environment.GetEnvironmentVariable, settings.Enabled), () => previous);
        // Cada cliente HTTP pasa por un PrivacyGate: lo que la persona desactivó no sale del equipo por ninguna ruta.
        using var http = new HttpClient(new PrivacyGate(privacy, _ => privacy.Lrclib)) {
            BaseAddress = new Uri("https://lrclib.net/api/"), Timeout = TimeSpan.FromSeconds(12),
            MaxResponseContentBufferSize = 8 * 1024 * 1024
        };
        // La versión del producto sale del ensamblado (Voca.Desktop.csproj): no se repite acá.
        string agent = "Voca/" + LyricsWindow.AppVersion;
        http.DefaultRequestHeaders.UserAgent.ParseAdd(agent);
        if (Environment.GetEnvironmentVariable("VOCA_LRCLIB_CONTACT") is { Length: > 0 } contact &&
            System.Net.Http.Headers.ProductInfoHeaderValue.TryParse($"({contact})", out var info))
            http.DefaultRequestHeaders.UserAgent.Add(info);
        // Timeout corto: si Voca Cloud tarda, la búsqueda sigue enseguida con LRCLIB.
        using var cloudHttp = settings.Enabled ? new HttpClient(new PrivacyGate(privacy, _ => privacy.Catalog)) {
            BaseAddress = settings.BaseAddress, Timeout = TimeSpan.FromSeconds(4), MaxResponseContentBufferSize = 1024 * 1024
        } : null;
        cloudHttp?.DefaultRequestHeaders.UserAgent.ParseAdd(agent);
        // Las preferencias de apariencia son globales y viven junto a window.txt, aparte de las letras y sus desfases.
        var appearance = new AppearanceService(
            new AppearanceStore(Path.Combine(root, "appearance.json"), AppearanceFonts.Exists), AppearanceFonts.Exists);
        // La cuenta es opcional y solo existe con Voca Cloud. Usa su propio cliente HTTP, que apunta únicamente a Voca.Api:
        // los tokens no pasan por el cliente de LRCLIB. El refresh token se guarda cifrado con DPAPI junto a window.txt.
        // Lo automático (perfil, renovación) exige Voca Cloud activado; cerrar una sesión guardada, un pedido expreso.
        using var accountHttp = settings.Enabled ? new HttpClient(new PrivacyGate(privacy, PrivacyGate.Accounts(privacy))) {
            BaseAddress = settings.BaseAddress, Timeout = TimeSpan.FromSeconds(10), MaxResponseContentBufferSize = 1024 * 1024
        } : null;
        accountHttp?.DefaultRequestHeaders.UserAgent.ParseAdd(agent);
        // Valoraciones y reportes tienen su propio cliente: dependen de Voca Cloud, no de la sesión.
        using var ratingsHttp = settings.Enabled ? new HttpClient(new PrivacyGate(privacy, PrivacyGate.Ratings(privacy))) {
            BaseAddress = settings.BaseAddress, Timeout = TimeSpan.FromSeconds(10), MaxResponseContentBufferSize = 1024 * 1024
        } : null;
        ratingsHttp?.DefaultRequestHeaders.UserAgent.ParseAdd(agent);
        static void Open(string url) => Process.Start(new ProcessStartInfo(url) { UseShellExecute = true })?.Dispose();
        // OpenID Connect usa su propio canal para el descubrimiento, el inicio de sesión y la renovación de tokens.
        // También pasa por un PrivacyGate: con Voca Cloud desactivado no sale ninguna de esas solicitudes.
        using var oidcGate = accountHttp is null ? null : new PrivacyGate(privacy, _ => privacy.Session);
        using var account = accountHttp is null ? null : new AccountSession(
            new VocaAccountBackend(settings.BaseAddress!, accountHttp, Open, oidcGate),
            new ProtectedAccountStore(Path.Combine(root, "account.bin")),
            action => app.Dispatcher.BeginInvoke(action), () => privacy.Session);
        var window = new LyricsWindow(new LocalLyrics(directory), new LrclibClient(http), bounds,
            cloudHttp is null ? null : new VocaCloudClient(cloudHttp), appearance, account,
            // Valoraciones y reportes apuntan solo a Voca.Api, igual que los tokens.
            ratings: ratingsHttp is null ? null : new VocaRatingsClient(ratingsHttp, account), privacy: privacy);
        app.MainWindow = window;
        // Restaurar la sesión no demora el arranque: corre aparte y, si falla, Voca sigue como invitado.
        // Solo ocurre con Voca Cloud activado. Desactivado, la sesión guardada queda en pausa, sin consultas ni
        // reintentos, y se retoma cuando la persona lo vuelve a activar.
        if (account is not null)
        {
            app.Startup += (_, _) => account.PolicyChanged();
            privacy.Changed += account.PolicyChanged;
        }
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

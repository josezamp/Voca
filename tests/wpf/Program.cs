using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Voca;

internal class Program
{
    [STAThread]
    public static int Main()
    {
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        int exit = 1;
        app.Startup += async (_, _) =>
        {
            try { await Verify(); exit = 0; }
            catch (Exception ex) { Console.Error.WriteLine(ex); }
            finally { app.Shutdown(); }
        };
        app.Run();
        return exit;
    }

    private static async Task Verify()
    {
        var dir = Directory.CreateTempSubdirectory("VocaSearch-");
        var fixture = new Catalog();
        using var http = new HttpClient(fixture) { BaseAddress = new Uri("https://lrclib.test/api/") };
        var client = new LrclibClient(http);
        var library = new LocalLyrics(dir.FullName);
        var video = new PlaybackFrame("paused", "abcdefghijk", "Tema & sol", "Banda", 1500, 1, 185);
        var other = video with { Id = "Abcdefghijk", Title = "Otro tema" };
        var window = new LyricsWindow(library, client);
        try
        {
            window.Show();
            window.Receive(video);
            Click(window.FindButton);
            var picker = window.OwnedWindows.OfType<SearchWindow>().Single();
            await Until(() => picker.Versions.Items.Count == 2);
            Check(fixture.Requests.Single().Query.Contains("track_name=Tema%20%26%20sol&artist_name=Banda"),
                "consulta con metadatos escapados");
            Check(((LrclibTrack)picker.Versions.Items[0]).Id == 2, "orden por duración, solo sincronizadas");
            picker.Versions.SelectedIndex = 0;
            Click(picker.UseButton);
            Check(window.Current.Text == "Dos" && library.Load(video.Id!).LrclibId == 2, "elegir y guardar desde la ventana");
            Click(window.Later);
            Click(window.Later);
            Check(window.Current.Text == "Uno" && library.ReadDelay(video.Id!) == 1000, "atrasar en pausa");
            Click(window.Earlier);
            Check(window.Current.Text == "Dos" && library.ReadDelay(video.Id!) == 500, "adelantar medio segundo");
            window.Receive(video with { PositionMs = 650 });
            Click(window.Earlier);
            Click(window.Earlier);
            Check(window.Current.Text == "Dos" && library.ReadDelay(video.Id!) == -500, "adelanto negativo efectivo");
            Click(window.Later);
            Click(window.Later);
            window.Receive(other);
            Click(window.FindButton);
            await Until(() => fixture.Requests.Count == 2);
            window.Receive(video);
            Check(window.OwnedWindows.Count == 0, "cambiar de pista cierra el selector anterior");
            fixture.FinishLate.TrySetResult(true);
            await Task.Delay(100);
            Check(window.Current.Text == "Dos" && library.Load(other.Id!).Count == 0, "respuesta tardía aislada por video");
            window.UpdateLayout();
            var linePosition = window.Current.TranslatePoint(new Point(), window);
            Click(window.LyricsOnlyButton);
            window.UpdateLayout();
            Check(!window.Panel.IsVisible && !window.Header.IsVisible && !window.Track.IsVisible &&
                !window.DelayControls.IsVisible && !window.Status.IsVisible && !window.Grip.IsVisible &&
                window.Current.IsVisible && window.NextLine.IsVisible && window.Current.Text == "Dos" &&
                window.Current.TranslatePoint(new Point(), window) == linePosition, "el ojo oculta el panel al hacer clic sin mover la letra");
            window.Receive(video with { PositionMs = 500 });
            Check(window.Current.Text == "Uno" && window.NextLine.Text == "Dos" && !window.DelayControls.IsVisible,
                "las dos líneas siguen sincronizadas con el panel oculto");
            window.Receive(PlaybackFrame.Idle);
            Check(window.Current.Text == "" && window.NextLine.Text == "", "solo letra oculta también los avisos");
            Hover(window, Mouse.MouseLeaveEvent);
            Hover(window, Mouse.MouseEnterEvent);
            Check(window.FindButton.IsVisible && window.Current.Text.Contains("YouTube Music") && !window.DelayControls.IsVisible,
                "al regresar el puntero vuelven los controles y el aviso de espera");
            Hover(window, Mouse.MouseLeaveEvent);
            Check(!window.FindButton.IsVisible, "al salir el puntero vuelve a ocultarse el panel");
            Hover(window, Mouse.MouseEnterEvent);
            Click(window.LyricsOnlyButton);
            window.Receive(video);
            Hover(window, Mouse.MouseLeaveEvent);
            Check(window.Header.IsVisible && window.DelayControls.IsVisible && window.Panel.IsVisible,
                "el ojo fija la ventana completa");
            window.Close();

            window = new LyricsWindow(new LocalLyrics(dir.FullName), client);
            window.Show();
            window.Receive(video);
            await Task.Delay(850);
            Check(fixture.Requests.Count == 2 && window.Current.Text == "Dos" && window.DelayLabel.Text == "+0,5 s",
                "recuperar la letra y el desfase sin red tras reiniciar");
            Click(window.FindButton);
            picker = window.OwnedWindows.OfType<SearchWindow>().Single();
            await Until(() => picker.Versions.SelectedItem is LrclibTrack { Id: 2 });
            picker.SongTitle.Text = "vacío";
            Click(picker.SubmitSearch);
            await Until(() => picker.SearchStatus.Text.StartsWith("Sin letras"));
            Check(!picker.UseButton.IsEnabled, "búsqueda sin resultados conserva el vínculo");
            picker.SongTitle.Text = "límite";
            Click(picker.SubmitSearch);
            await Until(() => picker.SearchStatus.Text.Contains("esperar"));
            int count = fixture.Requests.Count;
            Click(picker.SubmitSearch);
            Check(fixture.Requests.Count == count && library.Load(video.Id!).LrclibId == 2, "respeta Retry-After");
            window.Close();

            var bounds = Path.Combine(dir.FullName, "window.txt");
            window = new LyricsWindow(library, client, bounds);
            window.Show();
            Click(window.LyricsOnlyButton);
            window.Close();
            window = new LyricsWindow(library, client, bounds);
            window.Show();
            Hover(window, Mouse.MouseLeaveEvent);
            Check(File.ReadAllText(bounds).EndsWith(";1") && window.LyricsPanel.Effect is not null &&
                !window.Header.IsVisible, "recordar el modo solo letra al reabrir");
            var escape = new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(window), 0, Key.Escape)
                { RoutedEvent = Keyboard.PreviewKeyDownEvent };
            window.RaiseEvent(escape);
            Check(escape.Handled && window.Header.IsVisible, "Esc recupera el panel");
            window.Close();
            window = new LyricsWindow(library, client, bounds);
            Check(File.ReadAllText(bounds).EndsWith(";0") && window.Header.Visibility == Visibility.Visible, "recordar la ventana completa al reabrir");
            window.Close();
            File.WriteAllText(bounds, "10;20;600;250");
            window = new LyricsWindow(library, client, bounds);
            Check(window.Width == 600 && window.Header.Visibility == Visibility.Visible, "leer window.txt sin el modo");
        }
        finally
        {
            window.Close();
            foreach (var file in dir.GetFiles()) file.Delete();
            dir.Delete();
        }
    }

    private static void Click(Button button) => button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    private static void Hover(Window window, RoutedEvent mouseEvent) =>
        window.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice, 0) { RoutedEvent = mouseEvent });
    private static void Check(bool ok, string description)
    {
        if (!ok) throw new InvalidOperationException(description);
        Console.WriteLine("OK " + description);
    }
    private static async Task Until(Func<bool> condition)
    {
        for (int i = 0; i < 150; i++) { if (condition()) return; await Task.Delay(30); }
        throw new TimeoutException("La vista no alcanzó el estado esperado.");
    }

    private sealed class Catalog : HttpMessageHandler
    {
        public List<Uri> Requests { get; } = [];
        public TaskCompletionSource<bool> FinishLate { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            var uri = request.RequestUri!;
            Requests.Add(uri);
            string query = Uri.UnescapeDataString(uri.Query);
            if (query.Contains("Otro tema")) await FinishLate.Task;
            if (query.Contains("límite"))
            {
                var limited = new HttpResponseMessage(HttpStatusCode.TooManyRequests);
                limited.Headers.RetryAfter = new(TimeSpan.FromSeconds(30));
                return limited;
            }
            LrclibTrack[] tracks = query.Contains("vacío") ? [] : [
                new(1, "Tema & sol", "Banda", "En vivo", 301, false, "[00:00]Vivo"),
                new(4, "Tema & sol", "Banda", "Instrumental", 185, true, null),
                new(3, "Tema & sol", "Banda", "Texto", 185, false, null),
                new(2, "Tema & sol", "Banda", "Estudio", 185, false, "[00:00]Uno\n[00:01]Dos")
            ];
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(tracks) };
        }
    }
}

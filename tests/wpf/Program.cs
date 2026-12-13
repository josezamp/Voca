using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Voca;

internal partial class Program
{
    [STAThread]
    public static int Main()
    {
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        int exit = 1;
        app.Startup += async (_, _) =>
        {
            try { await Verify(); await VerifyAutoSelect(); await VerifyCloud(); VerifyMenu(); VerifyAppearance(); await VerifyAccount(); VerifyAccountStore(); await VerifyPrivacy(); exit = 0; }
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

    // Sin .lrc vinculado, la mejor coincidencia se muestra sola únicamente cuando es confiable.
    private static async Task VerifyAutoSelect()
    {
        LrclibTrack[] found = [
            new(1, "Tema & sol", "Banda", "En vivo", 301, false, null),
            new(5, "Tema & Sol", "Banda", "Remaster", 186.5, false, null),
            new(2, "Tema & sol", "Banda", "Estudio", 185, false, null),
            new(6, "Tema & sol", "Otra gente", "Versión", 184, false, null)
        ];
        Check(AutoMatch.Pick(found, "TEMA & SOL", "Banda", 184.2)?.Id == 2 &&
            AutoMatch.Pick(found, "Téma, sol", "Banda, Invitada", 186.4)?.Id == 5,
            "elige la candidata con el mismo título, artista compatible y la duración más cercana");
        Check(AutoMatch.Pick(found, "Tema & sol", "Banda", 190) is null &&
            AutoMatch.Pick(found, "Tema & sol (En vivo)", "Banda", 185) is null &&
            AutoMatch.Pick(found, "Tema & sol", "Bandada", 185) is null &&
            AutoMatch.Pick(found, "Tema & sol", "", 185) is null && AutoMatch.Pick(found, "Tema & sol", "Banda", null) is null,
            "no elige con más de 2 s de diferencia, otro título, otro artista o datos faltantes");
        LrclibTrack[] featured = [new(7, "HACE CALOR", "Maria Becerra, El Alfa, Xross", "QUIMERA", 146, false, null)];
        Check(AutoMatch.Pick(featured, "HACE CALOR", "Maria Becerra, El Alfa y XROSS", 146.4)?.Id == 7 &&
            AutoMatch.Pick(featured, "HACE CALOR", "El Alfa y Maria Becerra", 146) is null,
            "los invitados escritos distinto no impiden elegir si el artista principal es el mismo");
        Check(AutoMatch.SearchVariants(" HACE CALOR (Video Oficial) ", "Maria Becerra, El Alfa y XROSS").SequenceEqual(new[] {
                ("HACE CALOR (Video Oficial)", "Maria Becerra, El Alfa y XROSS"), ("HACE CALOR (Video Oficial)", "Maria Becerra"),
                ("HACE CALOR", "Maria Becerra") }) &&
            AutoMatch.SearchVariants("Tema", "Banda").Length == 1,
            "las consultas de respaldo usan el artista principal y el título sin agregados, sin repetirse");

        var dir = Directory.CreateTempSubdirectory("VocaAuto-");
        var fixture = new Catalog();
        using var http = new HttpClient(fixture) { BaseAddress = new Uri("https://lrclib.test/api/") };
        var library = new LocalLyrics(dir.FullName);
        var window = new LyricsWindow(library, new LrclibClient(http));
        try
        {
            window.Show();
            var exact = new PlaybackFrame("paused", "autodirect1", "TEMA & SOL", "Banda", 1500, 1, 186.2);
            window.Receive(exact);
            await Until(() => window.Current.Text == "Dos");
            Check(library.Load(exact.Id!).LrclibId == 2 && fixture.Requests.Count == 1 && window.OwnedWindows.Count == 0 &&
                window.DelayControls.IsVisible, "una coincidencia confiable se guarda y se muestra sin abrir el selector");

            var loose = exact with { Id = "autoloose01", Title = "Tema & sol", DurationSeconds = 190 };
            window.Receive(loose);
            await Until(() => window.NextLine.Text.Contains("versiones sincronizadas"));
            await Task.Delay(100);
            Check(window.Current.Text.StartsWith("Elegí una versión") && library.Load(loose.Id!).Count == 0,
                "con 5 s de diferencia las candidatas esperan en Buscar letra");

            // La duración llega después que los resultados: se decide con el cuadro que la trae.
            var late = exact with { Id = "autolate001", DurationSeconds = null };
            window.Receive(late);
            await Until(() => window.NextLine.Text.Contains("versiones sincronizadas"));
            Check(library.Load(late.Id!).Count == 0, "sin duración todavía no se elige");
            window.Receive(late with { DurationSeconds = 185 });
            Check(window.Current.Text == "Dos" && library.Load(late.Id!).LrclibId == 2, "al conocerse la duración se elige la coincidencia");

            // LRCLIB no reconoce «Banda, Invitada y Otros»: se reintenta con «Banda» y la coincidencia se elige sola.
            var guests = exact with { Id = "autoguests1", Title = "Tema & sol", Artist = "Banda, Invitada y Otros", DurationSeconds = 185 };
            int before = fixture.Requests.Count;
            window.Receive(guests);
            await Until(() => window.Current.Text == "Dos");
            Check(library.Load(guests.Id!).LrclibId == 2 && fixture.Requests.Count == before + 2 &&
                Uri.UnescapeDataString(fixture.Requests.Last().Query).EndsWith("artist_name=Banda"),
                "si LRCLIB no reconoce a los invitados se reintenta con el artista principal");

            var extras = guests with { Id = "autoextras1", Title = "Tema & sol (Video oficial)" };
            before = fixture.Requests.Count;
            window.Receive(extras);
            await Until(() => window.NextLine.Text.Contains("versiones sincronizadas"));
            await Task.Delay(100);
            Check(fixture.Requests.Count == before + 3 && library.Load(extras.Id!).Count == 0 &&
                Uri.UnescapeDataString(fixture.Requests.Last().Query).Contains("track_name=Tema & sol&"),
                "un título con agregados se busca sin ellos, pero no se elige solo");

            var manual = exact with { Id = "automanual1" };
            window.Receive(manual);
            Click(window.FindButton);
            var picker = window.OwnedWindows.OfType<SearchWindow>().Single();
            await Until(() => picker.Versions.Items.Count == 2);
            await Task.Delay(100);
            Check(library.Load(manual.Id!).Count == 0 && window.OwnedWindows.Count == 1,
                "con Buscar letra abierto decide la persona");
        }
        finally
        {
            window.Close();
            dir.Delete(true);
        }
    }

    // Voca Cloud: catálogo primero, LRCLIB como respaldo, sin enviar datos locales y sin respuestas tardías.
    private static async Task VerifyCloud()
    {
        Check(!CloudSettings.FromEnvironment(_ => null).Enabled &&
            CloudSettings.FromEnvironment(k => k == "VOCA_CLOUD_URL" ? "https://cloud.voca.test" : null).BaseAddress?.ToString() == "https://cloud.voca.test/" &&
            CloudSettings.FromEnvironment(k => k == "VOCA_CLOUD_URL" ? "http://localhost:5187" : null).Enabled &&
            !CloudSettings.FromEnvironment(k => k == "VOCA_CLOUD_URL" ? "http://cloud.voca.test" : null).Enabled &&
            !CloudSettings.FromEnvironment(k => k switch { "VOCA_CLOUD_URL" => "https://cloud.voca.test", "VOCA_CLOUD" => "off", _ => null }).Enabled,
            "sin dirección configurada Voca Cloud queda apagado; solo HTTPS remoto y con interruptor de apagado");

        var settingsDir = Directory.CreateTempSubdirectory("VocaSettings-");
        try
        {
            var file = Path.Combine(settingsDir.FullName, "appsettings.json");
            Func<string, string?> none = _ => null;
            File.WriteAllText(file, "{ \"VocaCloud\": { \"Enabled\": true, \"Url\": \"https://cloud.voca.test\" } }");
            Check(CloudSettings.Load(file, none).BaseAddress?.ToString() == "https://cloud.voca.test/" &&
                CloudSettings.Load(file, k => k == "VOCA_CLOUD_URL" ? "http://localhost:5187" : null).BaseAddress?.Port == 5187 &&
                !CloudSettings.Load(file, k => k == "VOCA_CLOUD" ? "off" : null).Enabled,
                "la dirección se lee de appsettings.json y las variables de entorno tienen prioridad");
            File.WriteAllText(file, "{ \"VocaCloud\": { \"Enabled\": false, \"Url\": \"https://cloud.voca.test\" } }");
            bool disabled = !CloudSettings.Load(file, none).Enabled;
            File.WriteAllText(file, "{ \"VocaCloud\": { \"Url\": \"http://cloud.voca.test\" } }");
            bool insecure = !CloudSettings.Load(file, none).Enabled;
            File.WriteAllText(file, "{ dañado");
            Check(disabled && insecure && !CloudSettings.Load(file, none).Enabled &&
                !CloudSettings.Load(Path.Combine(settingsDir.FullName, "no-existe.json"), none).Enabled,
                "Enabled=false, HTTP remoto, un archivo dañado o ausente dejan Voca Cloud apagado");
        }
        finally { settingsDir.Delete(true); }

        var dir = Directory.CreateTempSubdirectory("VocaCloud-");
        var fixture = new Catalog();
        var cloud = new CloudFixture();
        using var http = new HttpClient(fixture) { BaseAddress = new Uri("https://lrclib.test/api/") };
        using var cloudHttp = new HttpClient(cloud) { BaseAddress = new Uri("https://cloud.voca.test/") };
        var client = new LrclibClient(http);
        var library = new LocalLyrics(dir.FullName);
        var cloudClient = new VocaCloudClient(cloudHttp);
        // 240 s queda lejos de los 185 s de la candidata: no hay elección automática y se prueba el selector.
        var video = new PlaybackFrame("paused", "cloudvideo1", "Tema & sol", "Banda", 1500, 1, 240);
        var window = new LyricsWindow(library, client, null, cloudClient);
        try
        {
            window.Show();
            window.Receive(video);
            for (int i = 0; i < 5; i++) window.Receive(video with { PositionMs = 1500 + i * 100 });
            await Until(() => window.NextLine.Text.Contains("Voca Cloud"));
            Check(cloud.Bodies.Count == 1 && fixture.Requests.Count == 0, "una consulta a Voca Cloud por canción y ninguna búsqueda directa");
            var sent = JsonNode.Parse(cloud.Bodies[0])!.AsObject();
            Check(sent["provider"]!.GetValue<string>() == "youtube" && sent["externalId"]!.GetValue<string>() == "cloudvideo1" &&
                sent["durationMs"]!.GetValue<long>() == 240_000 &&
                sent.Select(p => p.Key).Order().SequenceEqual(new[] { "artist", "durationMs", "externalId", "provider", "title" }),
                "solo se envían el video, el título, el artista y la duración");
            Click(window.FindButton);
            var picker = window.OwnedWindows.OfType<SearchWindow>().Single();
            await Until(() => picker.Versions.Items.Count == 1);
            Check(fixture.Requests.Count == 0 && ((LrclibTrack)picker.Versions.Items[0]).SyncedLyrics is null,
                "las candidatas de Voca Cloud son referencias sin texto");
            picker.Versions.SelectedIndex = 0;
            Click(picker.UseButton);
            await Until(() => window.Current.Text == "Dos");
            Check(fixture.Requests.Single().AbsolutePath.EndsWith("/get/2") && library.Load(video.Id!).LrclibId == 2,
                "elegir una candidata descarga la letra de LRCLIB y la guarda en la PC");
            Click(window.Later);
            window.Close();

            window = new LyricsWindow(new LocalLyrics(dir.FullName), client, null, cloudClient);
            window.Show();
            // Sin desfase, 1,2 s mostraría «Dos»; con +0,5 s todavía corresponde «Uno».
            window.Receive(video with { PositionMs = 1200 });
            await Task.Delay(850);
            Check(cloud.Bodies.Count == 1 && window.Current.Text == "Uno" && window.DelayLabel.Text == "+0,5 s",
                "la preferencia local y el desfase se usan sin consultar a Voca Cloud");

            var source = Path.Combine(dir.FullName, "propia.lrc");
            File.WriteAllText(source, "[00:00.00]Letra privada del usuario");
            var imported = video with { Id = "importado1x", Title = "Importado" };
            library.Import(imported.Id!, source);
            library.AdjustDelay(imported.Id!, 1500);
            window.Receive(imported);
            await Task.Delay(850);
            Check(window.Current.Text.Contains("privada") &&
                cloud.Bodies.All(b => !b.Contains("privada") && !b.Contains("offset") && !b.Contains("delay")) &&
                !cloud.Bodies.Any(b => b.Contains("importado1x")), "los archivos locales y los desfases no se envían");

            var exact = video with { Id = "exactcloud1", DurationSeconds = 186.2 };
            int gets = fixture.Requests.Count;
            window.Receive(exact);
            await Until(() => window.Current.Text == "Dos");
            Check(library.Load(exact.Id!).LrclibId == 2 && fixture.Requests.Count == gets + 1 &&
                fixture.Requests.Last().AbsolutePath.EndsWith("/get/2") && window.OwnedWindows.Count == 0,
                "una candidata confiable de Voca Cloud se descarga de LRCLIB y se muestra sola");

            // El primer cuadro de un tema suele llegar sin duración: la consulta espera el que la trae.
            var late = video with { Id = "duraciontar", Title = "Otra pista", DurationSeconds = null };
            window.Receive(late);
            await Task.Delay(1000);
            bool waited = !cloud.Bodies.Any(b => b.Contains("duraciontar"));
            window.Receive(late with { PositionMs = 2500, DurationSeconds = 201.4 });
            await Until(() => cloud.Bodies.Any(b => b.Contains("duraciontar")));
            var lateBody = JsonNode.Parse(cloud.Bodies.Single(b => b.Contains("duraciontar")))!;
            Check(waited && lateBody["durationMs"]!.GetValue<long>() == 201_400,
                "si la duración llega después del primer cuadro, la consulta la espera y la envía");
            var never = video with { Id = "sinduracion", Title = "Pista sin duración", DurationSeconds = null };
            window.Receive(never);
            await Until(() => cloud.Bodies.Any(b => b.Contains("sinduracion")));
            Check(JsonNode.Parse(cloud.Bodies.Single(b => b.Contains("sinduracion")))!["durationMs"] is null,
                "si la duración no llega, se consulta igual sin ese dato");

            cloud.Hold = new(TaskCreationOptions.RunContinuationsAsynchronously);
            var slow = video with { Id = "lentocloud1", Title = "Lento" };
            var next = video with { Id = "siguiente01", Title = "Siguiente" };
            window.Receive(slow);
            await Until(() => cloud.Bodies.Any(b => b.Contains("lentocloud1")));
            window.Receive(next);
            await Until(() => cloud.Bodies.Any(b => b.Contains("siguiente01")));
            cloud.Hold.TrySetResult();
            await Until(() => window.NextLine.Text.Contains("versi"));
            Check(window.Track.Text.StartsWith("Siguiente") && library.Load(slow.Id!).Count == 0 && library.Load(next.Id!).Count == 0,
                "cambiar de canción durante la consulta descarta la respuesta tardía");

            cloud.Hold = null;
            // Otro cliente registró ese video con un título distinto: sus candidatas no se usan.
            cloud.StoredTitle = "Canción de otra persona";
            int before = fixture.Requests.Count, sentBefore = cloud.Bodies.Count;
            window.Receive(video with { Id = "ajenovideo1", Title = "Tema & sol" });
            await Until(() => fixture.Requests.Count > before && window.NextLine.Text.Contains("versiones sincronizadas"));
            Check(cloud.Bodies.Count == sentBefore + 1 && !window.NextLine.Text.Contains("Voca Cloud") &&
                fixture.Requests.Last().Query.Contains("track_name"),
                "si el catálogo registró ese video con otro título, se ignora y se busca en LRCLIB");
            cloud.StoredTitle = null;

            cloud.Fail = true;
            before = fixture.Requests.Count;
            var offline = video with { Id = "sinservidor", Title = "Tema & sol" };
            window.Receive(offline);
            await Until(() => fixture.Requests.Count > before && window.NextLine.Text.Contains("versiones sincronizadas"));
            Check(!window.NextLine.Text.Contains("Voca Cloud") && fixture.Requests.Last().Query.Contains("track_name"),
                "Voca Cloud no disponible: se busca directamente en LRCLIB");
            int cloudCalls = cloud.Bodies.Count;
            window.Receive(video with { Id = "otrovideo11", Title = "Tema & sol" });
            await Until(() => fixture.Requests.Count > before + 1);
            Check(cloud.Bodies.Count == cloudCalls, "tras una falla se deja de consultar a Voca Cloud por un rato");
        }
        finally
        {
            window.Close();
            foreach (var file in dir.GetFiles()) file.Delete();
            dir.Delete();
        }
    }

    // Menú del logo: opciones con función real, comandos compartidos con los botones, teclado y modo solo letra.
    private static void VerifyMenu()
    {
        var dir = Directory.CreateTempSubdirectory("VocaMenu-");
        using var http = new HttpClient(new Catalog()) { BaseAddress = new Uri("https://lrclib.test/api/") };
        var library = new LocalLyrics(dir.FullName);
        File.WriteAllText(Path.Combine(dir.FullName, "origen.lrc"), "[00:00]Uno\n[00:01]Dos");
        var video = new PlaybackFrame("paused", "menuvideo01", "Tema & sol", "Banda", 1500, 1, 185);
        library.Import(video.Id!, Path.Combine(dir.FullName, "origen.lrc"));
        var window = new LyricsWindow(library, new LrclibClient(http));
        try
        {
            window.Show();
            var menu = window.MainMenu;
            var size = new Size(window.Width, window.Height);
            Check(menu.Items.Select(i => i.Title).SequenceEqual(new[] { "Apariencia", "Solo letra", "Buscar letra", "Vincular .lrc", "Privacidad", "Acerca de Voca", "Salir" }) &&
                menu.Rows.Items.OfType<VocaMenuSeparator>().Count() == 4,
                "el menú muestra solo las opciones con función real, separadas por grupo");
            Check(menu.Items[5].Hint == "0.4.0" && LyricsWindow.AppVersion == typeof(LyricsWindow).Assembly.GetName().Version!.ToString(3),
                "Acerca de Voca informa la versión del ensamblado");
            Button Row(string title) => menu.RowButtons().Single(b => ((VocaMenuItem)b.DataContext).Title == title);

            Click(menu.MenuButton);
            window.UpdateLayout();
            Check(menu.IsOpen && menu.MenuPopup.IsOpen && menu.RowButtons().Count() == 7 &&
                !Row("Buscar letra").IsEnabled && !Row("Vincular .lrc").IsEnabled && Row("Solo letra").IsEnabled,
                "el logo abre el menú y sin tema no se puede buscar ni vincular");
            Click(menu.MenuButton);
            Check(!menu.IsOpen && !menu.MenuPopup.IsOpen, "el logo cierra el menú");

            window.Receive(video);
            Click(menu.MenuButton);
            Check(menu.Items[2].Command.CanExecute(null) && menu.Surface.ActualWidth == 240 &&
                Row("Salir").ActualHeight == 36 && new Size(window.Width, window.Height) == size,
                "con un tema se habilitan las letras; 240 px de ancho, 36 px por opción, sin cambiar la ventana");
            Press(Row("Apariencia"), Key.Down);
            Check(Row("Solo letra").IsKeyboardFocused || !window.IsActive, "la flecha abajo recorre las opciones");
            var escape = Press(Row("Solo letra"), Key.Escape);
            Check(escape.Handled && !menu.IsOpen, "Esc cierra el menú");

            Click(menu.MenuButton);
            Use(Row("Buscar letra"));
            Check(!menu.IsOpen && window.OwnedWindows.OfType<SearchWindow>().Count() == 1, "Buscar letra cierra el menú y abre el selector");
            window.OwnedWindows.OfType<SearchWindow>().Single().Close();

            Click(menu.MenuButton);
            Use(Row("Solo letra"));
            Check(!menu.IsOpen && !window.Header.IsVisible && menu.Items[1].IsChecked && window.Current.Text == "Dos",
                "Solo letra desde el menú lo cierra, oculta el panel y conserva la letra sincronizada");
            Hover(window, Mouse.MouseEnterEvent);
            Click(menu.MenuButton);
            Hover(window, Mouse.MouseLeaveEvent);
            Check(menu.IsOpen && window.Header.IsVisible, "con el menú abierto el panel no se esconde al pasar el puntero al menú");
            escape = Press(Row("Solo letra"), Key.Escape);
            Check(escape.Handled && !menu.IsOpen && menu.Items[1].IsChecked, "Esc cierra el menú sin salir del modo solo letra");
            Hover(window, Mouse.MouseEnterEvent);
            Click(window.LyricsOnlyButton);
            Check(!menu.Items[1].IsChecked && window.Header.IsVisible, "el ojo y el menú comparten el estado del modo solo letra");

            Click(window.Later);
            Click(window.Later);
            Click(window.Later);
            Click(window.Earlier);
            Check(library.ReadDelay(video.Id!) == 1000 && window.Current.Text == "Uno","el desfase de ±0,5 s sigue funcionando");
            bool closed = false;
            window.Closed += (_, _) => closed = true;
            Click(menu.MenuButton);
            Use(Row("Salir"));
            Check(closed, "Salir cierra la ventana principal, que termina la aplicación");
        }
        finally
        {
            window.Close();
            dir.Delete(true);
        }
    }

    // Apariencia: temas, vista previa en vivo, cancelar, restablecer, persistencia y modo solo letra.
    private static void VerifyAppearance()
    {
        var dir = Directory.CreateTempSubdirectory("VocaLook-");
        using var http = new HttpClient(new Catalog()) { BaseAddress = new Uri("https://lrclib.test/api/") };
        var library = new LocalLyrics(dir.FullName);
        File.WriteAllText(Path.Combine(dir.FullName, "origen.lrc"), "[00:00]Uno\n[00:01]Dos\n[00:02]Un verso bastante más largo que el ancho de la ventana para que tenga que partirse en renglones");
        var video = new PlaybackFrame("paused", "lookvideo01", "Tema", "Banda", 1500, 1, 185);
        library.Import(video.Id!, Path.Combine(dir.FullName, "origen.lrc"));
        library.AdjustDelay(video.Id!, 500);
        var file = Path.Combine(dir.FullName, "appearance.json");
        Func<string, bool> installed = name => name != "Fuente Que No Existe";
        var classic = AppearanceThemes.Classic.Settings;
        var window = new LyricsWindow(library, new LrclibClient(http));
        try
        {
            // Persistencia y validación, sin ventana.
            var store = new AppearanceStore(file, installed);
            Check(store.Load() == classic && !File.Exists(file), "sin archivo de preferencias se usa Voca Classic");
            File.WriteAllText(file, "{ dañado");
            bool corrupt = store.Load() == classic;
            File.WriteAllText(file, "[1, 2]");
            Check(corrupt && store.Load() == classic, "un archivo dañado o con otro formato vuelve a Voca Classic");
            File.WriteAllText(file, """{ "themeId": "ocean", "fontSize": 30, "futuro": true }""");
            var partial = store.Load();
            Check(partial == AppearanceThemes.Find("ocean")!.Settings with { FontSize = 30 } && AppearanceThemes.IsCustom(partial),
                "las propiedades faltantes toman el valor del tema y las desconocidas se ignoran");
            File.WriteAllText(file, """
                { "themeId": "no-existe", "fontFamily": "Fuente Que No Existe", "fontSize": 900, "fontWeight": 123,
                  "textAlignment": "diagonal", "activeLyricColor": "rojo", "inactiveLyricColor": "#12", "backgroundColor": 7,
                  "backgroundOpacity": -3, "lineSpacing": "mucho" }
                """);
            Check(store.Load() == classic with { FontSize = 40, BackgroundOpacity = 0 },
                "valores inválidos y fuentes no instaladas vuelven al predeterminado; los números fuera de rango se acotan");
            File.Delete(file);

            // Voca Classic conserva la apariencia anterior.
            window.Show();
            window.Receive(video);
            window.UpdateLayout();
            var back = (LinearGradientBrush)window.Panel.Background;
            Check(back.GradientStops[0].Color == Color.FromArgb(0xFB, 0x24, 0x22, 0x31) && back.GradientStops[1].Color == Color.FromArgb(0xF9, 0x16, 0x15, 0x1F) &&
                Tint(window.Panel.BorderBrush) == Color.FromRgb(0x51, 0x4C, 0x63) && Tint(window.HeaderBacking.Background).A == 0 &&
                Tint(window.Current.Foreground) == Color.FromRgb(0xFA, 0xF8, 0xFF) && Tint(window.NextLine.Foreground) == Color.FromRgb(0xBE, 0xB7, 0xCA) &&
                Tint(((TextBlock)window.LaterLines.Children[0]).Foreground) == Color.FromRgb(0xBE, 0xB7, 0xCA) &&
                window.Current.FontWeight == FontWeights.SemiBold && window.Current.FontFamily.Source == "Segoe UI" &&
                window.Current.TextAlignment == TextAlignment.Left && window.LyricsPanel.Effect is null,
                "Voca Classic conserva el degradado, los colores, la fuente y el grosor originales");
            double classicSize = window.Current.FontSize, classicGap = window.Current.Margin.Bottom;
            Check(Math.Abs(classicSize / window.NextLine.FontSize - 1) < 0.001 && classicSize is > 14 and <= 21 &&
                Math.Abs(classicGap / classicSize - 7d / 21) < 0.001, "el rollo conserva sus medidas originales");

            // El panel se abre desde el menú y no bloquea la ventana de letras.
            var menu = window.MainMenu;
            Click(menu.MenuButton);
            Use(menu.RowButtons().Single(b => ((VocaMenuItem)b.DataContext).Title == "Apariencia"));
            var panel = window.OwnedWindows.OfType<AppearanceWindow>().Single();
            var model = (AppearanceViewModel)panel.DataContext;
            panel.UpdateLayout();
            Check(!menu.IsOpen && panel.IsVisible && model.Themes.Select(t => t.Name).SequenceEqual(
                    new[] { "Voca Classic", "Midnight", "Lavender", "Ocean", "Karaoke", "Floating" }) &&
                model.Themes.Single(t => t.IsSelected).Id == "classic" && model.ThemeStatus == "Voca Classic" && !model.IsCustom &&
                panel.FontPicker.Items.Contains("Segoe UI") && (string)panel.FontPicker.SelectedItem == "Segoe UI" &&
                panel.SizeSlider.Value == 21 && panel.OpacitySlider.Value == 98 && panel.OpacityLabel.Text == "98 %",
                "Apariencia abre el panel con los seis temas y los valores vigentes");
            Click(window.Later);
            window.Receive(video with { PositionMs = 2600 });
            Check(window.Current.Text == "Dos" && library.ReadDelay(video.Id!) == 1000, "con el panel abierto Voca sigue sincronizando y ajustando el desfase");

            var expected = new (string Id, string Background, string Active, string Inactive)[]
            {
                ("midnight", "#101014", "#FFFFFF", "#8B8B98"), ("lavender", "#292039", "#D8B4FE", "#A396BC"),
                ("ocean", "#10232E", "#7DD3FC", "#7198AB"), ("karaoke", "#111111", "#FDE047", "#BDBDBD")
            };
            foreach (var theme in expected)
            {
                Run(CardButton(panel, theme.Id));
                Check(Hex(window.Panel.Background) == theme.Background && Hex(window.Current.Foreground) == theme.Active &&
                    Hex(window.NextLine.Foreground) == theme.Inactive && Hex(((TextBlock)window.PastLines.Children[0]).Foreground) == theme.Inactive &&
                    Tint(window.Panel.Background).A == 250 && model.Themes.Single(t => t.IsSelected).Id == theme.Id && !model.IsCustom &&
                    window.Current.Text == "Dos", $"el tema {theme.Id} se aplica en vivo sin interrumpir la letra");
            }
            window.UpdateLayout();
            Check(window.Current.TextAlignment == TextAlignment.Center && window.NextLine.TextAlignment == TextAlignment.Center &&
                window.Current.FontWeight == FontWeights.Bold && Math.Abs(window.Current.FontSize / classicSize - 28d / 21) < 0.001 &&
                panel.AlignmentPicker.SelectedValue is LyricAlignment.Center && panel.SizeSlider.Value == 28,
                "Karaoke centra la letra y usa tipografía grande y en negrita");

            Run(CardButton(panel, "floating"));
            window.UpdateLayout();
            Check(Tint(window.Panel.Background).A == 0 && Hex(window.Current.Foreground) == "#FFFFFF" && window.LyricsPanel.Effect is not null &&
                Tint(window.HeaderBacking.Background).A > 200 && Tint(window.FooterBacking.Background).A > 200 && window.Opacity == 1 &&
                window.Header.IsVisible && window.FindButton.IsVisible && window.DelayControls.IsVisible && panel.OpacityLabel.Text == "0 %",
                "Floating deja el fondo transparente, sombrea los versos y mantiene visibles los controles");
            Click(window.LyricsOnlyButton);
            Check(!window.Header.IsVisible && !window.HeaderBacking.IsVisible && !window.FooterBacking.IsVisible &&
                window.Current.IsVisible && window.Current.Text == "Dos" && window.LyricsPanel.Effect is not null,
                "Floating en modo solo letra muestra los versos con sombra");
            Hover(window, Mouse.MouseEnterEvent);
            Check(window.Header.IsVisible && window.HeaderBacking.IsVisible, "en Floating el puntero recupera los controles");
            Hover(window, Mouse.MouseLeaveEvent);
            var escape = Press(window, Key.Escape);
            Check(escape.Handled && window.Header.IsVisible && panel.IsVisible, "Esc sale del modo solo letra con el panel de apariencia abierto");

            // Cada control modifica una propiedad y la configuración pasa a ser personalizada.
            Run(CardButton(panel, "midnight"));
            panel.OpacitySlider.Value = 40;
            Check(Tint(window.Panel.Background).A == 102 && Hex(window.Panel.Background) == "#101014" && model.IsCustom &&
                model.ThemeStatus == "Midnight · personalizado" && panel.ThemeStatus.Text == model.ThemeStatus &&
                model.Themes.Single(t => t.IsSelected).Id == "midnight" && window.Opacity == 1 && Tint(window.Current.Foreground).A == 255 &&
                window.LyricsPanel.Effect is not null && Tint(window.HeaderBacking.Background).A > 0,
                "la opacidad afecta solo al fondo y marca la configuración como personalizada");
            panel.SizeSlider.Value = 30;
            panel.SpacingSlider.Value = 1.5;
            panel.WeightPicker.SelectedValue = 300;
            panel.AlignmentPicker.SelectedValue = LyricAlignment.Right;
            string otherFont = panel.FontPicker.Items.Cast<string>().First(name => name != "Segoe UI");
            panel.FontPicker.SelectedItem = otherFont;
            model.ActiveColor.Hex = "#ff8800";
            model.InactiveColor.Hex = "12345";
            model.BackgroundColor.PickCommand.Execute(model.BackgroundColor.Palette[0]);
            window.UpdateLayout();
            Check(Math.Abs(window.Current.FontSize / classicSize - 30d / 21) < 0.001 &&
                Math.Abs(window.Current.Margin.Bottom / classicGap - 30d / 21 * 1.5) < 0.001 &&
                window.Current.FontWeight == FontWeights.Light && window.Current.TextAlignment == TextAlignment.Right &&
                window.Current.FontFamily.Source == otherFont && window.NextLine.FontFamily.Source == otherFont &&
                window.Track.FontFamily.Source == "Segoe UI" && Hex(window.Current.Foreground) == "#FF8800" &&
                model.ActiveColor.Hex == "#ff8800" && Hex(window.NextLine.Foreground) == "#8B8B98" && Hex(window.Panel.Background) == "#FFFFFF",
                "tamaño, espaciado, grosor, alineación, fuente y colores se reflejan de inmediato; un color incompleto no cambia nada");
            window.Receive(video with { PositionMs = 3600 });
            window.UpdateLayout();
            Check(window.Current.Text.StartsWith("Un verso bastante") && window.Current.ActualHeight > window.Current.FontSize * 2 &&
                window.Current.ActualWidth <= window.LyricsArea.ActualWidth, "un verso extenso se reparte en renglones dentro del ancho disponible");
            window.Receive(video with { PositionMs = 2600 });

            // Cancelar y cerrar sin aplicar restauran lo guardado; nada se escribe.
            Run(panel.CancelButton);
            window.UpdateLayout();
            Check(window.OwnedWindows.Count == 0 && window.Panel.Background is LinearGradientBrush && window.Current.FontSize == classicSize &&
                Hex(window.Current.Foreground) == "#FAF8FF" && window.LyricsPanel.Effect is null && window.Current.Text == "Dos",
                "Cancelar cierra el panel y restaura la apariencia guardada");
            window.Close();

            // Con archivo de preferencias: aplicar persiste y restablecer se puede cancelar.
            var service = new AppearanceService(store, installed);
            window = new LyricsWindow(library, new LrclibClient(http), null, null, service);
            window.Show();
            window.Receive(video);
            panel = Open(window);
            model = (AppearanceViewModel)panel.DataContext;
            Run(CardButton(panel, "lavender"));
            panel.Close();
            Check(service.Current == classic && !File.Exists(file) && window.Panel.Background is LinearGradientBrush,
                "cerrar el panel sin aplicar restaura la apariencia y no escribe el archivo");
            panel = Open(window);
            Run(CardButton(panel, "ocean"));
            panel.SizeSlider.Value = 26;
            Run(panel.ApplyButton);
            var saved = AppearanceThemes.Find("ocean")!.Settings with { FontSize = 26 };
            Check(window.OwnedWindows.Count == 0 && File.Exists(file) && store.Load() == saved && service.Saved == saved &&
                Hex(window.Panel.Background) == "#10232E", "Aplicar guarda las preferencias y conserva la apariencia");
            panel = Open(window);
            model = (AppearanceViewModel)panel.DataContext;
            Check(model.ThemeStatus == "Ocean · personalizado" && panel.SizeSlider.Value == 26, "el panel reabre con la configuración guardada");
            Run(panel.ResetButton);
            Check(service.Current == classic && window.Panel.Background is LinearGradientBrush && model.ThemeStatus == "Voca Classic" &&
                panel.IsVisible && store.Load() == saved, "Restablecer muestra Voca Classic sin guardarlo todavía");
            Run(panel.CancelButton);
            Check(service.Current == saved && Hex(window.Panel.Background) == "#10232E", "Cancelar después de Restablecer vuelve a lo guardado");
            panel = Open(window);
            Run(panel.ResetButton);
            Run(panel.ApplyButton);
            Check(store.Load() == classic && service.Saved == classic, "Restablecer y Aplicar guarda Voca Classic");
            panel = Open(window);
            Run(CardButton(panel, "floating"));
            Run(panel.ApplyButton);
            window.Close();

            // Reinicio: las preferencias son globales y no tocan la letra ni el desfase de la canción.
            window = new LyricsWindow(new LocalLyrics(dir.FullName), new LrclibClient(http), null, null, new AppearanceService(store, installed));
            window.Show();
            window.Receive(video with { PositionMs = 2600 });
            Check(Tint(window.Panel.Background).A == 0 && window.LyricsPanel.Effect is not null && Hex(window.Current.Foreground) == "#FFFFFF" &&
                window.Current.Text == "Dos" && window.DelayLabel.Text == "+1,0 s" && library.ReadDelay(video.Id!) == 1000 &&
                dir.GetFiles("*.offset").Length == 1, "al reiniciar se restauran las preferencias; la letra y el desfase por canción siguen intactos");
        }
        finally
        {
            window.Close();
            dir.Delete(true);
        }
    }

    private static AppearanceWindow Open(LyricsWindow window)
    {
        window.MainMenu.Items.Single(item => item.Title == "Apariencia").Command.Execute(null);
        var panel = window.OwnedWindows.OfType<AppearanceWindow>().Single();
        panel.UpdateLayout();
        return panel;
    }

    private static Button CardButton(AppearanceWindow panel, string id)
    {
        var card = ((AppearanceViewModel)panel.DataContext).Themes.Single(theme => theme.Id == id);
        var row = (ContentPresenter)panel.ThemeCards.ItemContainerGenerator.ContainerFromItem(card);
        return (Button)VisualTreeHelper.GetChild(row, 0);
    }

    // Como un clic real en un botón con comando: el evento Click y después el comando con su parámetro.
    private static void Run(Button button)
    {
        Click(button);
        button.Command.Execute(button.CommandParameter);
    }

    private static Color Tint(Brush brush) => ((SolidColorBrush)brush).Color;
    private static string Hex(Brush brush) => $"#{Tint(brush).R:X2}{Tint(brush).G:X2}{Tint(brush).B:X2}";

    // Igual que un clic real: primero el evento Click (cierra el menú) y después el comando.
    private static void Use(Button row)
    {
        Click(row);
        row.Command.Execute(null);
    }

    private static KeyEventArgs Press(UIElement target, Key key)
    {
        var args = new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(target), 0, key)
            { RoutedEvent = Keyboard.PreviewKeyDownEvent };
        target.RaiseEvent(args);
        return args;
    }

    private sealed class CloudFixture : HttpMessageHandler
    {
        public List<string> Bodies { get; } = [];
        public TaskCompletionSource? Hold { get; set; }
        public bool Fail { get; set; }
        public string? StoredTitle { get; set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            var body = await request.Content!.ReadAsStringAsync(token);
            Bodies.Add(body);
            if (Fail) throw new HttpRequestException("Servidor apagado");
            if (body.Contains("lentocloud1") && Hold is { } hold) await hold.Task.WaitAsync(token);
            var sent = JsonNode.Parse(body)!;
            // El catálogo responde con los metadatos que tiene registrados; normalmente, los mismos que se enviaron.
            var known = new JsonObject { ["id"] = "0193a6c4-0000-7000-8000-000000000001",
                ["title"] = StoredTitle ?? sent["title"]!.GetValue<string>().ToUpperInvariant(), ["artist"] = sent["artist"]?.GetValue<string>() };
            var json = "{\"track\":" + known.ToJsonString() + """
                ,"lyricsLookup":"cached","candidates":[
                 {"provider":"lrclib","externalId":"2","isSynchronized":true,"title":"Tema & sol","artist":"Banda","album":"Estudio","durationMs":185000},
                 {"provider":"lrclib","externalId":"3","isSynchronized":false,"title":"Tema & sol"},
                 {"provider":"otro","externalId":"9","isSynchronized":true}]}
                """;
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json") };
        }
    }

    // La cuenta en la interfaz: el grupo del menú según el estado de la sesión y la ventana «Mi cuenta».
    private static async Task VerifyAccount()
    {
        var dir = Directory.CreateTempSubdirectory("VocaAccount-");
        using var http = new HttpClient(new Catalog()) { BaseAddress = new Uri("https://lrclib.test/api/") };
        var library = new LocalLyrics(dir.FullName);
        File.WriteAllText(Path.Combine(dir.FullName, "origen.lrc"), "[00:00]Uno\n[00:01]Dos");
        var video = new PlaybackFrame("paused", "cuentavid01", "Tema", "Banda", 1500, 1, 185);
        library.Import(video.Id!, Path.Combine(dir.FullName, "origen.lrc"));
        var backend = new FakeAccounts();
        var store = new MemoryStore();
        var opened = new List<Uri>();
        // Sin red, el reintento queda esperando: la prueba decide cuándo se vuelve a consultar.
        using var session = new AccountSession(backend, store) { Delay = (_, token) => Task.Delay(Timeout.Infinite, token) };
        var window = new LyricsWindow(library, new LrclibClient(http), account: session, openPage: opened.Add);
        try
        {
            window.Show();
            var menu = window.MainMenu;
            string[] Shown() => menu.Rows.Items.OfType<VocaMenuItem>().Select(i => i.Title).ToArray();
            VocaMenuItem Item(string title) => menu.Items.Single(i => i.Title == title);
            Check(Shown().SequenceEqual(new[] { "Apariencia", "Solo letra", "Buscar letra", "Vincular .lrc", "Privacidad", "Iniciar sesión", "Acerca de Voca", "Salir" }) &&
                menu.Rows.Items.OfType<VocaMenuSeparator>().Count() == 5 && Item("Iniciar sesión").Hint is null,
                "como invitado el menú suma un grupo con «Iniciar sesión»");

            Item("Iniciar sesión").Command.Execute(null);
            Check(session.State == AccountState.Authenticating && Shown().Contains("Cancelar inicio de sesión") &&
                !Shown().Contains("Iniciar sesión"), "mientras se espera al navegador el menú ofrece cancelar");
            window.Receive(video);
            Check(window.Current.Text == "Dos", "las letras siguen funcionando durante el inicio de sesión");
            Item("Cancelar inicio de sesión").Command.Execute(null);
            await Until(() => session.State == AccountState.Guest);
            Check(Shown().Contains("Iniciar sesión") && Item("Iniciar sesión").Hint is null && window.OwnedWindows.Count == 0,
                "cancelar vuelve a invitado sin avisos ni diálogos");

            backend.SignIn = new();
            Item("Iniciar sesión").Command.Execute(null);
            backend.SignIn.SetResult(AuthOutcome.Unavailable);
            await Until(() => session.State == AccountState.Guest);
            Check(Item("Iniciar sesión").Hint == "No se completó" && window.OwnedWindows.Count == 0 && store.Read() is null,
                "un inicio fallido se indica en el menú, sin diálogo");

            backend.SignIn = new();
            Item("Iniciar sesión").Command.Execute(null);
            backend.SignIn.SetResult(AuthOutcome.Ok);
            await Until(() => session.State == AccountState.Authenticated);
            Check(Shown().SequenceEqual(new[] { "Apariencia", "Solo letra", "Buscar letra", "Vincular .lrc", "Privacidad", "Mi cuenta", "Cerrar sesión", "Acerca de Voca", "Salir" }) &&
                Item("Mi cuenta").Hint == "@lucia_m" && store.Read() is { RefreshToken.Length: > 0, Username: "lucia_m" },
                "con sesión el menú muestra «Mi cuenta» con el usuario y «Cerrar sesión»");

            Item("Mi cuenta").Command.Execute(null);
            var panel = window.OwnedWindows.OfType<AccountWindow>().Single();
            panel.UpdateLayout();
            Check(panel.UsernameText.Text == "@lucia_m" && panel.DisplayNameBox.Text == "Lucía" && panel.EmailText.Text == "lucia@example.com" &&
                panel.VerifiedText.Text == "Correo verificado" && panel.SinceText.Text.EndsWith("de marzo de 2026") && !panel.SaveButton.IsEnabled,
                "«Mi cuenta» muestra usuario, nombre visible, correo, verificación y fecha de registro");
            Item("Mi cuenta").Command.Execute(null);
            Check(window.OwnedWindows.OfType<AccountWindow>().Count() == 1, "«Mi cuenta» no se abre dos veces");

            panel.DisplayNameBox.Text = "  Lu  ";
            Check(panel.SaveButton.IsEnabled, "editar el nombre visible habilita Guardar");
            Click(panel.SaveButton);
            await Until(() => panel.StatusText.Text == "Nombre visible guardado.");
            Check(backend.Profile.DisplayName == "Lu" && session.Profile!.DisplayName == "Lu" && store.Read()!.DisplayName == "Lu" &&
                !panel.SaveButton.IsEnabled, "el nombre visible se guarda en el servidor");
            backend.Error = "El nombre visible no es válido.";
            panel.DisplayNameBox.Text = "Otro";
            Click(panel.SaveButton);
            await Until(() => panel.StatusText.Text == "El nombre visible no es válido.");
            Check(session.Profile!.DisplayName == "Lu" && panel.StatusText.IsVisible, "un rechazo del servidor se muestra en la ventana");
            backend.Error = null;

            Click(panel.ChangePasswordButton);
            Click(panel.DeleteButton);
            Check(opened.Select(u => u.AbsoluteUri).SequenceEqual(new[] { "https://voca.test/account/change-password", "https://voca.test/account/delete" }) &&
                Descendants<PasswordBox>(panel).Count == 0 && panel.StatusText.Text == "Continuá en tu navegador.",
                "cambiar la contraseña y eliminar la cuenta se hacen en el navegador: la app no pide contraseñas");

            Click(panel.SignOutButton);
            await Until(() => session.State == AccountState.Guest && backend.Revoked == 1);
            Check(store.Read() is null && window.OwnedWindows.Count == 0 && Shown().Contains("Iniciar sesión") && !Shown().Contains("Mi cuenta"),
                "cerrar sesión borra las credenciales locales, avisa al servidor y cierra la ventana");

            store.Write(new StoredAccount("guardado", "lucia_m", "Lu"));
            backend.Online = false;
            await session.RestoreAsync();
            Check(session.State == AccountState.Offline && Item("Mi cuenta").Hint == "Sin conexión" && store.Read() is not null,
                "sin conexión la sesión guardada se conserva y el menú lo indica");
            Item("Mi cuenta").Command.Execute(null);
            panel = window.OwnedWindows.OfType<AccountWindow>().Single();
            Check(panel.UsernameText.Text == "@lucia_m" && panel.OfflineText.IsVisible && !panel.DisplayNameBox.IsEnabled &&
                !panel.SignOutAllButton.IsEnabled && panel.SignOutButton.IsEnabled, "sin conexión «Mi cuenta» muestra lo conocido y no deja editar");

            backend.Online = true;
            backend.Rejected = true;
            await session.RefreshProfileAsync();
            Check(session.State == AccountState.SessionExpired && store.Read() is null && window.OwnedWindows.Count == 0 &&
                Item("Iniciar sesión").Hint == "Sesión vencida", "una sesión vencida deja a Voca como invitado, sin diálogos");
            window.Receive(video with { PositionMs = 500 });
            Check(window.Current.Text == "Uno", "las letras siguen funcionando con la sesión vencida");

            backend.Rejected = false;
            backend.SignIn = new();
            Item("Iniciar sesión").Command.Execute(null);
            backend.SignIn.SetResult(AuthOutcome.Ok);
            await Until(() => session.State == AccountState.Authenticated);
            Item("Mi cuenta").Command.Execute(null);
            panel = window.OwnedWindows.OfType<AccountWindow>().Single();
            Click(panel.SignOutAllButton);
            await Until(() => session.State == AccountState.Guest);
            Check(backend.RevokedAll == 1 && store.Read() is null && window.OwnedWindows.Count == 0,
                "cerrar todas las sesiones también cierra la de este equipo");
        }
        finally
        {
            window.Close();
            dir.Delete(true);
        }
    }

    private static void VerifyAccountStore()
    {
        var dir = Directory.CreateTempSubdirectory("VocaStore-");
        try
        {
            string file = Path.Combine(dir.FullName, "cuenta", "account.bin");
            var store = new ProtectedAccountStore(file);
            Check(store.Read() is null, "sin archivo no hay sesión guardada");
            store.Write(new StoredAccount("refresh-token-secreto", "lucia_m", "Lucía"));
            var bytes = File.ReadAllBytes(file);
            bool Leaks(string text) => bytes.AsSpan().IndexOf(System.Text.Encoding.UTF8.GetBytes(text)) >= 0 ||
                bytes.AsSpan().IndexOf(System.Text.Encoding.Unicode.GetBytes(text)) >= 0;
            Check(!Leaks("refresh-token-secreto") && !Leaks("lucia_m") && !Leaks("RefreshToken"),
                "el archivo de la cuenta no contiene el token ni el usuario en texto plano");
            Check(new ProtectedAccountStore(file).Read() == new StoredAccount("refresh-token-secreto", "lucia_m", "Lucía") &&
                Directory.GetFiles(Path.GetDirectoryName(file)!).Length == 1, "el mismo usuario de Windows recupera la sesión guardada");
            bytes[^1] ^= 0xFF;
            File.WriteAllBytes(file, bytes);
            Check(store.Read() is null, "un archivo dañado equivale a no tener sesión");
            store.Clear();
            Check(!File.Exists(file) && store.Read() is null, "cerrar sesión elimina el archivo");
        }
        finally { dir.Delete(true); }
    }

    private static List<T> Descendants<T>(DependencyObject root) where T : DependencyObject
    {
        var found = new List<T>();
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is T match) found.Add(match);
            found.AddRange(Descendants<T>(child));
        }
        return found;
    }

    private sealed class MemoryStore : IAccountStore
    {
        private StoredAccount? saved;
        public StoredAccount? Read() => saved;
        public void Write(StoredAccount account) => saved = account;
        public void Clear() => saved = null;
    }

    private sealed class FakeAccounts : IAccountBackend
    {
        private int issued;
        public TaskCompletionSource<AuthOutcome> SignIn { get; set; } = new();
        public AccountProfile Profile { get; private set; } =
            new("0193a6c4-0000-7000-8000-0000000000aa", "lucia_m", "Lucía", "lucia@example.com", true, new DateTime(2026, 3, 5, 15, 0, 0));
        public bool Online { get; set; } = true;
        public bool Rejected { get; set; }
        public string? Error { get; set; }
        public int Revoked { get; private set; }
        public int RevokedAll { get; private set; }
        // Lo que Voca haría sola: renovar la sesión y leer el perfil.
        public int Refreshes { get; private set; }
        public int Profiles { get; private set; }
        public TaskCompletionSource? Hold { get; set; }

        private AccountTokens Tokens() => new("access-" + ++issued, DateTimeOffset.UtcNow.AddMinutes(15), "refresh-" + issued);
        private AuthOutcome Reach() => !Online ? AuthOutcome.Unavailable : Rejected ? AuthOutcome.Rejected : AuthOutcome.Ok;

        public async Task<(AuthOutcome, AccountTokens?)> SignInAsync(CancellationToken token)
        {
            var outcome = await SignIn.Task.WaitAsync(token);
            return (outcome, outcome == AuthOutcome.Ok ? Tokens() : null);
        }

        public async Task<(AuthOutcome, AccountTokens?)> RefreshAsync(string refreshToken, CancellationToken token)
        {
            Refreshes++;
            if (Hold is { } hold) await hold.Task.WaitAsync(token);
            return (Reach(), Reach() == AuthOutcome.Ok ? Tokens() : null);
        }

        public Task RevokeAsync(string refreshToken, CancellationToken token)
        {
            Revoked++;
            return Task.CompletedTask;
        }

        public Task<(AuthOutcome, AccountProfile?)> GetProfileAsync(string accessToken, CancellationToken token)
        {
            Profiles++;
            return Task.FromResult((Reach(), Reach() == AuthOutcome.Ok ? Profile : null));
        }

        public Task<(AuthOutcome, AccountProfile?, string?)> UpdateDisplayNameAsync(string accessToken, string? displayName, CancellationToken token)
        {
            if (Error is not null) return Task.FromResult<(AuthOutcome, AccountProfile?, string?)>((AuthOutcome.Rejected, null, Error));
            Profile = Profile with { DisplayName = displayName };
            return Task.FromResult<(AuthOutcome, AccountProfile?, string?)>((AuthOutcome.Ok, Profile, null));
        }

        public Task<AuthOutcome> RevokeAllAsync(string accessToken, CancellationToken token)
        {
            RevokedAll++;
            return Task.FromResult(AuthOutcome.Ok);
        }

        public Uri PageUri(string path) => new(new Uri("https://voca.test/"), path);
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
            if (uri.AbsolutePath.EndsWith("/get/2"))
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(
                    new LrclibTrack(2, "Tema & sol", "Banda", "Estudio", 185, false, "[00:00]Uno\n[00:01]Dos")) };
            if (uri.AbsolutePath.Contains("/get/")) return new HttpResponseMessage(HttpStatusCode.NotFound);
            string query = Uri.UnescapeDataString(uri.Query);
            if (query.Contains("Otro tema")) await FinishLate.Task;
            if (query.Contains("límite"))
            {
                var limited = new HttpResponseMessage(HttpStatusCode.TooManyRequests);
                limited.Headers.RetryAfter = new(TimeSpan.FromSeconds(30));
                return limited;
            }
            // Como LRCLIB: con un artista que no reconoce («… y Otros») o un título con agregados no devuelve nada.
            LrclibTrack[] tracks = query.Contains("vacío") || query.Contains(" y Otros") || query.Contains("(Video") ? [] : [
                new(1, "Tema & sol", "Banda", "En vivo", 301, false, "[00:00]Vivo"),
                new(4, "Tema & sol", "Banda", "Instrumental", 185, true, null),
                new(3, "Tema & sol", "Banda", "Texto", 185, false, null),
                new(2, "Tema & sol", "Banda", "Estudio", 185, false, "[00:00]Uno\n[00:01]Dos")
            ];
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(tracks) };
        }
    }
}

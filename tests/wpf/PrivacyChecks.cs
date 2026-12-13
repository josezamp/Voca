using System.IO;
using System.Net;
using System.Net.Http;
using System.Text.Json.Nodes;
using System.Windows.Controls;
using Voca;

// Voca Privacy Controls: preferencias, precedencia, bloqueo real de la red, almacenamiento local y la ventana.
// Todo corre con proveedores simulados y carpetas temporales: no toca datos reales ni sale a la red.
internal partial class Program
{
    private static async Task VerifyPrivacy()
    {
        VerifyPrivacySettings();
        await VerifyPrivacyGate();
        VerifyStorage();
        await VerifyPrivacyServices();
        await VerifyPrivacyWindow();
        await VerifyFirstRun();
        await VerifyHardening();
    }

    private static void VerifyPrivacySettings()
    {
        var dir = Directory.CreateTempSubdirectory("VocaPrivacy-");
        try
        {
            string file = Path.Combine(dir.FullName, "privacy.json");
            Func<string, string?> none = _ => null;
            var fresh = new PrivacyService(new PrivacyStore(file), previousInstall: () => false);
            var saved = JsonNode.Parse(File.ReadAllText(file))!.AsObject();
            Check(fresh.Settings.Origin == PrivacyOrigin.New && fresh.NeedsReview && !fresh.ConsentPending &&
                fresh.StateOf(PrivacyFeature.VocaCloud) == PrivacyChoiceState.Unset &&
                fresh.Lrclib && fresh.Catalog && fresh.Community && fresh.AutoSearch && fresh.Account &&
                saved["version"]!.GetValue<int>() == 1 && saved["origin"]!.GetValue<string>() == "new" &&
                saved.ContainsKey("vocaCloud") && saved["vocaCloud"] is null && saved["confirmedAtUtc"] is null,
                "una instalación nueva conserva el comportamiento de siempre y guarda que todavía nadie eligió");

            fresh.Set(PrivacyFeature.VocaCloud, false);
            var reopened = new PrivacyService(new PrivacyStore(file), previousInstall: () => true);
            Check(!reopened.Community && !reopened.Catalog && reopened.Lrclib && reopened.AutoSearch &&
                reopened.Settings.Origin == PrivacyOrigin.New && reopened.StateOf(PrivacyFeature.VocaCloud) == PrivacyChoiceState.Explicit &&
                reopened.StateOf(PrivacyFeature.Lrclib) == PrivacyChoiceState.Unset && dir.GetFiles().Length == 1,
                "una elección se guarda en el acto, sin archivos temporales, y se recupera al reabrir");
            var moment = new DateTimeOffset(2026, 12, 12, 15, 0, 0, TimeSpan.Zero);
            reopened.Confirm(moment);
            var confirmed = new PrivacyService(new PrivacyStore(file));
            Check(!confirmed.NeedsReview && confirmed.Settings == new PrivacySettings(false, true, true, PrivacyOrigin.New, moment, PrivacyService.DisclosureVersion),
                "confirmar deja todo como elección explícita, con su fecha");

            File.Delete(file);
            var legacy = new PrivacyService(new PrivacyStore(file), previousInstall: () => true);
            Check(legacy.Settings.Origin == PrivacyOrigin.Legacy && legacy.StateOf(PrivacyFeature.Lrclib) == PrivacyChoiceState.Legacy &&
                legacy.NeedsReview && legacy.Catalog && legacy.AutoSearch && File.ReadAllText(file).Contains("\"legacy\""),
                "una instalación anterior sigue funcionando igual, marcada como heredada y no como elegida");

            File.WriteAllText(file, "{ dañado");
            var broken = new PrivacyService(new PrivacyStore(file), previousInstall: () => true);
            bool restrictive = broken.Recovered && !broken.Lrclib && !broken.Community && !broken.AutoSearch &&
                File.ReadAllText(file) == "{ dañado";
            File.WriteAllText(file, "{\"version\":1,\"origin\":\"legacy\",\"vocaCloud\":\"sí\",\"lrclib\":true}");
            var partial = new PrivacyService(new PrivacyStore(file));
            // Un archivo con un valor ilegible no habilita nada, ni siquiera lo que sí se pudo leer.
            bool kept = partial.Recovered && !partial.Community && !partial.Lrclib && !partial.AutoSearch && partial.Consent == PrivacyConsent.Invalid;
            File.WriteAllText(file, "[1, 2]");
            var shape = new PrivacyService(new PrivacyStore(file));
            broken.Set(PrivacyFeature.Lrclib, true);
            var repaired = new PrivacyService(new PrivacyStore(file));
            Check(restrictive && kept && shape.Recovered && !shape.Lrclib && !broken.Recovered && repaired.Lrclib && !repaired.Community &&
                !repaired.Recovered && File.ReadAllText(Path.Combine(dir.FullName, "privacy.invalid.json")) == "[1, 2]",
                "un privacy.json dañado no se toma como permiso: queda todo apagado hasta elegir, y el archivo dañado se conserva aparte");

            // La carpeta de destino es en realidad un archivo: no se puede escribir.
            var unsaved = new PrivacyService(new PrivacyStore(Path.Combine(file, "privacy.json")));
            unsaved.Set(PrivacyFeature.Lrclib, false);
            Check(unsaved.Unsaved && !unsaved.Lrclib, "si no se puede escribir, la elección vale igual durante la sesión");

            string app = Path.Combine(dir.FullName, "appsettings.json");
            File.WriteAllText(app, "{ \"Lrclib\": { \"Enabled\": false }, \"Privacy\": { \"AutoSearch\": false } }");
            var fromFile = PrivacyLimits.Load(app, none, cloud: true);
            var insist = PrivacyLimits.Load(app, k => k is "VOCA_LRCLIB" or "VOCA_AUTO_SEARCH" ? "on" : null, cloud: true);
            File.WriteAllText(app, "{ \"Lrclib\": { \"Enabled\": true }, \"Privacy\": { \"AutoSearch\": true, \"RequireConsent\": false } }");
            var open = PrivacyLimits.Load(app, none, cloud: true);
            var env = PrivacyLimits.Load(app, k => k switch
                { "VOCA_LRCLIB" => "off", "VOCA_AUTO_SEARCH" => "0", "VOCA_PRIVACY_CONSENT" => "off", _ => null }, cloud: false);
            File.WriteAllText(app, "{ dañado");
            var required = PrivacyLimits.None with { RequireConsent = true };
            Check(fromFile == new PrivacyLimits(true, false, false, true) && insist == fromFile && open == required &&
                env == new PrivacyLimits(false, false, false, true) &&
                PrivacyLimits.Load(app, none, cloud: false) == required with { VocaCloud = false },
                "appsettings.json y las variables de entorno solo restringen; ninguna vuelve a encender lo que la otra apagó");
            Check(open.RequireConsent && env.RequireConsent && PrivacyLimits.Load(null, none, cloud: true).RequireConsent,
                "la aplicación siempre exige una elección previa: ninguna configuración la desactiva");

            File.Delete(file);
            var locked = new PrivacyService(new PrivacyStore(file), new PrivacyLimits(false, true, false, false));
            locked.Set(PrivacyFeature.VocaCloud, true);
            locked.Set(PrivacyFeature.Lrclib, true);
            Check(!locked.Community && !locked.Lrclib && !locked.Catalog && !locked.AutoSearch && !locked.Account &&
                locked.Preference(PrivacyFeature.Lrclib), "una preferencia de la persona no anula una restricción del equipo");

            File.Delete(file);
            var consent = new PrivacyService(new PrivacyStore(file), new PrivacyLimits(true, true, true, true), () => true);
            bool held = consent.ConsentPending && !consent.Lrclib && !consent.Community && !consent.Catalog && !consent.AutoSearch && !consent.Account;
            consent.Set(PrivacyFeature.Lrclib, true);
            bool some = consent.Lrclib && !consent.Community && !consent.AutoSearch && consent.ConsentPending;
            consent.Confirm();
            Check(held && some && !consent.ConsentPending && consent.Lrclib && !consent.Community && consent.Settings.VocaCloud == false && consent.Account &&
                !consent.Session,
                "con elección previa obligatoria, ni un valor predeterminado ni una instalación anterior habilitan un servicio");

            var depends = new PrivacyService();
            depends.Set(PrivacyFeature.Lrclib, false);
            Check(!depends.Lrclib && !depends.Catalog && !depends.AutoSearch && depends.Community && depends.Preference(PrivacyFeature.AutoSearch),
                "sin LRCLIB no hay catálogo ni búsqueda automática, pero siguen las valoraciones");
        }
        finally { dir.Delete(true); }
    }

    private static async Task VerifyPrivacyGate()
    {
        var privacy = new PrivacyService();
        var provider = new Counter();
        using var http = new HttpClient(new PrivacyGate(privacy, _ => privacy.Lrclib, provider)) { BaseAddress = new Uri("https://lrclib.test/api/") };
        var client = new LrclibClient(http);
        privacy.Set(PrivacyFeature.Lrclib, false);
        bool download = false, search = false;
        try { await client.GetAsync(2, CancellationToken.None); } catch (PrivacyBlockedException) { download = true; }
        try { await client.FindAsync("Tema", "Banda", null, CancellationToken.None); } catch (PrivacyBlockedException) { search = true; }
        Check(download && search && provider.Requests.Count == 0, "con LRCLIB desactivado ninguna búsqueda ni descarga llega a la red");

        privacy.Set(PrivacyFeature.Lrclib, true);
        provider.Hold = new(TaskCreationOptions.RunContinuationsAsynchronously);
        var pending = client.GetAsync(2, CancellationToken.None);
        await Until(() => provider.Requests.Count == 1);
        privacy.Set(PrivacyFeature.Lrclib, false);
        bool stopped = false;
        try { await pending.WaitAsync(TimeSpan.FromSeconds(3)); } catch (PrivacyBlockedException) { stopped = true; }
        Check(stopped && provider.Canceled == 1, "desactivar un proveedor cancela la solicitud que estaba en curso");
        provider.Hold = null;

        var api = new Counter();
        using var ratingsHttp = new HttpClient(new PrivacyGate(privacy, PrivacyGate.Ratings(privacy), api)) { BaseAddress = new Uri("https://cloud.voca.test/") };
        var ratings = new VocaRatingsClient(ratingsHttp);
        var identity = new CloudIdentity(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "lrclib", "2", "hash");
        var summary = await ratings.GetSummaryAsync(identity, CancellationToken.None);
        using var refresh = new HttpRequestMessage(HttpMethod.Post, $"https://cloud.voca.test/api/v1/tracks/{identity.TrackId:D}/lyrics/refresh");
        Check(summary.Ok && summary.Value?.Count == 2 && api.Requests.Count == 1 && !PrivacyGate.Ratings(privacy)(refresh),
            "sin LRCLIB las valoraciones siguen, pero no se le pide al servidor que consulte al proveedor");
        privacy.Set(PrivacyFeature.VocaCloud, false);
        var off = await ratings.GetSummaryAsync(identity, CancellationToken.None);
        privacy.Set(PrivacyFeature.Lrclib, true);
        Check(off.Outcome == RatingOutcome.Unavailable && api.Requests.Count == 1 && !PrivacyGate.Ratings(privacy)(refresh),
            "con Voca Cloud desactivado no sale ninguna consulta de valoraciones");
    }

    private static void VerifyStorage()
    {
        var dir = Directory.CreateTempSubdirectory("VocaStorage-");
        var origin = Directory.CreateTempSubdirectory("VocaOrigin-");
        try
        {
            var library = new LocalLyrics(dir.FullName);
            var storage = new LyricsStorage(dir.FullName);
            Check(new LyricsStorage(Path.Combine(dir.FullName, "no-existe")).Summarize() == new StorageSummary(0, 0, 0, 0),
                "una carpeta que todavía no existe se informa vacía");
            string source = Path.Combine(origin.FullName, "propia.lrc"), text = "[00:00]Letra original\n[00:02]Sigue";
            File.WriteAllText(source, text);
            library.SelectResult("descarga001", 2, "[00:00]Uno\n[00:01]Dos");
            library.SelectResult("descarga002", 5, "[00:00]Tres");
            library.AdjustDelay("descarga001", 500);
            library.Import("importada01", source);
            library.AdjustDelay("importada01", -1000);
            File.WriteAllText(Path.Combine(dir.FullName, "legacyvideo.lrc"), "[00:00]Vieja");
            // Nada de esto es una letra guardada por Voca para un video: no se cuenta ni se borra.
            string[] foreign = ["notas.txt", "mi cancion.lrc", "legacyvideo.json", "0123.json", "window.txt", "appearance.json", "privacy.json", "account.bin"];
            foreach (var name in foreign) File.WriteAllText(Path.Combine(dir.FullName, name), "[00:00]Ajeno");
            var sub = dir.CreateSubdirectory("otra");
            File.WriteAllText(Path.Combine(sub.FullName, "abcdefghijk.lrc"), "[00:00]Ajeno");
            string[] Names() => dir.GetFiles().Select(f => f.Name).Order().ToArray();
            long managed = dir.GetFiles().Where(f => !foreign.Contains(f.Name)).Sum(f => f.Length);
            Check(storage.Summarize() == new StorageSummary(2, 2, 2, managed) && storage.Summarize().Lyrics == 4,
                "cuenta letras descargadas, copias importadas, ajustes y el espacio que ocupan");

            int before = Names().Length;
            Check(storage.DeleteDownloaded() == 2 && library.Load("descarga001").Count == 0 && library.Load("descarga002").Count == 0 &&
                Names().Length == before - 4 && library.ReadDelay("descarga001") == 500 && library.Load("importada01").Count == 2 &&
                library.Load("legacyvideo").Count == 1 && storage.Summarize() is { Downloaded: 0, Imported: 2, Offsets: 2 },
                "eliminar las descargadas borra solo esas letras y sus datos de origen; los ajustes y las importadas quedan");
            Check(storage.DeleteImported() == 2 && library.Load("importada01").Count == 0 && library.Load("legacyvideo").Count == 0 &&
                File.ReadAllText(source) == text && library.ReadDelay("importada01") == -1000 && storage.Summarize() is { Lyrics: 0, Offsets: 2 },
                "eliminar las copias importadas no toca el archivo original");
            Check(storage.DeleteOffsets() == 2 && library.ReadDelay("descarga001") == 0 && library.ReadDelay("importada01") == 0 &&
                storage.Summarize() == new StorageSummary(0, 0, 0, 0), "eliminar los ajustes de sincronización borra solo los desfases");
            Check(Names().SequenceEqual(foreign.Order()) && File.Exists(Path.Combine(sub.FullName, "abcdefghijk.lrc")) &&
                foreign.All(name => File.ReadAllText(Path.Combine(dir.FullName, name)) == "[00:00]Ajeno"),
                "los archivos ajenos, la cuenta, la apariencia y las subcarpetas quedan intactos");
        }
        finally
        {
            dir.Delete(true);
            origin.Delete(true);
        }
    }

    // Las preferencias gobiernan de verdad lo que sale del equipo, en la ventana real y con proveedores simulados.
    private static async Task VerifyPrivacyServices()
    {
        var dir = Directory.CreateTempSubdirectory("VocaPrivacyNet-");
        var origin = Directory.CreateTempSubdirectory("VocaOrigin-");
        var privacy = new PrivacyService();
        var fixture = new Catalog();
        var cloud = new CloudFixture();
        var api = new Counter();
        using var http = new HttpClient(new PrivacyGate(privacy, _ => privacy.Lrclib, fixture)) { BaseAddress = new Uri("https://lrclib.test/api/") };
        using var cloudHttp = new HttpClient(new PrivacyGate(privacy, _ => privacy.Catalog, cloud)) { BaseAddress = new Uri("https://cloud.voca.test/") };
        using var ratingsHttp = new HttpClient(new PrivacyGate(privacy, PrivacyGate.Ratings(privacy), api)) { BaseAddress = new Uri("https://cloud.voca.test/") };
        var library = new LocalLyrics(dir.FullName);
        var window = new LyricsWindow(library, new LrclibClient(http), null, new VocaCloudClient(cloudHttp),
            ratings: new VocaRatingsClient(ratingsHttp), privacy: privacy);
        try
        {
            window.Show();
            string[] Titles() => window.MainMenu.Items.Select(i => i.Title).ToArray();
            VocaMenuItem Item(string title) => window.MainMenu.Items.Single(i => i.Title == title);
            Check(Titles().SequenceEqual(new[] { "Apariencia", "Solo letra", "Buscar letra", "Vincular .lrc", "Valorar letra actual",
                "Reportar un problema", "Privacidad", "Acerca de Voca", "Salir" }), "el menú suma Privacidad en su propio grupo");

            // 240 s queda lejos de los 185 s de las candidatas: nunca hay elección automática.
            var video = new PlaybackFrame("paused", "privauto001", "Tema & sol", "Banda", 1500, 1, 240);
            privacy.Set(PrivacyFeature.AutoSearch, false);
            window.Receive(video);
            await Task.Delay(1000);
            Check(fixture.Requests.Count == 0 && cloud.Bodies.Count == 0 && window.Current.Text.StartsWith("Buscá una letra") &&
                window.FindButton.IsEnabled, "sin búsqueda automática, empezar una canción no envía nada");
            Click(window.FindButton);
            var picker = window.OwnedWindows.OfType<SearchWindow>().Single();
            await Until(() => picker.Versions.Items.Count == 1);
            Check(cloud.Bodies.Count == 1 && fixture.Requests.Count == 0, "la búsqueda manual sigue disponible cuando la persona la pide");
            picker.Close();

            privacy.Set(PrivacyFeature.AutoSearch, true);
            privacy.Set(PrivacyFeature.VocaCloud, false);
            Check(!Titles().Contains("Valorar letra actual") && !Titles().Contains("Reportar un problema") && Titles().Contains("Privacidad"),
                "sin Voca Cloud el menú deja de ofrecer valorar y reportar");
            window.Receive(video with { Id = "privcloud01" });
            await Until(() => window.NextLine.Text.Contains("versiones sincronizadas"));
            Check(cloud.Bodies.Count == 1 && fixture.Requests.Count == 1 && fixture.Requests[0].Query.Contains("track_name") &&
                !window.NextLine.Text.Contains("Voca Cloud") && api.Requests.Count == 0,
                "sin Voca Cloud la búsqueda va directo a LRCLIB y nada llega al catálogo");

            privacy.Set(PrivacyFeature.VocaCloud, true);
            cloud.Hold = new(TaskCreationOptions.RunContinuationsAsynchronously);
            var slow = video with { Id = "lentocloud1", Title = "Lento" };
            window.Receive(slow);
            await Until(() => cloud.Bodies.Any(b => b.Contains("lentocloud1")));
            int direct = fixture.Requests.Count, catalog = cloud.Bodies.Count;
            privacy.Set(PrivacyFeature.Lrclib, false);
            await Task.Delay(200);
            cloud.Hold.TrySetResult();
            await Task.Delay(300);
            Check(fixture.Requests.Count == direct && library.Load(slow.Id!).Count == 0 && !window.FindButton.IsEnabled &&
                !Item("Buscar letra").Command.CanExecute(null) && Item("Vincular .lrc").Command.CanExecute(null) &&
                window.Current.Text.StartsWith("Vinculá un .lrc") && window.NextLine.Text == LyricsSearch.Disabled &&
                window.OwnedWindows.Count == 0, "desactivar LRCLIB cancela la búsqueda en curso y no sigue por otra ruta");

            window.Receive(video with { Id = "privsilent1" });
            await Task.Delay(1000);
            Check(cloud.Bodies.Count == catalog && fixture.Requests.Count == direct && Titles().Contains("Valorar letra actual"),
                "sin LRCLIB no hay consultas directas ni indirectas a través de Voca Cloud");

            string source = Path.Combine(origin.FullName, "propia.lrc");
            File.WriteAllText(source, "[00:00]Letra local\n[00:02]Sigue");
            library.Import("privsilent1", source);
            window.ReloadLyrics();
            bool imported = window.Current.Text == "Letra local" && window.DelayControls.IsVisible;
            library.SelectResult("privlocal01", 2, "[00:00]Uno\n[00:01]Dos");
            window.Receive(video with { Id = "privlocal01" });
            bool saved = window.Current.Text == "Dos";
            Click(window.Later);
            Click(window.Later);
            Check(imported && saved && window.Current.Text == "Uno" && library.ReadDelay("privlocal01") == 1000 &&
                cloud.Bodies.Count == catalog && fixture.Requests.Count == direct,
                "sin servicios externos siguen las letras guardadas, la importación de .lrc y el ajuste de sincronización");

            window.Receive(video with { Id = "privresume1" });
            await Task.Delay(900);
            bool quiet = cloud.Bodies.Count == catalog;
            privacy.Set(PrivacyFeature.Lrclib, true);
            await Until(() => cloud.Bodies.Any(b => b.Contains("privresume1")));
            await Until(() => window.NextLine.Text.Contains("Voca Cloud"));
            Check(quiet && window.FindButton.IsEnabled, "al reactivar LRCLIB la búsqueda automática se retoma para el tema que suena");
        }
        finally
        {
            window.Close();
            dir.Delete(true);
            origin.Delete(true);
        }
    }

    private static async Task VerifyPrivacyWindow()
    {
        var root = Directory.CreateTempSubdirectory("VocaPrivacyRoot-");
        var dir = root.CreateSubdirectory("Lyrics");
        var origin = Directory.CreateTempSubdirectory("VocaOrigin-");
        string file = Path.Combine(root.FullName, "privacy.json"), look = Path.Combine(root.FullName, "appearance.json");
        var privacy = new PrivacyService(new PrivacyStore(file), previousInstall: () => true);
        var appearance = new AppearanceService(new AppearanceStore(look));
        appearance.Preview(AppearanceThemes.Find("midnight")!.Settings);
        appearance.Commit();
        var backend = new FakeAccounts();
        var store = new MemoryStore();
        using var session = new AccountSession(backend, store) { Delay = (_, token) => Task.Delay(Timeout.Infinite, token) };
        var opened = new List<Uri>();
        var folders = new List<string>();
        var fixture = new Catalog();
        using var http = new HttpClient(new PrivacyGate(privacy, _ => privacy.Lrclib, fixture)) { BaseAddress = new Uri("https://lrclib.test/api/") };
        var library = new LocalLyrics(dir.FullName);
        string source = Path.Combine(origin.FullName, "propia.lrc"), text = "[00:00]Letra original\n[00:02]Sigue";
        File.WriteAllText(source, text);
        library.SelectResult("ventana0001", 2, "[00:00]Uno\n[00:01]Dos");
        library.AdjustDelay("ventana0001", 500);
        library.Import("ventana0002", source);
        File.WriteAllText(Path.Combine(dir.FullName, "notas.txt"), "ajeno");
        var video = new PlaybackFrame("paused", "ventana0001", "Tema & sol", "Banda", 1500, 1, 185);
        var window = new LyricsWindow(library, new LrclibClient(http), appearance: appearance, account: session, openPage: opened.Add,
            privacy: privacy, openFolder: folders.Add);
        try
        {
            window.Show();
            window.Receive(video);
            window.MainMenu.Items.Single(item => item.Title == "Privacidad").Command.Execute(null);
            var panel = window.OwnedWindows.OfType<PrivacyWindow>().Single();
            panel.UpdateLayout();
            var model = (PrivacyViewModel)panel.DataContext;
            window.MainMenu.Items.Single(item => item.Title == "Privacidad").Command.Execute(null);
            Check(window.OwnedWindows.OfType<PrivacyWindow>().Count() == 1 && window.Current.Text == "Dos" && panel.Width <= 432 &&
                panel.Scroller.ScrollableHeight > 0, "Privacidad se abre una sola vez desde el menú, sin interrumpir la letra");
            Check(panel.ReviewBanner.IsVisible && panel.ReviewText.Text.Contains("instalación anterior") && panel.ConfirmChoicesButton.IsVisible &&
                model.Services.Select(s => s.Title).SequenceEqual(new[] { "Voca Cloud", "Búsqueda automática de letras", "LRCLIB" }) &&
                model.Services.All(s => s.IsOn && !s.IsLocked && s.Status.StartsWith("Sin elegir")),
                "una instalación anterior ve sus servicios activos y el aviso de que todavía no los eligió");
            Check(panel.LyricsCountText.Text == "2" && panel.LyricsDetailText.Text == "1 descargada · 1 importada" && panel.OffsetText.Text == "1" &&
                panel.FolderText.Text == dir.FullName && panel.SpaceText.Text.EndsWith(" bytes"),
                "muestra cuántas letras hay, el espacio usado, los ajustes y la ubicación");

            var switches = Descendants<CheckBox>(panel.ServiceList);
            switches[2].IsChecked = false;
            panel.UpdateLayout();
            Check(switches.Count == 3 && !privacy.Lrclib && !window.FindButton.IsEnabled && File.ReadAllText(file).Contains("\"lrclib\": false") &&
                model.AutoSearch.Status.Contains("LRCLIB") && model.VocaCloud.Status.Contains("no se consulta el catálogo") &&
                model.Lrclib.Status == "Elegido por vos." && switches[1].IsChecked == true,
                "el interruptor de LRCLIB vale y se guarda en el acto, y explica de qué dependen los otros dos");
            switches[2].IsChecked = true;
            Run(panel.ConfirmChoicesButton);
            panel.UpdateLayout();
            Check(privacy.Lrclib && !privacy.NeedsReview && !panel.ReviewBanner.IsVisible && File.ReadAllText(file).Contains("confirmedAtUtc\": \"2") &&
                model.Services.All(s => s.Status == "Elegido por vos."), "confirmar la configuración la deja como elección propia");

            Run(panel.OpenFolderButton);
            Check(folders.Single() == dir.FullName, "Abrir carpeta abre la ubicación de las letras");

            Run(panel.DeleteDownloadedButton);
            panel.UpdateLayout();
            Check(panel.ConfirmPanel.IsVisible && panel.ConfirmMessage.Text.Contains("1 letra descargada") &&
                (string)panel.ConfirmButton.Content == "Eliminar descargadas" && library.Load(video.Id!).Count == 2,
                "eliminar letras descargadas pide antes una confirmación específica");
            Run(panel.CancelConfirmButton);
            panel.UpdateLayout();
            Check(!panel.ConfirmPanel.IsVisible && library.Load(video.Id!).Count == 2 && window.Current.Text == "Dos", "cancelar no borra nada");
            Run(panel.DeleteDownloadedButton);
            Run(panel.ConfirmButton);
            panel.UpdateLayout();
            await Task.Delay(900);
            Check(library.Load(video.Id!).Count == 0 && library.ReadDelay(video.Id!) == 500 && library.Load("ventana0002").Count == 2 &&
                window.Current.Text.StartsWith("Buscá una letra") && fixture.Requests.Count == 0 && panel.LyricsCountText.Text == "1" &&
                panel.StorageNoticeText.Text == "Se eliminó 1 letra descargada." && !panel.DeleteDownloadedButton.Command.CanExecute(null),
                "al confirmar se borra solo lo descargado, la ventana lo refleja y no lo vuelve a bajar por su cuenta");

            Run(panel.DeleteImportedButton);
            panel.UpdateLayout();
            bool asked = panel.ConfirmMessage.Text.Contains("1 copia") && panel.ConfirmMessage.Text.Contains("originales");
            Run(panel.ConfirmButton);
            Check(asked && library.Load("ventana0002").Count == 0 && File.ReadAllText(source) == text && panel.LyricsCountText.Text == "0",
                "eliminar las copias importadas conserva el archivo original");
            Run(panel.DeleteOffsetsButton);
            panel.UpdateLayout();
            asked = panel.ConfirmMessage.Text.Contains("1 ajuste de sincronización");
            Run(panel.ConfirmButton);
            Check(asked && library.ReadDelay(video.Id!) == 0 && panel.OffsetText.Text == "0" && panel.SpaceText.Text == "0 bytes",
                "eliminar los ajustes de sincronización borra los desfases");
            Run(panel.ResetAppearanceButton);
            panel.UpdateLayout();
            asked = panel.ConfirmMessage.Text.Contains("Voca Classic") && appearance.Current.ThemeId == "midnight";
            Run(panel.ConfirmButton);
            Check(asked && appearance.Saved == AppearanceThemes.Classic.Settings && new AppearanceStore(look).Load() == AppearanceThemes.Classic.Settings &&
                !panel.ResetAppearanceButton.Command.CanExecute(null), "restablecer la apariencia vuelve a Voca Classic y lo guarda");
            Check(File.Exists(Path.Combine(dir.FullName, "notas.txt")) && File.Exists(file) && File.Exists(look) && dir.GetFiles().Length == 1,
                "los borrados no tocan archivos ajenos ni las preferencias de privacidad");

            Check(panel.AccountStatusText.Text.StartsWith("No iniciaste sesión") && !panel.ViewAccountButton.Command.CanExecute(null) &&
                !panel.SignOutButton.Command.CanExecute(null) && !panel.DeleteAccountButton.Command.CanExecute(null),
                "sin sesión no hay acciones de cuenta, y Voca funciona igual");
            backend.SignIn.SetResult(AuthOutcome.Ok);
            await session.SignInAsync();
            Check(panel.AccountStatusText.Text == "Sesión iniciada como @lucia_m." && panel.ViewAccountButton.Command.CanExecute(null),
                "con sesión iniciada muestra de quién es la cuenta");
            Run(panel.ViewAccountButton);
            var profile = window.OwnedWindows.OfType<AccountWindow>().Single();
            profile.Close();
            Run(panel.DeleteAccountButton);
            Check(opened.Single().AbsoluteUri == "https://voca.test/account/delete" && panel.AccountNoticeText.Text == "Continuá en tu navegador." &&
                session.State == AccountState.Authenticated && store.Read() is not null,
                "Consultar mi cuenta abre Mi cuenta; eliminarla se hace en el navegador y no borra nada local");
            Run(panel.SignOutButton);
            await Until(() => session.State == AccountState.Guest && backend.Revoked == 1);
            Check(store.Read() is null && panel.AccountStatusText.Text.StartsWith("No iniciaste sesión"), "Cerrar sesión borra la sesión guardada");

            Run(panel.PrivacyLink);
            Run(panel.TermsLink);
            Check(opened.Skip(1).Select(u => u.AbsoluteUri).SequenceEqual(new[] { "https://voca.lacasadelplan.com.ar/privacy", "https://voca.lacasadelplan.com.ar/terms" }) &&
                Descendants<TextBlock>(panel).All(t => !t.Text.Contains("1.0") && !t.Text.Contains("ersión ")),
                "los enlaces legales abren las páginas oficiales y no se inventa ninguna versión");

            var limited = new PrivacyViewModel(new PrivacyService(limits: new PrivacyLimits(false, true, true, false)), new LyricsStorage(dir.FullName),
                appearance, null, opened.Add, folders.Add);
            limited.VocaCloud.IsOn = true;
            Check(limited.VocaCloud.IsLocked && !limited.VocaCloud.IsOn && limited.VocaCloud.Status.Contains("configuración de este equipo") &&
                !limited.AccountAvailable && limited.Lrclib.IsOn, "lo que el equipo restringe se muestra apagado y no se puede cambiar");
            limited.Dispose();
            panel.Close();
            Check(window.OwnedWindows.Count == 0, "la ventana de privacidad se cierra sin dejar nada pendiente");
        }
        finally
        {
            window.Close();
            root.Delete(true);
            origin.Delete(true);
        }
    }

    // Proveedor simulado que solo cuenta lo que le llega. Responde un resumen de valoraciones.
    private sealed class Counter : HttpMessageHandler
    {
        public List<Uri> Requests { get; } = [];
        public TaskCompletionSource? Hold { get; set; }
        public int Canceled { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            Requests.Add(request.RequestUri!);
            if (Hold is { } hold)
            {
                try { await hold.Task.WaitAsync(token); }
                catch (OperationCanceledException) { Canceled++; throw; }
            }
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("{\"average\":4.5,\"count\":2,\"distribution\":[0,0,0,1,1],\"recommended\":false,\"isCurrentVersion\":true}",
                    System.Text.Encoding.UTF8, "application/json")
            };
        }
    }
}

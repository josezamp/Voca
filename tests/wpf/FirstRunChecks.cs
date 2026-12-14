using System.IO;
using System.Net.Http;
using System.Text.Json.Nodes;
using Voca;

// First Run Experience: el asistente aparece al abrir mientras falte una elección, no sale ninguna consulta
// hasta que la persona termina y cerrar la ventana no autoriza nada. Proveedores simulados y carpetas temporales.
internal partial class Program
{
    private static readonly PrivacyLimits Required = PrivacyLimits.None with { RequireConsent = true };

    private static async Task VerifyFirstRun()
    {
        var root = Directory.CreateTempSubdirectory("VocaFirstRun-");
        string file = Path.Combine(root.FullName, "privacy.json");
        var opened = new List<Uri>();
        var song = new PlaybackFrame("playing", "primera0001", "Tema & sol", "Banda", 1500, 1, 185);
        try
        {
            // Instalación nueva.
            var privacy = new PrivacyService(new PrivacyStore(file), Required, () => false);
            var fixture = new Catalog();
            using var http = new HttpClient(new PrivacyGate(privacy, _ => privacy.Lrclib, fixture)) { BaseAddress = new Uri("https://lrclib.test/api/") };
            var window = new LyricsWindow(new LocalLyrics(root.CreateSubdirectory("Lyrics").FullName), new LrclibClient(http),
                openPage: opened.Add, privacy: privacy);
            try
            {
                window.Show();
                window.Receive(song);
                var panel = window.OwnedWindows.OfType<FirstRunWindow>().Single();
                panel.UpdateLayout();
                var model = (FirstRunViewModel)panel.DataContext;
                await Task.Delay(250);
                Check(panel.TitleText.Text == "Te damos la bienvenida a Voca" && panel.IntroText.Text.Contains("no sale nada de tu equipo") &&
                    panel.PlayerText.Text.Contains("ID del video") && panel.PlayerText.Text.Contains("dentro de tu equipo") &&
                    model.Choices.Select(c => c.Title).SequenceEqual(new[] { "Voca Cloud", "Búsqueda automática de letras", "LRCLIB" }) &&
                    model.Choices.All(c => !c.IsOn && !c.IsLocked && c.Description.Length > 40) && panel.AcceptButton.IsVisible &&
                    panel.SummaryText.Text.StartsWith("Modo local") && panel.SummaryText.Text.Contains("ninguna consulta por su cuenta"),
                    "en una instalación nueva el asistente se abre solo, informa qué se lee y qué se envía, y no trae nada premarcado");
                Check(panel.PlayerText.Text.Contains("cada pestaña de YouTube Music") && panel.PlayerText.Text.Contains("una sola sesión") &&
                    model.Choices.First().Description.Contains("catálogo compartido") && model.Choices.First().Description.Contains("visible"),
                    "el asistente explica la selección entre pestañas y la visibilidad de los datos del catálogo");
                Check(fixture.Requests.Count == 0 && !window.FindButton.IsEnabled && window.NextLine.Text == LyricsSearch.Pending &&
                    privacy.FirstRunPending, "mientras el asistente espera no sale ninguna consulta, ni automática ni manual");

                panel.PrivacyLink.Command.Execute(null);
                panel.TermsLink.Command.Execute(null);
                Check(opened.Select(u => u.AbsoluteUri).SequenceEqual(new[] { PrivacyViewModel.PrivacyUrl, PrivacyViewModel.TermsUrl }) &&
                    privacy.FirstRunPending, "la política y los términos se pueden leer antes de elegir, sin que eso cuente como elección");

                model.Lrclib.IsOn = true;
                panel.Close();
                await Task.Delay(150);
                var untouched = JsonNode.Parse(File.ReadAllText(file))!;
                Check(window.OwnedWindows.OfType<FirstRunWindow>().Count() == 0 && privacy.FirstRunPending && !privacy.Lrclib &&
                    untouched["lrclib"] is null && untouched["confirmedAtUtc"] is null && fixture.Requests.Count == 0,
                    "cerrar el asistente sin guardar no autoriza nada, aunque se haya marcado una opción");

                window.ShowFirstRun();
                window.ShowFirstRun();
                panel = window.OwnedWindows.OfType<FirstRunWindow>().Single();
                model = (FirstRunViewModel)panel.DataContext;
                bool fresh = model.Choices.All(c => !c.IsOn) && panel.EnableAllButton.IsEnabled;
                panel.EnableAllButton.Command.Execute(null);
                bool marked = model.Choices.All(c => c.IsOn) && privacy.FirstRunPending && fixture.Requests.Count == 0 &&
                    model.Summary.Contains("Voca Cloud y LRCLIB") && model.Summary.Contains("al empezar una canción");
                model.AutoSearch.IsOn = false;
                bool manual = model.Summary.Contains("únicamente cuando elegís");
                model.AutoSearch.IsOn = true;
                Check(fresh && marked && manual, "«Activar todo» solo marca las opciones: nada se guarda ni sale hasta continuar");

                panel.AcceptButton.Command.Execute(null);
                await Until(() => fixture.Requests.Count > 0);
                var saved = JsonNode.Parse(File.ReadAllText(file))!;
                Check(window.OwnedWindows.OfType<FirstRunWindow>().Count() == 0 && !privacy.FirstRunPending && !privacy.NeedsReview &&
                    privacy.Lrclib && privacy.AutoSearch && privacy.Community && privacy.Settings.ConfirmedAtUtc is not null &&
                    (bool)saved["vocaCloud"]! && (bool)saved["autoSearch"]! && (bool)saved["lrclib"]! && saved["confirmedAtUtc"] is not null &&
                    (string)saved["origin"]! == "new" && Enum.GetValues<PrivacyFeature>().All(f => privacy.StateOf(f) == PrivacyChoiceState.Explicit),
                    "al continuar, las tres elecciones se guardan como explícitas y la búsqueda de la canción actual empieza en el acto");
            }
            finally { window.Close(); }

            // Segundo arranque: ya eligió.
            var again = new PrivacyService(new PrivacyStore(file), Required, () => true);
            var second = new LyricsWindow(new LocalLyrics(Path.Combine(root.FullName, "Lyrics")), new LrclibClient(new HttpClient(new Catalog()) {
                BaseAddress = new Uri("https://lrclib.test/api/") }), privacy: again);
            try
            {
                second.Show();
                Check(!again.FirstRunPending && again.Lrclib && second.OwnedWindows.OfType<FirstRunWindow>().Count() == 0,
                    "después de elegir, el asistente no vuelve a aparecer");
            }
            finally { second.Close(); }

            // Instalación anterior: lo que funcionaba sin preguntar queda detenido hasta elegir.
            File.Delete(file);
            var legacy = new PrivacyService(new PrivacyStore(file), Required, () => true);
            var counter = new Catalog();
            using var legacyHttp = new HttpClient(new PrivacyGate(legacy, _ => legacy.Lrclib, counter)) { BaseAddress = new Uri("https://lrclib.test/api/") };
            var third = new LyricsWindow(new LocalLyrics(Path.Combine(root.FullName, "Lyrics")), new LrclibClient(legacyHttp), privacy: legacy);
            try
            {
                third.Show();
                third.Receive(song with { Id = "primera0002" });
                var panel = third.OwnedWindows.OfType<FirstRunWindow>().Single();
                var model = (FirstRunViewModel)panel.DataContext;
                await Task.Delay(200);
                bool asked = panel.TitleText.Text == "Voca ahora te pregunta antes" && panel.IntroText.Text.Contains("sin preguntarte") &&
                    model.Choices.All(c => !c.IsOn) && counter.Requests.Count == 0 && !legacy.Lrclib;
                model.VocaCloud.IsOn = true;
                model.AutoSearch.IsOn = true;
                bool notes = model.VocaCloud.Status.Contains("Sin LRCLIB") && model.AutoSearch.Status.Contains("LRCLIB") &&
                    model.Summary.Contains("no busca ni descarga");
                model.VocaCloud.IsOn = false;
                model.AutoSearch.IsOn = false;
                model.Lrclib.IsOn = true;
                panel.AcceptButton.Command.Execute(null);
                await Task.Delay(200);
                Check(asked && notes && legacy.Lrclib && !legacy.Community && !legacy.AutoSearch && !legacy.FirstRunPending &&
                    legacy.Settings.Origin == PrivacyOrigin.Legacy && counter.Requests.Count == 0 && third.FindButton.IsEnabled &&
                    third.OwnedWindows.OfType<FirstRunWindow>().Count() == 0,
                    "una instalación anterior también elige antes de consultar, y solo se activa lo que marcó");
            }
            finally { third.Close(); }

            // Elegir todo desde la ventana de privacidad cierra el asistente.
            File.Delete(file);
            var aside = new PrivacyService(new PrivacyStore(file), Required, () => false);
            var fourth = new LyricsWindow(new LocalLyrics(Path.Combine(root.FullName, "Lyrics")), new LrclibClient(new HttpClient(new Catalog()) {
                BaseAddress = new Uri("https://lrclib.test/api/") }), privacy: aside);
            try
            {
                fourth.Show();
                bool open = fourth.OwnedWindows.OfType<FirstRunWindow>().Count() == 1;
                aside.Set(PrivacyFeature.VocaCloud, false);
                aside.Set(PrivacyFeature.AutoSearch, false);
                bool still = fourth.OwnedWindows.OfType<FirstRunWindow>().Count() == 1;
                aside.Set(PrivacyFeature.Lrclib, true);
                await Task.Delay(100);
                Check(open && still && fourth.OwnedWindows.OfType<FirstRunWindow>().Count() == 0 && aside.Lrclib,
                    "si la persona termina de elegir en Privacidad, el asistente se cierra solo");
            }
            finally { fourth.Close(); }

            // Restricción del equipo: no se puede activar desde el asistente.
            File.Delete(file);
            var limited = new PrivacyService(new PrivacyStore(file), Required with { Lrclib = false }, () => false);
            using (var model = new FirstRunViewModel(limited, opened.Add))
            {
                model.EnableAllCommand.Execute(null);
                bool locked = model.Lrclib.IsLocked && !model.Lrclib.IsOn && model.Lrclib.Status.Contains("configuración de este equipo") &&
                    model.VocaCloud.IsOn && model.AutoSearch.IsOn && !model.EnableAllCommand.CanExecute(null);
                model.AcceptCommand.Execute(null);
                Check(locked && limited.Settings.Lrclib == false && !limited.Lrclib && !limited.Catalog && limited.Community && !limited.FirstRunPending,
                    "lo que el equipo restringe aparece bloqueado en el asistente y no se guarda como activado");
            }

            // privacy.json dañado: se vuelve a preguntar.
            File.WriteAllText(file, "{ dañado");
            var broken = new PrivacyService(new PrivacyStore(file), Required, () => true);
            using (var model = new FirstRunViewModel(broken, opened.Add))
            {
                bool asks = broken.FirstRunPending && !broken.Lrclib && model.Title == "Revisá tu privacidad" && model.Choices.All(c => !c.IsOn);
                model.Lrclib.IsOn = true;
                model.AcceptCommand.Execute(null);
                Check(asks && !broken.FirstRunPending && !broken.Recovered && broken.Lrclib && !broken.Community,
                    "con las preferencias dañadas el asistente vuelve a preguntar y la nueva elección las repara");
            }

            // Versión de la divulgación aceptada.
            int current = PrivacyService.DisclosureVersion;
            File.Delete(file);
            var versioned = new PrivacyService(new PrivacyStore(file), Required, () => false);
            bool none = versioned.Settings.Disclosure is null && JsonNode.Parse(File.ReadAllText(file))!["disclosure"] is null;
            versioned.Set(PrivacyFeature.Lrclib, true);
            versioned.Set(PrivacyFeature.VocaCloud, false);
            bool partial = versioned.Settings.Disclosure == current && (int)JsonNode.Parse(File.ReadAllText(file))!["disclosure"]! == current &&
                versioned.FirstRunPending && versioned.Consent == PrivacyConsent.Incomplete;
            versioned.Set(PrivacyFeature.AutoSearch, false);
            var reread = new PrivacyService(new PrivacyStore(file), Required, () => true);
            Check(none && partial && versioned.Settings.Disclosure == current && (int)JsonNode.Parse(File.ReadAllText(file))!["disclosure"]! == current &&
                reread.Settings.Disclosure == current && !reread.DisclosureChanged && !reread.FirstRunPending && reread.Lrclib,
                "la versión de la divulgación se guarda con cada elección, en el asistente o en Privacidad, y se recupera al reabrir");

            // Archivo anterior a este campo: no hay constancia de qué divulgación vio la persona.
            File.WriteAllText(file, "{ \"version\": 1, \"origin\": \"new\", \"vocaCloud\": true, \"autoSearch\": true, \"lrclib\": true, \"confirmedAtUtc\": \"2026-12-12T10:00:00Z\" }");
            var before = new PrivacyService(new PrivacyStore(file), Required, () => true);
            File.WriteAllText(file, "{ \"version\": 1, \"origin\": \"new\", \"vocaCloud\": true, \"autoSearch\": null, \"lrclib\": true }");
            var halfway = new PrivacyService(new PrivacyStore(file), Required, () => true);
            Check(before.Settings.Disclosure is null && before.Unverified && !before.DisclosureChanged && before.FirstRunPending && !before.Lrclib &&
                !before.Community && halfway.Unverified && halfway.FirstRunPending && !halfway.Lrclib && !halfway.AutoSearch,
                "un privacy.json sin versión de divulgación no cuenta como aceptado, esté completo o no");

            // Elegido con otra versión (anterior, posterior o ilegible): se vuelve a preguntar y nada sale mientras tanto.
            foreach (string other in new[] { (current + 1).ToString(), "0", "\"uno\"" })
            {
                string old = "{ \"version\": 1, \"origin\": \"new\", \"vocaCloud\": true, \"autoSearch\": true, \"lrclib\": true, " +
                    "\"confirmedAtUtc\": \"2026-12-12T10:00:00Z\", \"disclosure\": " + other + " }";
                File.WriteAllText(file, old);
                var changed = new PrivacyService(new PrivacyStore(file), Required, () => true);
                var relaxed = new PrivacyService(new PrivacyStore(file));
                var requests = new Catalog();
                using var gate = new HttpClient(new PrivacyGate(changed, _ => changed.Lrclib, requests)) { BaseAddress = new Uri("https://lrclib.test/api/") };
                var fifth = new LyricsWindow(new LocalLyrics(Path.Combine(root.FullName, "Lyrics")), new LrclibClient(gate), privacy: changed);
                try
                {
                    fifth.Show();
                    fifth.Receive(song with { Id = "primera0003" });
                    var panel = fifth.OwnedWindows.OfType<FirstRunWindow>().Single();
                    var model = (FirstRunViewModel)panel.DataContext;
                    await Task.Delay(200);
                    bool held = changed.DisclosureChanged && changed.FirstRunPending && !changed.Lrclib && !changed.Community && !changed.AutoSearch &&
                        !changed.Account && requests.Requests.Count == 0 && File.ReadAllText(file) == old &&
                        !relaxed.Lrclib && !relaxed.Community && relaxed.DisclosureChanged;
                    bool asked = panel.TitleText.Text == "Volvé a revisar tu privacidad" && panel.IntroText.Text.Contains("Cambió la información") &&
                        model.Choices.All(c => !c.IsOn);
                    model.Lrclib.IsOn = true;
                    panel.AcceptButton.Command.Execute(null);
                    await Task.Delay(100);
                    var saved = JsonNode.Parse(File.ReadAllText(file))!;
                    Check(held && asked && !changed.DisclosureChanged && !changed.FirstRunPending && changed.Lrclib && !changed.Community &&
                        (int)saved["disclosure"]! == current && (bool)saved["vocaCloud"]! == false &&
                        fifth.OwnedWindows.OfType<FirstRunWindow>().Count() == 0,
                        $"una elección hecha con otra divulgación ({other}) deja de valer: nada sale hasta volver a elegir, y queda la versión vigente");
                }
                finally { fifth.Close(); }
            }
        }
        finally
        {
            root.Delete(true);
        }
    }
}

using System.IO;
using System.Net.Http;
using System.Text.Json.Nodes;
using Voca;

// Voca Privacy Hardening (etapa 4): el modo local no consulta nada por su cuenta, una sesión guardada queda en
// pausa sin borrarse, y las preferencias heredadas, vencidas o inválidas no valen como consentimiento.
// Proveedores simulados, carpetas temporales y credenciales inventadas: no sale a la red ni toca datos reales.
internal partial class Program
{
    private static async Task VerifyHardening()
    {
        VerifyConsentStates();
        await VerifyLocalMode();
        await VerifyLocalWindow();
        await VerifyPausedAccount();
    }

    private static bool Silent(PrivacyService privacy) =>
        !privacy.Lrclib && !privacy.Community && !privacy.Catalog && !privacy.AutoSearch && !privacy.Session;

    private static void VerifyConsentStates()
    {
        var root = Directory.CreateTempSubdirectory("VocaHardening-");
        try
        {
            string file = Path.Combine(root.FullName, "privacy.json"), invalid = Path.Combine(root.FullName, "privacy.invalid.json");
            int current = PrivacyService.DisclosureVersion;
            // Archivos de la instalación que ninguna migración ni recuperación debe tocar.
            root.CreateSubdirectory("Lyrics");
            var keep = new Dictionary<string, string>
            {
                ["window.txt"] = "10,20,300,200", ["appearance.json"] = "{\"version\":1,\"themeId\":\"midnight\"}", ["account.bin"] = "cifrado",
                [Path.Combine("Lyrics", "6162636465666768696a6b.lrc")] = "[00:00]Letra", [Path.Combine("Lyrics", "6162636465666768696a6b.offset")] = "500"
            };
            foreach (var (name, text) in keep) File.WriteAllText(Path.Combine(root.FullName, name), text);
            bool Intact() => keep.All(pair => File.ReadAllText(Path.Combine(root.FullName, pair.Key)) == pair.Value);
            PrivacyService Open(bool previous = true) => new(new PrivacyStore(file), Required, () => previous);
            string Json(string choices, string tail = "") => "{ \"version\": 1, \"origin\": \"new\", " + choices +
                ", \"confirmedAtUtc\": \"2026-12-12T10:00:00Z\"" + tail + " }";
            const string all = "\"vocaCloud\": true, \"autoSearch\": true, \"lrclib\": true";

            var fresh = Open(previous: false);
            File.Delete(file);
            var legacy = Open();
            Check(fresh.Consent == PrivacyConsent.New && fresh.FirstRunPending && Silent(fresh) && !fresh.Account &&
                legacy.Consent == PrivacyConsent.Unverified && legacy.FirstRunPending && Silent(legacy) && !legacy.Account,
                "una instalación nueva y una anterior sin privacy.json arrancan sin consultas y piden elegir");

            // Preferencias completas de antes del versionado, o con disclosure: null.
            foreach (string tail in new[] { "", ", \"disclosure\": null" })
            {
                string old = Json(all, tail);
                File.WriteAllText(file, old);
                var unverified = Open();
                var relaxed = new PrivacyService(new PrivacyStore(file));
                using var model = new FirstRunViewModel(unverified, _ => { });
                bool asks = unverified.Consent == PrivacyConsent.Unverified && unverified.Unverified && unverified.FirstRunPending && Silent(unverified) &&
                    !unverified.Account && Silent(relaxed) && File.ReadAllText(file) == old && model.Title == "Voca ahora te pregunta antes" &&
                    model.Intro.Contains("no puede comprobar") && model.Choices.All(choice => !choice.IsOn) &&
                    Enum.GetValues<PrivacyFeature>().All(feature => unverified.StateOf(feature) != PrivacyChoiceState.Explicit);
                model.Lrclib.IsOn = true;
                model.AcceptCommand.Execute(null);
                Check(asks && unverified.Consent == PrivacyConsent.Current && !unverified.Unverified && unverified.Lrclib && !unverified.Community &&
                    (int)JsonNode.Parse(File.ReadAllText(file))!["disclosure"]! == current && !File.Exists(invalid) && Intact(),
                    $"preferencias completas sin versión de divulgación{(tail.Length > 0 ? " (disclosure: null)" : "")} no se dan por aceptadas: " +
                    "se vuelve a preguntar, nada viene marcado y los archivos locales quedan intactos");
            }

            File.WriteAllText(file, Json(all, $", \"disclosure\": {current - 1}"));
            var expired = Open();
            File.WriteAllText(file, Json("\"vocaCloud\": null, \"autoSearch\": false, \"lrclib\": true", $", \"disclosure\": {current}"));
            var incomplete = Open();
            File.WriteAllText(file, Json(all, $", \"disclosure\": {current}"));
            var valid = Open();
            Check(expired.Consent == PrivacyConsent.Expired && expired.FirstRunPending && Silent(expired) &&
                incomplete.Consent == PrivacyConsent.Incomplete && incomplete.FirstRunPending && incomplete.Lrclib && !incomplete.Community &&
                !incomplete.Session && !incomplete.AutoSearch &&
                valid.Consent == PrivacyConsent.Current && !valid.FirstRunPending && valid.Lrclib && valid.Catalog && valid.AutoSearch && valid.Session,
                "se distinguen el consentimiento vencido, el incompleto (vale solo lo ya elegido) y el vigente");

            // Archivos que no se pueden interpretar: nada de lo que digan habilita un servicio.
            string[] damaged =
            [
                "{ dañado", "[true, true, true]", "",
                Json(all, $", \"disclosure\": {current}").Replace("\"version\": 1", "\"version\": 2"),
                Json(all, $", \"disclosure\": {current}").Replace("\"version\": 1, ", ""),
                Json(all, $", \"disclosure\": {current}").Replace("\"origin\": \"new\"", "\"origin\": \"otro\""),
                Json("\"vocaCloud\": true, \"autoSearch\": true, \"lrclib\": \"sí\"", $", \"disclosure\": {current}"),
                Json(all, $", \"disclosure\": {current}, \"relleno\": \"{new string('x', 70 * 1024)}\"")
            ];
            foreach (string content in damaged)
            {
                File.Delete(invalid);
                File.WriteAllText(file, content);
                var broken = Open();
                var relaxed = new PrivacyService(new PrivacyStore(file));
                bool held = broken.Consent == PrivacyConsent.Invalid && broken.FirstRunPending && Silent(broken) && Silent(relaxed) &&
                    File.ReadAllText(file) == content && !File.Exists(invalid);
                broken.Choose(vocaCloud: false, autoSearch: false, lrclib: true);
                var repaired = Open();
                Check(held && broken.Consent == PrivacyConsent.Current && repaired.Consent == PrivacyConsent.Current && repaired.Lrclib &&
                    !repaired.Community && File.ReadAllText(invalid) == content && Intact(),
                    $"un privacy.json inválido ({content[..Math.Min(content.Length, 24)].Trim()}…) no habilita nada, no se sobrescribe sin " +
                    "una elección explícita y queda copiado aparte al recuperarlo");
            }

            var saved = JsonNode.Parse(File.ReadAllText(file))!;
            Check((int)saved["version"]! == PrivacyStore.Version && (int)saved["disclosure"]! == current && PrivacyStore.Version != current &&
                !LyricsWindow.AppVersion.StartsWith(current + "."),
                "la versión de la divulgación es independiente de la versión del formato y de la aplicación");
        }
        finally { root.Delete(true); }
    }

    // La sesión de la cuenta en modo local, sin ventana: lo automático se detiene y lo guardado no se borra.
    private static async Task VerifyLocalMode()
    {
        var privacy = new PrivacyService(limits: Required);
        privacy.Choose(vocaCloud: false, autoSearch: false, lrclib: false);
        var backend = new FakeAccounts();
        var store = new MemoryStore();
        var kept = new StoredAccount("guardado", "lucia_m", "Lu");
        store.Write(kept);
        var retry = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        int delays = 0;
        using var session = new AccountSession(backend, store, null, () => privacy.Session)
        {
            Delay = (_, token) => { delays++; return retry.Task.WaitAsync(token); }
        };
        privacy.Changed += session.PolicyChanged;

        session.PolicyChanged();
        await session.RestoreAsync();
        await session.RefreshProfileAsync();
        bool signedIn = await session.SignInAsync();
        string? access = await session.GetAccessTokenAsync(CancellationToken.None);
        await Task.Delay(150);
        Check(Silent(privacy) && session.State == AccountState.Paused && session.Profile?.Username == "lucia_m" && !signedIn && access is null &&
            backend.Refreshes == 0 && backend.Profiles == 0 && backend.Revoked == 0 && delays == 0 && store.Read() == kept,
            "en modo local una sesión guardada queda en pausa: no se restaura, no se renueva, no se lee el perfil y no se borra");

        privacy.Set(PrivacyFeature.VocaCloud, true);
        await Until(() => session.State == AccountState.Authenticated);
        bool resumed = backend.Refreshes == 1 && backend.Profiles == 1 && store.Read()!.RefreshToken == "refresh-1" &&
            await session.GetAccessTokenAsync(CancellationToken.None) == "access-1";
        privacy.Set(PrivacyFeature.Lrclib, true);
        privacy.Set(PrivacyFeature.AutoSearch, true);
        await Task.Delay(150);
        Check(resumed && backend.Refreshes == 1 && backend.Profiles == 1,
            "al activar Voca Cloud la sesión guardada se retoma una sola vez; otros cambios de privacidad no la vuelven a renovar");

        privacy.Set(PrivacyFeature.VocaCloud, false);
        Check(session.State == AccountState.Paused && await session.GetAccessTokenAsync(CancellationToken.None) is null &&
            store.Read()!.RefreshToken == "refresh-1" && backend.Revoked == 0 && backend.Refreshes == 1,
            "desactivar Voca Cloud suelta el token de acceso en el acto y conserva la sesión guardada, sin avisarle al servidor");

        // Sin conexión hay un reintento programado; al desactivar Voca Cloud ese reintento no llega a ejecutarse.
        backend.Online = false;
        privacy.Set(PrivacyFeature.VocaCloud, true);
        await Until(() => session.State == AccountState.Offline && delays == 1);
        int refreshes = backend.Refreshes;
        privacy.Set(PrivacyFeature.VocaCloud, false);
        backend.Online = true;
        retry.TrySetResult();
        await Task.Delay(200);
        Check(refreshes == 2 && session.State == AccountState.Paused && backend.Refreshes == refreshes && delays == 1 && store.Read() is not null,
            "los reintentos de autenticación se detienen con Voca Cloud desactivado");

        // Una renovación en curso: al desactivar no deja la sesión «sin conexión» ni programa reintentos, y si el
        // servidor ya había rotado el token, el nuevo se conserva.
        retry = new(TaskCreationOptions.RunContinuationsAsynchronously);
        backend.Hold = new(TaskCreationOptions.RunContinuationsAsynchronously);
        int profiles = backend.Profiles;
        privacy.Set(PrivacyFeature.VocaCloud, true);
        await Until(() => backend.Refreshes == refreshes + 1);
        privacy.Set(PrivacyFeature.VocaCloud, false);
        bool cut = session.State == AccountState.Paused;
        backend.Hold.TrySetResult();
        await Until(() => store.Read()!.RefreshToken != "refresh-1");
        await Task.Delay(150);
        backend.Hold = null;
        Check(cut && session.State == AccountState.Paused && backend.Profiles == profiles && delays == 1 && backend.Refreshes == refreshes + 1 &&
            await session.GetAccessTokenAsync(CancellationToken.None) is null,
            "desactivar Voca Cloud durante una renovación la corta: no se lee el perfil, no hay reintentos y no se pierde la sesión guardada");

        await session.SignOutAsync();
        Check(session.State == AccountState.Guest && store.Read() is null && backend.Revoked == 1 && backend.Refreshes == refreshes + 1,
            "cerrar una sesión en pausa es un pedido expreso: borra las credenciales y revoca el token, sin renovar nada");

        // El control de red de la cuenta, por si algo llamara al cliente salteando la sesión.
        var none = new PrivacyService(limits: Required);
        var locked = new PrivacyService(limits: Required with { VocaCloud = false });
        locked.Choose(vocaCloud: true, autoSearch: false, lrclib: false);
        using var automatic = new HttpRequestMessage(HttpMethod.Get, "https://cloud.voca.test/api/v1/accounts/me");
        using var asked = new HttpRequestMessage(HttpMethod.Post, "https://cloud.voca.test/connect/revoke");
        asked.Options.Set(PrivacyGate.Requested, true);
        Check(!privacy.Session && privacy.Account && !PrivacyGate.Accounts(privacy)(automatic) && PrivacyGate.Accounts(privacy)(asked) &&
            !PrivacyGate.Accounts(none)(asked) && !PrivacyGate.Accounts(locked)(asked) && !none.Account && !locked.Account,
            "con Voca Cloud desactivado solo pasa una solicitud pedida expresamente; sin elección o con el servicio restringido, ninguna");
    }

    // Modo local en la ventana real, con los clientes HTTP reales de la cuenta detrás de sus controles.
    private static async Task VerifyLocalWindow()
    {
        var dir = Directory.CreateTempSubdirectory("VocaLocal-");
        var privacy = new PrivacyService(limits: Required);
        privacy.Choose(vocaCloud: false, autoSearch: false, lrclib: false);
        Counter lrclib = new(), cloud = new(), api = new(), accounts = new(), oidc = new();
        var authority = new Uri("https://cloud.voca.test/");
        using var http = new HttpClient(new PrivacyGate(privacy, _ => privacy.Lrclib, lrclib)) { BaseAddress = new Uri("https://lrclib.test/api/") };
        using var cloudHttp = new HttpClient(new PrivacyGate(privacy, _ => privacy.Catalog, cloud)) { BaseAddress = authority };
        using var ratingsHttp = new HttpClient(new PrivacyGate(privacy, PrivacyGate.Ratings(privacy), api)) { BaseAddress = authority };
        using var accountHttp = new HttpClient(new PrivacyGate(privacy, PrivacyGate.Accounts(privacy), accounts)) { BaseAddress = authority };
        // Igual que Program.cs: el canal de OpenID Connect también pasa por un PrivacyGate.
        var backend = new VocaAccountBackend(authority, accountHttp, _ => { }, new PrivacyGate(privacy, _ => privacy.Session, oidc));
        var store = new MemoryStore();
        store.Write(new StoredAccount("guardado", "lucia_m", "Lu"));
        using var session = new AccountSession(backend, store, null, () => privacy.Session);
        var library = new LocalLyrics(dir.FullName);
        library.SelectResult("localmode01", 2, "[00:00]Uno\n[00:01]Dos");
        var window = new LyricsWindow(library, new LrclibClient(http), null, new VocaCloudClient(cloudHttp), account: session,
            ratings: new VocaRatingsClient(ratingsHttp, session), privacy: privacy);
        try
        {
            window.Show();
            session.PolicyChanged();
            var song = new PlaybackFrame("paused", "localmode01", "Tema & sol", "Banda", 1500, 1, 185);
            window.Receive(song);
            bool lyrics = window.Current.Text == "Dos" && window.DelayControls.IsVisible;
            Click(window.Later);
            Click(window.Later);
            bool synced = window.Current.Text == "Uno" && library.ReadDelay("localmode01") == 1000;
            window.Receive(song with { Id = "localmode02" });
            await Task.Delay(1000);
            string[] titles = window.MainMenu.Items.Select(item => item.Title).ToArray();
            int Total() => lrclib.Requests.Count + cloud.Requests.Count + api.Requests.Count + accounts.Requests.Count + oidc.Requests.Count;
            Check(lyrics && synced && window.Current.Text.StartsWith("Vinculá un .lrc") && window.NextLine.Text == LyricsSearch.Disabled &&
                !window.FindButton.IsEnabled && Total() == 0 && session.State == AccountState.Paused && store.Read() is not null &&
                titles.Contains("Vincular .lrc") && titles.Contains("Apariencia") && titles.Contains("Privacidad") &&
                !titles.Any(title => title is "Iniciar sesión" or "Mi cuenta" or "Cerrar sesión" or "Valorar letra actual" or "Reportar un problema"),
                "en modo local siguen las letras guardadas, la sincronización y la personalización, y no sale ninguna solicitud aunque haya una sesión guardada");

            // Aunque algo llamara directo al cliente de la cuenta, nada automático sale del equipo.
            var refresh = await backend.RefreshAsync("guardado", CancellationToken.None);
            var profile = await backend.GetProfileAsync("acceso", CancellationToken.None);
            var edit = await backend.UpdateDisplayNameAsync("acceso", "Otro", CancellationToken.None);
            Check(refresh.Item1 == AuthOutcome.Unavailable && profile.Item1 == AuthOutcome.Unavailable && edit.Item1 == AuthOutcome.Unavailable &&
                await backend.RevokeAllAsync("acceso", CancellationToken.None) == AuthOutcome.Unavailable && Total() == 0,
                "con Voca Cloud desactivado, OpenID Connect, el perfil y las sesiones no llegan a la red ni llamando directo al cliente");
            await backend.RevokeAsync("guardado", CancellationToken.None);
            Check(Total() == 1 && accounts.Requests.Single().AbsolutePath == "/connect/revoke",
                "la revocación que acompaña a cerrar sesión es la única solicitud que pasa, porque la pide la persona");
        }
        finally
        {
            window.Close();
            dir.Delete(true);
        }
    }

    // Una sesión en pausa se administra desde Privacidad, que avisa antes de cualquier acción que necesite conexión.
    private static async Task VerifyPausedAccount()
    {
        var dir = Directory.CreateTempSubdirectory("VocaPaused-");
        try
        {
            var privacy = new PrivacyService(limits: Required);
            privacy.Choose(vocaCloud: false, autoSearch: false, lrclib: true);
            var backend = new FakeAccounts();
            var store = new MemoryStore();
            store.Write(new StoredAccount("guardado", "lucia_m", "Lu"));
            using var session = new AccountSession(backend, store, null, () => privacy.Session);
            session.PolicyChanged();
            var opened = new List<Uri>();
            int shown = 0;
            using var model = new PrivacyViewModel(privacy, new LyricsStorage(dir.FullName), new AppearanceService(), session, opened.Add, _ => { },
                () => shown++);
            Check(model.AccountAvailable && model.AccountStatus.Contains("@lucia_m") && model.AccountStatus.Contains("en pausa") &&
                !model.ViewAccountCommand.CanExecute(null) && model.SignOutCommand.CanExecute(null) && model.DeleteAccountCommand.CanExecute(null) &&
                model.AccountExplanation.Contains("antes te avisa") && model.VocaCloud.Description.Contains("queda en pausa"),
                "con Voca Cloud desactivado, Privacidad muestra la sesión guardada en pausa y explica qué hace cada acción");

            model.SignOutCommand.Execute(null);
            bool warned = model.ConfirmVisible && model.ConfirmText.Contains("una única solicitud") && model.ConfirmAction == "Cerrar sesión" &&
                backend.Revoked == 0 && store.Read() is not null;
            model.CancelCommand.Execute(null);
            Check(warned && !model.ConfirmVisible && backend.Revoked == 0 && store.Read() is not null && session.State == AccountState.Paused,
                "cerrar una sesión en pausa avisa antes que necesita conexión, y cancelar no envía ni borra nada");
            model.SignOutCommand.Execute(null);
            model.ConfirmCommand.Execute(null);
            await Until(() => backend.Revoked == 1);
            Check(store.Read() is null && session.State == AccountState.Guest && model.AccountNotice.Contains("se envió el pedido") &&
                model.AccountStatus.Contains("no se puede iniciar sesión") && !model.SignOutCommand.CanExecute(null) &&
                backend.Refreshes == 0 && backend.Profiles == 0, "al confirmar se borra la sesión guardada y se revoca, sin ninguna otra consulta");

            store.Write(new StoredAccount("guardado", "lucia_m", "Lu"));
            session.PolicyChanged();
            model.DeleteAccountCommand.Execute(null);
            Check(opened.Single().AbsoluteUri == "https://voca.test/account/delete" && model.AccountNotice == "Continuá en tu navegador." &&
                store.Read() is not null && backend.Refreshes == 0 && backend.Profiles == 0 && backend.Revoked == 1 && shown == 0,
                "eliminar la cuenta se hace en el navegador: Voca no envía nada ni borra las credenciales locales");
        }
        finally { dir.Delete(true); }
    }
}

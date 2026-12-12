using System.Net;
using System.Net.Http.Json;
using System.Net.Sockets;
using Duende.IdentityModel.OidcClient.Browser;
using static Voca.Api.Tests.Checks;

namespace Voca.Api.Tests;

// El servicio de sesión de Voca Desktop (desktop/Account.cs) contra la API real: inicio con PKCE y retorno
// loopback, restauración, renovación, falta de conexión, sesión vencida y cierre. El «navegador» recorre las
// pantallas reales y llama de verdad a la dirección loopback que abrió la app.
internal static class DesktopChecks
{
    private const string Password = "una frase larga y simple";

    public static async Task Run()
    {
        await Loopback();
        await Session();
        await Failures();
    }

    private static async Task Loopback()
    {
        using var real = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false });
        var done = new Uri("https://voca.test/account/signed-in");
        HttpResponseMessage? other = null, callback = null;
        string redirect;
        using (var browser = new LoopbackBrowser(_ => { }, done))
        {
            redirect = browser.RedirectUri;
            var waiting = browser.InvokeAsync(new BrowserOptions("https://voca.test/connect/authorize", redirect));
            other = await real.GetAsync(redirect.Replace("/callback", "/favicon.ico"));
            bool stillWaiting = !waiting.IsCompleted;
            callback = await real.GetAsync(redirect + "?code=abc&state=xyz");
            var result = await waiting;
            Check(redirect.StartsWith("http://127.0.0.1:") && redirect.EndsWith("/callback") && other.StatusCode == HttpStatusCode.NotFound && stillWaiting &&
                result.ResultType == BrowserResultType.Success && result.Response.EndsWith("/callback?code=abc&state=xyz") &&
                callback.StatusCode == HttpStatusCode.Redirect && callback.Headers.Location == done,
                "el retorno loopback usa 127.0.0.1 con puerto dinámico, ignora otras solicitudes y saca el código de la barra de direcciones");
        }
        bool closed = false;
        try { await real.GetAsync(redirect + "?code=abc&state=xyz"); }
        catch (HttpRequestException) { closed = true; }
        using var second = new LoopbackBrowser(_ => { }, done);
        Check(closed && second.RedirectUri != redirect, "el listener deja de existir al terminar y cada inicio usa otro puerto");

        // El puerto elegido puede ocuparse antes de empezar a escuchar: se reintenta con otro.
        int taken = new Uri(second.RedirectUri).Port, picks = 0;
        int Free()
        {
            var probe = new System.Net.Sockets.TcpListener(IPAddress.Loopback, 0);
            probe.Start();
            int port = ((IPEndPoint)probe.LocalEndpoint).Port;
            probe.Stop();
            return port;
        }
        using (var retried = new LoopbackBrowser(_ => { }, done, () => picks++ == 0 ? taken : Free()))
            Check(picks == 2 && new Uri(retried.RedirectUri).Port != taken, "si el puerto elegido ya está ocupado se prueba con otro");

        using var cancel = new CancellationTokenSource();
        var pending = second.InvokeAsync(new BrowserOptions("https://voca.test/", second.RedirectUri), cancel.Token);
        cancel.Cancel();
        bool canceled = false;
        try { await pending; }
        catch (OperationCanceledException) { canceled = true; }
        Check(canceled, "cancelar interrumpe la espera del navegador");
    }

    private static async Task Session()
    {
        await using var api = new Api(now: DateTimeOffset.UtcNow);
        await Flow.Register(api, "ana", "ana@voca.test", Password);
        var net = new Network(api.Server.CreateHandler());
        using var http = new HttpClient(net) { BaseAddress = new Uri("https://localhost/") };
        var user = new SimulatedUser(api, "ana", Password);
        var backend = new VocaAccountBackend(new Uri("https://localhost/"), http, user.Open, net, TimeSpan.FromSeconds(30));
        var store = new MemoryStore();
        var states = new List<AccountState>();
        var session = new AccountSession(backend, store);
        session.Changed += () => states.Add(session.State);

        await session.RestoreAsync();
        Check(session.State == AccountState.Guest && net.Requests.Count == 0, "sin sesión guardada Voca abre como invitado y no llama al servidor");

        bool signedIn = await session.SignInAsync();
        await user.Finished;
        var opened = new Uri(user.Opened.Single());
        var query = System.Web.HttpUtility.ParseQueryString(opened.Query);
        Check(signedIn && session.State == AccountState.Authenticated && states.SequenceEqual([AccountState.Authenticating, AccountState.Authenticated]) &&
            session.Profile is { Username: "ana", Email: "ana@voca.test", EmailConfirmed: true, Id.Length: 36 },
            "inicio de sesión completo: Authenticating, luego Authenticated con el perfil");
        Check(opened.AbsolutePath == "/connect/authorize" && query["client_id"] == "voca-desktop" && query["response_type"] == "code" &&
            query["code_challenge_method"] == "S256" && query["code_challenge"] is { Length: > 40 } && query["state"] is { Length: > 10 } &&
            query["nonce"] is { Length: > 10 } && query["redirect_uri"]!.StartsWith("http://127.0.0.1:") && query["client_secret"] is null &&
            !opened.Query.Contains(Password) && user.Callback?.Headers.Location?.AbsolutePath == "/account/signed-in" && user.Error is null,
            "la app abre el navegador con PKCE, state y nonce, sin secretos ni credenciales");
        Check(store.Account is { RefreshToken.Length: > 20, Username: "ana" } && !net.Requests.Any(r => r.Token && r.Host != "localhost"),
            "solo se guarda el refresh token (y el nombre para mostrar); el access token viaja únicamente a Voca.Api");
        bool listening = true;
        try { using var probe = new TcpClient(); await probe.ConnectAsync(IPAddress.Loopback, new Uri(query["redirect_uri"]!).Port); }
        catch (SocketException) { listening = false; }
        Check(!listening, "terminado el inicio de sesión no queda ningún puerto escuchando");

        // Reabrir Voca: la sesión se restaura con el refresh token guardado, que rota.
        string firstRefresh = store.Account!.RefreshToken;
        var reopened = new AccountSession(backend, store);
        await reopened.RestoreAsync();
        Check(reopened.State == AccountState.Authenticated && reopened.Profile?.Username == "ana" && store.Account!.RefreshToken != firstRefresh,
            "al reabrir Voca la sesión se restaura y guarda el refresh token nuevo");

        // Renovación automática y sin duplicados: varias llamadas con el token vencido hacen una sola renovación.
        var aging = new AgingBackend(backend) { ExpireNext = true };
        var expiring = new AccountSession(aging, store);
        await expiring.RestoreAsync();
        int before = net.TokenRequests;
        var all = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => expiring.GetAccessTokenAsync(CancellationToken.None)));
        Check(all.Distinct().Count() == 1 && all[0] is not null && net.TokenRequests == before + 1 && expiring.State == AccountState.Authenticated,
            "el access token vencido se renueva solo, con una única renovación aunque lo pidan varias llamadas a la vez");

        string? error = await expiring.UpdateDisplayNameAsync("  Ana María ");
        string? tooLong = await expiring.UpdateDisplayNameAsync(new string('a', 60));
        Check(error is null && expiring.Profile?.DisplayName == "Ana María" && store.Account!.DisplayName == "Ana María" &&
            tooLong == "Máximo 50 caracteres." && (await api.User("ana"))!.DisplayName == "Ana María",
            "modificar el nombre visible desde la app, con el error del servidor si no es válido");

        // Sin conexión: la sesión guardada no se pierde ni se da por válida, y se recupera sola.
        var retry = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var recovered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var offline = new AccountSession(backend, store) { Delay = (_, token) => retry.Task.WaitAsync(token) };
        offline.Changed += () => { if (offline.State == AccountState.Authenticated) recovered.TrySetResult(); };
        net.Mode = NetworkMode.Down;
        await offline.RestoreAsync();
        string kept = store.Account!.RefreshToken;
        Check(offline.State == AccountState.Offline && offline.Profile is { Username: "ana", DisplayName: "Ana María" } && offline.Notice is null &&
            await offline.GetAccessTokenAsync(CancellationToken.None) is null && store.Account is not null,
            "sin conexión: estado Offline con el nombre guardado, sin token utilizable, sin avisos y sin borrar la sesión");
        net.Mode = NetworkMode.ServerError;
        await offline.RefreshProfileAsync();
        Check(offline.State == AccountState.Offline && store.Account!.RefreshToken == kept, "un error del servidor tampoco cierra la sesión");
        net.Mode = NetworkMode.Up;
        retry.SetResult();
        await recovered.Task.WaitAsync(TimeSpan.FromSeconds(20));
        Check(offline.State == AccountState.Authenticated && store.Account!.RefreshToken != kept, "al volver la conexión la sesión se recupera sola");

        // Sesión revocada en el servidor: la app pasa a SessionExpired, borra lo guardado y sigue como invitada.
        var server = await Flow.SignIn(api, "ana", Password);
        await Flow.Send(api.CreateClient(), HttpMethod.Post, "/api/v1/accounts/me/revoke-sessions", server.Access, null);
        var revoked = new AccountSession(backend, store);
        await revoked.RestoreAsync();
        Check(revoked.State == AccountState.SessionExpired && revoked.Profile is null && store.Account is null && revoked.Notice is { Length: > 0 } &&
            await revoked.GetAccessTokenAsync(CancellationToken.None) is null,
            "una sesión revocada en el servidor queda como SessionExpired y se borran las credenciales locales");

        // Cerrar sesión: borra lo local y revoca en el servidor.
        Check(await revoked.SignInAsync() && revoked.State == AccountState.Authenticated && user.Opened.Count == 2,
            "desde SessionExpired se puede iniciar sesión de nuevo, otra vez con credenciales");
        string access = (await revoked.GetAccessTokenAsync(CancellationToken.None))!, refresh = store.Account!.RefreshToken;
        await revoked.SignOutAsync();
        Check(revoked.State == AccountState.Guest && revoked.Profile is null && store.Account is null &&
            (await Flow.Get(api.CreateClient(), "/api/v1/accounts/me", access)).Status == HttpStatusCode.Unauthorized &&
            (await Flow.Refresh(api.CreateClient(), refresh)).Tokens is null,
            "cerrar sesión elimina las credenciales locales y revoca la sesión en el servidor");

        // Cerrar todas las sesiones desde la app.
        var other = await Flow.SignIn(api, "ana", Password);
        await revoked.SignInAsync();
        bool everywhere = await revoked.SignOutEverywhereAsync();
        Check(everywhere && revoked.State == AccountState.Guest && store.Account is null &&
            (await Flow.Refresh(api.CreateClient(), other.Refresh)).Tokens is null, "cerrar todas las sesiones desde la app cierra también las de otros equipos");

        // Cerrar sesión sin conexión: lo local se borra igual.
        await revoked.SignInAsync();
        net.Mode = NetworkMode.Down;
        await revoked.SignOutAsync();
        net.Mode = NetworkMode.Up;
        Check(revoked.State == AccountState.Guest && store.Account is null, "sin conexión, cerrar sesión borra igual las credenciales locales");
    }

    private static async Task Failures()
    {
        await using var api = new Api(now: DateTimeOffset.UtcNow);
        await Flow.Register(api, "ana", "ana@voca.test", Password);
        var net = new Network(api.Server.CreateHandler());
        using var http = new HttpClient(net) { BaseAddress = new Uri("https://localhost/") };
        var store = new MemoryStore();

        // La persona cierra el navegador o no termina: cancelar deja todo como estaba.
        var opened = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        var idle = new AccountSession(new VocaAccountBackend(new Uri("https://localhost/"), http, url => opened.TrySetResult(url), net), store);
        var attempt = idle.SignInAsync();
        string url = await opened.Task.WaitAsync(TimeSpan.FromSeconds(20));
        bool waiting = idle.State == AccountState.Authenticating && !await idle.SignInAsync();
        idle.CancelSignIn();
        Check(waiting && !await attempt && idle.State == AccountState.Guest && idle.Notice is null && store.Account is null && !await Listening(url),
            "cancelar el inicio de sesión vuelve a invitado, sin avisos y sin dejar el puerto abierto");

        var slow = new AccountSession(new VocaAccountBackend(new Uri("https://localhost/"), http, _ => { }, net, TimeSpan.FromMilliseconds(400)), store);
        Check(!await slow.SignInAsync() && slow.State == AccountState.Guest && slow.Notice == "El inicio de sesión no se completó a tiempo.",
            "si el navegador no vuelve, el inicio de sesión vence solo");

        // Una respuesta que no corresponde a este inicio (otro state) se rechaza.
        using var real = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false });
        var forged = new AccountSession(new VocaAccountBackend(new Uri("https://localhost/"), http, start =>
        {
            string redirect = System.Web.HttpUtility.ParseQueryString(new Uri(start).Query)["redirect_uri"]!;
            _ = real.GetAsync(redirect + "?code=codigo-ajeno&state=otro-state");
        }, net, TimeSpan.FromSeconds(20)), store);
        Check(!await forged.SignInAsync() && forged.State == AccountState.Guest && forged.Notice == "No se pudo iniciar sesión." && store.Account is null,
            "un retorno con otro state no inicia sesión");

        // Credenciales incorrectas o cuenta sin confirmar: el navegador muestra el error y nunca hay código.
        var wrong = new SimulatedUser(api, "ana", "no es la contraseña correcta");
        var denied = new AccountSession(new VocaAccountBackend(new Uri("https://localhost/"), http, wrong.Open, net, TimeSpan.FromSeconds(3)), store);
        bool refused = !await denied.SignInAsync();
        await wrong.Finished;
        Check(refused && denied.State == AccountState.Guest && wrong.Error!.Contains("Usuario o contraseña incorrectos") && store.Account is null,
            "con credenciales incorrectas la app nunca recibe un código");

        // Servidor no disponible: no se abre el navegador y Voca sigue como invitado.
        net.Mode = NetworkMode.Down;
        bool launched = false;
        var down = new AccountSession(new VocaAccountBackend(new Uri("https://localhost/"), http, _ => launched = true, net, TimeSpan.FromSeconds(20)), store);
        Check(!await down.SignInAsync() && !launched && down.State == AccountState.Guest && down.Notice!.Contains("No se pudo conectar"),
            "con el servidor caído el inicio de sesión falla con un aviso, sin abrir el navegador");
        net.Mode = NetworkMode.Up;

        // El refresh token guardado nunca aparece en una URL.
        var user = new SimulatedUser(api, "ana", Password);
        var session = new AccountSession(new VocaAccountBackend(new Uri("https://localhost/"), http, user.Open, net, TimeSpan.FromSeconds(30)), store);
        await session.SignInAsync();
        string token = store.Account!.RefreshToken;
        await session.GetAccessTokenAsync(CancellationToken.None);
        Check(!net.Requests.Any(r => r.Url.Contains(token)) && !user.Opened.Any(u => u.Contains(token)),
            "los tokens no viajan en direcciones");
        session.Dispose();
    }

    private static async Task<bool> Listening(string authorizeUrl)
    {
        int port = new Uri(System.Web.HttpUtility.ParseQueryString(new Uri(authorizeUrl).Query)["redirect_uri"]!).Port;
        try
        {
            using var probe = new TcpClient();
            await probe.ConnectAsync(IPAddress.Loopback, port);
            return true;
        }
        catch (SocketException) { return false; }
    }
}

internal sealed class MemoryStore : IAccountStore
{
    public StoredAccount? Account { get; private set; }
    public StoredAccount? Read() => Account;
    public void Write(StoredAccount account) => Account = account;
    public void Clear() => Account = null;
}

// Entrega una vez un access token ya vencido, como si Voca hubiera quedado abierta más de 15 minutos.
internal sealed class AgingBackend(IAccountBackend inner) : IAccountBackend
{
    public bool ExpireNext { get; set; }

    public async Task<(AuthOutcome Outcome, AccountTokens? Tokens)> RefreshAsync(string refreshToken, CancellationToken token)
    {
        var (outcome, tokens) = await inner.RefreshAsync(refreshToken, token);
        if (!ExpireNext || tokens is null) return (outcome, tokens);
        ExpireNext = false;
        return (outcome, tokens with { AccessTokenExpiration = DateTimeOffset.UtcNow.AddMinutes(-1) });
    }

    public Task<(AuthOutcome Outcome, AccountTokens? Tokens)> SignInAsync(CancellationToken token) => inner.SignInAsync(token);
    public Task RevokeAsync(string refreshToken, CancellationToken token) => inner.RevokeAsync(refreshToken, token);
    public Task<(AuthOutcome Outcome, AccountProfile? Profile)> GetProfileAsync(string accessToken, CancellationToken token) => inner.GetProfileAsync(accessToken, token);
    public Task<(AuthOutcome Outcome, AccountProfile? Profile, string? Error)> UpdateDisplayNameAsync(string accessToken, string? displayName, CancellationToken token) =>
        inner.UpdateDisplayNameAsync(accessToken, displayName, token);
    public Task<AuthOutcome> RevokeAllAsync(string accessToken, CancellationToken token) => inner.RevokeAllAsync(accessToken, token);
    public Uri PageUri(string path) => inner.PageUri(path);
}

internal enum NetworkMode { Up, Down, ServerError }

// Red entre la app y la API: permite cortarla y registra qué se pidió y si llevaba un token.
internal sealed class Network(HttpMessageHandler inner) : DelegatingHandler(inner)
{
    private readonly Lock gate = new();
    private readonly List<(string Host, string Url, bool Token)> requests = [];
    public NetworkMode Mode { get; set; }
    public IReadOnlyList<(string Host, string Url, bool Token)> Requests { get { lock (gate) return requests.ToArray(); } }
    public int TokenRequests => Requests.Count(r => r.Url.EndsWith("/connect/token"));

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
    {
        lock (gate) requests.Add((request.RequestUri!.Host, request.RequestUri.ToString(), request.Headers.Authorization is not null));
        return Mode switch
        {
            NetworkMode.Down => Task.FromException<HttpResponseMessage>(new HttpRequestException("sin conexión")),
            NetworkMode.ServerError => Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)),
            _ => base.SendAsync(request, token)
        };
    }

    protected override void Dispose(bool disposing) { /* Compartido entre la app y su cliente OpenID Connect. */ }
}

// La persona en su navegador: abre la dirección que le pasó la app, escribe sus credenciales en la pantalla
// real y sigue la redirección final hasta la dirección loopback de la app.
internal sealed class SimulatedUser(Api api, string identifier, string password)
{
    private readonly List<string> opened = [];
    public IReadOnlyList<string> Opened { get { lock (opened) return opened.ToArray(); } }
    public HttpResponseMessage? Callback { get; private set; }
    public string? Error { get; private set; }
    // Termina cuando el navegador recibió la respuesta de la dirección loopback (o falló antes).
    public Task Finished { get; private set; } = Task.CompletedTask;

    public void Open(string url)
    {
        lock (opened) opened.Add(url);
        Finished = Task.Run(async () =>
        {
            try
            {
                var browser = Flow.Browser(api);
                var start = await browser.GetAsync(new Uri(url).PathAndQuery);
                var posted = await Flow.Submit(browser, Flow.Local(browser, start.Headers.Location!), new() { ["Identifier"] = identifier, ["Password"] = password });
                if (posted.StatusCode != HttpStatusCode.Redirect)
                {
                    Error = WebUtility.HtmlDecode(await posted.Content.ReadAsStringAsync());
                    return;
                }
                var issued = await browser.GetAsync(Flow.Local(browser, posted.Headers.Location!));
                using var real = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false });
                Callback = await real.GetAsync(issued.Headers.Location);
            }
            catch (Exception ex) { Error = ex.ToString(); }
        });
    }
}

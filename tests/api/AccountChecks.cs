using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Voca.Api.Domain;
using Voca.Api.Features.Accounts;
using Voca.Api.Infrastructure.Email;
using Voca.Api.Infrastructure.Persistence;
using static Voca.Api.Tests.Checks;

namespace Voca.Api.Tests;

// Pruebas de Voca Accounts. El «navegador» es un HttpClient con cookies que recorre las pantallas reales; el
// cliente OAuth de estas pruebas arma PKCE a mano solo para poder enviar también solicitudes inválidas.
internal static partial class AccountChecks
{
    private const string Password = "una frase larga y simple", Other = "otra frase distinta y larga";

    public static async Task Run()
    {
        Usernames();
        await Registration();
        await RegistrationGates();
        await TermsRegistration();
        await Reacceptance();
        await SignIn();
        await Sessions();
        await SessionLifetime();
        await PasswordRecovery();
        await ProfileAndDeletion();
        await AccountThrottling();
        await DesktopChecks.Run();
    }

    private static void Usernames()
    {
        Check(new[] { "ana", "Vocalista_99", "x_y_z", "moderno", "a23456789012345678901234" }.All(u => Voca.Api.Features.Accounts.Usernames.Validate(u) is null),
            "nombres de usuario válidos: letras ASCII, números y guion bajo, de 3 a 24");
        Check(new[] { "ab", "a2345678901234567890123456", "con espacio", "ñandú", "a-b", "a.b", "" }.All(u => Voca.Api.Features.Accounts.Usernames.Validate(u) is not null),
            "se rechazan nombres cortos, largos o con otros caracteres");
        Check(new[] { "admin", "ADMIN", "Administrator", "support", "system", "voca", "Voca_Admin", "v0ca", "adm1n", "admin2", "_voca_", "VocaSupport", "soporte_voca", "5ystem" }
            .All(Voca.Api.Features.Accounts.Usernames.IsReserved),
            "nombres reservados y sus variantes con números, guiones o combinaciones");
    }

    private static async Task Registration()
    {
        await using var api = new Api();
        var http = api.CreateClient();
        async Task<(HttpStatusCode Status, JsonObject? Body)> Post(object body)
        {
            var data = System.Text.Json.JsonSerializer.SerializeToNode(body)!.AsObject();
            data["termsVersion"] = Api.TestTerms;
            data["acceptTerms"] = true;
            var response = await http.PostAsJsonAsync("/api/v1/accounts/register", data);
            var text = await response.Content.ReadAsStringAsync();
            return (response.StatusCode, text.Length > 0 ? JsonNode.Parse(text) as JsonObject : null);
        }

        var (status, body) = await Post(new { username = "a b", email = "sin-arroba", password = "corta", confirmPassword = "corta" });
        Check(status == HttpStatusCode.BadRequest && body!["errors"]!["username"] is not null && body["errors"]!["email"] is not null &&
            body["errors"]!["password"] is not null && await api.Count<VocaUser>() == 0, "registro inválido: errores por campo y ninguna cuenta");
        (status, body) = await Post(new { username = "Voca_Admin", email = "a@voca.test", password = Password, confirmPassword = Password });
        Check(status == HttpStatusCode.BadRequest && body!["errors"]!["username"] is not null, "el servidor rechaza nombres reservados");
        (status, body) = await Post(new { username = "ana", email = "ana@voca.test", password = "catorce_letras", confirmPassword = "catorce_letras" });
        Check(status == HttpStatusCode.BadRequest && body!["errors"]!["password"] is not null, "contraseña de 14 caracteres rechazada");
        (status, body) = await Post(new { username = "ana", email = "ana@voca.test", password = Password, confirmPassword = Other });
        Check(status == HttpStatusCode.BadRequest && body!["errors"]!["confirmPassword"] is not null, "la confirmación de contraseña debe coincidir");
        (status, _) = await Post(new { username = "ana", email = "ana@voca.test", password = new string('a', 129), confirmPassword = new string('a', 129) });
        Check(status == HttpStatusCode.BadRequest && api.Mail.Sent.Count == 0, "contraseña de más de 128 caracteres rechazada");

        // Solo minúsculas y espacios, 15 caracteres: sin reglas de composición. El rol enviado se ignora.
        (status, body) = await Post(new { username = "Ana", email = "Ana@Voca.Test", password = "quince letras aa", confirmPassword = "quince letras aa", role = "Administrator", roles = new[] { "Administrator" } });
        var ana = await api.User("ana");
        Check(status == HttpStatusCode.Accepted && ana is { EmailConfirmed: false, UserName: "Ana", Status: AccountStatus.Active } &&
            ana.PasswordHash is { Length: > 20 } hash && !hash.Contains("quince") && ana.Id.Version == 7 &&
            ana.CreatedAtUtc == api.Time.GetUtcNow().UtcDateTime && (await api.Roles("ana")).SequenceEqual(["User"]),
            "registro válido: cuenta pendiente, contraseña hasheada, Id estable y solo el rol User");
        var mail = api.Mail.Sent.Single();
        Check(mail.To == "Ana@Voca.Test" && mail.Html.Contains("Voca") && mail.Html.Contains("@Ana") && mail.Text.Contains("24 horas") &&
            mail.Text.Contains("ignorá este mensaje") && mail.Text.Contains("/account/confirm-email?userId=") &&
            !mail.Text.Contains("quince") && !mail.Html.Contains("quince"),
            "correo de confirmación con identidad, usuario, enlace, vencimiento y aviso para ignorarlo");
        string long64 = string.Concat(Enumerable.Repeat("frase larga ", 6))[..64];
        (status, _) = await Post(new { username = "largo", email = "largo@voca.test", password = long64, confirmPassword = long64 });
        Check(status == HttpStatusCode.Accepted && await api.User("largo") is not null, "se admiten frases de 64 caracteres");

        (status, body) = await Post(new { username = "ANA", email = "otra@voca.test", password = Password, confirmPassword = Password });
        Check(status == HttpStatusCode.BadRequest && body!["errors"]!["username"] is not null && await api.Count<VocaUser>() == 2,
            "el nombre de usuario es único sin distinguir mayúsculas");
        int sent = api.Mail.Sent.Count;
        (status, body) = await Post(new { username = "otra_ana", email = "ana@voca.test", password = Password, confirmPassword = Password });
        Check(status == HttpStatusCode.Accepted && await api.Count<VocaUser>() == 2 && await api.User("otra_ana") is null &&
            api.Mail.Sent.Count == sent + 1 && api.Mail.Sent[^1].To == "Ana@Voca.Test" && api.Mail.Sent[^1].Subject.Contains("Confirmá"),
            "un correo ya registrado responde igual, no duplica la cuenta y reenvía la confirmación a su dueño");

        // Sin confirmar no hay sesión ni perfil público.
        var browser = Flow.Browser(api);
        var attempt = await Flow.Authorize(browser, "ana", "quince letras aa");
        Check(attempt.Code is null && attempt.Html.Contains("Todavía no confirmaste tu correo") && attempt.Html.Contains("Reenviar confirmación"),
            "una cuenta sin confirmar no obtiene un código de autorización");
        attempt = await Flow.Authorize(Flow.Browser(api), "ana", "contraseña incorrecta y larga");
        Check(attempt.Code is null && attempt.Html.Contains("Usuario o contraseña incorrectos") && !attempt.Html.Contains("confirmaste"),
            "con la contraseña equivocada no se revela que la cuenta está sin confirmar");
        Check((await http.GetAsync("/api/v1/users/ana")).StatusCode == HttpStatusCode.NotFound, "sin confirmar no hay perfil público");

        // Falla del proveedor: la cuenta queda creada y el reenvío no la duplica.
        api.Mail.Fail = true;
        (status, _) = await Post(new { username = "beto", email = "beto@voca.test", password = Password, confirmPassword = Password });
        Check(status == HttpStatusCode.Accepted && await api.User("beto") is { EmailConfirmed: false }, "si el correo falla, la cuenta queda pendiente");
        api.Mail.Fail = false;
        sent = api.Mail.Sent.Count;
        var resend = await http.PostAsJsonAsync("/api/v1/accounts/resend-confirmation", new { email = "beto@voca.test" });
        var unknown = await http.PostAsJsonAsync("/api/v1/accounts/resend-confirmation", new { email = "nadie@voca.test" });
        Check(resend.StatusCode == HttpStatusCode.Accepted && unknown.StatusCode == HttpStatusCode.Accepted &&
            await resend.Content.ReadAsStringAsync() == await unknown.Content.ReadAsStringAsync() &&
            api.Mail.Sent.Count == sent + 1 && api.Mail.Sent[^1].To == "beto@voca.test" && await api.Count<VocaUser>() == 3,
            "reenviar la confirmación no duplica usuarios y responde igual para correos desconocidos");

        // El enlace exige una acción explícita: abrirlo (como haría un escáner) no confirma.
        string link = Flow.Link(api.Mail.Sent[^1]);
        var page = await browser.GetAsync(link);
        string html = await page.Content.ReadAsStringAsync();
        Check(page.IsSuccessStatusCode && html.Contains("Confirmar correo") && await api.User("beto") is { EmailConfirmed: false } &&
            page.Headers.CacheControl?.NoStore == true && page.Headers.GetValues("Referrer-Policy").Single() == "no-referrer" &&
            page.Headers.GetValues("Content-Security-Policy").Single().Contains("default-src 'none'"),
            "abrir el enlace no confirma la cuenta; la pantalla no se guarda en caché ni filtra la dirección");
        var bad = await Flow.Submit(browser, link.Replace("token=", "token=AAAA"), []);
        Check((await bad.Content.ReadAsStringAsync()).Contains("no es válido o venció") && await api.User("beto") is { EmailConfirmed: false },
            "un token alterado no confirma");
        var confirmed = await Flow.Submit(browser, link, []);
        Check((await confirmed.Content.ReadAsStringAsync()).Contains("quedó confirmado") && await api.User("beto") is { EmailConfirmed: true },
            "confirmar con el botón habilita la cuenta");
        var profile = await http.GetFromJsonAsync<JsonObject>("/api/v1/users/BETO");
        Check(profile!.Select(p => p.Key).Order().SequenceEqual(["displayName", "id", "username"]) && (string?)profile!["username"] == "beto",
            "el perfil público expone solo identificador, nombre de usuario y nombre visible");

        // Una cuenta confirmada: el intento de registro con su correo avisa al dueño, sin crear nada.
        sent = api.Mail.Sent.Count;
        (status, _) = await Post(new { username = "beto2", email = "beto@voca.test", password = Password, confirmPassword = Password });
        Check(status == HttpStatusCode.Accepted && await api.User("beto2") is null && api.Mail.Sent.Count == sent + 1 &&
            api.Mail.Sent[^1].Subject.Contains("Ya tenés una cuenta"), "registro con el correo de una cuenta confirmada: misma respuesta y aviso al dueño");

        // Una cuenta que nunca se confirmó libera su nombre y su correo cuando vence el enlace.
        api.Time.Advance(TimeSpan.FromHours(25));
        (status, _) = await Post(new { username = "ana", email = "nueva-ana@voca.test", password = Password, confirmPassword = Password });
        Check(status == HttpStatusCode.Accepted && await api.User("ana") is { Email: "nueva-ana@voca.test" },
            "una cuenta sin confirmar y vencida no retiene el nombre de usuario");
        var openApi = await http.GetStringAsync("/openapi/v1.json");
        Check(new[] { "/api/v1/accounts/register", "/api/v1/accounts/resend-confirmation", "/api/v1/accounts/forgot-password",
            "/api/v1/accounts/reset-password", "/api/v1/accounts/me", "/api/v1/accounts/me/change-password",
            "/api/v1/accounts/me/revoke-sessions", "/api/v1/users/{username}", "/api/v1/catalog/resolve" }.All(openApi.Contains),
            "OpenAPI documenta los endpoints de cuentas junto al catálogo");
    }

    private static async Task RegistrationGates()
    {
        await using (var api = new Api())
        {
            api.Mail.IsConfigured = false;
            var http = api.CreateClient();
            var closed = await http.PostAsJsonAsync("/api/v1/accounts/register", new { username = "ana", email = "ana@voca.test", password = Password, confirmPassword = Password });
            var page = await http.GetStringAsync("/account/register");
            Check(closed.StatusCode == HttpStatusCode.ServiceUnavailable && await api.Count<VocaUser>() == 0 && page.Contains("todavía no está habilitado"),
                "sin proveedor de correo el registro permanece cerrado");
        }
        await using (var api = new Api())
        {
            var http = api.CreateClient();
            var seed = api.Services.GetRequiredService<Voca.Api.Infrastructure.Authentication.IdentitySeedState>();
            bool seeded = seed.Ready;
            seed.Ready = false;
            var early = await http.PostAsJsonAsync("/api/v1/accounts/register", new { username = "ana", email = "ana@voca.test", password = Password, confirmPassword = Password, acceptTerms = true, termsVersion = Api.TestTerms });
            int during = await api.Count<VocaUser>();
            seed.Ready = true;
            var later = await http.PostAsJsonAsync("/api/v1/accounts/register", new { username = "ana", email = "ana@voca.test", password = Password, confirmPassword = Password, acceptTerms = true, termsVersion = Api.TestTerms });
            Check(seeded && early.StatusCode == HttpStatusCode.ServiceUnavailable && during == 0 && later.StatusCode == HttpStatusCode.Accepted &&
                (await api.Roles("ana")).SequenceEqual(["User"]),
                "hasta que los roles estén en la base el registro permanece cerrado y no deja cuentas a medias");
        }
        await using (var api = new Api(settings: new()
        {
            ["Accounts:TermsUrl"] = "https://voca.test/terminos", ["Accounts:PrivacyUrl"] = "https://voca.test/privacidad", ["Accounts:TermsVersion"] = "2027-01"
        }))
        {
            var http = api.CreateClient();
            var refused = await http.PostAsJsonAsync("/api/v1/accounts/register", new { username = "ana", email = "ana@voca.test", password = Password, confirmPassword = Password });
            var accepted = await http.PostAsJsonAsync("/api/v1/accounts/register", new { username = "ana", email = "ana@voca.test", password = Password, confirmPassword = Password, acceptTerms = true, termsVersion = "2027-01" });
            var page = await http.GetStringAsync("/account/register");
            Check(refused.StatusCode == HttpStatusCode.BadRequest && accepted.StatusCode == HttpStatusCode.Accepted &&
                await api.User("ana") is { TermsVersion: "2027-01", TermsAcceptedAtUtc: not null } &&
                page.Contains("https://voca.test/terminos") && page.Contains("https://voca.test/privacidad"),
                "con términos publicados, el registro exige aceptarlos y guarda la versión aceptada");
        }
        await using (var api = new Api(settings: new() { ["Accounts:TermsVersion"] = "" }))
        {
            var http = api.CreateClient();
            var page = await http.GetStringAsync("/account/register");
            var response = await http.PostAsJsonAsync("/api/v1/accounts/register", new { username = "ana", email = "ana@voca.test",
                password = Password, confirmPassword = Password, acceptTerms = true, termsVersion = Api.TestTerms });
            Check(!page.Contains("Acepto los") && response.StatusCode == HttpStatusCode.ServiceUnavailable &&
                await api.Count<VocaUser>() == 0 && api.Mail.Sent.Count == 0,
                "sin versión no se ofrece el alta ni se puede crear una cuenta por JSON");
        }
    }

    private static async Task SignIn()
    {
        await using var api = new Api();
        var http = api.CreateClient();
        await Flow.Register(api, "ana", "ana@voca.test", Password);

        var discovery = await http.GetFromJsonAsync<JsonObject>("/.well-known/openid-configuration");
        var grants = discovery!["grant_types_supported"]!.AsArray().Select(g => g!.GetValue<string>()).Order().ToArray();
        Check(discovery["issuer"]!.GetValue<string>() == "https://localhost/" && grants.SequenceEqual(["authorization_code", "refresh_token"]) &&
            discovery["response_types_supported"]!.AsArray().Select(g => g!.GetValue<string>()).SequenceEqual(["code"]) &&
            discovery["code_challenge_methods_supported"]!.AsArray().Any(m => m!.GetValue<string>() == "S256"),
            "descubrimiento OpenID Connect: solo código de autorización y renovación, con PKCE");

        var browser = Flow.Browser(api);
        string query = "client_id=voca-desktop&response_type=code&scope=openid%20offline_access&state=s&nonce=n&redirect_uri=";
        var noPkce = await browser.GetAsync("/connect/authorize?" + query + Uri.EscapeDataString(Flow.Redirect));
        var foreign = await browser.GetAsync("/connect/authorize?" + query + Uri.EscapeDataString("https://evil.test/callback") + "&code_challenge=x&code_challenge_method=S256");
        var localhostName = await browser.GetAsync("/connect/authorize?" + query + Uri.EscapeDataString("http://127.0.0.1.evil.test:5000/callback") + "&code_challenge=x&code_challenge_method=S256");
        var implicitFlow = await browser.GetAsync("/connect/authorize?" + query.Replace("response_type=code", "response_type=token") + Uri.EscapeDataString(Flow.Redirect));
        var unknownClient = await browser.GetAsync("/connect/authorize?" + query.Replace("voca-desktop", "otro") + Uri.EscapeDataString(Flow.Redirect) + "&code_challenge=x&code_challenge_method=S256");
        Check(Flow.IsProtocolError(noPkce) && Flow.IsProtocolError(implicitFlow), "se rechazan la autorización sin PKCE y el flujo implícito");
        Check(foreign.StatusCode == HttpStatusCode.BadRequest && localhostName.StatusCode == HttpStatusCode.BadRequest &&
            unknownClient.StatusCode == HttpStatusCode.BadRequest && foreign.Headers.Location is null,
            "un redirect_uri que no es loopback o un cliente desconocido no reciben redirección");

        string same = Flow.Verifier();
        var wrong = await Flow.Authorize(browser, "ana", "contraseña equivocada larga", same);
        var missing = await Flow.Authorize(browser, "nadie", Password, same);
        Check(wrong.Code is null && missing.Code is null && wrong.Html.Contains("Usuario o contraseña incorrectos") &&
            Flow.Strip(wrong.Html) == Flow.Strip(missing.Html),
            "contraseña incorrecta y cuenta inexistente muestran la misma respuesta");

        string verifier = Flow.Verifier();
        var login = await Flow.Authorize(browser, "ANA@voca.test", Password, verifier, redirect: "http://127.0.0.1:49152/callback", state: "estado-1");
        Check(login.Code is { Length: > 20 } && login.Location!.StartsWith("http://127.0.0.1:49152/callback?") && login.State == "estado-1" &&
            login.Location.Contains("iss="),
            "acceso con correo: el código vuelve a la dirección loopback con el puerto elegido y el state original");
        var silent = await browser.GetAsync(Flow.AuthorizeUrl(Flow.Verifier()));
        Check(silent.StatusCode == HttpStatusCode.Redirect && silent.Headers.Location!.ToString().Contains("/account/login"),
            "emitido el código no queda sesión en el navegador: otro inicio vuelve a pedir credenciales");

        var badVerifier = await Flow.Token(http, new() { ["grant_type"] = "authorization_code", ["client_id"] = "voca-desktop", ["code"] = login.Code!, ["redirect_uri"] = "http://127.0.0.1:49152/callback", ["code_verifier"] = Flow.Verifier() });
        Check(badVerifier.Status == HttpStatusCode.BadRequest && badVerifier.Body["error"]!.GetValue<string>() == "invalid_grant", "un code_verifier distinto no canjea el código");
        login = await Flow.Authorize(browser, "ana", Password, verifier);
        var otherRedirect = await Flow.Token(http, new() { ["grant_type"] = "authorization_code", ["client_id"] = "voca-desktop", ["code"] = login.Code!, ["redirect_uri"] = "http://127.0.0.1:1/otra", ["code_verifier"] = verifier });
        Check(otherRedirect.Status == HttpStatusCode.BadRequest, "el canje exige el mismo redirect_uri de la autorización");
        login = await Flow.Authorize(browser, "ana", Password, verifier);
        var tokens = await Flow.Token(http, Flow.CodeGrant(login.Code!, verifier));
        Check(tokens.Status == HttpStatusCode.OK && tokens.Body["access_token"] is not null && tokens.Body["refresh_token"] is not null &&
            tokens.Body["id_token"] is not null && tokens.Body["expires_in"]!.GetValue<int>() is > 890 and <= 900 &&
            tokens.Body["token_type"]!.GetValue<string>() == "Bearer", "canje correcto: access token de 15 minutos, refresh token e id_token");
        var idClaims = Flow.JwtPayload(tokens.Body["id_token"]!.GetValue<string>());
        Check(idClaims["sub"]!.GetValue<string>() == (await api.User("ana"))!.Id.ToString() && idClaims["nonce"]!.GetValue<string>() == "n1" &&
            idClaims["iss"]!.GetValue<string>() == "https://localhost/" && idClaims["aud"]!.GetValue<string>() == "voca-desktop" &&
            idClaims["email"] is null && !tokens.Body.ToJsonString().Contains("voca.test"),
            "el id_token identifica a la cuenta por su Id y no lleva el correo");
        var passwordGrant = await Flow.Token(http, new() { ["grant_type"] = "password", ["client_id"] = "voca-desktop", ["username"] = "ana", ["password"] = Password });
        Check(passwordGrant.Status == HttpStatusCode.BadRequest && passwordGrant.Body["error"]!.GetValue<string>() is "unsupported_grant_type" or "unauthorized_client",
            "el endpoint de tokens no acepta usuario y contraseña");

        string access = tokens.Body["access_token"]!.GetValue<string>();
        var me = await Flow.Get(http, "/api/v1/accounts/me", access);
        var anonymous = await http.GetAsync("/api/v1/accounts/me");
        var garbage = await Flow.Get(http, "/api/v1/accounts/me", "no-es-un-token");
        var withCookieOnly = await browser.GetAsync("/api/v1/accounts/me");
        Check(me.Status == HttpStatusCode.OK && me.Body!["username"]!.GetValue<string>() == "ana" && me.Body["email"]!.GetValue<string>() == "ana@voca.test" &&
            me.Body["emailConfirmed"]!.GetValue<bool>() && me.Body["roles"]!.AsArray().Single()!.GetValue<string>() == "User" &&
            anonymous.StatusCode == HttpStatusCode.Unauthorized && garbage.Status == HttpStatusCode.Unauthorized &&
            withCookieOnly.StatusCode == HttpStatusCode.Unauthorized && anonymous.Headers.Location is null,
            "el perfil personal exige un access token válido; sin él responde 401 sin redirigir");
        var replay = await Flow.Token(http, Flow.CodeGrant(login.Code!, verifier));
        Check(replay.Status == HttpStatusCode.BadRequest && replay.Body["error"]!.GetValue<string>() == "invalid_grant" &&
            (await Flow.Get(http, "/api/v1/accounts/me", access)).Status == HttpStatusCode.Unauthorized,
            "un código de autorización sirve una sola vez: reutilizarlo revoca los tokens que había emitido");
        var catalog = await http.PostAsJsonAsync("/api/v1/catalog/resolve", new { provider = "youtube", externalId = "abcdefghijk", title = "Tema" });
        Check(catalog.IsSuccessStatusCode && (await http.GetAsync("/health")).IsSuccessStatusCode, "el catálogo sigue funcionando sin autenticación");

        // Bloqueo temporal tras intentos fallidos.
        await Flow.Register(api, "beto", "beto@voca.test", Password);
        for (int i = 0; i < 5; i++) await Flow.Authorize(Flow.Browser(api), "beto", "contraseña equivocada larga");
        var locked = await Flow.Authorize(Flow.Browser(api), "beto", Password);
        Check(locked.Code is null && locked.Html.Contains("Usuario o contraseña incorrectos") && await api.User("beto") is { LockoutEnd: not null },
            "tras cinco intentos fallidos la cuenta se bloquea y ni la contraseña correcta entra");
        await api.Update("beto", u => u.LockoutEnd = null);
        await api.Update("beto", u => u.Status = AccountStatus.Suspended);
        var suspended = await Flow.Authorize(Flow.Browser(api), "beto", Password);
        Check(suspended.Code is null, "una cuenta suspendida no inicia sesión");
    }

    // Comportamiento real de OpenIddict: rotación, reutilización, revocación y validación contra la base.
    private static async Task Sessions()
    {
        await using var api = new Api(settings: new() { ["Accounts:RefreshReuseLeewaySeconds"] = "0" });
        var http = api.CreateClient();
        await Flow.Register(api, "ana", "ana@voca.test", Password);

        var first = await Flow.SignIn(api, "ana", Password);
        var second = await Flow.Refresh(http, first.Refresh);
        Check(second.Tokens is { } rotated && rotated.Refresh != first.Refresh && rotated.Access != first.Access &&
            (await Flow.Get(http, "/api/v1/accounts/me", rotated.Access)).Status == HttpStatusCode.OK,
            "renovar entrega un access token y un refresh token nuevos");
        var reuse = await Flow.Refresh(http, first.Refresh);
        var afterReuse = await Flow.Refresh(http, second.Tokens!.Refresh);
        Check(reuse.Tokens is null && reuse.Error == "invalid_grant" && afterReuse.Tokens is null &&
            (await Flow.Get(http, "/api/v1/accounts/me", second.Tokens.Access)).Status == HttpStatusCode.Unauthorized,
            "reutilizar un refresh token ya canjeado revoca toda la sesión: ni el token nuevo ni su access token sirven");

        // Cierre de sesión individual desde la app: revocación estándar del refresh token.
        var desktop = await Flow.SignIn(api, "ana", Password);
        var laptop = await Flow.SignIn(api, "ana", Password);
        var revoke = await http.PostAsync("/connect/revoke", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["client_id"] = "voca-desktop", ["token"] = desktop.Refresh, ["token_type_hint"] = "refresh_token"
        }));
        Check(revoke.IsSuccessStatusCode && (await Flow.Refresh(http, desktop.Refresh)).Tokens is null &&
            (await Flow.Get(http, "/api/v1/accounts/me", desktop.Access)).Status == HttpStatusCode.Unauthorized &&
            (await Flow.Get(http, "/api/v1/accounts/me", laptop.Access)).Status == HttpStatusCode.OK,
            "cerrar una sesión invalida su refresh token y su access token, y no afecta a las demás");

        // Cambio de contraseña con la sesión activa: conserva la actual y cierra las otras.
        var third = await Flow.SignIn(api, "ana", Password);
        var wrongCurrent = await Flow.Send(http, HttpMethod.Post, "/api/v1/accounts/me/change-password", third.Access,
            new { currentPassword = "no es la actual, pero larga", newPassword = Other, confirmPassword = Other });
        int sent = api.Mail.Sent.Count;
        var changed = await Flow.Send(http, HttpMethod.Post, "/api/v1/accounts/me/change-password", third.Access,
            new { currentPassword = Password, newPassword = Other, confirmPassword = Other });
        Check(wrongCurrent.Status == HttpStatusCode.BadRequest && wrongCurrent.Body!["errors"]!["currentPassword"] is not null &&
            changed.Status == HttpStatusCode.NoContent && api.Mail.Sent.Count == sent + 1 && api.Mail.Sent[^1].Subject.Contains("Cambiaste tu contraseña") &&
            (await Flow.Get(http, "/api/v1/accounts/me", third.Access)).Status == HttpStatusCode.OK &&
            (await Flow.Refresh(http, third.Refresh)).Tokens is not null &&
            (await Flow.Get(http, "/api/v1/accounts/me", laptop.Access)).Status == HttpStatusCode.Unauthorized &&
            (await Flow.Refresh(http, laptop.Refresh)).Tokens is null,
            "cambiar la contraseña pide la actual, avisa por correo, conserva esta sesión y cierra las demás");
        Check((await Flow.Authorize(Flow.Browser(api), "ana", Password)).Code is null && (await Flow.Authorize(Flow.Browser(api), "ana", Other)).Code is not null,
            "la contraseña anterior deja de servir");

        // Cerrar todas las sesiones.
        var a = await Flow.SignIn(api, "ana", Other);
        var b = await Flow.SignIn(api, "ana", Other);
        var all = await Flow.Send(http, HttpMethod.Post, "/api/v1/accounts/me/revoke-sessions", a.Access, null);
        Check(all.Status == HttpStatusCode.NoContent &&
            (await Flow.Get(http, "/api/v1/accounts/me", a.Access)).Status == HttpStatusCode.Unauthorized &&
            (await Flow.Get(http, "/api/v1/accounts/me", b.Access)).Status == HttpStatusCode.Unauthorized &&
            (await Flow.Refresh(http, a.Refresh)).Tokens is null && (await Flow.Refresh(http, b.Refresh)).Tokens is null,
            "cerrar todas las sesiones invalida los tokens de cada una");

        // Una sesión del navegador a medio camino tampoco sobrevive a la revocación.
        var browser = Flow.Browser(api);
        var pending = await Flow.Authorize(browser, "ana", Other, stopBeforeCode: true);
        var active = await Flow.SignIn(api, "ana", Other);
        await Flow.Send(http, HttpMethod.Post, "/api/v1/accounts/me/revoke-sessions", active.Access, null);
        var resumed = await browser.GetAsync(pending.Location);
        Check(resumed.StatusCode == HttpStatusCode.Redirect && resumed.Headers.Location!.ToString().Contains("/account/login"),
            "revocar las sesiones invalida también una cookie de acceso pendiente en el navegador");

        // Si la cuenta deja de poder iniciar sesión, la renovación se rechaza.
        var last = await Flow.SignIn(api, "ana", Other);
        await api.Update("ana", u => u.Status = AccountStatus.Suspended);
        Check((await Flow.Refresh(http, last.Refresh)).Error == "invalid_grant" &&
            (await Flow.Get(http, "/api/v1/accounts/me", last.Access)).Status == HttpStatusCode.Unauthorized,
            "una cuenta suspendida no renueva su sesión ni usa su perfil");
    }

    private static async Task SessionLifetime()
    {
        await using (var api = new Api())
        {
            var http = api.CreateClient();
            await Flow.Register(api, "ana", "ana@voca.test", Password);
            var tokens = await Flow.SignIn(api, "ana", Password);
            api.Time.Advance(TimeSpan.FromMinutes(14));
            bool valid = (await Flow.Get(http, "/api/v1/accounts/me", tokens.Access)).Status == HttpStatusCode.OK;
            api.Time.Advance(TimeSpan.FromMinutes(2));
            Check(valid && (await Flow.Get(http, "/api/v1/accounts/me", tokens.Access)).Status == HttpStatusCode.Unauthorized,
                "el access token vence a los 15 minutos");
            // Dentro del margen, repetir la misma renovación (respuesta perdida) no rompe la sesión.
            var renewed = await Flow.Refresh(http, tokens.Refresh);
            var repeated = await Flow.Refresh(http, tokens.Refresh);
            Check(renewed.Tokens is not null && repeated.Tokens is not null, "una renovación repetida dentro del margen de 30 segundos se acepta");
            api.Time.Advance(TimeSpan.FromSeconds(31));
            Check((await Flow.Refresh(http, tokens.Refresh)).Tokens is null && (await Flow.Refresh(http, renewed.Tokens!.Refresh)).Tokens is null,
                "pasado el margen, reutilizar el refresh token revoca la sesión");

            var idle = await Flow.SignIn(api, "ana", Password);
            api.Time.Advance(TimeSpan.FromDays(29));
            var alive = await Flow.Refresh(http, idle.Refresh);
            api.Time.Advance(TimeSpan.FromDays(31));
            Check(alive.Tokens is not null && (await Flow.Refresh(http, alive.Tokens.Refresh)).Tokens is null,
                "30 días sin renovar vencen la sesión; renovar antes la extiende");
        }
        await using (var api = new Api())
        {
            var http = api.CreateClient();
            await Flow.Register(api, "ana", "ana@voca.test", Password);
            var tokens = await Flow.SignIn(api, "ana", Password);
            // Uso continuo: una renovación cada 20 días. La sesión termina igual a los 90 días.
            for (int day = 20; day <= 80; day += 20)
            {
                api.Time.Advance(TimeSpan.FromDays(20));
                tokens = (await Flow.Refresh(http, tokens.Refresh)).Tokens ?? throw new InvalidOperationException($"FALLÓ: renovación del día {day}");
            }
            api.Time.Advance(TimeSpan.FromDays(9));
            var day89 = await Flow.Refresh(http, tokens.Refresh);
            api.Time.Advance(TimeSpan.FromDays(2));
            var day91 = await Flow.Refresh(http, day89.Tokens!.Refresh);
            Check(day89.Tokens is not null && day91.Tokens is null && day91.Error == "invalid_grant",
                "la sesión dura como máximo 90 días aunque se renueve seguido");
        }
    }

    private static async Task PasswordRecovery()
    {
        await using var api = new Api();
        var http = api.CreateClient();
        await Flow.Register(api, "ana", "ana@voca.test", Password);
        var session = await Flow.SignIn(api, "ana", Password);
        int sent = api.Mail.Sent.Count;

        var unknown = await http.PostAsJsonAsync("/api/v1/accounts/forgot-password", new { email = "nadie@voca.test" });
        var known = await http.PostAsJsonAsync("/api/v1/accounts/forgot-password", new { email = "ANA@voca.test" });
        Check(unknown.StatusCode == HttpStatusCode.Accepted && known.StatusCode == HttpStatusCode.Accepted &&
            await unknown.Content.ReadAsStringAsync() == await known.Content.ReadAsStringAsync() && api.Mail.Sent.Count == sent + 1,
            "recuperar contraseña responde igual exista o no la cuenta, y solo escribe a cuentas reales");
        var mail = api.Mail.Sent[^1];
        string link = Flow.Link(mail);
        Check(mail.To == "ana@voca.test" && mail.Text.Contains("30 minutos") && mail.Text.Contains("@ana") && link.Contains("/account/reset-password?userId="),
            "correo de recuperación con enlace y vencimiento");

        var query = System.Web.HttpUtility.ParseQueryString(link[(link.IndexOf('?') + 1)..]);
        var garbage = await http.PostAsJsonAsync("/api/v1/accounts/reset-password", new { userId = query["userId"], token = "AAAA", password = Other, confirmPassword = Other });
        var weak = await http.PostAsJsonAsync("/api/v1/accounts/reset-password", new { userId = query["userId"], token = query["token"], password = "corta", confirmPassword = "corta" });
        Check(garbage.StatusCode == HttpStatusCode.BadRequest && weak.StatusCode == HttpStatusCode.BadRequest &&
            (await Flow.Get(http, "/api/v1/accounts/me", session.Access)).Status == HttpStatusCode.OK,
            "un token inválido o una contraseña débil no cambian nada");

        var browser = Flow.Browser(api);
        sent = api.Mail.Sent.Count;
        var done = await Flow.Submit(browser, link, new() { ["Password"] = Other, ["ConfirmPassword"] = Other });
        Check((await done.Content.ReadAsStringAsync()).Contains("Tu contraseña se cambió") && api.Mail.Sent.Count == sent + 1 &&
            api.Mail.Sent[^1].Subject.Contains("Cambiaste tu contraseña") &&
            (await Flow.Get(http, "/api/v1/accounts/me", session.Access)).Status == HttpStatusCode.Unauthorized &&
            (await Flow.Refresh(http, session.Refresh)).Tokens is null,
            "restablecer la contraseña confirma el resultado, avisa por correo y revoca las sesiones anteriores");
        var again = await Flow.Submit(browser, link, new() { ["Password"] = Password, ["ConfirmPassword"] = Password });
        Check((await again.Content.ReadAsStringAsync()).Contains("no es válido o venció") &&
            (await Flow.Authorize(Flow.Browser(api), "ana", Password)).Code is null && (await Flow.Authorize(Flow.Browser(api), "ana", Other)).Code is not null,
            "el enlace de recuperación sirve una sola vez");

        // Cambio de contraseña desde la pantalla web: pide las credenciales en el momento.
        var bad = await Flow.Submit(browser, "/account/change-password", new() { ["Identifier"] = "ana", ["CurrentPassword"] = Password, ["NewPassword"] = Password, ["ConfirmPassword"] = Password });
        var ok = await Flow.Submit(browser, "/account/change-password", new() { ["Identifier"] = "ana", ["CurrentPassword"] = Other, ["NewPassword"] = Password, ["ConfirmPassword"] = Password });
        Check((await bad.Content.ReadAsStringAsync()).Contains("Usuario o contraseña incorrectos") && (await ok.Content.ReadAsStringAsync()).Contains("Tu contraseña se cambió") &&
            (await Flow.Authorize(Flow.Browser(api), "ana", Password)).Code is not null,
            "la pantalla de cambio de contraseña exige la contraseña actual");

        // Sin el token antifalsificación, un formulario enviado desde otro sitio no hace nada.
        var forged = await browser.PostAsync("/account/forgot-password", new FormUrlEncodedContent(new Dictionary<string, string> { ["Email"] = "ana@voca.test" }));
        Check(forged.StatusCode == HttpStatusCode.BadRequest, "los formularios exigen el token antifalsificación");
    }

    private static async Task ProfileAndDeletion()
    {
        await using var api = new Api();
        var http = api.CreateClient();
        await Flow.Register(api, "ana", "ana@voca.test", Password);
        await Flow.Register(api, "beto", "beto@voca.test", Password);
        var ana = await Flow.SignIn(api, "ana", Password);
        var beto = await Flow.SignIn(api, "beto", Password);
        var betoId = (await api.User("beto"))!.Id;

        // El cuerpo no puede elegir otra cuenta ni cambiar el nombre de usuario, el correo o el rol.
        var patched = await Flow.Send(http, HttpMethod.Patch, "/api/v1/accounts/me", ana.Access,
            new { displayName = "  Ana\u0000 María  ", id = betoId, username = "otra", email = "x@voca.test", roles = new[] { "Administrator" } });
        Check(patched.Status == HttpStatusCode.OK && patched.Body!["displayName"]!.GetValue<string>() == "Ana María" &&
            patched.Body["username"]!.GetValue<string>() == "ana" && patched.Body["email"]!.GetValue<string>() == "ana@voca.test" &&
            await api.User("beto") is { DisplayName: null } && (await api.Roles("ana")).SequenceEqual(["User"]),
            "solo se modifica el nombre visible de la cuenta autenticada");
        var tooLong = await Flow.Send(http, HttpMethod.Patch, "/api/v1/accounts/me", ana.Access, new { displayName = new string('a', 51) });
        var cleared = await Flow.Send(http, HttpMethod.Patch, "/api/v1/accounts/me", beto.Access, new { displayName = "" });
        var raw = await http.GetStringAsync("/api/v1/users/ana");
        Check(tooLong.Status == HttpStatusCode.BadRequest && cleared.Status == HttpStatusCode.OK && cleared.Body!["displayName"] is null &&
            raw.Contains("Ana María") && !raw.Contains("voca.test") && !raw.Contains("role", StringComparison.OrdinalIgnoreCase) &&
            (await http.GetAsync("/api/v1/users/no_existe")).StatusCode == HttpStatusCode.NotFound,
            "nombre visible de hasta 50 caracteres; el perfil público no expone el correo");

        var wrong = await Flow.Send(http, HttpMethod.Delete, "/api/v1/accounts/me", ana.Access, new { currentPassword = "no es la contraseña real" });
        int sent = api.Mail.Sent.Count;
        var deleted = await Flow.Send(http, HttpMethod.Delete, "/api/v1/accounts/me", ana.Access, new { currentPassword = Password });
        Check(wrong.Status == HttpStatusCode.BadRequest && deleted.Status == HttpStatusCode.NoContent && await api.User("ana") is null &&
            api.Mail.Sent.Count == sent + 1 && api.Mail.Sent[^1].To == "ana@voca.test" && api.Mail.Sent[^1].Subject.Contains("se eliminó") &&
            (await Flow.Get(http, "/api/v1/accounts/me", ana.Access)).Status == HttpStatusCode.Unauthorized &&
            (await Flow.Refresh(http, ana.Refresh)).Tokens is null && (await http.GetAsync("/api/v1/users/ana")).StatusCode == HttpStatusCode.NotFound &&
            (await Flow.Get(http, "/api/v1/accounts/me", beto.Access)).Status == HttpStatusCode.OK,
            "eliminar la cuenta pide la contraseña, la borra, invalida sus sesiones y confirma por correo");
        Check(await api.Any(db => !db.Set<OpenIddict.EntityFrameworkCore.Models.OpenIddictEntityFrameworkCoreToken>().AsEnumerable()
            .Any(t => t.Subject == betoId.ToString() && t.Status == "revoked")), "eliminar una cuenta no toca las sesiones de otras");

        var browser = Flow.Browser(api);
        var unconfirmed = await Flow.Submit(browser, "/account/delete", new() { ["Identifier"] = "beto", ["Password"] = Password });
        var gone = await Flow.Submit(browser, "/account/delete", new() { ["Identifier"] = "beto", ["Password"] = Password, ["Confirm"] = "true" });
        Check((await unconfirmed.Content.ReadAsStringAsync()).Contains("Marcá la casilla") && (await gone.Content.ReadAsStringAsync()).Contains("Tu cuenta se eliminó") &&
            await api.User("beto") is null && (await Flow.Get(http, "/api/v1/accounts/me", beto.Access)).Status == HttpStatusCode.Unauthorized,
            "la pantalla de eliminación exige credenciales y una confirmación explícita");
        Check(await api.Any(db => db.Roles.Count() == 3 && !db.UserRoles.Any()),
            "los roles User, Moderator y Administrator existen y no queda ninguna asignación huérfana");
    }

    private static async Task AccountThrottling()
    {
        await using var api = new Api(settings: new() { ["ApiLimits:AccountsPerMinute"] = "2", ["ApiLimits:SignInPerMinute"] = "3", ["Accounts:EmailCooldownSeconds"] = "60" });
        var http = api.CreateClient();
        await Flow.Register(api, "ana", "ana@voca.test", Password);
        int sent = api.Mail.Sent.Count;
        var statuses = new List<HttpStatusCode>();
        for (int i = 0; i < 3; i++)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/accounts/forgot-password") { Content = JsonContent.Create(new { email = "ana@voca.test" }) };
            request.Headers.Add(RemoteAddressFilter.Header, "203.0.113.20");
            statuses.Add((await http.SendAsync(request)).StatusCode);
        }
        Check(statuses is [HttpStatusCode.Accepted, HttpStatusCode.Accepted, HttpStatusCode.TooManyRequests] && api.Mail.Sent.Count == sent + 1,
            "recuperación limitada por IP, y un solo correo por cuenta dentro del minuto de espera");
        var pages = new List<HttpStatusCode>();
        for (int i = 0; i < 4; i++)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, "/account/register");
            request.Headers.Add(RemoteAddressFilter.Header, "203.0.113.21");
            pages.Add((await http.SendAsync(request)).StatusCode);
        }
        Check(pages.All(p => p == HttpStatusCode.OK), "mostrar un formulario no consume el límite");
        var tokenStatuses = new List<HttpStatusCode>();
        for (int i = 0; i < 4; i++)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, "/connect/token")
            {
                Content = new FormUrlEncodedContent(new Dictionary<string, string> { ["grant_type"] = "refresh_token", ["client_id"] = "voca-desktop", ["refresh_token"] = "x" })
            };
            request.Headers.Add(RemoteAddressFilter.Header, "203.0.113.22");
            tokenStatuses.Add((await http.SendAsync(request)).StatusCode);
        }
        Check(tokenStatuses is [HttpStatusCode.BadRequest, HttpStatusCode.BadRequest, HttpStatusCode.BadRequest, HttpStatusCode.TooManyRequests],
            "el endpoint de tokens tiene límite por IP");
    }
}

internal sealed record Tokens(string Access, string Refresh, string? Id);

internal sealed record AuthorizeResult(string? Code, string? State, string? Location, string Html);

// Recorre las pantallas y endpoints reales como lo harían un navegador y un cliente OAuth.
internal static partial class Flow
{
    public const string Redirect = "http://127.0.0.1:53127/callback";

    public static HttpClient Browser(Api api) => api.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, BaseAddress = new Uri("https://localhost") });

    public static string Verifier() => Base64Url(RandomNumberGenerator.GetBytes(32));

    public static string AuthorizeUrl(string verifier, string redirect = Redirect, string state = "estado") =>
        "/connect/authorize?client_id=voca-desktop&response_type=code&scope=openid%20profile%20offline_access" +
        $"&redirect_uri={Uri.EscapeDataString(redirect)}&code_challenge={Base64Url(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)))}" +
        $"&code_challenge_method=S256&state={state}&nonce=n1";

    public static async Task<AuthorizeResult> Authorize(HttpClient browser, string identifier, string password, string? verifier = null,
        string redirect = Redirect, string state = "estado", bool stopBeforeCode = false)
    {
        var start = await browser.GetAsync(AuthorizeUrl(verifier ?? Verifier(), redirect, state));
        if (start.StatusCode != HttpStatusCode.Redirect) throw new InvalidOperationException($"authorize: {(int)start.StatusCode} {await start.Content.ReadAsStringAsync()}");
        string login = Local(browser, start.Headers.Location!);
        if (!login.StartsWith("/account/login?")) throw new InvalidOperationException("authorize no llevó a la pantalla de acceso: " + login);
        var posted = await Submit(browser, login, new() { ["Identifier"] = identifier, ["Password"] = password });
        if (posted.StatusCode != HttpStatusCode.Redirect) return new(null, null, null, WebUtility.HtmlDecode(await posted.Content.ReadAsStringAsync()));
        string back = Local(browser, posted.Headers.Location!);
        if (stopBeforeCode) return new(null, null, back, "");
        var issued = await browser.GetAsync(back);
        if (issued.StatusCode != HttpStatusCode.Redirect) return new(null, null, null, await issued.Content.ReadAsStringAsync());
        var location = issued.Headers.Location!;
        if (!location.IsAbsoluteUri) return new(null, null, location.OriginalString, ""); // Revisión de términos antes del código.
        var query = System.Web.HttpUtility.ParseQueryString(location.Query);
        return new(query["code"], query["state"], location.ToString(), "");
    }

    public static Dictionary<string, string> CodeGrant(string code, string verifier, string redirect = Redirect) => new()
    {
        ["grant_type"] = "authorization_code", ["client_id"] = "voca-desktop", ["code"] = code, ["redirect_uri"] = redirect, ["code_verifier"] = verifier
    };

    public static async Task<(HttpStatusCode Status, JsonObject Body)> Token(HttpClient http, Dictionary<string, string> form)
    {
        var response = await http.PostAsync("/connect/token", new FormUrlEncodedContent(form));
        var text = await response.Content.ReadAsStringAsync();
        return (response.StatusCode, text.StartsWith('{') ? JsonNode.Parse(text)!.AsObject() : new JsonObject { ["raw"] = text });
    }

    public static async Task<Tokens> SignIn(Api api, string identifier, string password)
    {
        string verifier = Verifier();
        var result = await Authorize(Browser(api), identifier, password, verifier);
        if (result.Code is null) throw new InvalidOperationException("inicio de sesión rechazado: " + Strip(result.Html));
        var (status, body) = await Token(api.CreateClient(), CodeGrant(result.Code, verifier));
        if (status != HttpStatusCode.OK) throw new InvalidOperationException("canje rechazado: " + body.ToJsonString());
        return Read(body);
    }

    public static async Task<(Tokens? Tokens, string? Error)> Refresh(HttpClient http, string refreshToken)
    {
        var (status, body) = await Token(http, new() { ["grant_type"] = "refresh_token", ["client_id"] = "voca-desktop", ["refresh_token"] = refreshToken });
        return status == HttpStatusCode.OK ? (Read(body), null) : (null, body["error"]?.GetValue<string>() ?? status.ToString());
    }

    public static Task<(HttpStatusCode Status, JsonObject? Body)> Get(HttpClient http, string url, string accessToken) =>
        Send(http, HttpMethod.Get, url, accessToken, null);

    public static async Task<(HttpStatusCode Status, JsonObject? Body)> Send(HttpClient http, HttpMethod method, string url, string accessToken, object? body)
    {
        using var request = new HttpRequestMessage(method, url) { Content = body is null ? null : JsonContent.Create(body) };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        var response = await http.SendAsync(request);
        var text = await response.Content.ReadAsStringAsync();
        return (response.StatusCode, text.StartsWith('{') ? JsonNode.Parse(text)!.AsObject() : null);
    }

    // Abre la pantalla, conserva sus campos ocultos (incluido el token antifalsificación) y la envía.
    public static async Task<HttpResponseMessage> Submit(HttpClient browser, string url, Dictionary<string, string> fields)
    {
        var page = await browser.GetAsync(url);
        string html = await page.Content.ReadAsStringAsync();
        if (!page.IsSuccessStatusCode) throw new InvalidOperationException($"{url}: {(int)page.StatusCode}");
        var form = new Dictionary<string, string>();
        foreach (Match input in InputTag().Matches(html))
        {
            var name = NameAttribute().Match(input.Value);
            var value = ValueAttribute().Match(input.Value);
            if (name.Success && input.Value.Contains("type=\"hidden\"") && value.Success)
                form[name.Groups[1].Value] = WebUtility.HtmlDecode(value.Groups[1].Value);
        }
        foreach (var (key, value) in fields) form[key] = value;
        return await browser.PostAsync(url, new FormUrlEncodedContent(form));
    }

    // Registra y confirma una cuenta por el camino real: API, correo y botón de confirmación.
    public static async Task Register(Api api, string username, string email, string password)
    {
        int before = api.Mail.Sent.Count;
        var response = await api.CreateClient().PostAsJsonAsync("/api/v1/accounts/register", new { username, email, password, confirmPassword = password, acceptTerms = true, termsVersion = Api.TestTerms });
        if (response.StatusCode != HttpStatusCode.Accepted || api.Mail.Sent.Count != before + 1)
            throw new InvalidOperationException($"registro de {username}: {(int)response.StatusCode} {await response.Content.ReadAsStringAsync()}");
        var confirmed = await Submit(Browser(api), Link(api.Mail.Sent[^1]), []);
        if (!(await confirmed.Content.ReadAsStringAsync()).Contains("quedó confirmado")) throw new InvalidOperationException($"confirmación de {username}");
    }

    public static string Link(EmailMessage message)
    {
        var match = LinkPattern().Match(message.Text);
        if (!match.Success) throw new InvalidOperationException("el correo no tiene enlace: " + message.Subject);
        var uri = new Uri(match.Value);
        return uri.PathAndQuery;
    }

    public static bool IsProtocolError(HttpResponseMessage response) => response.StatusCode == HttpStatusCode.BadRequest ||
        (response.StatusCode == HttpStatusCode.Redirect && response.Headers.Location!.ToString().Contains("error=") &&
            !response.Headers.Location.ToString().Contains("code="));

    public static JsonObject JwtPayload(string jwt)
    {
        string part = jwt.Split('.')[1].Replace('-', '+').Replace('_', '/');
        return JsonNode.Parse(Convert.FromBase64String(part.PadRight(part.Length + (4 - part.Length % 4) % 4, '=')))!.AsObject();
    }

    // Texto visible sin campos ocultos, para comparar dos respuestas.
    public static string Strip(string html) => Regex.Replace(InputTag().Replace(html, ""), @"\s+", " ");

    private static Tokens Read(JsonObject body) => new(body["access_token"]!.GetValue<string>(), body["refresh_token"]!.GetValue<string>(),
        body["id_token"]?.GetValue<string>());

    public static string Local(HttpClient browser, Uri location) =>
        (location.IsAbsoluteUri ? location : new Uri(browser.BaseAddress!, location)).PathAndQuery;

    private static string Base64Url(byte[] bytes) => Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    [GeneratedRegex("<input[^>]*>")] private static partial Regex InputTag();
    [GeneratedRegex("name=\"([^\"]+)\"")] private static partial Regex NameAttribute();
    [GeneratedRegex("value=\"([^\"]*)\"")] private static partial Regex ValueAttribute();
    [GeneratedRegex(@"https?://\S+")] private static partial Regex LinkPattern();
}

internal sealed class FakeMail : IAccountEmailSender
{
    private readonly Lock gate = new();
    private readonly List<EmailMessage> sent = [];
    public bool IsConfigured { get; set; } = true;
    public bool Fail { get; set; }
    public IReadOnlyList<EmailMessage> Sent { get { lock (gate) return sent.ToArray(); } }

    public Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        if (Fail) throw new HttpRequestException("proveedor de correo caído");
        lock (gate) sent.Add(message);
        return Task.CompletedTask;
    }
}

internal static class ApiAccounts
{
    public static async Task<VocaUser?> User(this Api api, string username)
    {
        using var scope = api.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<UserManager<VocaUser>>().FindByNameAsync(username);
    }

    public static async Task<string[]> Roles(this Api api, string username)
    {
        using var scope = api.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<VocaUser>>();
        return [.. await users.GetRolesAsync((await users.FindByNameAsync(username))!)];
    }

    public static async Task Update(this Api api, string username, Action<VocaUser> change)
    {
        using var scope = api.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<VocaDbContext>();
        var user = await db.Users.SingleAsync(u => u.NormalizedUserName == username.ToUpperInvariant());
        change(user);
        await db.SaveChangesAsync();
    }
}

using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Voca.Api.Configuration;
using Voca.Api.Domain;
using static Voca.Api.Tests.Checks;

namespace Voca.Api.Tests;

internal static partial class AccountChecks
{
    private static async Task TermsRegistration()
    {
        const string register = "/api/v1/accounts/register";
        var options = new AccountOptions { TermsUrl = "https://voca.test/terms", PrivacyUrl = "https://voca.test/privacy" };
        Check(!options.RegistrationEnabled && !options.HasTerms, "el alta queda cerrada de forma predeterminada");
        foreach (var version in new[] { "", " ", " v1", "v1 ", "A/B", new string('a', 33) })
        {
            options.TermsVersion = version;
            Check(!options.HasTerms, "una versión vacía, ambigua o demasiado larga no es válida");
        }
        options.TermsVersion = "1.0.0";
        foreach (var document in new[] { "", "/terms", "http://voca.test/t", "https://user@voca.test/t", "https://voca.test/privacy" })
        {
            options.TermsUrl = document;
            Check(!options.HasTerms, "los documentos requieren URL distintas, absolutas y HTTPS sin credenciales");
        }

        await using var api = new Api();
        var http = api.CreateClient();
        var settings = api.Services.GetRequiredService<IOptions<AccountOptions>>().Value;
        Task<HttpResponseMessage> Register(string? version, bool accepted) => http.PostAsJsonAsync(register,
            new { username = "ana", email = "ana@voca.test", password = Password, confirmPassword = Password,
                termsVersion = version, acceptTerms = accepted });
        settings.RegistrationEnabled = false;
        Check((await Register(Api.TestTerms, true)).StatusCode == HttpStatusCode.ServiceUnavailable &&
            !(await http.GetStringAsync("/account/register")).Contains("name=\"AcceptTerms\""),
            "el interruptor de altas cierra web y JSON aun con correo y documentos configurados");
        settings.RegistrationEnabled = true;
        settings.PrivacyUrl = "http://voca.test/privacy";
        Check((await Register(Api.TestTerms, true)).StatusCode == HttpStatusCode.ServiceUnavailable,
            "una política sin HTTPS mantiene cerrado el registro");
        settings.PrivacyUrl = "https://voca.test/privacy";
        Check((await Register(null, true)).StatusCode == HttpStatusCode.BadRequest &&
            (await Register("TEST-1", true)).StatusCode == HttpStatusCode.BadRequest &&
            (await Register(Api.TestTerms, false)).StatusCode == HttpStatusCode.BadRequest &&
            await api.Count<VocaUser>() == 0 && api.Mail.Sent.Count == 0,
            "el alta JSON exige aceptación explícita y coincidencia exacta de versión antes de escribir o enviar correo");

        var browser = Flow.Browser(api);
        const string url = "/account/register";
        var page = await browser.GetStringAsync(url);
        var label = page.Split("class=\"check\"").Last().Split("</label>").First();
        Check(label.Contains("Términos de Uso") && !label.Contains("Privacidad") && !label.Contains("checked") &&
            page.Contains("Política de Privacidad") && page.Contains("name=\"TermsVersion\" value=\"test-1\""),
            "la casilla vacía solo acepta los términos mostrados y el aviso de privacidad queda separado");
        Dictionary<string, string> form = new()
        {
            ["Username"] = "ana", ["Email"] = "ana@voca.test", ["Password"] = Password, ["ConfirmPassword"] = Password
        };
        await Flow.Submit(browser, url + "?AcceptTerms=true", form);
        form["AcceptTerms"] = "true";
        form["TermsVersion"] = "anterior";
        var stale = await Flow.Submit(browser, url, form);
        var html = await stale.Content.ReadAsStringAsync();
        Check(html.Contains("versión vigente") && html.Contains("value=\"test-1\"") && !html.Contains("checked") &&
            await api.Count<VocaUser>() == 0 && api.Mail.Sent.Count == 0,
            "ni la URL ni una versión anterior aceptan por la persona y el formulario vuelve sin marcar");
        form.Remove("TermsVersion");
        await Flow.Submit(browser, url, form);
        var registered = await api.User("ana");
        Check(registered?.TermsVersion == Api.TestTerms && registered.TermsAcceptedAtUtc == api.Time.GetUtcNow().UtcDateTime &&
            api.Mail.Sent.Count == 1, "la web guarda la versión presentada y la hora UTC del servidor");
    }

    private static async Task Reacceptance()
    {
        await using var api = new Api();
        await Flow.Register(api, "ana", "ana@voca.test", Password);
        var http = api.CreateClient();
        const string me = "/api/v1/accounts/me";
        var tokens = await Flow.SignIn(api, "ana", Password);
        var verifier = Flow.Verifier();
        var inFlight = await Flow.Authorize(Flow.Browser(api), "ana", Password, verifier);
        var original = (await api.User("ana"))!.TermsAcceptedAtUtc;
        var settings = api.Services.GetRequiredService<IOptions<AccountOptions>>().Value;
        settings.RegistrationEnabled = false;
        settings.TermsVersion = "test-2";
        api.Time.Advance(TimeSpan.FromMinutes(1));
        var rejected = await Flow.Token(http, Flow.CodeGrant(inFlight.Code!, verifier));
        Check(rejected.Body["error"]?.GetValue<string>() == "invalid_grant" &&
            (await Flow.Get(http, me, tokens.Access)).Status == HttpStatusCode.Unauthorized &&
            (await Flow.Refresh(http, tokens.Refresh)).Error == "invalid_grant",
            "al cambiar los términos se bloquean el código pendiente, el acceso y la renovación anteriores");

        var browser = Flow.Browser(api);
        var review = await Flow.Authorize(browser, "ana", Password, verifier);
        Check(review.Code is null && review.Location!.StartsWith("/account/terms?") &&
            (await http.GetAsync(review.Location)).StatusCode == HttpStatusCode.Unauthorized &&
            (await browser.GetAsync("/account/terms?returnUrl=https://voca.test/")).StatusCode == HttpStatusCode.BadRequest,
            "solo la sesión breve del navegador puede revisar una solicitud local de autorización");
        var url = review.Location!;
        var page = await browser.GetStringAsync(url);
        var noCsrf = await browser.PostAsync(url, new FormUrlEncodedContent(new Dictionary<string, string>
            { ["AcceptTerms"] = "true", ["TermsVersion"] = "test-2" }));
        var uncheckedForm = await Flow.Submit(browser, url, []);
        Check(page.Contains("test-2") && !page.Contains("checked") && noCsrf.StatusCode == HttpStatusCode.BadRequest &&
            (await uncheckedForm.Content.ReadAsStringAsync()).Contains("aceptar los términos") &&
            (await api.User("ana"))!.TermsAcceptedAtUtc == original,
            "abrir, omitir la casilla o enviar sin antifalsificación nunca registra una aceptación");

        var cancelled = await Flow.Submit(browser, url, new() { ["Decline"] = "true" });
        Check((await cancelled.Content.ReadAsStringAsync()).Contains("Cancelaste") &&
            (await browser.GetAsync(url)).StatusCode == HttpStatusCode.Unauthorized &&
            (await api.User("ana"))!.TermsVersion == Api.TestTerms,
            "cancelar descarta la cookie sin emitir código ni modificar la aceptación");
        review = await Flow.Authorize(browser, "ana", Password, verifier);
        url = review.Location!;
        settings.TermsVersion = "test-3";
        var wrong = await Flow.Submit(browser, url, new() { ["TermsVersion"] = "test-2", ["AcceptTerms"] = "true" });
        Check((await wrong.Content.ReadAsStringAsync()).Contains("versión vigente") && (await api.User("ana"))!.TermsVersion == Api.TestTerms,
            "el cambio de versión durante la revisión exige una decisión nueva");
        var accepted = await Flow.Submit(browser, url, new() { ["AcceptTerms"] = "true" });
        var saved = await api.User("ana");
        Check(accepted.StatusCode == HttpStatusCode.Redirect && saved?.TermsVersion == "test-3" &&
            saved.TermsAcceptedAtUtc == api.Time.GetUtcNow().UtcDateTime,
            "la reaceptación guarda la última versión y su fecha aun con las altas cerradas");
        var issued = await browser.GetAsync(accepted.Headers.Location);
        var query = System.Web.HttpUtility.ParseQueryString(issued.Headers.Location!.Query);
        var current = await Flow.Token(http, Flow.CodeGrant(query["code"]!, verifier));
        Check(query["state"] == "estado" && current.Status == HttpStatusCode.OK &&
            (await Flow.Get(http, me, current.Body["access_token"]!.GetValue<string>())).Status == HttpStatusCode.OK &&
            (await Flow.Get(http, me, tokens.Access)).Status == HttpStatusCode.Unauthorized,
            "se retoma el pedido PKCE original sin reactivar el acceso de una versión anterior");
        api.Time.Advance(TimeSpan.FromMinutes(1));
        Check((await Flow.Authorize(browser, "ana", Password)).Code is not null &&
            (await api.User("ana"))!.TermsAcceptedAtUtc == saved!.TermsAcceptedAtUtc,
            "una aceptación vigente no se pide de nuevo ni reescribe su fecha");
        await api.Update("ana", u => u.TermsAcceptedAtUtc = null);
        Check((await Flow.Authorize(browser, "ana", Password)).Location!.StartsWith("/account/terms?"),
            "una cuenta sin constancia completa debe revisar la versión vigente");
        var deleted = await Flow.Submit(Flow.Browser(api), "/account/delete",
            new() { ["Identifier"] = "ana", ["Password"] = Password, ["Confirm"] = "true" });
        Check((await deleted.Content.ReadAsStringAsync()).Contains("se eliminó") && await api.User("ana") is null,
            "la baja con contraseña sigue disponible sin reaceptar y elimina la constancia");
    }
}

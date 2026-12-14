using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using Voca.Api.Common;
using Voca.Api.Configuration;
using Voca.Api.Domain;
using Voca.Api.Features.Accounts;

namespace Voca.Api.Features.Identity;

// Pantallas web de cuentas (server/Pages/Account). Las contraseñas solo se escriben aquí, en el navegador de
// la persona: nunca en la app de escritorio ni en la extensión. Todas usan las reglas de AccountService.
public abstract class AccountPageModel : PageModel
{
    protected const string CheckMail = "Si los datos son correctos, te enviamos un correo con los pasos a seguir. Revisá también el correo no deseado.";

    // Mensaje final: reemplaza al formulario.
    public string? Done { get; protected set; }

    protected bool IsAuthorizationReturn(string? url) => url is { Length: > 0 } && Url.IsLocalUrl(url) &&
        url.StartsWith(Request.PathBase + "/connect/authorize?", StringComparison.Ordinal);

    protected IActionResult Fail(string message)
    {
        ModelState.AddModelError("", message);
        return Page();
    }

    protected IActionResult Fail(Dictionary<string, string[]> errors)
    {
        foreach (var message in errors.Values.SelectMany(m => m)) ModelState.AddModelError("", message);
        return Page();
    }

    protected IActionResult Finish(string message)
    {
        Done = message;
        return Page();
    }
}

[EnableRateLimiting(ApiSecurity.SignInPolicy)]
public sealed class LoginModel(AccountService accounts, SignInManager<VocaUser> signIn) : AccountPageModel
{
    [BindProperty(SupportsGet = true)] public string? ReturnUrl { get; set; }
    [BindProperty] public string? Identifier { get; set; }
    [BindProperty] public string? Password { get; set; }
    public bool Unconfirmed { get; private set; }

    // Solo se inicia sesión para continuar un pedido de autorización de Voca: no hay sesión web que mantener.
    public bool CanContinue => IsAuthorizationReturn(ReturnUrl);

    public void OnGet() { }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!CanContinue) return Page();
        var (user, result) = await accounts.CheckCredentialsAsync(Identifier, Password);
        if (result == CredentialCheck.Unconfirmed)
        {
            Unconfirmed = true;
            return Fail("Todavía no confirmaste tu correo. Abrí el enlace que te enviamos o pedí uno nuevo.");
        }
        if (user is null)
            return Fail("Usuario o contraseña incorrectos. Tras varios intentos fallidos la cuenta se bloquea por unos minutos.");
        await signIn.SignInAsync(user, isPersistent: false);
        return LocalRedirect(ReturnUrl!);
    }
}

[EnableRateLimiting(ApiSecurity.AccountsPolicy)]
public sealed class RegisterModel(AccountService accounts, IOptions<AccountOptions> options) : AccountPageModel
{
    [BindProperty(SupportsGet = true)] public string? ReturnUrl { get; set; }
    [BindProperty] public string? Username { get; set; }
    [BindProperty] public string? Email { get; set; }
    [BindProperty] public string? Password { get; set; }
    [BindProperty] public string? ConfirmPassword { get; set; }
    [BindProperty, FromForm] public bool AcceptTerms { get; set; }
    [BindProperty, FromForm] public string? TermsVersion { get; set; }
    public bool Open => accounts.RegistrationOpen;
    public AccountOptions Documents => options.Value;

    public void OnGet() { }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!Open) return Page();
        var errors = await accounts.RegisterAsync(new RegisterRequest(Username, Email, Password, ConfirmPassword, AcceptTerms, TermsVersion));
        return errors.Count > 0 ? Fail(errors)
            : Finish("Te enviamos un correo para confirmar tu cuenta. Abrilo, confirmá y volvé a Voca para iniciar sesión. Revisá también el correo no deseado.");
    }
}

// La cookie de Identity une el acceso con el pedido de código. Nunca se acepta un identificador de cuenta del formulario.
[EnableRateLimiting(ApiSecurity.SignInPolicy)]
public sealed class TermsModel(AccountService accounts, IOptions<AccountOptions> options, SignInManager<VocaUser> signIn) : AccountPageModel
{
    [BindProperty(SupportsGet = true)] public string? ReturnUrl { get; set; }
    [BindProperty, FromForm] public string? TermsVersion { get; set; }
    [BindProperty, FromForm] public bool AcceptTerms { get; set; }
    [BindProperty, FromForm] public bool Decline { get; set; }
    public AccountOptions Documents => options.Value;
    public string? Username { get; private set; }

    public Task<IActionResult> OnGetAsync() => ReviewAsync(submitted: false);
    public Task<IActionResult> OnPostAsync() => ReviewAsync(submitted: true);

    private async Task<IActionResult> ReviewAsync(bool submitted)
    {
        if (!IsAuthorizationReturn(ReturnUrl)) return BadRequest();
        if (await signIn.ValidateSecurityStampAsync(User) is not { Status: AccountStatus.Active, EmailConfirmed: true } user)
            return Unauthorized();
        if (!Documents.HasTerms || (submitted && Decline))
        {
            await signIn.SignOutAsync();
            return Finish(!Documents.HasTerms
                ? "Los términos no están disponibles. Volvé a iniciar sesión más tarde."
                : "Cancelaste el inicio de sesión. Podés seguir usando Voca sin cuenta.");
        }
        Username = user.UserName;
        if (!submitted) return Page();
        if (await accounts.AcceptTermsAsync(user, AcceptTerms, TermsVersion) is { } error) return Fail(error);
        return LocalRedirect(ReturnUrl!);
    }
}

// El enlace del correo solo muestra un botón: la confirmación exige una acción explícita, así un escáner
// automático de enlaces no consume el token.
[EnableRateLimiting(ApiSecurity.AccountsPolicy)]
public sealed class ConfirmEmailModel(AccountService accounts) : AccountPageModel
{
    [BindProperty(SupportsGet = true)] public string? UserId { get; set; }
    [BindProperty(SupportsGet = true)] public string? Token { get; set; }

    public void OnGet() { }

    public async Task<IActionResult> OnPostAsync() => await accounts.ConfirmEmailAsync(UserId, Token)
        ? Finish("Tu correo quedó confirmado. Ya podés iniciar sesión desde Voca.")
        : Fail("El enlace no es válido o venció. Pedí uno nuevo desde «Reenviar confirmación».");
}

[EnableRateLimiting(ApiSecurity.AccountsPolicy)]
public sealed class ResendConfirmationModel(AccountService accounts) : AccountPageModel
{
    [BindProperty] public string? Email { get; set; }

    public void OnGet() { }

    public async Task<IActionResult> OnPostAsync()
    {
        await accounts.ResendConfirmationAsync(Email);
        return Finish(CheckMail);
    }
}

[EnableRateLimiting(ApiSecurity.AccountsPolicy)]
public sealed class ForgotPasswordModel(AccountService accounts) : AccountPageModel
{
    [BindProperty] public string? Email { get; set; }

    public void OnGet() { }

    public async Task<IActionResult> OnPostAsync()
    {
        await accounts.ForgotPasswordAsync(Email);
        return Finish(CheckMail);
    }
}

[EnableRateLimiting(ApiSecurity.AccountsPolicy)]
public sealed class ResetPasswordModel(AccountService accounts) : AccountPageModel
{
    [BindProperty(SupportsGet = true)] public string? UserId { get; set; }
    [BindProperty(SupportsGet = true)] public string? Token { get; set; }
    [BindProperty] public string? Password { get; set; }
    [BindProperty] public string? ConfirmPassword { get; set; }

    public void OnGet() { }

    public async Task<IActionResult> OnPostAsync()
    {
        var errors = await accounts.ResetPasswordAsync(UserId, Token, Password, ConfirmPassword);
        return errors.Count > 0 ? Fail(errors)
            : Finish("Tu contraseña se cambió y se cerraron todas las sesiones. Volvé a Voca para iniciar sesión.");
    }
}

// Cambiar la contraseña y eliminar la cuenta piden las credenciales en el momento: no dependen de una sesión
// web y equivalen a una reautenticación reciente.
[EnableRateLimiting(ApiSecurity.SignInPolicy)]
public sealed class ChangePasswordModel(AccountService accounts) : AccountPageModel
{
    [BindProperty] public string? Identifier { get; set; }
    [BindProperty] public string? CurrentPassword { get; set; }
    [BindProperty] public string? NewPassword { get; set; }
    [BindProperty] public string? ConfirmPassword { get; set; }

    public void OnGet() { }

    public async Task<IActionResult> OnPostAsync()
    {
        var (user, _) = await accounts.CheckCredentialsAsync(Identifier, CurrentPassword);
        if (user is null) return Fail("Usuario o contraseña incorrectos.");
        var errors = await accounts.ChangePasswordAsync(user, CurrentPassword, NewPassword, ConfirmPassword, keepAuthorizationId: null);
        return errors.Count > 0 ? Fail(errors)
            : Finish("Tu contraseña se cambió y se cerraron todas las sesiones. Volvé a Voca para iniciar sesión.");
    }
}

[EnableRateLimiting(ApiSecurity.SignInPolicy)]
public sealed class DeleteAccountModel(AccountService accounts) : AccountPageModel
{
    [BindProperty] public string? Identifier { get; set; }
    [BindProperty] public string? Password { get; set; }
    [BindProperty] public bool Confirm { get; set; }

    public void OnGet() { }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!Confirm) return Fail("Marcá la casilla para confirmar que querés eliminar la cuenta.");
        var (user, _) = await accounts.CheckCredentialsAsync(Identifier, Password);
        if (user is null) return Fail("Usuario o contraseña incorrectos.");
        var errors = await accounts.DeleteAsync(user, Password);
        return errors.Count > 0 ? Fail(errors) : Finish("Tu cuenta se eliminó. Voca sigue funcionando sin cuenta.");
    }
}

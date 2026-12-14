using System.Security.Claims;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using OpenIddict.Abstractions;
using Voca.Api.Common;
using Voca.Api.Domain;
using Voca.Api.Infrastructure.Authentication;

namespace Voca.Api.Features.Accounts;

public sealed record RegisterRequest(string? Username, string? Email, string? Password, string? ConfirmPassword, bool AcceptTerms, string? TermsVersion);
public sealed record EmailRequest(string? Email);
public sealed record ResetPasswordRequest(string? UserId, string? Token, string? Password, string? ConfirmPassword);
public sealed record ChangePasswordRequest(string? CurrentPassword, string? NewPassword, string? ConfirmPassword);
public sealed record UpdateProfileRequest(string? DisplayName);
public sealed record DeleteAccountRequest(string? CurrentPassword);
public sealed record AcceptedResponse(string Message);

// Perfil personal: solo lo ve su dueño.
public sealed record AccountResponse(Guid Id, string Username, string? DisplayName, string Email, bool EmailConfirmed,
    DateTime CreatedAtUtc, DateTime UpdatedAtUtc, IReadOnlyList<string> Roles);

// Perfil público: sin correo, datos de seguridad ni actividad.
public sealed record PublicProfileResponse(Guid Id, string Username, string? DisplayName);

public static class AccountEndpoints
{
    private const string CheckMail = "Si los datos son correctos, te enviamos un correo con los pasos a seguir.";

    public static void MapAccounts(this IEndpointRouteBuilder v1)
    {
        var open = v1.MapGroup("/accounts").WithTags("Accounts").RequireRateLimiting(ApiSecurity.AccountsPolicy)
            .ProducesProblem(StatusCodes.Status429TooManyRequests);
        open.MapPost("/register", RegisterAsync).WithName("RegisterAccount")
            .WithSummary("Crea una cuenta pendiente de verificación y envía el correo de confirmación.")
            .WithDescription("La respuesta es la misma si el correo ya estaba registrado. La cuenta no puede iniciar sesión " +
                "hasta confirmar el correo. Requiere acceptTerms=true y la versión exacta en termsVersion. Toda cuenta nueva es un usuario común.")
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);
        open.MapPost("/resend-confirmation", ResendAsync).WithName("ResendConfirmation")
            .WithSummary("Reenvía el correo de confirmación. Responde igual exista o no la cuenta.");
        open.MapPost("/forgot-password", ForgotAsync).WithName("ForgotPassword")
            .WithSummary("Envía un enlace para restablecer la contraseña. Responde igual exista o no la cuenta.");
        open.MapPost("/reset-password", ResetAsync).WithName("ResetPassword")
            .WithSummary("Establece una contraseña nueva con el enlace recibido y cierra todas las sesiones.");

        var me = v1.MapGroup("/accounts/me").WithTags("Accounts").RequireAuthorization(VocaAuth.UserPolicy)
            .RequireRateLimiting(ApiSecurity.ReadPolicy)
            .ProducesProblem(StatusCodes.Status401Unauthorized).ProducesProblem(StatusCodes.Status429TooManyRequests);
        me.MapGet("", GetAsync).WithName("GetAccount").WithSummary("Devuelve el perfil personal de la cuenta autenticada.");
        me.MapPatch("", UpdateAsync).WithName("UpdateAccount").WithSummary("Modifica el nombre visible. El nombre de usuario no cambia.");
        me.MapDelete("", DeleteAsync).WithName("DeleteAccount")
            .WithSummary("Elimina la cuenta y todas sus sesiones. Requiere la contraseña actual.");
        me.MapPost("/change-password", ChangePasswordAsync).WithName("ChangePassword")
            .WithSummary("Cambia la contraseña con la actual y cierra las demás sesiones.");
        me.MapPost("/revoke-sessions", RevokeAsync).WithName("RevokeSessions")
            .WithSummary("Cierra todas las sesiones de la cuenta, incluida la actual.");

        v1.MapGet("/users/{username}", GetPublicAsync).WithName("GetPublicProfile").WithTags("Users")
            .WithSummary("Perfil público: identificador, nombre de usuario y nombre visible.")
            .ProducesProblem(StatusCodes.Status404NotFound).ProducesProblem(StatusCodes.Status429TooManyRequests)
            .RequireRateLimiting(ApiSecurity.ReadPolicy);
    }

    private static async Task<Results<Accepted<AcceptedResponse>, ValidationProblem, ProblemHttpResult>> RegisterAsync(
        RegisterRequest? request, AccountService accounts)
    {
        if (!accounts.RegistrationOpen)
            return TypedResults.Problem(title: "El registro todavía no está habilitado.", statusCode: StatusCodes.Status503ServiceUnavailable);
        var errors = await accounts.RegisterAsync(request);
        return errors.Count > 0 ? TypedResults.ValidationProblem(errors, title: "Datos de la cuenta inválidos.")
            : TypedResults.Accepted((string?)null, new AcceptedResponse(CheckMail));
    }

    private static async Task<Accepted<AcceptedResponse>> ResendAsync(EmailRequest? request, AccountService accounts)
    {
        await accounts.ResendConfirmationAsync(request?.Email);
        return TypedResults.Accepted((string?)null, new AcceptedResponse(CheckMail));
    }

    private static async Task<Accepted<AcceptedResponse>> ForgotAsync(EmailRequest? request, AccountService accounts)
    {
        await accounts.ForgotPasswordAsync(request?.Email);
        return TypedResults.Accepted((string?)null, new AcceptedResponse(CheckMail));
    }

    private static async Task<Results<NoContent, ValidationProblem>> ResetAsync(ResetPasswordRequest? request, AccountService accounts)
    {
        var errors = await accounts.ResetPasswordAsync(request?.UserId, request?.Token, request?.Password, request?.ConfirmPassword);
        return errors.Count > 0 ? TypedResults.ValidationProblem(errors, title: "No se pudo cambiar la contraseña.") : TypedResults.NoContent();
    }

    // La cuenta siempre sale del token validado, nunca de un identificador enviado por el cliente.
    private static async Task<Results<Ok<AccountResponse>, UnauthorizedHttpResult>> GetAsync(ClaimsPrincipal principal, AccountService accounts) =>
        await accounts.FindActiveAsync(principal) is { } user ? TypedResults.Ok(await accounts.DescribeAsync(user)) : TypedResults.Unauthorized();

    private static async Task<Results<Ok<AccountResponse>, ValidationProblem, UnauthorizedHttpResult>> UpdateAsync(
        UpdateProfileRequest? request, ClaimsPrincipal principal, AccountService accounts)
    {
        if (await accounts.FindActiveAsync(principal) is not { } user) return TypedResults.Unauthorized();
        var errors = await accounts.UpdateDisplayNameAsync(user, request?.DisplayName);
        return errors.Count > 0 ? TypedResults.ValidationProblem(errors, title: "Perfil inválido.") : TypedResults.Ok(await accounts.DescribeAsync(user));
    }

    private static async Task<Results<NoContent, ValidationProblem, UnauthorizedHttpResult>> ChangePasswordAsync(
        ChangePasswordRequest? request, ClaimsPrincipal principal, AccountService accounts)
    {
        if (await accounts.FindActiveAsync(principal) is not { } user) return TypedResults.Unauthorized();
        var errors = await accounts.ChangePasswordAsync(user, request?.CurrentPassword, request?.NewPassword, request?.ConfirmPassword,
            keepAuthorizationId: principal.GetAuthorizationId());
        return errors.Count > 0 ? TypedResults.ValidationProblem(errors, title: "No se pudo cambiar la contraseña.") : TypedResults.NoContent();
    }

    private static async Task<Results<NoContent, ValidationProblem, UnauthorizedHttpResult>> DeleteAsync(
        [FromBody] DeleteAccountRequest? request, ClaimsPrincipal principal, AccountService accounts)
    {
        if (await accounts.FindActiveAsync(principal) is not { } user) return TypedResults.Unauthorized();
        var errors = await accounts.DeleteAsync(user, request?.CurrentPassword);
        return errors.Count > 0 ? TypedResults.ValidationProblem(errors, title: "No se pudo eliminar la cuenta.") : TypedResults.NoContent();
    }

    private static async Task<Results<NoContent, UnauthorizedHttpResult>> RevokeAsync(ClaimsPrincipal principal, AccountService accounts)
    {
        if (await accounts.FindActiveAsync(principal) is not { } user) return TypedResults.Unauthorized();
        await accounts.RevokeSessionsAsync(user);
        return TypedResults.NoContent();
    }

    private static async Task<Results<Ok<PublicProfileResponse>, ProblemHttpResult>> GetPublicAsync(string username, AccountService accounts) =>
        await accounts.FindPublicAsync(username) is { } profile ? TypedResults.Ok(profile)
            : TypedResults.Problem(title: "El usuario no existe.", statusCode: StatusCodes.Status404NotFound);
}

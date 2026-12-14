using System.Collections.Immutable;
using System.Security.Claims;
using Microsoft.AspNetCore;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using OpenIddict.Abstractions;
using OpenIddict.Server.AspNetCore;
using Voca.Api.Common;
using Voca.Api.Configuration;
using Voca.Api.Domain;
using Voca.Api.Features.Accounts;
using Voca.Api.Infrastructure.Authentication;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace Voca.Api.Features.Identity;

// Endpoints de OpenID Connect. OpenIddict valida el protocolo (cliente, redirect_uri, PKCE, códigos, rotación
// y firma de tokens); aquí solo se decide quién es la persona y si su cuenta puede tener una sesión.
public static class ConnectEndpoints
{
    public static void MapConnect(this IEndpointRouteBuilder app)
    {
        app.MapGet("/connect/authorize", AuthorizeAsync).ExcludeFromDescription().RequireRateLimiting(ApiSecurity.SignInPolicy);
        app.MapPost("/connect/token", TokenAsync).ExcludeFromDescription().RequireRateLimiting(ApiSecurity.SignInPolicy)
            .DisableAntiforgery();
    }

    private static async Task<IResult> AuthorizeAsync(HttpContext http, UserManager<VocaUser> users, SignInManager<VocaUser> signIn, AccountService accounts)
    {
        var request = http.GetOpenIddictServerRequest() ?? throw new InvalidOperationException("Solicitud de autorización ausente.");
        var cookie = await http.AuthenticateAsync(IdentityConstants.ApplicationScheme);
        // El sello de seguridad se compara aquí mismo: una cookie anterior a un cambio de contraseña o a un
        // cierre de todas las sesiones no emite códigos.
        var user = cookie.Succeeded ? await signIn.ValidateSecurityStampAsync(cookie.Principal) : null;
        if (user is null || !await CanHaveSessionAsync(user, signIn))
            return Results.Challenge(new AuthenticationProperties { RedirectUri = http.Request.PathBase + http.Request.Path + http.Request.QueryString },
                [IdentityConstants.ApplicationScheme]);

        // Una cookie temporal nunca sustituye la aceptación, incluso si la versión cambió durante el acceso.
        if (!accounts.HasAcceptedTerms(user))
            return Results.LocalRedirect(Microsoft.AspNetCore.WebUtilities.QueryHelpers.AddQueryString(
                http.Request.PathBase + "/account/terms", "returnUrl", http.Request.PathBase + http.Request.Path + http.Request.QueryString));

        var principal = await CreatePrincipalAsync(user, users, request.GetScopes());
        // La cookie ya cumplió su función. Sin ella, el próximo inicio de sesión vuelve a pedir credenciales:
        // quien cierra sesión para cambiar de cuenta no entra de nuevo en silencio a la anterior.
        await http.SignOutAsync(IdentityConstants.ApplicationScheme);
        return Results.SignIn(principal, authenticationScheme: OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
    }

    private static async Task<IResult> TokenAsync(HttpContext http, UserManager<VocaUser> users, SignInManager<VocaUser> signIn,
        SessionService sessions, IOptions<AccountOptions> options, TimeProvider time, AccountService accounts)
    {
        var request = http.GetOpenIddictServerRequest() ?? throw new InvalidOperationException("Solicitud de token ausente.");
        if (!request.IsAuthorizationCodeGrantType() && !request.IsRefreshTokenGrantType())
            return Reject(Errors.UnsupportedGrantType, "Tipo de concesión no admitido.");

        // El código o el refresh token ya fueron validados por OpenIddict; esta es la identidad que contienen.
        var grant = await http.AuthenticateAsync(OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
        var user = grant.Principal?.GetClaim(Claims.Subject) is { } subject ? await users.FindByIdAsync(subject) : null;
        if (user is null || grant.Principal is null || !await CanHaveSessionAsync(user, signIn))
            return Reject(Errors.InvalidGrant, "La cuenta ya no puede iniciar sesión.");

        if (!accounts.HasAcceptedTerms(user) || grant.Principal.GetClaim(VocaAuth.TermsClaim) != user.TermsVersion)
            return Reject(Errors.InvalidGrant, "Volvé a iniciar sesión para revisar los términos de uso.");

        var principal = await CreatePrincipalAsync(user, users, grant.Principal.GetScopes());
        // Duración máxima de la sesión, contada desde el inicio. El plazo del refresh token nuevo nunca la supera.
        if (grant.Principal.GetAuthorizationId() is { } authorizationId &&
            await sessions.GetStartAsync(authorizationId, http.RequestAborted) is { } start)
        {
            var remaining = start.AddDays(options.Value.MaxSessionDays) - time.GetUtcNow();
            if (remaining <= TimeSpan.Zero)
            {
                await sessions.RevokeAsync(authorizationId, http.RequestAborted);
                return Reject(Errors.InvalidGrant, "La sesión alcanzó su duración máxima.");
            }
            var sliding = TimeSpan.FromDays(options.Value.RefreshTokenDays);
            principal.SetRefreshTokenLifetime(remaining < sliding ? remaining : sliding);
        }
        return Results.SignIn(principal, authenticationScheme: OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
    }

    private static async Task<bool> CanHaveSessionAsync(VocaUser user, SignInManager<VocaUser> signIn) =>
        user.Status == AccountStatus.Active && await signIn.CanSignInAsync(user);

    // El access token identifica a la cuenta por su Id estable y lleva sus roles. El correo no viaja en ningún token.
    private static async Task<ClaimsPrincipal> CreatePrincipalAsync(VocaUser user, UserManager<VocaUser> users, ImmutableArray<string> scopes)
    {
        var identity = new ClaimsIdentity(TokenValidationParameters.DefaultAuthenticationType, Claims.Name, Claims.Role);
        identity.SetClaim(Claims.Subject, user.Id.ToString())
            .SetClaim(VocaAuth.TermsClaim, user.TermsVersion)
            .SetClaim(Claims.PreferredUsername, user.UserName)
            .SetClaim(Claims.Name, user.DisplayName ?? user.UserName)
            .SetClaims(Claims.Role, [.. await users.GetRolesAsync(user)]);
        identity.SetScopes(scopes);
        identity.SetResources(VocaAuth.ApiResource);
        bool profile = scopes.Contains(Scopes.Profile);
        identity.SetDestinations(claim => claim.Type switch
        {
            Claims.Name or Claims.PreferredUsername when profile => [Destinations.AccessToken, Destinations.IdentityToken],
            Claims.Subject => [Destinations.AccessToken, Destinations.IdentityToken],
            _ => [Destinations.AccessToken]
        });
        return new ClaimsPrincipal(identity);
    }

    private static IResult Reject(string error, string description) => Results.Forbid(
        new AuthenticationProperties(new Dictionary<string, string?>
        {
            [OpenIddictServerAspNetCoreConstants.Properties.Error] = error,
            [OpenIddictServerAspNetCoreConstants.Properties.ErrorDescription] = description
        }), [OpenIddictServerAspNetCoreDefaults.AuthenticationScheme]);
}

using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using OpenIddict.Abstractions;
using OpenIddict.Core;
using OpenIddict.Server;
using OpenIddict.Validation;
using OpenIddict.Validation.AspNetCore;
using Voca.Api.Configuration;
using Voca.Api.Domain;
using Voca.Api.Infrastructure.Email;
using Voca.Api.Infrastructure.Persistence;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace Voca.Api.Infrastructure.Authentication;

// Cuentas de Voca: ASP.NET Core Identity para usuarios y contraseñas, OpenIddict como servidor OpenID Connect.
// El único flujo habilitado es Authorization Code con PKCE para clientes públicos, más la renovación con
// refresh tokens. No hay secretos de cliente, flujo implícito ni contraseñas enviadas al endpoint de tokens.
public static class VocaAuth
{
    public const string DesktopClientId = "voca-desktop", ApiResource = "voca-api";
    public const string UserPolicy = "user", ModeratorPolicy = "moderator", AdministratorPolicy = "administrator";
    public const string TermsClaim = "voca_terms_version";
    public const string ConfirmationTokens = "VocaEmailConfirmation";
    public const int MaxPasswordLength = 128;

    public static IServiceCollection AddVocaAccounts(this IServiceCollection services, IConfiguration configuration,
        IHostEnvironment environment)
    {
        var account = configuration.GetSection(AccountOptions.Section).Get<AccountOptions>() ?? new();
        services.Configure<AccountOptions>(configuration.GetSection(AccountOptions.Section));
        services.Configure<EmailOptions>(configuration.GetSection(EmailOptions.Section));
        AddEmail(services, configuration, environment);

        var keys = services.AddDataProtection().SetApplicationName("Voca.Api");
        if (!string.IsNullOrWhiteSpace(account.KeysPath))
        {
            keys.PersistKeysToFileSystem(new DirectoryInfo(account.KeysPath));
            if (OperatingSystem.IsWindows()) keys.ProtectKeysWithDpapi(protectToLocalMachine: true);
        }

        services.AddIdentity<VocaUser, IdentityRole<Guid>>(options =>
            {
                // Frases largas en lugar de reglas de composición.
                options.Password.RequiredLength = 15;
                options.Password.RequiredUniqueChars = 1;
                options.Password.RequireDigit = options.Password.RequireLowercase =
                    options.Password.RequireUppercase = options.Password.RequireNonAlphanumeric = false;
                options.User.AllowedUserNameCharacters = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789_";
                options.User.RequireUniqueEmail = true;
                options.SignIn.RequireConfirmedEmail = true;
                options.Lockout.AllowedForNewUsers = true;
                options.Lockout.MaxFailedAccessAttempts = Math.Max(1, account.LockoutAttempts);
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(account.LockoutMinutes);
                options.Tokens.EmailConfirmationTokenProvider = ConfirmationTokens;
                options.ClaimsIdentity.UserIdClaimType = Claims.Subject;
            })
            .AddEntityFrameworkStores<VocaDbContext>()
            .AddDefaultTokenProviders()
            .AddTokenProvider<EmailConfirmationTokenProvider>(ConfirmationTokens)
            .AddPasswordValidator<MaxLengthPasswordValidator>()
            .AddErrorDescriber<SpanishIdentityErrors>();
        // El proveedor predeterminado firma los enlaces de recuperación; el de confirmación tiene su propio plazo.
        services.Configure<DataProtectionTokenProviderOptions>(o => o.TokenLifespan = TimeSpan.FromMinutes(account.PasswordResetMinutes));
        services.Configure<EmailConfirmationTokenProviderOptions>(o =>
        {
            o.Name = ConfirmationTokens;
            o.TokenLifespan = TimeSpan.FromHours(account.EmailConfirmationHours);
        });
        // La sesión del navegador solo une la pantalla de acceso con la emisión del código: dura minutos, se
        // borra al emitirlo y se comprueba contra el sello de seguridad en cada uso.
        services.ConfigureApplicationCookie(o =>
        {
            o.Cookie.Name = "voca.signin";
            o.Cookie.HttpOnly = true;
            o.Cookie.SameSite = SameSiteMode.Lax;
            o.Cookie.SecurePolicy = environment.IsDevelopment() ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
            o.LoginPath = o.AccessDeniedPath = "/account/login";
            o.ExpireTimeSpan = TimeSpan.FromMinutes(account.SignInCookieMinutes);
            o.SlidingExpiration = false;
        });
        services.Configure<SecurityStampValidatorOptions>(o => o.ValidationInterval = TimeSpan.Zero);
        services.AddAntiforgery(o =>
        {
            o.Cookie.Name = "voca.af";
            o.Cookie.SecurePolicy = environment.IsDevelopment() ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
        });

        services.AddOpenIddict()
            .AddCore(o => o.UseEntityFrameworkCore().UseDbContext<VocaDbContext>())
            .AddServer(o =>
            {
                o.SetAuthorizationEndpointUris("connect/authorize").SetTokenEndpointUris("connect/token")
                    .SetRevocationEndpointUris("connect/revoke");
                o.AllowAuthorizationCodeFlow().AllowRefreshTokenFlow().RequireProofKeyForCodeExchange();
                o.RegisterScopes(Scopes.OpenId, Scopes.Profile, Scopes.OfflineAccess);
                o.SetAccessTokenLifetime(TimeSpan.FromMinutes(account.AccessTokenMinutes))
                    .SetIdentityTokenLifetime(TimeSpan.FromMinutes(account.AccessTokenMinutes))
                    .SetRefreshTokenLifetime(TimeSpan.FromDays(account.RefreshTokenDays))
                    .SetAuthorizationCodeLifetime(TimeSpan.FromMinutes(account.AuthorizationCodeMinutes))
                    .SetRefreshTokenReuseLeeway(TimeSpan.FromSeconds(account.RefreshReuseLeewaySeconds));
                if (!string.IsNullOrWhiteSpace(account.PublicUrl)) o.SetIssuer(new Uri(account.PublicUrl.TrimEnd('/') + "/"));

                if (environment.IsDevelopment())
                    o.AddDevelopmentEncryptionCertificate().AddDevelopmentSigningCertificate();
                else if (account is { SigningCertificateThumbprint.Length: > 0, EncryptionCertificateThumbprint.Length: > 0 })
                    o.AddSigningCertificate(account.SigningCertificateThumbprint).AddEncryptionCertificate(account.EncryptionCertificateThumbprint);
                else if (environment.IsEnvironment("Testing"))
                    o.AddEphemeralEncryptionKey().AddEphemeralSigningKey();
                else
                    throw new InvalidOperationException("Faltan Accounts:SigningCertificateThumbprint y " +
                        "Accounts:EncryptionCertificateThumbprint. Ver docs/deployment/voca-api.md.");

                o.AddEventHandler(RevokeSessionOnTokenRevocation.Descriptor);
                var host = o.UseAspNetCore().EnableAuthorizationEndpointPassthrough().EnableTokenEndpointPassthrough();
                // HTTP solo para el servidor de desarrollo en el mismo equipo.
                if (environment.IsDevelopment()) host.DisableTransportSecurityRequirement();
            })
            .AddValidation(o =>
            {
                o.UseLocalServer();
                o.UseAspNetCore();
                o.AddAudiences(ApiResource);
                // Cada solicitud comprueba en la base que el token y su sesión sigan vigentes: revocar surte efecto enseguida.
                o.EnableTokenEntryValidation();
                o.EnableAuthorizationEntryValidation();
            });
        // Un solo reloj para toda la API (y para las pruebas).
        services.AddOptions<OpenIddictCoreOptions>().Configure<TimeProvider>((o, time) => o.TimeProvider = time);
        services.AddOptions<OpenIddictServerOptions>().Configure<TimeProvider>((o, time) => o.TimeProvider = time);
        services.AddOptions<OpenIddictValidationOptions>().Configure<TimeProvider>((o, time) => o.TimeProvider = time);

        // Políticas reutilizables. Autentican con el access token, nunca con la cookie del navegador.
        const string bearer = OpenIddictValidationAspNetCoreDefaults.AuthenticationScheme;
        services.AddAuthorizationBuilder()
            .AddPolicy(UserPolicy, p => p.AddAuthenticationSchemes(bearer).RequireAuthenticatedUser())
            .AddPolicy(ModeratorPolicy, p => p.AddAuthenticationSchemes(bearer).RequireAuthenticatedUser()
                .RequireRole(VocaRoles.Moderator, VocaRoles.Administrator))
            .AddPolicy(AdministratorPolicy, p => p.AddAuthenticationSchemes(bearer).RequireAuthenticatedUser()
                .RequireRole(VocaRoles.Administrator));

        services.AddScoped<SessionService>();
        services.AddSingleton<IdentitySeedState>();
        services.AddHostedService<IdentityMaintenance>();
        return services;
    }

    private static void AddEmail(IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
    {
        var provider = (configuration.GetSection(EmailOptions.Section).Get<EmailOptions>() ?? new()).Provider.Trim();
        if (provider.Length == 0 || provider.Equals("None", StringComparison.OrdinalIgnoreCase))
            services.AddSingleton<IAccountEmailSender, NullEmailSender>();
        else if (provider.Equals("Pickup", StringComparison.OrdinalIgnoreCase))
        {
            // Los archivos contienen enlaces de confirmación y recuperación: nunca fuera de un equipo de desarrollo.
            if (!environment.IsDevelopment())
                throw new InvalidOperationException("Email:Provider=Pickup solo se admite en Development.");
            services.AddSingleton<IAccountEmailSender, PickupEmailSender>();
        }
        else throw new InvalidOperationException($"Email:Provider desconocido: {provider}.");
    }

    // Voca Desktop: cliente público nativo. Vuelve a la app por una dirección loopback; para clientes nativos
    // OpenIddict acepta cualquier puerto, que la app elige en cada inicio de sesión.
    public static OpenIddictApplicationDescriptor DesktopClient() => new()
    {
        ClientId = DesktopClientId, DisplayName = "Voca Desktop", ClientType = ClientTypes.Public,
        ApplicationType = ApplicationTypes.Native, ConsentType = ConsentTypes.Implicit,
        RedirectUris = { new Uri("http://127.0.0.1/callback") },
        Permissions =
        {
            Permissions.Endpoints.Authorization, Permissions.Endpoints.Token, Permissions.Endpoints.Revocation,
            Permissions.GrantTypes.AuthorizationCode, Permissions.GrantTypes.RefreshToken,
            Permissions.ResponseTypes.Code, Permissions.Scopes.Profile
        },
        Requirements = { Requirements.Features.ProofKeyForCodeExchange }
    };
}

public sealed class EmailConfirmationTokenProviderOptions : DataProtectionTokenProviderOptions;

public sealed class EmailConfirmationTokenProvider(IDataProtectionProvider protection,
    IOptions<EmailConfirmationTokenProviderOptions> options, ILogger<DataProtectorTokenProvider<VocaUser>> logger)
    : DataProtectorTokenProvider<VocaUser>(protection, options, logger);

public sealed class MaxLengthPasswordValidator : IPasswordValidator<VocaUser>
{
    public Task<IdentityResult> ValidateAsync(UserManager<VocaUser> manager, VocaUser user, string? password) =>
        Task.FromResult(password is { Length: > VocaAuth.MaxPasswordLength }
            ? IdentityResult.Failed(new IdentityError
            {
                Code = "PasswordTooLong", Description = $"La contraseña admite hasta {VocaAuth.MaxPasswordLength} caracteres."
            })
            : IdentityResult.Success);
}

public sealed class SpanishIdentityErrors : IdentityErrorDescriber
{
    public override IdentityError DefaultError() => Error(nameof(DefaultError), "No se pudo completar la operación.");
    public override IdentityError PasswordTooShort(int length) =>
        Error(nameof(PasswordTooShort), $"La contraseña debe tener al menos {length} caracteres. Puede ser una frase.");
    public override IdentityError PasswordMismatch() => Error(nameof(PasswordMismatch), "La contraseña actual no es correcta.");
    public override IdentityError InvalidToken() => Error(nameof(InvalidToken), "El enlace no es válido o venció.");
    public override IdentityError DuplicateUserName(string userName) => Error(nameof(DuplicateUserName), "Ese nombre de usuario ya está en uso.");
    public override IdentityError InvalidUserName(string? userName) =>
        Error(nameof(InvalidUserName), "El nombre de usuario solo admite letras sin acento, números y guion bajo.");
    public override IdentityError DuplicateEmail(string email) => Error(nameof(DuplicateEmail), "Ese correo ya está registrado.");
    public override IdentityError InvalidEmail(string? email) => Error(nameof(InvalidEmail), "El correo no es válido.");

    private static IdentityError Error(string code, string description) => new() { Code = code, Description = description };
}

// Sesiones de una cuenta. Cada inicio de sesión crea una autorización de OpenIddict de la que cuelgan sus
// tokens: revocarla invalida el refresh token y, por la validación contra la base, también los access tokens.
public sealed class SessionService(IOpenIddictAuthorizationManager authorizations, IOpenIddictTokenManager tokens,
    UserManager<VocaUser> users)
{
    public async Task RevokeAllAsync(VocaUser user, string? exceptAuthorizationId = null, CancellationToken cancellationToken = default)
    {
        string subject = user.Id.ToString();
        var sessions = new List<object>();
        await foreach (var authorization in authorizations.FindBySubjectAsync(subject, cancellationToken)) sessions.Add(authorization);
        foreach (var authorization in sessions)
        {
            var id = await authorizations.GetIdAsync(authorization, cancellationToken);
            if (id is null || id == exceptAuthorizationId) continue;
            await RevokeAsync(id, cancellationToken);
        }
        if (exceptAuthorizationId is null) await tokens.RevokeBySubjectAsync(subject, cancellationToken);
        // El sello nuevo invalida también cualquier cookie de acceso pendiente en un navegador.
        await users.UpdateSecurityStampAsync(user);
    }

    public async Task RevokeAsync(string authorizationId, CancellationToken cancellationToken = default)
    {
        if (await authorizations.FindByIdAsync(authorizationId, cancellationToken) is { } authorization)
            await authorizations.TryRevokeAsync(authorization, cancellationToken);
        await tokens.RevokeByAuthorizationIdAsync(authorizationId, cancellationToken);
    }

    public async Task<DateTimeOffset?> GetStartAsync(string authorizationId, CancellationToken cancellationToken = default) =>
        await authorizations.FindByIdAsync(authorizationId, cancellationToken) is { } authorization
            ? await authorizations.GetCreationDateAsync(authorization, cancellationToken) : null;
}

// Cerrar sesión desde la app revoca el refresh token en el endpoint estándar. Este paso extiende la revocación
// a toda la sesión, para que tampoco sirvan los access tokens que ya se habían emitido.
public sealed class RevokeSessionOnTokenRevocation(SessionService sessions)
    : IOpenIddictServerHandler<OpenIddictServerEvents.HandleRevocationRequestContext>
{
    public static OpenIddictServerHandlerDescriptor Descriptor { get; } =
        OpenIddictServerHandlerDescriptor.CreateBuilder<OpenIddictServerEvents.HandleRevocationRequestContext>()
            .UseScopedHandler<RevokeSessionOnTokenRevocation>()
            .SetOrder(OpenIddictServerHandlers.Revocation.RevokeToken.Descriptor.Order + 500)
            .SetType(OpenIddictServerHandlerType.Custom)
            .Build();

    public async ValueTask HandleAsync(OpenIddictServerEvents.HandleRevocationRequestContext context)
    {
        if (context.GenericTokenPrincipal?.GetAuthorizationId() is { Length: > 0 } id)
            await sessions.RevokeAsync(id, context.CancellationToken);
    }
}

// Indica si los roles y el cliente de escritorio ya están en la base. Hasta entonces el registro permanece cerrado:
// una cuenta nueva necesita el rol User.
public sealed class IdentitySeedState
{
    private volatile bool ready;
    public bool Ready { get => ready; set => ready = value; }
}

// Al iniciar registra los roles y el cliente de escritorio (son datos, no esquema: las migraciones siguen
// siendo un paso explícito). Después borra a diario los tokens y sesiones vencidos o revocados.
public sealed class IdentityMaintenance(IServiceProvider services, IOptions<AccountOptions> options, TimeProvider time,
    IdentitySeedState state, ILogger<IdentityMaintenance> logger) : BackgroundService
{
    private bool seeded => state.Ready;

    public override async Task StartAsync(CancellationToken cancellationToken)
    {
        await TrySeedAsync(cancellationToken);
        await base.StartAsync(cancellationToken);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            while (!seeded)
            {
                await Task.Delay(TimeSpan.FromMinutes(1), stoppingToken);
                await TrySeedAsync(stoppingToken);
            }
            using var timer = new PeriodicTimer(TimeSpan.FromHours(24));
            do
            {
                try
                {
                    await using var scope = services.CreateAsyncScope();
                    var threshold = time.GetUtcNow().AddDays(-Math.Max(1, options.Value.PruneAfterDays));
                    await scope.ServiceProvider.GetRequiredService<IOpenIddictTokenManager>().PruneAsync(threshold, stoppingToken);
                    await scope.ServiceProvider.GetRequiredService<IOpenIddictAuthorizationManager>().PruneAsync(threshold, stoppingToken);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    logger.LogWarning("No se pudieron borrar los tokens vencidos: {Error}", ex.GetType().Name);
                }
            } while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) { }
    }

    private async Task TrySeedAsync(CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = services.CreateAsyncScope();
            var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
            foreach (var name in VocaRoles.All)
                if (!await roles.RoleExistsAsync(name))
                    await roles.CreateAsync(new IdentityRole<Guid>(name) { Id = Guid.CreateVersion7() });
            var applications = scope.ServiceProvider.GetRequiredService<IOpenIddictApplicationManager>();
            var descriptor = VocaAuth.DesktopClient();
            if (await applications.FindByClientIdAsync(VocaAuth.DesktopClientId, cancellationToken) is { } existing)
                await applications.UpdateAsync(existing, descriptor, cancellationToken);
            else await applications.CreateAsync(descriptor, cancellationToken);
            state.Ready = true;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Sin las tablas de cuentas (migración pendiente) el catálogo sigue funcionando; se reintenta cada minuto.
            logger.LogError(ex, "No se pudieron registrar los roles y el cliente de escritorio");
        }
    }
}

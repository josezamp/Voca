using System.Net.Mail;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using OpenIddict.Abstractions;
using Voca.Api.Common;
using Voca.Api.Configuration;
using Voca.Api.Domain;
using Voca.Api.Infrastructure.Authentication;
using Voca.Api.Infrastructure.Email;
using Voca.Api.Infrastructure.Persistence;

namespace Voca.Api.Features.Accounts;

public enum CredentialCheck { Invalid, Unconfirmed, Valid }

// Reglas de las cuentas, compartidas por la API REST y por las pantallas web. Las respuestas a pedidos por
// correo son siempre las mismas, exista o no la cuenta; el nombre de usuario es público y sí informa si está en uso.
public sealed class AccountService(UserManager<VocaUser> users, SessionService sessions, IAccountEmailSender mail,
    IOptions<AccountOptions> options, IHttpContextAccessor http, TimeProvider time,
    BoundedCache cache, IdentitySeedState seed, VocaDbContext db, ILogger<AccountService> logger)
{
    private const string LinkError = "El enlace no es válido o venció. Pedí uno nuevo.";
    private AccountOptions Options => options.Value;
    private DateTime Now => time.GetUtcNow().UtcDateTime;

    public bool RegistrationOpen => Options.RegistrationEnabled && Options.HasTerms && mail.IsConfigured && seed.Ready;
    public bool HasAcceptedTerms(VocaUser user) => Options.HasTerms && user.TermsAcceptedAtUtc is not null &&
        user.TermsVersion == Options.TermsVersion;

    private string? ValidateAcceptance(bool accepted, string? version)
    {
        if (!Options.HasTerms || version != Options.TermsVersion)
            return "Revisá la versión vigente de los términos y volvé a elegir.";
        return accepted ? null : "Para continuar tenés que aceptar los términos de uso.";
    }

    public async Task<string?> AcceptTermsAsync(VocaUser user, bool accepted, string? version)
    {
        if (ValidateAcceptance(accepted, version) is { } error) return error;
        if (HasAcceptedTerms(user)) return null; // Repetir el envío no cambia la fecha.
        user.TermsVersion = Options.TermsVersion;
        user.TermsAcceptedAtUtc = user.UpdatedAtUtc = Now;
        return (await users.UpdateAsync(user)).Succeeded ? null : "No se pudo guardar la aceptación. Volvé a iniciar sesión.";
    }

    public async Task<Dictionary<string, string[]>> RegisterAsync(RegisterRequest? request)
    {
        if (!RegistrationOpen) return new() { ["registration"] = ["El registro todavía no está habilitado."] };
        var errors = new Dictionary<string, string[]>();
        string username = request?.Username?.Trim() ?? "", email = request?.Email?.Trim() ?? "";
        if (Usernames.Validate(username) is { } invalid) errors["username"] = [invalid];
        if (!IsEmail(email)) errors["email"] = ["Ingresá un correo válido."];
        ValidatePassword(request?.Password, request?.ConfirmPassword, "password", errors);
        if (ValidateAcceptance(request?.AcceptTerms == true, request?.TermsVersion) is { } errorMessage)
            errors[request?.TermsVersion == Options.TermsVersion ? "acceptTerms" : "termsVersion"] = [errorMessage];
        if (errors.Count > 0) return errors;

        // Una cuenta que nunca se confirmó y cuyo enlace venció no retiene el nombre ni el correo.
        var byName = await DropIfStaleAsync(await users.FindByNameAsync(username));
        var byEmail = await DropIfStaleAsync(await users.FindByEmailAsync(email));
        if (byName is not null && byName.Id != byEmail?.Id)
        {
            errors["username"] = ["Ese nombre de usuario ya está en uso."];
            return errors;
        }
        if (byEmail is not null)
        {
            // Misma respuesta que un registro nuevo. Quien es dueño del correo recibe cómo seguir.
            if (!byEmail.EmailConfirmed) await SendConfirmationAsync(byEmail);
            else await SendAsync("exists", byEmail, () => Task.FromResult(
                AccountEmails.AlreadyRegistered(byEmail.Email!, byEmail.UserName!, $"{BaseUrl}/account/forgot-password")));
            return errors;
        }

        var user = new VocaUser
        {
            UserName = username, Email = email, CreatedAtUtc = Now, UpdatedAtUtc = Now,
            TermsVersion = Options.TermsVersion, TermsAcceptedAtUtc = Now
        };
        IdentityResult created;
        try { created = await users.CreateAsync(user, request!.Password!); }
        catch (DbUpdateException)
        {
            // Dos registros simultáneos: decide la restricción única de la base.
            if (await users.FindByEmailAsync(email) is null) errors["username"] = ["Ese nombre de usuario ya está en uso."];
            return errors;
        }
        if (!created.Succeeded)
        {
            foreach (var error in created.Errors)
            {
                if (error.Code == nameof(IdentityErrorDescriber.DuplicateEmail)) return [];
                Add(errors, error.Code.Contains("UserName") ? "username" : error.Code.Contains("Email") ? "email" : "password", error.Description);
            }
            return errors;
        }
        // El rol nunca viene del cliente: toda cuenta nueva es un usuario común.
        // Si no se puede asignar, la cuenta no queda a medias.
        try
        {
            if (!(await users.AddToRoleAsync(user, VocaRoles.User)).Succeeded) throw new InvalidOperationException("No se pudo asignar el rol.");
        }
        catch (Exception ex) when (ex is InvalidOperationException or DbUpdateException)
        {
            await users.DeleteAsync(user);
            throw;
        }
        await SendConfirmationAsync(user);
        return errors;
    }

    public async Task ResendConfirmationAsync(string? email)
    {
        if (email is { Length: > 0 and <= 254 } && await users.FindByEmailAsync(email.Trim()) is { EmailConfirmed: false } user)
            await SendConfirmationAsync(user);
    }

    public async Task<bool> ConfirmEmailAsync(string? userId, string? token)
    {
        if (Decode(token) is not { } decoded || await FindAsync(userId) is not { } user) return false;
        if (!(await users.ConfirmEmailAsync(user, decoded)).Succeeded) return false;
        user.UpdatedAtUtc = Now;
        await users.UpdateAsync(user);
        return true;
    }

    public async Task ForgotPasswordAsync(string? email)
    {
        if (email is not { Length: > 0 and <= 254 } || await users.FindByEmailAsync(email.Trim()) is not { } user) return;
        // Sin correo confirmado todavía no hay cuenta habilitada: se reenvía la confirmación.
        if (!user.EmailConfirmed) { await SendConfirmationAsync(user); return; }
        await SendAsync("reset", user, async () =>
        {
            var token = Encode(await users.GeneratePasswordResetTokenAsync(user));
            return AccountEmails.PasswordReset(user.Email!, user.UserName!,
                $"{BaseUrl}/account/reset-password?userId={user.Id}&token={token}", Options.PasswordResetMinutes);
        });
    }

    public async Task<Dictionary<string, string[]>> ResetPasswordAsync(string? userId, string? token, string? password, string? confirm)
    {
        var errors = new Dictionary<string, string[]>();
        ValidatePassword(password, confirm, "password", errors);
        if (errors.Count > 0) return errors;
        if (Decode(token) is not { } decoded || await FindAsync(userId) is not { } user)
        {
            errors["token"] = [LinkError];
            return errors;
        }
        // Identity cambia el sello de seguridad: el mismo enlace no sirve dos veces.
        var result = await users.ResetPasswordAsync(user, decoded, password!);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
                Add(errors, error.Code == nameof(IdentityErrorDescriber.InvalidToken) ? "token" : "password",
                    error.Code == nameof(IdentityErrorDescriber.InvalidToken) ? LinkError : error.Description);
            return errors;
        }
        await users.SetLockoutEndDateAsync(user, null);
        await users.ResetAccessFailedCountAsync(user);
        await AfterPasswordChangeAsync(user, keepAuthorizationId: null);
        return errors;
    }

    public async Task<Dictionary<string, string[]>> ChangePasswordAsync(VocaUser user, string? current, string? password, string? confirm,
        string? keepAuthorizationId)
    {
        var errors = new Dictionary<string, string[]>();
        ValidatePassword(password, confirm, "newPassword", errors);
        if (errors.Count > 0) return errors;
        if (!await CheckPasswordAsync(user, current))
        {
            errors["currentPassword"] = ["La contraseña actual no es correcta."];
            return errors;
        }
        var result = await users.ChangePasswordAsync(user, current!, password!);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors) Add(errors, "newPassword", error.Description);
            return errors;
        }
        await AfterPasswordChangeAsync(user, keepAuthorizationId);
        return errors;
    }

    public async Task<Dictionary<string, string[]>> DeleteAsync(VocaUser user, string? password)
    {
        var errors = new Dictionary<string, string[]>();
        if (!await CheckPasswordAsync(user, password))
        {
            errors["currentPassword"] = ["La contraseña no es correcta."];
            return errors;
        }
        string email = user.Email!, username = user.UserName!;
        await sessions.RevokeAllAsync(user);
        // Todo o nada: los datos vinculados a la cuenta y la cuenta misma se eliminan en una transacción.
        bool deleted = await db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            await using var transaction = await db.Database.BeginTransactionAsync();
            // Las valoraciones se borran: los promedios públicos dejan de contarlas en la consulta siguiente.
            await db.LyricsRatings.Where(r => r.UserId == user.Id).ExecuteDeleteAsync();
            // Los reportes quedan sin autor y sin su texto libre; la categoría sigue sirviendo a la moderación.
            await db.LyricsReports.Where(r => r.UserId == user.Id).ExecuteUpdateAsync(s => s
                .SetProperty(r => r.UserId, (Guid?)null).SetProperty(r => r.Description, (string?)null));
            // Lo que verificó sigue verificado, sin el dato de quién lo hizo.
            await db.TrackLyrics.Where(l => l.VerifiedByUserId == user.Id).ExecuteUpdateAsync(s => s
                .SetProperty(l => l.VerifiedByUserId, (Guid?)null));
            if (!(await users.DeleteAsync(user)).Succeeded) return false;
            await transaction.CommitAsync();
            return true;
        });
        if (!deleted)
        {
            errors[""] = ["No se pudo eliminar la cuenta. Intentá de nuevo."];
            return errors;
        }
        logger.LogInformation("Cuenta {UserId} eliminada", user.Id);
        await SendAsync("deleted", user, () => Task.FromResult(AccountEmails.AccountDeleted(email, username)), throttle: false);
        return errors;
    }

    public Task RevokeSessionsAsync(VocaUser user) => sessions.RevokeAllAsync(user);

    public async Task<Dictionary<string, string[]>> UpdateDisplayNameAsync(VocaUser user, string? displayName)
    {
        var errors = new Dictionary<string, string[]>();
        var clean = displayName is null || displayName.Length > FieldLimits.DisplayName * 4 ? null : TextNormalizer.Clean(displayName);
        if (displayName is { Length: > 0 } && (clean is null || clean.Length > FieldLimits.DisplayName))
        {
            errors["displayName"] = [$"Máximo {FieldLimits.DisplayName} caracteres."];
            return errors;
        }
        user.DisplayName = string.IsNullOrEmpty(clean) ? null : clean;
        user.UpdatedAtUtc = Now;
        if (!(await users.UpdateAsync(user)).Succeeded) errors["displayName"] = ["No se pudo guardar el nombre."];
        return errors;
    }

    // Credenciales con usuario o correo. Una cuenta inexistente, una contraseña incorrecta y una cuenta
    // bloqueada responden igual; «sin confirmar» solo se informa a quien ya demostró conocer la contraseña.
    public async Task<(VocaUser? User, CredentialCheck Result)> CheckCredentialsAsync(string? identifier, string? password)
    {
        identifier = identifier?.Trim() ?? "";
        password ??= "";
        var user = identifier.Length is 0 or > 254 || password.Length > VocaAuth.MaxPasswordLength ? null
            : identifier.Contains('@') ? await users.FindByEmailAsync(identifier) : await users.FindByNameAsync(identifier);
        if (user is null)
        {
            // Mismo costo que verificar una contraseña real, para no distinguir cuentas por el tiempo de respuesta.
            users.PasswordHasher.HashPassword(new VocaUser(), password.Length > VocaAuth.MaxPasswordLength ? "" : password);
            return (null, CredentialCheck.Invalid);
        }
        if (!await CheckPasswordAsync(user, password) || user.Status != AccountStatus.Active) return (null, CredentialCheck.Invalid);
        return (user, user.EmailConfirmed ? CredentialCheck.Valid : CredentialCheck.Unconfirmed);
    }

    public async Task<VocaUser?> FindActiveAsync(ClaimsPrincipal principal) =>
        principal.GetClaim(VocaAuth.TermsClaim) == Options.TermsVersion &&
        await FindAsync(principal.GetClaim(OpenIddictConstants.Claims.Subject)) is { Status: AccountStatus.Active, EmailConfirmed: true } user &&
        HasAcceptedTerms(user) ? user : null;

    // Se consulta la base, no el token: un rol retirado deja de servir aunque el access token siga vigente.
    public async Task<bool> IsModeratorAsync(VocaUser user) =>
        await users.IsInRoleAsync(user, VocaRoles.Moderator) || await users.IsInRoleAsync(user, VocaRoles.Administrator);

    public async Task<AccountResponse> DescribeAsync(VocaUser user) => new(user.Id, user.UserName!, user.DisplayName, user.Email!,
        user.EmailConfirmed, user.CreatedAtUtc, user.UpdatedAtUtc, [.. (await users.GetRolesAsync(user)).Order()]);

    // Perfil público: solo cuentas habilitadas, y nada más que el identificador y los nombres.
    public async Task<PublicProfileResponse?> FindPublicAsync(string username) =>
        Usernames.HasValidFormat(username) && await users.FindByNameAsync(username) is { Status: AccountStatus.Active, EmailConfirmed: true } user
            ? new(user.Id, user.UserName!, user.DisplayName) : null;

    // Cada intento fallido cuenta para el bloqueo temporal, también fuera de la pantalla de acceso.
    private async Task<bool> CheckPasswordAsync(VocaUser user, string? password)
    {
        if (await users.IsLockedOutAsync(user)) return false;
        if (password is not { Length: > 0 and <= VocaAuth.MaxPasswordLength } || !await users.CheckPasswordAsync(user, password))
        {
            await users.AccessFailedAsync(user);
            return false;
        }
        await users.ResetAccessFailedCountAsync(user);
        return true;
    }

    private async Task AfterPasswordChangeAsync(VocaUser user, string? keepAuthorizationId)
    {
        user.UpdatedAtUtc = Now;
        await users.UpdateAsync(user);
        await sessions.RevokeAllAsync(user, keepAuthorizationId);
        await SendAsync("changed", user, () => Task.FromResult(AccountEmails.PasswordChanged(user.Email!, user.UserName!)), throttle: false);
    }

    private Task SendConfirmationAsync(VocaUser user) => SendAsync("confirm", user, async () =>
    {
        var token = Encode(await users.GenerateEmailConfirmationTokenAsync(user));
        return AccountEmails.Confirmation(user.Email!, user.UserName!,
            $"{BaseUrl}/account/confirm-email?userId={user.Id}&token={token}", Options.EmailConfirmationHours);
    });

    // Una falla del proveedor no revierte la operación: la persona puede pedir el correo de nuevo.
    // El registro nunca incluye el destinatario, el enlace ni el contenido.
    private async Task SendAsync(string kind, VocaUser user, Func<Task<EmailMessage>> build, bool throttle = true)
    {
        string key = $"mail:{kind}:{user.Id}";
        if (throttle && Options.EmailCooldownSeconds > 0)
        {
            if (cache.TryGetValue(key, out _)) return;
            cache.Set(key, true, new MemoryCacheEntryOptions { Size = 1, AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(Options.EmailCooldownSeconds) });
        }
        try { await mail.SendAsync(await build(), CancellationToken.None); }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            cache.Remove(key);
            logger.LogWarning("No se pudo enviar el correo {Kind} de la cuenta {UserId}: {Error}", kind, user.Id, ex.GetType().Name);
        }
    }

    private async Task<VocaUser?> DropIfStaleAsync(VocaUser? user)
    {
        if (user is not { EmailConfirmed: false } || user.CreatedAtUtc >= Now.AddHours(-Options.EmailConfirmationHours)) return user;
        await users.DeleteAsync(user);
        return null;
    }

    private async Task<VocaUser?> FindAsync(string? userId) => Guid.TryParse(userId, out _) ? await users.FindByIdAsync(userId!) : null;

    private string BaseUrl => Options.PublicUrl is { Length: > 0 } configured ? configured.TrimEnd('/')
        : http.HttpContext?.Request is { } request ? $"{request.Scheme}://{request.Host}{request.PathBase}"
        : throw new InvalidOperationException("Falta Accounts:PublicUrl.");

    private static void ValidatePassword(string? password, string? confirm, string field, Dictionary<string, string[]> errors)
    {
        if (password is null || password.Length < 15) errors[field] = ["La contraseña debe tener al menos 15 caracteres. Puede ser una frase."];
        else if (password.Length > VocaAuth.MaxPasswordLength) errors[field] = [$"La contraseña admite hasta {VocaAuth.MaxPasswordLength} caracteres."];
        else if (password != confirm) errors["confirmPassword"] = ["Las contraseñas no coinciden."];
    }

    private static bool IsEmail(string email) => email.Length is > 2 and <= 254 && !email.Any(char.IsWhiteSpace) &&
        MailAddress.TryCreate(email, out var parsed) && parsed.Address == email && parsed.Host.Contains('.');

    private static void Add(Dictionary<string, string[]> errors, string field, string message) =>
        errors[field] = errors.TryGetValue(field, out var existing) ? [.. existing, message] : [message];

    private static string Encode(string token) => WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));

    private static string? Decode(string? token)
    {
        if (token is not { Length: > 0 and <= 4096 }) return null;
        try { return Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(token)); }
        catch (FormatException) { return null; }
    }
}

public static class Usernames
{
    public const int MinLength = 3, MaxLength = 24;

    // Nombres que sugieren hablar en nombre de Voca. También se rechazan sus combinaciones y variantes con
    // números o guiones: «voca_admin», «Adm1n», «soporte2».
    private static readonly string[] Reserved =
    [
        "admin", "administrator", "administrador", "support", "soporte", "system", "sistema", "voca", "moderator",
        "moderador", "mod", "staff", "official", "oficial", "root", "team", "equipo", "help", "ayuda", "security",
        "seguridad", "api", "app"
    ];

    public static bool HasValidFormat(string? username) => username is { Length: >= MinLength and <= MaxLength } &&
        username.All(c => char.IsAsciiLetterOrDigit(c) || c == '_');

    public static string? Validate(string username) =>
        !HasValidFormat(username) ? $"Entre {MinLength} y {MaxLength} caracteres: letras sin acento, números y guion bajo."
        : IsReserved(username) ? "Ese nombre de usuario no está disponible."
        : null;

    public static bool IsReserved(string username)
    {
        var lower = username.ToLowerInvariant();
        var letters = new string([.. lower.Where(char.IsAsciiLetter)]);
        var decoded = new string([.. lower.Where(c => c != '_').Select(c => c switch
        {
            '0' => 'o', '1' => 'i', '3' => 'e', '4' => 'a', '5' => 's', '7' => 't', _ => c
        }).Where(char.IsAsciiLetter)]);
        return IsMadeOfReserved(letters) || IsMadeOfReserved(decoded);
    }

    private static bool IsMadeOfReserved(string value)
    {
        if (value.Length == 0) return false;
        var reachable = new bool[value.Length + 1];
        reachable[0] = true;
        for (int i = 0; i < value.Length; i++)
        {
            if (!reachable[i]) continue;
            foreach (var word in Reserved)
                if (string.CompareOrdinal(value, i, word, 0, word.Length) == 0 && i + word.Length <= value.Length)
                    reachable[i + word.Length] = true;
        }
        return reachable[value.Length];
    }
}

using Microsoft.AspNetCore.Identity;

namespace Voca.Api.Domain;

// Cuenta de Voca. El correo, su confirmación, el hash de la contraseña, el bloqueo y el sello de seguridad
// los administra ASP.NET Core Identity. `Id` es el identificador estable al que se vincularán las
// valoraciones y contribuciones de las próximas etapas; `UserName` es el nombre público y no cambia.
public sealed class VocaUser : IdentityUser<Guid>
{
    public VocaUser() => Id = Guid.CreateVersion7();

    public string? DisplayName { get; set; }
    public AccountStatus Status { get; set; } = AccountStatus.Active;
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
    // Versión de los términos aceptada al registrarse. Vacío mientras no haya términos publicados.
    public string? TermsVersion { get; set; }
    public DateTime? TermsAcceptedAtUtc { get; set; }
}

public enum AccountStatus
{
    Active = 1,
    // Reservado para la moderación de etapas futuras: una cuenta suspendida no puede iniciar sesión.
    Suspended = 2
}

public static class VocaRoles
{
    public const string User = "User", Moderator = "Moderator", Administrator = "Administrator";
    public static readonly string[] All = [User, Moderator, Administrator];
}

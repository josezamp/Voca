using System.Text;
using System.Text.Encodings.Web;
using Microsoft.Extensions.Options;
using Voca.Api.Configuration;

namespace Voca.Api.Infrastructure.Email;

public sealed record EmailMessage(string To, string Subject, string Html, string Text);

// Envío de correos de cuentas, independiente del proveedor. La implementación real (Conecta) se registra
// cuando exista su contrato; hasta entonces no hay proveedor de producción.
public interface IAccountEmailSender
{
    // Sin un proveedor capaz de entregar correo, el registro permanece cerrado.
    bool IsConfigured { get; }
    Task SendAsync(EmailMessage message, CancellationToken cancellationToken);
}

public sealed class NullEmailSender : IAccountEmailSender
{
    public bool IsConfigured => false;
    public Task SendAsync(EmailMessage message, CancellationToken cancellationToken) => Task.CompletedTask;
}

// Solo para desarrollo: deja cada mensaje como archivo en una carpeta local. Los mensajes contienen enlaces
// de confirmación y recuperación, por eso Program se niega a registrarlo fuera de Development.
public sealed class PickupEmailSender(IOptions<EmailOptions> options, TimeProvider time) : IAccountEmailSender
{
    public bool IsConfigured => true;

    public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        var directory = options.Value.PickupDirectory is { Length: > 0 } configured ? configured
            : Path.Combine(Path.GetTempPath(), "voca-mail");
        Directory.CreateDirectory(directory);
        var file = Path.Combine(directory, $"{time.GetUtcNow():yyyyMMdd-HHmmss}-{Guid.NewGuid():N}.html");
        var header = $"<!-- Para: {HtmlEncoder.Default.Encode(message.To)} | Asunto: {HtmlEncoder.Default.Encode(message.Subject)} -->\n";
        await File.WriteAllTextAsync(file, header + message.Html, Encoding.UTF8, cancellationToken);
    }
}

// Textos de los correos. Todos llevan la identidad de Voca, el nombre de usuario y cómo actuar si el
// destinatario no pidió el mensaje. Ninguno incluye la contraseña ni datos de la sesión.
public static class AccountEmails
{
    public static EmailMessage Confirmation(string to, string username, string link, int hours) => Build(to,
        "Confirmá tu correo en Voca", username,
        $"Para terminar de crear tu cuenta, confirmá que este correo es tuyo. El enlace vence en {Hours(hours)}.",
        "Confirmar correo", link,
        "Si no creaste una cuenta en Voca, ignorá este mensaje: sin la confirmación la cuenta no se habilita.");

    public static EmailMessage PasswordReset(string to, string username, string link, int minutes) => Build(to,
        "Restablecé tu contraseña de Voca", username,
        $"Recibimos un pedido para cambiar la contraseña de tu cuenta. El enlace vence en {minutes} minutos y sirve una sola vez.",
        "Elegir una contraseña nueva", link,
        "Si no lo pediste, ignorá este mensaje: tu contraseña sigue siendo la misma.");

    public static EmailMessage PasswordChanged(string to, string username) => Build(to,
        "Cambiaste tu contraseña de Voca", username,
        "La contraseña de tu cuenta se cambió y se cerraron las demás sesiones.", null, null,
        "Si no fuiste vos, restablecé la contraseña desde la pantalla de acceso con la opción «Olvidé mi contraseña».");

    public static EmailMessage AccountDeleted(string to, string username) => Build(to,
        "Tu cuenta de Voca se eliminó", username,
        "Eliminamos tu cuenta y cerramos todas sus sesiones. Voca sigue funcionando sin cuenta.", null, null,
        "Si no fuiste vos, alguien conocía tu contraseña: cambiala en los otros servicios donde la uses.");

    public static EmailMessage AlreadyRegistered(string to, string username, string link) => Build(to,
        "Ya tenés una cuenta en Voca", username,
        "Alguien intentó crear una cuenta con este correo, que ya está registrado. Si fuiste vos, entrá con tu " +
        "nombre de usuario o recuperá la contraseña.", "Olvidé mi contraseña", link,
        "Si no fuiste vos, ignorá este mensaje: tu cuenta no cambió.");

    private static string Hours(int hours) => hours == 1 ? "1 hora" : $"{hours} horas";

    private static EmailMessage Build(string to, string subject, string username, string body, string? action, string? link, string footer)
    {
        var html = HtmlEncoder.Default;
        var button = link is null ? "" :
            $"<p style=\"margin:26px 0\"><a href=\"{html.Encode(link)}\" style=\"background:#CDB8FA;color:#261D37;font-weight:600;" +
            $"text-decoration:none;padding:11px 18px;border-radius:9px;display:inline-block\">{html.Encode(action!)}</a></p>" +
            $"<p style=\"font-size:12px;color:#9C94AC;word-break:break-all\">Si el botón no funciona, copiá este enlace en el navegador:<br>{html.Encode(link)}</p>";
        var document =
            "<!doctype html><html lang=\"es\"><body style=\"margin:0;padding:24px;background:#12101A;font-family:'Segoe UI',Arial,sans-serif\">" +
            "<div style=\"max-width:460px;margin:0 auto;background:#1B1926;border:1px solid #373343;border-radius:14px;padding:28px;color:#EEEAF6\">" +
            "<p style=\"margin:0 0 22px;font-size:20px;font-weight:600;color:#FAF7FF\"><span style=\"color:#CBB7FF\">&#10003;&#10003;</span> Voca</p>" +
            $"<p style=\"margin:0 0 12px;font-size:15px\">Hola, <strong>@{html.Encode(username)}</strong>.</p>" +
            $"<p style=\"margin:0;font-size:14px;line-height:1.55;color:#D5CEE2\">{html.Encode(body)}</p>{button}" +
            $"<p style=\"margin:22px 0 0;font-size:12px;line-height:1.5;color:#9C94AC\">{html.Encode(footer)}</p>" +
            "</div></body></html>";
        var text = $"Voca\n\nHola, @{username}.\n\n{body}\n" + (link is null ? "" : $"\n{action}: {link}\n") + $"\n{footer}\n";
        return new EmailMessage(to, subject, document, text);
    }
}

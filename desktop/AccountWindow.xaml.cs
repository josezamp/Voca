using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Voca;

// Perfil personal. No es modal y no pide contraseñas: cambiarla o eliminar la cuenta se hace en el navegador.
// Los avisos se muestran como texto en la ventana, nunca como diálogos.
internal partial class AccountWindow : Window
{
    private static readonly CultureInfo Spanish = CultureInfo.GetCultureInfo("es");
    private readonly AccountSession session;
    private readonly Action<Uri> openPage;
    private bool busy, edited, visitedWeb, closed;

    public AccountWindow(AccountSession session, Action<Uri> openPage)
    {
        InitializeComponent();
        this.session = session;
        this.openPage = openPage;
        session.Changed += Render;
        Closed += (_, _) => { closed = true; session.Changed -= Render; };
        // Al volver del navegador puede haber cambiado algo (o haberse eliminado la cuenta): se vuelve a consultar.
        Activated += (_, _) =>
        {
            if (!visitedWeb) return;
            visitedWeb = false;
            _ = session.RefreshProfileAsync();
        };
        Render();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        UpdateLayout();
        var area = SystemParameters.WorkArea;
        double left = area.Right - Width - 16, top = area.Top + 16;
        if (Owner is { } main)
        {
            // Arriba de la ventana de letras si hay lugar; si no, debajo.
            left = main.Left;
            top = main.Top + 2 - ActualHeight >= area.Top ? main.Top + 2 - ActualHeight : main.Top + main.Height - 2;
        }
        Left = Math.Clamp(left, area.Left, Math.Max(area.Left, area.Right - Width));
        Top = Math.Clamp(top, area.Top, Math.Max(area.Top, area.Bottom - ActualHeight));
    }

    private void Render()
    {
        // Sin sesión no hay nada que mostrar: la ventana se cierra sola y el menú vuelve a ofrecer «Iniciar sesión».
        if (closed) return;
        if (session.State is not (AccountState.Authenticated or AccountState.Offline))
        {
            Close();
            return;
        }
        // Sin conexión puede no conocerse todavía el perfil: se muestra lo que haya.
        var profile = session.Profile;
        bool online = session.State == AccountState.Authenticated && profile is not null;
        UsernameText.Text = profile is null ? "Tu cuenta" : "@" + profile.Username;
        OfflineText.Visibility = online ? Visibility.Collapsed : Visibility.Visible;
        // Lo que la persona está escribiendo no se pisa con lo que llegue del servidor.
        if (!edited) DisplayNameBox.Text = profile?.DisplayName ?? "";
        EmailText.Text = profile?.Email ?? "—";
        EmailText.ToolTip = profile?.Email;
        VerifiedText.Text = profile?.Email is null ? "—" : profile.EmailConfirmed ? "Correo verificado" : "Pendiente";
        SinceText.Text = profile?.CreatedAtUtc is { } created
            ? DateTime.SpecifyKind(created, DateTimeKind.Utc).ToLocalTime().ToString("d 'de' MMMM 'de' yyyy", Spanish) : "—";
        DisplayNameBox.IsEnabled = online && !busy;
        SaveButton.IsEnabled = online && !busy && edited;
        SignOutAllButton.IsEnabled = online && !busy;
        SignOutButton.IsEnabled = !busy;
        if (session.Notice is { } notice) Say(notice);
    }

    private void Say(string? text)
    {
        StatusText.Text = text ?? "";
        StatusText.Visibility = string.IsNullOrEmpty(text) ? Visibility.Collapsed : Visibility.Visible;
    }

    private async Task Run(Func<Task> work)
    {
        if (busy) return;
        busy = true;
        Render();
        try { await work(); }
        finally
        {
            busy = false;
            Render();
        }
    }

    private void DisplayNameChanged(object sender, TextChangedEventArgs e)
    {
        if (session is null) return;
        edited = DisplayNameBox.Text.Trim() != (session.Profile?.DisplayName ?? "");
        SaveButton.IsEnabled = edited && !busy && session.State == AccountState.Authenticated;
    }

    private async void SaveClick(object sender, RoutedEventArgs e) => await Run(async () =>
    {
        var name = DisplayNameBox.Text.Trim();
        var error = await session.UpdateDisplayNameAsync(name.Length == 0 ? null : name);
        if (error is null) edited = false;
        Say(error ?? "Nombre visible guardado.");
    });

    private void ChangePasswordClick(object sender, RoutedEventArgs e) => OpenWeb("account/change-password");

    private void DeleteClick(object sender, RoutedEventArgs e) => OpenWeb("account/delete");

    private void OpenWeb(string path)
    {
        try
        {
            openPage(session.PageUri(path));
            visitedWeb = true;
            Say("Continuá en tu navegador.");
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            Say("No se pudo abrir el navegador.");
        }
    }

    private async void SignOutAllClick(object sender, RoutedEventArgs e) => await Run(async () => await session.SignOutEverywhereAsync());

    private async void SignOutClick(object sender, RoutedEventArgs e) => await Run(session.SignOutAsync);

    private void CloseClick(object sender, RoutedEventArgs e) => Close();

    private void DragHeader(object sender, MouseButtonEventArgs e)
    {
        if (e.LeftButton == MouseButtonState.Pressed) DragMove();
    }
}

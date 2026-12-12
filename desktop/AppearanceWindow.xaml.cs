using System.Windows;
using System.Windows.Input;

namespace Voca;

// Panel de apariencia. No es modal: Voca sigue mostrando la letra y refleja cada cambio mientras está abierto.
internal partial class AppearanceWindow : Window
{
    public AppearanceWindow(AppearanceViewModel model)
    {
        InitializeComponent();
        DataContext = model;
        model.CloseRequested += Close;
        // Cerrar por cualquier vía sin aplicar restaura lo guardado.
        Closed += (_, _) => model.Dispose();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        Place();
    }

    // Se ubica al lado de la ventana de letras sin taparla: arriba, a la derecha o a la izquierda, según haya lugar.
    private void Place()
    {
        var area = SystemParameters.WorkArea;
        if (Owner is { } owner && !area.Contains(new Point(owner.Left + owner.Width / 2, owner.Top + owner.Height / 2)))
            area = new Rect(SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenTop,
                SystemParameters.VirtualScreenWidth, SystemParameters.VirtualScreenHeight);
        Height = Math.Min(Height, area.Height);
        double left = area.Right - Width - 16, top = area.Top + 16;
        if (Owner is { } main)
        {
            // El margen transparente de 10 px no cuenta como separación.
            const double gap = -2;
            if (main.Top - gap - Height >= area.Top) (left, top) = (main.Left, main.Top - gap - Height);
            else if (main.Left + main.Width + gap + Width <= area.Right) (left, top) = (main.Left + main.Width + gap, main.Top + main.Height - Height);
            else if (main.Left - gap - Width >= area.Left) (left, top) = (main.Left - gap - Width, main.Top + main.Height - Height);
        }
        Left = Math.Clamp(left, area.Left, Math.Max(area.Left, area.Right - Width));
        Top = Math.Clamp(top, area.Top, Math.Max(area.Top, area.Bottom - Height));
    }

    private void DragHeader(object sender, MouseButtonEventArgs e)
    {
        if (e.LeftButton == MouseButtonState.Pressed) DragMove();
    }
}

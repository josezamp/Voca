using System.Windows;
using System.Windows.Input;

namespace Voca;

// Centro de privacidad. No es modal: la letra sigue en pantalla y cada cambio vale en el acto.
internal partial class PrivacyWindow : Window
{
    public PrivacyWindow(PrivacyViewModel model)
    {
        InitializeComponent();
        DataContext = model;
        // Al volver a la ventana se recuentan los archivos: pudo guardarse o reemplazarse una letra mientras tanto.
        Activated += (_, _) => model.RefreshStorage();
        Closed += (_, _) => model.Dispose();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        Place();
    }

    // Igual que Apariencia: al lado de la ventana de letras sin taparla, según haya lugar.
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

    private void CloseClick(object sender, RoutedEventArgs e) => Close();

    private void DragHeader(object sender, MouseButtonEventArgs e)
    {
        if (e.LeftButton == MouseButtonState.Pressed) DragMove();
    }
}

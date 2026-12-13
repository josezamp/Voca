using System.Windows;
using System.Windows.Input;

namespace Voca;

// Asistente de primera ejecución. No es modal: la letra guardada sigue en pantalla mientras la persona decide.
internal partial class FirstRunWindow : Window
{
    public FirstRunWindow(FirstRunViewModel model)
    {
        InitializeComponent();
        DataContext = model;
        model.CloseRequested += Close;
        Closed += (_, _) => { model.CloseRequested -= Close; model.Dispose(); };
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        // Centrado en la pantalla donde está la ventana de letras: es lo primero que hay que mirar.
        var area = SystemParameters.WorkArea;
        if (Owner is { } owner && !area.Contains(new Point(owner.Left + owner.Width / 2, owner.Top + owner.Height / 2)))
            area = new Rect(SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenTop,
                SystemParameters.VirtualScreenWidth, SystemParameters.VirtualScreenHeight);
        Height = Math.Min(Height, area.Height);
        Left = area.Left + Math.Max(0, (area.Width - Width) / 2);
        Top = area.Top + Math.Max(0, (area.Height - Height) / 2);
    }

    private void CloseClick(object sender, RoutedEventArgs e) => Close();

    private void DragHeader(object sender, MouseButtonEventArgs e)
    {
        if (e.LeftButton == MouseButtonState.Pressed) DragMove();
    }
}

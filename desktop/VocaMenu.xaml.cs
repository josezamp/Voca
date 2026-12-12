using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Voca;

// Categorías del menú, en el orden en que se muestran. Las que no tienen opciones no se dibujan,
// así que una etapa futura solo agrega VocaMenuItem con su grupo.
internal enum VocaMenuGroup { Apariencia, Letras, Comportamiento, Configuracion, Cuenta, Aplicacion, Salir }

internal sealed class VocaMenuItem(VocaMenuGroup group, string title, string icon, ICommand command) : INotifyPropertyChanged
{
    private bool isChecked;

    public VocaMenuGroup Group => group;
    public string Title => title;
    public Geometry Icon { get; } = Geometry.Parse(icon);
    public ICommand Command => command;
    // Texto secundario a la derecha, por ejemplo la versión.
    public string? Hint { get; init; }

    public bool IsChecked
    {
        get => isChecked;
        set
        {
            if (isChecked == value) return;
            isChecked = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsChecked)));
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
}

internal sealed class VocaMenuSeparator;

internal sealed class RelayCommand(Action execute, Func<bool>? canExecute = null) : ICommand
{
    public event EventHandler? CanExecuteChanged
    {
        add => CommandManager.RequerySuggested += value;
        remove => CommandManager.RequerySuggested -= value;
    }

    public bool CanExecute(object? parameter) => canExecute?.Invoke() ?? true;
    public void Execute(object? parameter) => execute();
}

// Botón con el logo y el nombre que despliega un menú propio debajo, alineado a la izquierda.
internal partial class VocaMenu : UserControl
{
    public static readonly DependencyProperty IsOpenProperty = DependencyProperty.Register(
        nameof(IsOpen), typeof(bool), typeof(VocaMenu),
        new PropertyMetadata(false, (d, e) => ((VocaMenu)d).OnIsOpenChanged((bool)e.NewValue)));

    private static readonly Duration OpenTime = TimeSpan.FromMilliseconds(150);
    private IReadOnlyList<VocaMenuItem> items = [];
    private Point? pressedAt;
    private bool openedByKeyboard, closedByPress;
    private long closedAt;

    public VocaMenu() => InitializeComponent();

    public event EventHandler? Closed;

    public bool IsOpen
    {
        get => (bool)GetValue(IsOpenProperty);
        set => SetValue(IsOpenProperty, value);
    }

    public IReadOnlyList<VocaMenuItem> Items
    {
        get => items;
        set
        {
            items = value;
            var rows = new List<object>();
            foreach (var group in value.GroupBy(item => item.Group).OrderBy(g => g.Key))
            {
                if (rows.Count > 0) rows.Add(new VocaMenuSeparator());
                rows.AddRange(group);
            }
            Rows.ItemsSource = rows;
        }
    }

    // Las filas existen mientras el menú está abierto.
    internal IEnumerable<Button> RowButtons()
    {
        for (int i = 0; i < Rows.Items.Count; i++)
            if (Rows.ItemContainerGenerator.ContainerFromIndex(i) is ContentPresenter { } row &&
                VisualTreeHelper.GetChildrenCount(row) > 0 && VisualTreeHelper.GetChild(row, 0) is Button button)
                yield return button;
    }

    private void OnIsOpenChanged(bool open)
    {
        MenuPopup.IsOpen = open;
        ChevronTurn.BeginAnimation(RotateTransform.AngleProperty,
            new DoubleAnimation(open ? 180 : 0, SystemParameters.ClientAreaAnimation ? OpenTime : TimeSpan.Zero));
    }

    private void ToggleClick(object sender, RoutedEventArgs e)
    {
        // El clic que cierra el menú desde afuera cae sobre este botón: no debe volver a abrirlo.
        if (closedByPress) { closedByPress = false; return; }
        openedByKeyboard = InputManager.Current.MostRecentInputDevice is KeyboardDevice;
        IsOpen = !IsOpen;
    }

    private void PopupOpened(object? sender, EventArgs e)
    {
        if (SystemParameters.ClientAreaAnimation)
        {
            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            Surface.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, OpenTime));
            Slide.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(-6, 0, OpenTime) { EasingFunction = ease });
        }
        Surface.UpdateLayout();
        // Con teclado se entra a la primera opción; con mouse el foco queda en el menú sin resaltar ninguna.
        if (!openedByKeyboard || RowButtons().FirstOrDefault(b => b.IsEnabled) is not { } first) Surface.Focus();
        else first.Focus();
    }

    private void PopupClosed(object? sender, EventArgs e)
    {
        bool hadFocus = Surface.IsKeyboardFocusWithin;
        closedAt = Environment.TickCount64;
        closedByPress = IsOpen && Mouse.LeftButton == MouseButtonState.Pressed &&
            new Rect(MenuButton.RenderSize).Contains(Mouse.GetPosition(MenuButton));
        IsOpen = false;
        if (hadFocus) MenuButton.Focus();
        Closed?.Invoke(this, EventArgs.Empty);
    }

    private void RowClick(object sender, RoutedEventArgs e) => IsOpen = false;

    private void MenuKeyDown(object sender, KeyEventArgs e)
    {
        if (!IsOpen)
        {
            if (e.Key != Key.Down || !MenuButton.IsKeyboardFocused) return;
            openedByKeyboard = true;
            IsOpen = true;
            e.Handled = true;
            return;
        }
        var rows = RowButtons().Where(b => b.IsEnabled).ToList();
        int current = rows.FindIndex(b => b.IsKeyboardFocused);
        int target;
        switch (e.Key)
        {
            case Key.Escape: IsOpen = false; e.Handled = true; return;
            case Key.Down: target = current + 1; break;
            case Key.Up: target = current < 0 ? rows.Count - 1 : current - 1; break;
            case Key.Home: target = 0; break;
            case Key.End: target = rows.Count - 1; break;
            default: return;
        }
        e.Handled = true;
        if (rows.Count > 0) rows[(target + rows.Count) % rows.Count].Focus();
    }

    private void ButtonMouseDown(object sender, MouseButtonEventArgs e)
    {
        pressedAt = e.GetPosition(this);
        // Solo la misma pulsación que cerró el menú llega enseguida; una posterior es un clic nuevo.
        if (Environment.TickCount64 - closedAt > 50) closedByPress = false;
    }

    // El logo sigue sirviendo para mover la ventana: si se arrastra, no cuenta como clic.
    private void ButtonMouseMove(object sender, MouseEventArgs e)
    {
        if (pressedAt is not { } from) return;
        if (e.LeftButton != MouseButtonState.Pressed) { pressedAt = null; return; }
        var moved = e.GetPosition(this) - from;
        if (Math.Abs(moved.X) < SystemParameters.MinimumHorizontalDragDistance &&
            Math.Abs(moved.Y) < SystemParameters.MinimumVerticalDragDistance) return;
        pressedAt = null;
        closedByPress = false;
        MenuButton.ReleaseMouseCapture();
        Window.GetWindow(this)?.DragMove();
    }
}

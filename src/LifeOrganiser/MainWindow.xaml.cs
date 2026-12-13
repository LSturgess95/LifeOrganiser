using System.ComponentModel;
using System.Windows;
using System.Windows.Threading;
using LifeOrganiser.ViewModels;

namespace LifeOrganiser;

public partial class MainWindow : Window
{
    private DateOnly _shownDate = DateOnly.FromDateTime(DateTime.Now);
    private int _shownHour = DateTime.Now.Hour;

    public MainWindow()
    {
        InitializeComponent();

        // Coming back to the window, or the clock passing midnight / an hour, reloads the lists
        // so "today" and the current routine are always right.
        Activated += (_, _) => Vm?.Refresh();
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMinutes(1) };
        timer.Tick += (_, _) =>
        {
            var now = DateTime.Now;
            if (DateOnly.FromDateTime(now) != _shownDate || now.Hour != _shownHour)
            {
                _shownDate = DateOnly.FromDateTime(now);
                _shownHour = now.Hour;
                if (IsVisible) Vm?.Refresh();
            }
        };
        timer.Start();

        // Ctrl+F anywhere in the window jumps to the search box. Esc on the search page goes back.
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == System.Windows.Input.Key.F && System.Windows.Input.Keyboard.Modifiers == System.Windows.Input.ModifierKeys.Control)
            {
                SearchBox.Focus();
                SearchBox.SelectAll();
                e.Handled = true;
            }
            else if (e.Key == System.Windows.Input.Key.Escape && Vm?.Selected == "Search" && !SearchBox.IsKeyboardFocusWithin)
            {
                Vm.ClearSearchCommand.Execute(null);
                e.Handled = true;
            }
        };
    }

    private MainViewModel? Vm => DataContext as MainViewModel;

    /// <summary>Set by App when exiting from the tray menu; otherwise closing just hides to the tray.</summary>
    public bool AllowClose { get; set; }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (!AllowClose)
        {
            e.Cancel = true;
            Hide();
        }
        base.OnClosing(e);
    }
}

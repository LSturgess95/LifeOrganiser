using System.Windows;
using System.Windows.Input;
using LifeOrganiser.ViewModels;

namespace LifeOrganiser.Views;

/// <summary>The pop-up opened by the global shortcut. It hides again on Esc, after saving, or when you click away.</summary>
public partial class QuickCaptureWindow : Window
{
    private DateTime _shownAt;

    public QuickCaptureWindow()
    {
        InitializeComponent();
        // Click away to dismiss. Ignore the first moment after opening, when the tray menu
        // closing can briefly take focus back.
        Deactivated += (_, _) =>
        {
            if (DateTime.Now - _shownAt > TimeSpan.FromMilliseconds(400)) Hide();
        };
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
            {
                e.Handled = true;
                Hide();
            }
        };
    }

    public void ShowCentered()
    {
        if (IsVisible)
        {
            Activate();
            return;
        }
        (DataContext as QuickCaptureViewModel)?.Reset();
        _shownAt = DateTime.Now;
        Show();
        // Position after Show so the height (SizeToContent) is known. Sits a little above centre.
        var area = SystemParameters.WorkArea;
        Left = area.Left + (area.Width - ActualWidth) / 2;
        Top = area.Top + (area.Height - ActualHeight) / 3;
        Activate();
        Input.Focus();
        Keyboard.Focus(Input);
    }
}

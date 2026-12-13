using System.Threading;
using System.Windows;
using LifeOrganiser.Core.Data;
using LifeOrganiser.Core.Models;
using LifeOrganiser.Core.Services;
using LifeOrganiser.Services;
using LifeOrganiser.ViewModels;
using LifeOrganiser.Views;

namespace LifeOrganiser;

/// <summary>
/// Startup wiring. The app lives in the tray: closing the main window hides it,
/// and the global hotkey opens the quick capture window from anywhere.
/// </summary>
public partial class App : Application
{
    private Mutex? _singleInstance;
    private GlobalHotkey? _hotkey;
    private TrayIcon? _tray;
    private MainWindow? _main;
    private QuickCaptureWindow? _capture;
    private MainViewModel? _mainVm;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Only one copy should run, otherwise two would fight over the hotkey.
        _singleInstance = new Mutex(true, "LifeOrganiser.SingleInstance", out var isFirst);
        if (!isFirst)
        {
            MessageBox.Show("Life Organiser is already running. Look for its icon by the clock.", "Life Organiser");
            Shutdown();
            return;
        }

        // Carry data over from when the app was called "Life tasks".
        var movedFromOldName = AppPaths.CopyDataFromOldName();
        AppPaths.EnsureExists();
        var settings = new SettingsService();
        settings.Load();
        if (movedFromOldName)
        {
            StartupRegistration.RemoveOldName();
            if (settings.Current.StartWithWindows) StartupRegistration.Set(true);
        }
        ThemeManager.Apply(settings.Current.Theme);

        var tasks = new TaskService(() => new LifeOrganiserDb(AppPaths.Database));
        tasks.EnsureDatabase();

        _hotkey = new GlobalHotkey();
        _hotkey.Pressed += (_, _) => ShowCapture();

        var settingsVm = new SettingsViewModel(settings, gesture => _hotkey.TryRegister(gesture));
        var dialogs = new Dialogs();
        _mainVm = new MainViewModel(
            navigate => new TodayViewModel(tasks, navigate),
            new ListsViewModel(tasks, dialogs),
            new ThoughtsViewModel(tasks),
            settingsVm,
            new StatsSummaryViewModel(tasks),
            new TaskHistoryViewModel(tasks),
            new SearchViewModel(tasks, dialogs),
            new PlannerViewModel(tasks, dialogs));

        _main = new MainWindow { DataContext = _mainVm };

        var captureVm = new QuickCaptureViewModel(tasks);
        captureVm.Saved += (_, message) =>
        {
            _capture?.Hide();
            _mainVm.Refresh();
            _tray?.ShowMessage("Saved", message);
        };
        _capture = new QuickCaptureWindow { DataContext = captureVm };

        _tray = new TrayIcon(ShowMain, ShowCapture, ExitApp);

        if (!_hotkey.TryRegister(settings.Current.CaptureHotkey))
        {
            _tray.ShowMessage("Shortcut unavailable",
                $"{settings.Current.CaptureHotkey} is used by another app. Pick a different shortcut in Settings.");
        }

        // Started with Windows: stay quietly in the tray.
        if (!e.Args.Contains("--tray")) ShowMain();
    }

    private void ShowMain()
    {
        if (_main is null) return;
        _mainVm?.Refresh();
        _main.Show();
        if (_main.WindowState == WindowState.Minimized) _main.WindowState = WindowState.Normal;
        _main.Activate();
    }

    private void ShowCapture() => _capture?.ShowCentered();

    private void ExitApp()
    {
        if (_main is not null) _main.AllowClose = true;
        Shutdown();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _hotkey?.Dispose();
        _tray?.Dispose();
        _singleInstance?.Dispose();
        base.OnExit(e);
    }
}

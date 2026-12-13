using System.Diagnostics;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LifeOrganiser.Services;

namespace LifeOrganiser.ViewModels;

public partial class SettingsViewModel : ObservableObject, IPage
{
    private readonly SettingsService _settings;
    private readonly Func<string, bool> _applyHotkey;
    private bool _loading;

    public SettingsViewModel(SettingsService settings, Func<string, bool> applyHotkey)
    {
        _settings = settings;
        _applyHotkey = applyHotkey;
        // Load straight away: the sidebar shows the shortcut before Settings is ever opened.
        Refresh();
    }

    [ObservableProperty] private bool _isDark;
    [ObservableProperty] private bool _isLight;
    [ObservableProperty] private string _hotkey = "";
    [ObservableProperty] private string _hotkeyStatus = "";
    [ObservableProperty] private bool _startWithWindows;
    [ObservableProperty] private string _backupStatus = "";

    public string DataFolder => AppPaths.DataFolder;

    public void Refresh()
    {
        _loading = true;
        var s = _settings.Current;
        IsDark = s.Theme == AppTheme.Dark;
        IsLight = !IsDark;
        Hotkey = s.CaptureHotkey;
        StartWithWindows = s.StartWithWindows;
        _loading = false;
    }

    partial void OnIsDarkChanged(bool value)
    {
        if (_loading || !value) return;
        SetTheme(AppTheme.Dark);
    }

    partial void OnIsLightChanged(bool value)
    {
        if (_loading || !value) return;
        SetTheme(AppTheme.Light);
    }

    private void SetTheme(AppTheme theme)
    {
        _settings.Current.Theme = theme;
        _settings.Save();
        ThemeManager.Apply(theme);
    }

    /// <summary>Called by the view after the hotkey box records a new key combination.</summary>
    public void SetHotkey(string gesture)
    {
        if (!GlobalHotkey.IsValid(gesture))
        {
            HotkeyStatus = "Use at least one of Ctrl, Alt, Shift or Win plus a key.";
            return;
        }
        if (_applyHotkey(gesture))
        {
            Hotkey = gesture;
            _settings.Current.CaptureHotkey = gesture;
            _settings.Save();
            HotkeyStatus = $"Saved. Press {gesture} anywhere to capture.";
        }
        else
        {
            HotkeyStatus = $"{gesture} is already used by another app. Try a different one.";
            _applyHotkey(_settings.Current.CaptureHotkey);
        }
    }

    partial void OnStartWithWindowsChanged(bool value)
    {
        if (_loading) return;
        StartupRegistration.Set(value);
        _settings.Current.StartWithWindows = value;
        _settings.Save();
    }

    [RelayCommand]
    private void OpenDataFolder() =>
        Process.Start(new ProcessStartInfo { FileName = AppPaths.DataFolder, UseShellExecute = true });

    /// <summary>Copies the database to Backups\lifeorganiser-yyyy-MM-dd-HHmm.db.</summary>
    [RelayCommand]
    private void BackupNow()
    {
        var folder = Path.Combine(AppPaths.DataFolder, "Backups");
        Directory.CreateDirectory(folder);
        var target = Path.Combine(folder, $"lifeorganiser-{DateTime.Now:yyyy-MM-dd-HHmm}.db");
        File.Copy(AppPaths.Database, target, overwrite: true);
        BackupStatus = $"Backed up to {target}";
    }
}

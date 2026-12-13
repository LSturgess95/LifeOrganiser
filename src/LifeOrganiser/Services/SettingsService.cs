using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace LifeOrganiser.Services;

public enum AppTheme
{
    Dark,
    Light,
}

public class AppSettings
{
    public AppTheme Theme { get; set; } = AppTheme.Dark;
    public string CaptureHotkey { get; set; } = "Ctrl+Space";
    public bool StartWithWindows { get; set; }
}

/// <summary>Loads and saves settings.json. Small enough that a JSON file is simpler than a database table.</summary>
public class SettingsService
{
    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    public AppSettings Current { get; private set; } = new();

    public event EventHandler? Changed;

    public void Load()
    {
        try
        {
            if (File.Exists(AppPaths.Settings))
                Current = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(AppPaths.Settings), Json) ?? new();
        }
        catch (Exception)
        {
            // A damaged settings file shouldn't stop the app opening; fall back to defaults.
            Current = new AppSettings();
        }
    }

    public void Save()
    {
        AppPaths.EnsureExists();
        File.WriteAllText(AppPaths.Settings, JsonSerializer.Serialize(Current, Json));
        Changed?.Invoke(this, EventArgs.Empty);
    }
}

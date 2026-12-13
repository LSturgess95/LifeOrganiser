using Microsoft.Win32;

namespace LifeOrganiser.Services;

/// <summary>Adds or removes the app from HKCU\...\Run so it starts (in the tray) when you sign in to Windows.</summary>
public static class StartupRegistration
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "LifeOrganiser";

    /// <summary>Removes the start-with-Windows entry left by the app's old name ("LifeTasks").</summary>
    public static void RemoveOldName()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey, writable: true);
        key?.DeleteValue("LifeTasks", throwOnMissingValue: false);
    }

    public static void Set(bool enabled)
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey, writable: true)
                        ?? Registry.CurrentUser.CreateSubKey(RunKey);
        if (enabled)
        {
            var exe = Environment.ProcessPath;
            if (exe is not null) key.SetValue(ValueName, $"\"{exe}\" --tray");
        }
        else
        {
            key.DeleteValue(ValueName, throwOnMissingValue: false);
        }
    }
}

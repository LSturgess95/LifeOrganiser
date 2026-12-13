using System.IO;

namespace LifeOrganiser.Services;

/// <summary>Where the app keeps its files: %LocalAppData%\LifeOrganiser.</summary>
public static class AppPaths
{
    private static readonly string LocalAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);

    public static string DataFolder { get; } = Path.Combine(LocalAppData, "LifeOrganiser");

    public static string Database => Path.Combine(DataFolder, "lifeorganiser.db");
    public static string Settings => Path.Combine(DataFolder, "settings.json");

    /// <summary>The folder the app used when it was called "Life tasks".</summary>
    private static string OldDataFolder => Path.Combine(LocalAppData, "LifeTasks");

    public static void EnsureExists() => Directory.CreateDirectory(DataFolder);

    /// <summary>
    /// One-off move from the old "LifeTasks" name: copies the database, settings and backups into the
    /// new folder (renaming lifetasks.db to lifeorganiser.db). Runs only when the new folder has no
    /// database yet. The old folder is left in place as a backup.
    /// Returns true if data was copied.
    /// </summary>
    public static bool CopyDataFromOldName()
    {
        if (File.Exists(Database) || !Directory.Exists(OldDataFolder)) return false;
        EnsureExists();
        foreach (var source in Directory.EnumerateFiles(OldDataFolder, "*", SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(OldDataFolder, source);
            var name = Path.GetFileName(relative);
            // The live database (and SQLite's -wal / -shm side files) get the new name; backups keep theirs.
            if (Path.GetDirectoryName(relative) is null or "" && name.StartsWith("lifetasks.db", StringComparison.OrdinalIgnoreCase))
                relative = "lifeorganiser.db" + name["lifetasks.db".Length..];
            var target = Path.Combine(DataFolder, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            if (!File.Exists(target)) File.Copy(source, target);
        }
        return true;
    }
}

namespace ChargerUps.Shared.Data;

/// <summary>
/// Where the user's own files go (profiles, backups, logs) and the window's settings, as Notepad++ does it:
/// a settings file next to the program makes the copy portable and keeps everything beside it, even on a read-only stick;
/// otherwise files go to Documents\ChargerUps and settings to AppData, since COM port names differ per computer.
/// </summary>
public static class UserPaths
{
    public const string SettingsName = "settings.json";
    private const string Folder = "ChargerUps";

    public static string Get(string child) => Path.Combine(Root(AppContext.BaseDirectory), child);

    public static bool Portable(string programDir) => File.Exists(Path.Combine(programDir, SettingsName));

    public static string Root(string programDir) =>
        Portable(programDir)
            ? programDir
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), Folder);

    public static string SettingsFile(string programDir) =>
        Portable(programDir)
            ? Path.Combine(programDir, SettingsName)
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), Folder, SettingsName);
}

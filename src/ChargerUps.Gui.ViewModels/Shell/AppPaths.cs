using ChargerUps.Shared.Data;

namespace ChargerUps.Gui.ViewModels.Shell;

/// <summary>Where the window keeps the user's files and its settings (<see cref="UserPaths"/>). No settings path keeps none.</summary>
public sealed record AppPaths(string ProfilesDir, string BackupDir, string LogDir, string? Settings = null)
{
    public static AppPaths Default =>
        new(
            UserPaths.Get("profiles"),
            UserPaths.Get("backups"),
            UserPaths.Get("logs"),
            UserPaths.SettingsFile(AppContext.BaseDirectory)
        );
}

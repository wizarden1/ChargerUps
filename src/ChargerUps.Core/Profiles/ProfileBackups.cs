using System.Globalization;
using ChargerUps.Shared.Data;
using ChargerUps.Shared.Device;

namespace ChargerUps.Core.Profiles;

public static class ProfileBackups
{
    /// <summary>The name inside a backup made by hand rather than before a write.</summary>
    public const string ManualName = "Manual backup";

    public static string DefaultDir => UserPaths.Get("backups");

    /// <summary>Model and time to the millisecond, so two backups never share a file.</summary>
    public static string FileName(string model) =>
        string.Create(CultureInfo.InvariantCulture, $"{model}-{DateTime.Now:yyyyMMdd-HHmmss-fff}.json");

    /// <summary>Every writable parameter with its device value and the device's own facts, into a new file of the backup folder.</summary>
    /// <returns>The path of the file.</returns>
    public static Task<string> SaveAsync(
        IDevice device,
        string backupDir,
        string profileName,
        CancellationToken cancellationToken = default
    )
    {
        return device.ExportAsync(
            System.IO.Path.Combine(backupDir, FileName(device.Model)),
            profileName: profileName,
            describeDevice: true,
            cancellationToken: cancellationToken
        );
    }

    /// <summary>
    /// A backup put back is a rollback. The state it replaces is that backup plus the profile applied after it,
    /// both already on disk, so a backup of it adds nothing.
    /// </summary>
    public static bool IsBackup(string path, string? backupDir = null)
    {
        var dir =
            System.IO.Path.TrimEndingDirectorySeparator(System.IO.Path.GetFullPath(backupDir ?? DefaultDir))
            + System.IO.Path.DirectorySeparatorChar;
        return System.IO.Path.GetFullPath(path).StartsWith(dir, StringComparison.OrdinalIgnoreCase);
    }
}

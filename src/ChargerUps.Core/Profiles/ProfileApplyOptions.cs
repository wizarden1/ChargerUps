using ChargerUps.Shared.Device;

namespace ChargerUps.Core.Profiles;

public sealed record ProfileApplyOptions
{
    /// <summary>Only these parameters of the profile; the rest stay as they are on the device.</summary>
    public IReadOnlyCollection<string>? Names { get; init; }

    /// <summary>Write past the map's ranges and rules; a failed write does not stop the rest.</summary>
    public bool Force { get; init; }
    public bool NoBackup { get; init; }
    public string BackupDir { get; init; } = ProfileBackups.DefaultDir;
    public IProgress<ApplyProgress>? Progress { get; init; }
}

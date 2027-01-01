using System.Management.Automation;
using ChargerUps.Core.Profiles;
using ChargerUps.PowerShell.Completion;
using ChargerUps.PowerShell.Devices;
using ChargerUps.PowerShell.Values;
using ChargerUps.Shared.Text;

namespace ChargerUps.PowerShell.Profiles;

/// <summary>
/// A profile file into the unit through the core: the plan with the map's ranges and rules, a backup first, the write.
/// A file from the backup folder is a rollback and makes no backup of itself.
/// </summary>
[Cmdlet(VerbsData.Import, "CucProfile", SupportsShouldProcess = true, ConfirmImpact = ConfirmImpact.High)]
[OutputType(typeof(CucWrite))]
public sealed class ImportCucProfileCommand : DeviceCmdlet
{
    [Parameter(Mandatory = true, Position = 0)]
    public string Path { get; set; } = "";

    /// <summary>Only these parameters of the profile; the rest stay as the unit holds them.</summary>
    [Parameter]
    [CompleteNames(NameSet.Settings)]
    public string[]? Name { get; set; }

    /// <summary>Writes past the map's ranges and rules, and a failed write does not stop the rest.</summary>
    [Parameter]
    public SwitchParameter Force { get; set; }

    [Parameter]
    public SwitchParameter NoBackup { get; set; }

    /// <summary>Where backups go; Documents\ChargerUps\backups without it.</summary>
    [Parameter]
    public string? BackupPath { get; set; }

    protected override void Process()
    {
        var unit = Target;
        var device = unit.Open;
        var path = GetUnresolvedProviderPathFromPSPath(Path);
        var backups = BackupPath is null ? ProfileBackups.DefaultDir : GetUnresolvedProviderPathFromPSPath(BackupPath);
        // Forced only to show the whole plan: without -Force the apply below still refuses what the map objects to
        var preview = Wait(device.PlanAsync(DeviceProfile.Read(path), force: true, Name, Cancellation));
        var changed = preview.Changes.ToList();
        if (changed.Count > 0 && !ShouldWrite(unit, changed, "ps.caption-import"))
        {
            return;
        }
        var options = new ProfileApplyOptions
        {
            Names = Name,
            Force = Force,
            NoBackup = NoBackup,
            BackupDir = backups,
        };
        var result = Wait(device.ApplyProfileAsync(path, options, Cancellation));
        if (result.BackupFile is { } backup)
        {
            // Shown like Write-Host and kept in the information stream for -InformationVariable
            var message = new HostInformationMessage { Message = Lang.T("ps.backup", ("path", backup)) };
            WriteInformation(message, ["PSHOST"]);
        }
        Report(result.Rows, result.Warnings);
    }
}

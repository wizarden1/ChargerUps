using System.Management.Automation;
using ChargerUps.Core.Profiles;
using ChargerUps.PowerShell.Devices;
using ChargerUps.Shared.Text;

namespace ChargerUps.PowerShell.Profiles;

/// <summary>Every setting of the unit and its passport into a profile file: the same file a backup is.</summary>
[Cmdlet(VerbsData.Export, "CucProfile", SupportsShouldProcess = true)]
public sealed class ExportCucProfileCommand : DeviceCmdlet
{
    /// <summary>The file to write; a relative path is taken from the current location of pwsh.</summary>
    [Parameter(Mandatory = true, Position = 0)]
    public string Path { get; set; } = "";

    /// <summary>The name inside the file; the model and the time without it.</summary>
    [Parameter]
    public string? ProfileName { get; set; }

    protected override void Process()
    {
        var unit = Target;
        // pwsh's location is not the process's current directory: Set-Location does not move the latter
        var path = GetUnresolvedProviderPathFromPSPath(Path);
        if (!ShouldProcess(path, Lang.T("ps.export", ("device", unit))))
        {
            return;
        }
        Wait(
            unit.Open.ExportAsync(path, profileName: ProfileName, describeDevice: true, cancellationToken: Cancellation)
        );
    }
}

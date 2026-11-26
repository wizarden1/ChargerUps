using System.Management.Automation;
using ChargerUps.Shared.Text;

namespace ChargerUps.PowerShell.Devices;

/// <summary>Closes the line: the port is free again and the SBP-001 goes back to UART.</summary>
[Cmdlet(VerbsCommunications.Disconnect, "CucDevice")]
public sealed class DisconnectCucDeviceCommand : DeviceCmdlet
{
    protected override void Process()
    {
        // Nothing connected is nothing to do: a finally block may run after a connect that failed
        if (Chosen is not { } unit)
        {
            return;
        }
        DeviceRegistry.Remove(unit);
        if (unit.Close() is { } failure)
        {
            WriteWarning(new Phrase("log.port-close-failed", ("message", failure.Message)).ToString());
        }
    }
}

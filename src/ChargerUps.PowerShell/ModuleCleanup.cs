using System.Management.Automation;
using System.Management.Automation.Runspaces;
using ChargerUps.PowerShell.Devices;

namespace ChargerUps.PowerShell;

/// <summary>Remove-Module closes the units this runspace still holds open.</summary>
public sealed class ModuleCleanup : IModuleAssemblyCleanup
{
    public void OnRemove(PSModuleInfo psModuleInfo) => DeviceRegistry.CloseAll(Runspace.DefaultRunspace);
}

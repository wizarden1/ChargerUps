using System.Management.Automation.Runspaces;
using System.Runtime.CompilerServices;

namespace ChargerUps.PowerShell.Devices;

/// <summary>
/// The units open in each runspace, so parallel runspaces of one pwsh never share a default; the last one connected
/// is the default for the other cmdlets. A runspace that closes takes its units with it.
/// </summary>
internal static class DeviceRegistry
{
    private static readonly ConditionalWeakTable<Runspace, List<CucDevice>> Open = new();

    public static CucDevice? Current
    {
        get
        {
            if (!Open.TryGetValue(Runspace.DefaultRunspace, out var units))
            {
                return null;
            }
            lock (units)
            {
                return units.LastOrDefault(u => u.Connected);
            }
        }
    }

    public static void Add(CucDevice unit)
    {
        var units = Open.GetValue(Runspace.DefaultRunspace, Watch);
        lock (units)
        {
            units.Add(unit);
        }
    }

    public static void Remove(CucDevice unit)
    {
        if (Open.TryGetValue(Runspace.DefaultRunspace, out var units))
        {
            lock (units)
            {
                units.Remove(unit);
            }
        }
    }

    /// <summary>Remove-Module and a closing runspace: the ports are let go, the SBP goes back to UART.</summary>
    public static void CloseAll(Runspace runspace)
    {
        if (!Open.TryGetValue(runspace, out var units))
        {
            return;
        }
        List<CucDevice> closing;
        lock (units)
        {
            closing = [.. units];
            units.Clear();
        }
        foreach (var unit in closing)
        {
            unit.Close();
        }
    }

    private static List<CucDevice> Watch(Runspace runspace)
    {
        runspace.StateChanged += (_, e) =>
        {
            if (e.RunspaceStateInfo.State is RunspaceState.Closing or RunspaceState.Closed or RunspaceState.Broken)
            {
                CloseAll(runspace);
            }
        };
        return [];
    }
}

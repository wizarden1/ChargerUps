using System.Management.Automation;
using ChargerUps.PowerShell.Completion;
using ChargerUps.PowerShell.Devices;
using ChargerUps.Shared.Catalog;

namespace ChargerUps.PowerShell.Values;

/// <summary>Values read from the unit, one object per parameter; every setting without -Name.</summary>
[Cmdlet(VerbsCommon.Get, "CucValue")]
[OutputType(typeof(CucValue))]
public sealed class GetCucValueCommand : DeviceCmdlet
{
    /// <summary>Parameter names of any kind, wildcards allowed: settings, commands, passport, live values.</summary>
    [Parameter(Position = 0)]
    [SupportsWildcards]
    [CompleteNames(NameSet.All)]
    public string[]? Name { get; set; }

    protected override void Process()
    {
        var device = Target.Open;
        var catalog = device.Describe();
        var names = Name is null
            ? [.. catalog.Parameters.Where(p => p.Role == ParameterRole.Setting).Select(p => p.Name)]
            : Resolve(Name, [.. catalog.Parameters.Select(p => p.Name)], catalog);
        if (names.Count == 0)
        {
            return;
        }
        foreach (var v in Wait(device.ReadAsync(names, Cancellation)))
        {
            WriteObject(new CucValue(v.Name, Plain(v.Value)));
        }
    }
}

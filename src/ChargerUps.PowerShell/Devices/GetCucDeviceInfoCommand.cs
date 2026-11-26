using System.Management.Automation;
using ChargerUps.Shared.Catalog;

namespace ChargerUps.PowerShell.Devices;

/// <summary>The unit's passport: model and address, then every info parameter under its name in the map.</summary>
[Cmdlet(VerbsCommon.Get, "CucDeviceInfo")]
[OutputType(typeof(PSObject))]
public sealed class GetCucDeviceInfoCommand : DeviceCmdlet
{
    protected override void Process()
    {
        var unit = Target;
        var device = unit.Open;
        var info = device.Describe().Parameters.Where(p => p.Role == ParameterRole.Info).Select(p => p.Name).ToList();
        var values = Wait(device.ReadAsync(info, Cancellation));
        var passport = new PSObject();
        passport.Properties.Add(new PSNoteProperty("Model", unit.Model));
        passport.Properties.Add(new PSNoteProperty("Address", unit.Address));
        foreach (var v in values)
        {
            passport.Properties.Add(new PSNoteProperty(v.Name, Plain(v.Value)));
        }
        WriteObject(passport);
    }
}

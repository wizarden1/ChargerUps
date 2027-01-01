using System.Management.Automation;
using ChargerUps.Core.Plan;
using ChargerUps.PowerShell.Completion;
using ChargerUps.PowerShell.Devices;
using ChargerUps.Shared.Catalog;
using ChargerUps.Shared.Errors;
using ChargerUps.Shared.Text;

namespace ChargerUps.PowerShell.Values;

/// <summary>
/// A command acts at once (output on/off, a power-supply voltage) and no profile keeps it. The model's range is still
/// checked; there is no -Force, since a command has no rules of the map to step past.
/// </summary>
[Cmdlet(VerbsLifecycle.Invoke, "CucCommand", SupportsShouldProcess = true, ConfirmImpact = ConfirmImpact.High)]
[OutputType(typeof(CucWrite))]
public sealed class InvokeCucCommandCommand : DeviceCmdlet
{
    [Parameter(Mandatory = true, Position = 0)]
    [CompleteNames(NameSet.Commands)]
    public string Name { get; set; } = "";

    [Parameter(Mandatory = true, Position = 1)]
    [ArgumentCompleter(typeof(ValueCompleter))]
    public object Value { get; set; } = "";

    protected override void Process()
    {
        var unit = Target;
        var device = unit.Open;
        var catalog = device.Describe();
        var command = catalog.Find(Name);
        if (command is null)
        {
            throw new ChargerUpsException(new Phrase("ps.no-parameter", ("model", catalog.Model), ("name", Name)));
        }
        if (command.Role != ParameterRole.Command)
        {
            throw new ChargerUpsException(new Phrase("ps.not-command", ("name", command.Name)));
        }
        var plan = Wait(device.PlanAsync([new(command.Name, ValueInput.Of(Value, command))], false, Cancellation));
        var changed = plan.Changes.ToList();
        if (changed.Count > 0 && !ShouldWrite(unit, changed, "ps.caption-command"))
        {
            return;
        }
        var report = Wait(device.ApplyAsync(plan, false, null, Cancellation));
        Report(report.Rows, report.Warnings);
    }
}

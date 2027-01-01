using System.Management.Automation;
using ChargerUps.Core.Plan;
using ChargerUps.PowerShell.Completion;
using ChargerUps.PowerShell.Devices;
using ChargerUps.Shared.Catalog;
using ChargerUps.Shared.Device;
using ChargerUps.Shared.Errors;
using ChargerUps.Shared.Text;

namespace ChargerUps.PowerShell.Values;

/// <summary>
/// Settings written through the core's checks. Everything that comes down the pipeline is one plan, so the map's
/// rules see the values together: CV and FV lowered at once pass where either alone would not.
/// </summary>
[Cmdlet(VerbsCommon.Set, "CucValue", SupportsShouldProcess = true, ConfirmImpact = ConfirmImpact.High)]
[OutputType(typeof(CucWrite))]
public sealed class SetCucValueCommand : DeviceCmdlet
{
    private readonly List<(string Name, object Value)> _asked = [];

    [Parameter(Mandatory = true, Position = 0, ValueFromPipelineByPropertyName = true)]
    [CompleteNames(NameSet.Settings)]
    public string Name { get; set; } = "";

    /// <summary>A number, or a value name such as on or 3stage.</summary>
    [Parameter(Mandatory = true, Position = 1, ValueFromPipelineByPropertyName = true)]
    [ArgumentCompleter(typeof(ValueCompleter))]
    public object Value { get; set; } = "";

    /// <summary>Writes past the map's ranges and rules, as «without checks» in the window.</summary>
    [Parameter]
    public SwitchParameter Force { get; set; }

    protected override void Process() => _asked.Add((Name, Value));

    protected override void End()
    {
        if (_asked.Count == 0)
        {
            return;
        }
        var unit = Target;
        var device = unit.Open;
        var catalog = device.Describe();
        var changes = new List<KeyValuePair<string, ParameterValue>>();
        foreach (var (name, value) in _asked)
        {
            var parameter = catalog.Find(name);
            if (parameter is { Role: ParameterRole.Command })
            {
                WriteError(Error(new ChargerUpsException(new Phrase("ps.is-command", ("name", parameter.Name)))));
                continue;
            }
            changes.Add(new(name, ValueInput.Of(value, parameter)));
        }
        if (changes.Count == 0)
        {
            return;
        }
        var plan = Wait(device.PlanAsync(changes, Force, Cancellation));
        foreach (var problem in plan.Problems)
        {
            WriteWarning(problem.Message.ToString());
        }
        var changed = plan.Changes.ToList();
        if (changed.Count == 0)
        {
            WriteVerbose(Lang.T("ps.no-changes"));
        }
        else if (!ShouldWrite(unit, changed, "ps.caption-set"))
        {
            return;
        }
        var report = Wait(device.ApplyAsync(plan, Force, null, Cancellation));
        Report(report.Rows, report.Warnings);
    }
}

using System.Diagnostics;
using System.Management.Automation;
using ChargerUps.Core.Monitor;
using ChargerUps.PowerShell.Completion;
using ChargerUps.PowerShell.Devices;

namespace ChargerUps.PowerShell.Values;

/// <summary>
/// Live values as Get-Counter takes them: one object per sample, its time and a property per name. Flags of one
/// register come as the raised ones joined by commas. Without -Name, what the map suggests watching.
/// </summary>
[Cmdlet(VerbsCommon.Get, "CucSample", DefaultParameterSetName = CountSet)]
[OutputType(typeof(PSObject))]
public sealed class GetCucSampleCommand : DeviceCmdlet
{
    private const string CountSet = "Count";
    private const string ContinuousSet = "Continuous";

    /// <summary>Live values or flag registers, wildcards allowed.</summary>
    [Parameter(Position = 0)]
    [SupportsWildcards]
    [CompleteNames(NameSet.Watched)]
    public string[]? Name { get; set; }

    /// <summary>Seconds from the start of one sample to the start of the next; a slower read simply follows at once.</summary>
    [Parameter]
    [ValidateRange(0.1, 86400.0)]
    public double SampleInterval { get; set; } = 1;

    [Parameter(ParameterSetName = CountSet)]
    [ValidateRange(1, long.MaxValue)]
    public long MaxSamples { get; set; } = 1;

    /// <summary>Samples until Ctrl+C.</summary>
    [Parameter(Mandatory = true, ParameterSetName = ContinuousSet)]
    public SwitchParameter Continuous { get; set; }

    protected override void Process()
    {
        var device = Target.Open;
        var catalog = device.Describe();
        IReadOnlyList<string>? names = Name is null
            ? null
            : Resolve(Name, [.. catalog.MonitorItems().Select(i => i.Name)], catalog);
        if (names is { Count: 0 })
        {
            return;
        }
        var interval = TimeSpan.FromSeconds(SampleInterval);
        for (var taken = 1L; ; taken++)
        {
            var started = Stopwatch.GetTimestamp();
            WriteObject(Row(Wait(device.SampleAsync(names, Cancellation))));
            if (!Continuous && taken >= MaxSamples)
            {
                return;
            }
            var left = interval - Stopwatch.GetElapsedTime(started);
            if (left > TimeSpan.Zero)
            {
                Wait(Task.Delay(left, Cancellation));
            }
        }
    }

    private static PSObject Row(MonitorSample sample)
    {
        var row = new PSObject();
        row.Properties.Add(new PSNoteProperty("Time", sample.Time));
        foreach (var (name, value) in sample.Values)
        {
            row.Properties.Add(new PSNoteProperty(name, Plain(value)));
        }
        return row;
    }
}

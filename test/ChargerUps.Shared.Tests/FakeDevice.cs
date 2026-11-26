using ChargerUps.Shared.Catalog;
using ChargerUps.Shared.Device;
using ChargerUps.Shared.Errors;
using ChargerUps.Shared.Rules;
using ChargerUps.Shared.Text;

namespace ChargerUps.Shared.Tests;

/// <summary>An in-memory device with two ruled voltages and two plain fields; proves the shared code needs no hardware.</summary>
internal sealed class FakeDevice : IDevice
{
    public Dictionary<string, ParameterValue> Store { get; } =
        new()
        {
            ["V1"] = 10.0,
            ["V2"] = 5.0,
            ["MODE"] = "a",
            ["MODE2"] = "a",
        };
    public List<string> Log { get; } = [];

    /// <summary>Names whose write fails, as a broken line would.</summary>
    public HashSet<string> Broken { get; } = [];

    /// <summary>Names whose write hits a bug in the driver.</summary>
    public HashSet<string> Buggy { get; } = [];

    /// <summary>Key per name for merged steps; null: every name alone.</summary>
    public Func<string, string>? StepKey { get; set; }

    public string Model => "FAKE-1";
    public string Family => "Fake";
    public string Driver => "Fake";
    public string Connection => "memory";
    public string Address => "-";
    public string Line => "-";
    public string Language => "en";

    public bool KeepAlive { get; set; }
    public LinkState Link => LinkState.Up;

    // A fake link never changes
    public event EventHandler<LinkState>? LinkChanged
    {
        add { }
        remove { }
    }

    public DeviceCatalog Describe() =>
        new()
        {
            Driver = "Fake",
            Family = "Fake",
            Model = "FAKE-1",
            Parameters =
            [
                new()
                {
                    Name = "V1",
                    Kind = ParameterKind.Number,
                    Writable = true,
                    Min = 0,
                    Max = 20,
                    Step = 0.1,
                },
                new()
                {
                    Name = "V2",
                    Kind = ParameterKind.Number,
                    Writable = true,
                    Min = 0,
                    Max = 20,
                    Step = 0.1,
                },
                new()
                {
                    Name = "MODE",
                    Kind = ParameterKind.Enum,
                    Writable = true,
                    Values = ["a", "b"],
                },
                new()
                {
                    Name = "MODE2",
                    Kind = ParameterKind.Enum,
                    Writable = true,
                    Values = ["a", "b"],
                },
                new()
                {
                    Name = "SERIAL",
                    Kind = ParameterKind.Text,
                    Protected = true,
                },
            ],
            Rules = [new Rule("V2", RuleOp.LessOrEqual, "V1")],
        };

    public Task<IReadOnlyList<DeviceValue>> ReadAsync(
        IReadOnlyList<string> names,
        CancellationToken cancellationToken = default
    ) =>
        Task.FromResult<IReadOnlyList<DeviceValue>>([
            .. names.Select(n => new DeviceValue(n, Store[n], null, "", "memory")),
        ]);

    public Task<IReadOnlyList<ApplyResult>> ApplyAsync(
        IReadOnlyDictionary<string, ParameterValue> changes,
        bool force,
        IProgress<ApplyProgress>? progress = null,
        CancellationToken cancellationToken = default
    ) => SequentialApply.RunAsync(this, changes, WriteStep, StepKey, force, progress, cancellationToken);

    private Task WriteStep(IReadOnlyDictionary<string, ParameterValue> values, CancellationToken cancellationToken)
    {
        // The contract: a driver reports its line's failures as DeviceException
        if (values.Keys.FirstOrDefault(Broken.Contains) is { } broken)
        {
            throw new DeviceException(new Phrase($"line dropped at {broken}"));
        }

        if (values.Keys.Any(Buggy.Contains))
        {
            throw new InvalidOperationException("a bug in the driver");
        }

        Log.Add(string.Join('+', values.Keys));
        foreach (var (k, v) in values)
        {
            Store[k] = v;
        }

        return Task.CompletedTask;
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}

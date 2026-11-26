using ChargerUps.Shared.Catalog;
using ChargerUps.Shared.Device;
using ChargerUps.Shared.Rules;

namespace ChargerUps.Core.Tests;

/// <summary>An in-memory device: proves the core needs no driver of its own kind.</summary>
internal sealed class FakeDevice : IDevice
{
    public Dictionary<string, ParameterValue> Store { get; } =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["V1"] = 10.0,
            ["V2"] = 5.0,
            ["MODE"] = "a",
            ["SERIAL"] = "X1",
        };
    public List<string> Log { get; } = [];

    /// <summary>One parameter written; tests swap it to fail or to lie.</summary>
    public Func<string, ParameterValue, Task>? WriteOne { get; set; }

    /// <summary>Runs before every read; tests make it throw as a dead line would.</summary>
    public Action? ReadOverride { get; set; }

    /// <summary>Replaces the whole Apply, for drivers that misreport.</summary>
    public Func<IReadOnlyDictionary<string, ParameterValue>, IReadOnlyList<ApplyResult>>? ApplyOverride { get; set; }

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
                    Name = "SERIAL",
                    Kind = ParameterKind.Text,
                    Protected = true,
                },
            ],
            Rules = [new Rule("V2", RuleOp.LessOrEqual, "V1")],
            Monitor = ["V1"],
        };

    public Task<IReadOnlyList<DeviceValue>> ReadAsync(
        IReadOnlyList<string> names,
        CancellationToken cancellationToken = default
    )
    {
        ReadOverride?.Invoke();
        return Task.FromResult<IReadOnlyList<DeviceValue>>([
            .. names.Select(n => new DeviceValue(n, Store[n], null, "", "memory")),
        ]);
    }

    public Task<IReadOnlyList<ApplyResult>> ApplyAsync(
        IReadOnlyDictionary<string, ParameterValue> changes,
        bool force,
        IProgress<ApplyProgress>? progress = null,
        CancellationToken cancellationToken = default
    )
    {
        if (ApplyOverride is not null)
        {
            return Task.FromResult(ApplyOverride(changes));
        }

        return SequentialApply.RunAsync(
            this,
            changes,
            async (values, _) =>
            {
                foreach (var (k, v) in values)
                {
                    if (WriteOne is not null)
                    {
                        await WriteOne(k, v);
                    }

                    Log.Add($"{k}={v}");
                    Store[k] = v;
                }
            },
            null,
            force,
            progress,
            cancellationToken
        );
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}

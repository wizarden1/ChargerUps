using ChargerUps.Shared.Device;
using Xunit;

namespace ChargerUps.Shared.Tests;

public class SequentialApplyTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static async Task<(IReadOnlyList<ApplyResult> Results, List<string> Events)> Apply(
        FakeDevice d,
        Dictionary<string, ParameterValue> changes,
        bool force = false
    )
    {
        var events = new List<string>();
        var results = await d.ApplyAsync(
            changes,
            force,
            new SyncProgress(p => events.Add($"{string.Join('+', p.Names)}:{p.Status}")),
            Ct
        );
        return (results, events);
    }

    [Fact]
    public async Task Lowering_both_writes_the_lower_one_first()
    {
        var d = new FakeDevice();
        var (results, _) = await Apply(d, new() { ["V1"] = 4.0, ["V2"] = 3.0 });
        Assert.Equal("V2;V1", string.Join(';', d.Log));
        Assert.All(results, r => Assert.Equal(ApplyOutcome.Written, r.Outcome));
    }

    [Fact]
    public async Task A_step_may_merge_names_but_a_name_in_a_rule_goes_alone()
    {
        var d = new FakeDevice { StepKey = _ => "REG" };
        await Apply(
            d,
            new()
            {
                ["MODE"] = "b",
                ["V1"] = 4.0,
                ["V2"] = 3.0,
                ["MODE2"] = "b",
            }
        );
        Assert.Equal("MODE+MODE2;V2;V1", string.Join(';', d.Log));
    }

    [Fact]
    public async Task The_first_failure_stops_the_run_and_the_rest_is_skipped()
    {
        var d = new FakeDevice();
        d.Broken.Add("V2");
        var (results, events) = await Apply(
            d,
            new()
            {
                ["V1"] = 4.0,
                ["V2"] = 3.0,
                ["MODE"] = "b",
            }
        );
        var r = results.ToDictionary(x => x.Name);
        Assert.Equal(ApplyOutcome.Error, r["V2"].Outcome);
        Assert.Equal("line dropped at V2", r["V2"].Message?.ToString());
        Assert.Equal(ApplyOutcome.Skipped, r["V1"].Outcome);
        Assert.Equal(10.0, d.Store["V1"]);
        Assert.Equal("V2:Writing,V2:Error", string.Join(',', events));
    }

    [Fact]
    public async Task Forced_each_step_stands_alone()
    {
        var d = new FakeDevice();
        d.Broken.Add("V2");
        var (results, _) = await Apply(
            d,
            new()
            {
                ["V1"] = 4.0,
                ["V2"] = 3.0,
                ["MODE"] = "b",
            },
            force: true
        );
        var r = results.ToDictionary(x => x.Name);
        Assert.Equal(ApplyOutcome.Error, r["V2"].Outcome);
        Assert.Equal(ApplyOutcome.Written, r["V1"].Outcome);
        Assert.Equal("b", d.Store["MODE"]);
    }

    [Fact]
    public async Task A_bug_in_a_step_is_not_a_step_result_even_when_forced()
    {
        var d = new FakeDevice();
        d.Buggy.Add("V2");
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Apply(d, new() { ["V1"] = 4.0, ["V2"] = 3.0 }, force: true)
        );
    }

    [Fact]
    public async Task Each_step_is_written_read_back_and_reported()
    {
        var d = new FakeDevice();
        var (_, events) = await Apply(d, new() { ["MODE"] = "b" });
        Assert.Equal("MODE:Writing,MODE:Reading,MODE:Ok", string.Join(',', events));
    }
}

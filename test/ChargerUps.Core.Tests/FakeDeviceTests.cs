using System.Globalization;
using ChargerUps.Core.Monitor;
using ChargerUps.Core.Plan;
using ChargerUps.Core.Profiles;
using ChargerUps.Shared.Device;
using ChargerUps.Shared.Errors;
using ChargerUps.Shared.Text;
using Xunit;
using static ChargerUps.Core.Tests.TestHelpers;

namespace ChargerUps.Core.Tests;

// The core with an in-memory fake driver (it is device-agnostic) and with the map driver; mirrors powershell\tests\Test-Core.ps1
public class FakeDeviceTests
{
    [Fact]
    public async Task A_value_in_range_is_written_snapped_to_step_and_enums_are_normalised()
    {
        var f = new FakeDevice();
        await f.SetValueAsync("V1", 7.04, cancellationToken: Ct);
        Assert.Equal(7.0, f.Store["V1"]);
        await f.SetValueAsync("MODE", "B", cancellationToken: Ct);
        Assert.Equal("b", f.Store["MODE"]);
        var before = f.Log.Count;
        var r = await f.SetValueAsync("MODE", "b", cancellationToken: Ct);
        Assert.Equal(WriteStatus.Unchanged, Assert.Single(r.Rows).Status);
        Assert.Equal(before, f.Log.Count);
    }

    [Theory]
    [InlineData("V1", 25, "outside 0..20")]
    [InlineData("V2", 12, "V2 (12) must be <= V1 (10)")]
    [InlineData("MODE", "c", "allowed: a, b")]
    [InlineData("SERIAL", "x", "protected")]
    [InlineData("NOPE", 1, "Unknown parameter")]
    [InlineData("V1", "abc", "not a number")]
    public async Task What_cannot_or_should_not_be_written_is_refused(string name, object raw, string why)
    {
        ParameterValue value = raw is string text ? text : Convert.ToDouble(raw, CultureInfo.InvariantCulture);
        var e = await Assert.ThrowsAsync<PlanException>(() =>
            new FakeDevice().SetValueAsync(name, value, cancellationToken: Ct)
        );
        Assert.Contains(why, e.Message);
    }

    [Fact]
    public async Task Force_writes_past_range_and_rules_and_says_what_it_stepped_over()
    {
        var f = new FakeDevice();
        var a = await f.SetValueAsync("V2", 12, force: true, Ct);
        var b = await f.SetValueAsync("V1", 25, force: true, Ct);
        Assert.Equal(12.0, f.Store["V2"]);
        Assert.Equal(25.0, f.Store["V1"]);
        Assert.Equal("Forced: V2 (12) must be <= V1 (10)", Assert.Single(a.Warnings).ToString());
        Assert.StartsWith("Forced: V1 = 25 is outside 0..20", Assert.Single(b.Warnings).ToString());
        await Assert.ThrowsAsync<PlanException>(() => f.SetValueAsync("V1", "abc", force: true, Ct));
        await Assert.ThrowsAsync<PlanException>(() => f.SetValueAsync("SERIAL", "x", force: true, Ct));
    }

    [Fact]
    public async Task A_profile_goes_in_rule_safe_order_and_a_wrong_target_is_refused()
    {
        var f = new FakeDevice();
        var p = Profile("""{ "target": "FAKE-*", "set": { "V1": 4, "V2": 3 } }""");
        await f.ApplyProfileAsync(p, new ProfileApplyOptions { NoBackup = true }, Ct);
        Assert.Equal("V2=3;V1=4", string.Join(';', f.Log));
        var other = Profile("""{ "target": "DRS-*", "set": { "V1": 4 } }""");
        var e = await Assert.ThrowsAsync<ChargerUpsException>(() => f.CompareAsync(other, Ct));
        Assert.Contains("does not match", e.Message);
    }

    [Theory]
    [InlineData("""{ "target": "FAKE-*", "set": { "V1": 4 """, "Profile ")]
    [InlineData("""{ "set": { "V1": 4 } }""", "'target' is missing")]
    [InlineData("""{ "target": 5, "set": { "V1": 4 } }""", "'target' must be a model name")]
    [InlineData("""{ "target": "FAKE-*", "set": {} }""", "'set' is empty")]
    public async Task A_broken_profile_file_is_the_users_to_fix_not_a_bug(string json, string why)
    {
        var e = await Assert.ThrowsAsync<ChargerUpsException>(() => new FakeDevice().CompareAsync(Profile(json), Ct));
        Assert.Contains(why, e.Message);
        Assert.Contains(
            why,
            Assert.Single(await new FakeDevice().CheckAsync(Profile(json), cancellationToken: Ct)).ToString()
        );
    }

    [Fact]
    public async Task A_dead_line_is_not_reported_as_a_problem_of_the_profile()
    {
        var f = new FakeDevice { ReadOverride = () => throw new DeviceException(new Phrase("No answer")) };
        var p = Profile("""{ "target": "FAKE-*", "set": { "V1": 4 } }""");
        await Assert.ThrowsAsync<DeviceException>(() => f.CheckAsync(p, cancellationToken: Ct));
    }

    [Fact]
    public async Task Compare_shows_a_profile_that_breaks_range_and_rules_with_the_problem_on_its_row()
    {
        var f = new FakeDevice();
        var rows = (
            await f.CompareAsync(Profile("""{ "target": "FAKE-*", "set": { "V1": 25, "V2": 12, "MODE": "b" } }"""), Ct)
        ).ToDictionary(r => r.Name);
        Assert.StartsWith("V1 = 25 is outside 0..20", Assert.Single(rows["V1"].Problems).ToString());
        // Against V1 = 25 the rule holds
        Assert.Empty(rows["V2"].Problems);
        Assert.True(rows["V2"].Change);
        var both = await f.CompareAsync(Profile("""{ "target": "FAKE-*", "set": { "V1": 4, "V2": 6 } }"""), Ct);
        Assert.All(both, r => Assert.Equal("V2 (6) must be <= V1 (4)", Assert.Single(r.Problems).ToString()));
    }

    [Fact]
    public async Task A_failed_write_stops_the_run_and_the_result_comes_from_the_device()
    {
        var f = new FakeDevice
        {
            WriteOne = (n, _) => n == "V2" ? throw new DeviceException(new Phrase("line dropped")) : Task.CompletedTask,
        };
        var events = new List<string>();
        var result = await f.ApplyProfileAsync(
            Profile("""{ "target": "FAKE-*", "set": { "V1": 4, "V2": 3, "MODE": "b" } }"""),
            new ProfileApplyOptions
            {
                NoBackup = true,
                Progress = new SyncProgress(p => events.Add($"{string.Join('+', p.Names)}:{p.Status}")),
            },
            Ct
        );
        var st = result.Rows.ToDictionary(r => r.Name);
        Assert.Equal((WriteStatus.Error, "line dropped"), (st["V2"].Status, st["V2"].Message?.ToString()));
        Assert.Equal(WriteStatus.Skipped, st["V1"].Status);
        Assert.Equal(10.0, f.Store["V1"]);
        Assert.Equal("V1+V2+MODE:Waiting,V2:Writing,V2:Error", string.Join(',', events));
        Assert.Equal(
            "Write failed at V2: line dropped; the rest was not written, it depended on this",
            Assert.Single(result.Warnings).ToString()
        );
    }

    [Fact]
    public async Task The_report_is_what_the_device_holds_not_what_the_driver_says()
    {
        var liar = new FakeDevice
        {
            ApplyOverride = c => [.. c.Keys.Select(k => new ApplyResult(k, ApplyOutcome.Written))],
        };
        var r = Assert.Single((await liar.SetValueAsync("V1", 12, cancellationToken: Ct)).Rows);
        Assert.Equal(WriteStatus.Error, r.Status);
        Assert.Contains("device holds 10", r.Message?.ToString());
        var lostEcho = new FakeDevice();
        lostEcho.ApplyOverride = c =>
            [
                .. c.Select(kv =>
                {
                    lostEcho.Store[kv.Key] = kv.Value;
                    return new ApplyResult(kv.Key, ApplyOutcome.Error, new Phrase("no echo"));
                }),
            ];
        Assert.Equal(
            WriteStatus.Written,
            Assert.Single((await lostEcho.SetValueAsync("V1", 12, cancellationToken: Ct)).Rows).Status
        );
    }

    [Fact]
    public async Task Monitor_items_and_samples_work_with_a_minimal_catalog()
    {
        var f = new FakeDevice();
        Assert.Empty(f.Describe().MonitorItems());
        var s = await f.SampleAsync(cancellationToken: Ct);
        Assert.Equal(10.0, Assert.Single(s.Values).Value);
    }
}

using System.Text.Json;
using ChargerUps.Core.Monitor;
using ChargerUps.Core.Plan;
using ChargerUps.Core.Profiles;
using ChargerUps.Shared.Device;
using ChargerUps.Shared.Errors;
using Xunit;
using static ChargerUps.Core.Tests.TestHelpers;

namespace ChargerUps.Core.Tests;

public class DrsTests
{
    [Fact]
    public async Task Profile_diff_then_apply_leaves_nothing_to_change()
    {
        await using var d = await Drs();
        var cv = (await d.CompareAsync(Lto, Ct)).Single(r => r.Name == "CURVE_CV");
        Assert.True(cv.Change);
        // The sample profile is user data: the expected value comes from the file, not from the test
        Assert.Equal(DeviceProfile.Read(Lto).Changes.Single(c => c.Key == "CURVE_CV").Value, cv.Desired);
        var result = await d.ApplyProfileAsync(Lto, new ProfileApplyOptions { NoBackup = true }, Ct);
        Assert.DoesNotContain(result.Rows, r => r.Status == WriteStatus.Skipped);
        Assert.DoesNotContain(await d.CompareAsync(Lto, Ct), r => r.Change);
    }

    [Fact]
    public async Task Monitor_items_are_telemetry_with_flag_registers_as_one_item_and_a_sample_is_one_read()
    {
        await using var d = await Drs();
        var items = d.Describe().MonitorItems().ToList();
        Assert.Equal(MonitorKind.Value, items.Single(i => i.Name == "READ_VBAT").Kind);
        var chg = items.Single(i => i.Name == "CHG_STATUS");
        Assert.Equal((MonitorKind.Flags, "status"), (chg.Kind, chg.Section));
        Assert.DoesNotContain(items, i =>
            i.Name.StartsWith("CHG_STATUS.", StringComparison.Ordinal) || i.Name is "CURVE_CV" or "MFR_MODEL"
        );
        Assert.Equal(10, items.Count(i => i.Default));
        var before = d.Emulator!.Requests;
        var s = await d.SampleAsync(["READ_VBAT", "READ_IBAT", "CURVE_VBST", "CHG_STATUS"], Ct);
        Assert.Equal(3, d.Emulator.Requests - before);
        Assert.Equal("READ_VBAT,READ_IBAT,CURVE_CV,CHG_STATUS", string.Join(',', s.Values.Select(v => v.Key)));
        Assert.Equal("FVM", s.Values[^1].Value);
    }

    [Fact]
    public async Task A_field_watched_beside_its_whole_register_keeps_its_own_value()
    {
        await using var d = await Drs();
        var s = await d.SampleAsync(["SYSTEM_STATUS", "SYSTEM_STATUS.CHG_UPS"], Ct);
        var values = s.Values.ToDictionary(v => v.Key, v => v.Value.ToString());
        Assert.Equal("charging", values["SYSTEM_STATUS.CHG_UPS"]);
        Assert.DoesNotContain("CHG_UPS", values["SYSTEM_STATUS"], StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_backup_carries_the_device_facts_and_reads_back_as_a_profile()
    {
        await using var d = await Drs();
        var path = await ProfileBackups.SaveAsync(d, TempDir(), "Backup before x", Ct);
        using var json = JsonDocument.Parse(await File.ReadAllTextAsync(path, Ct));
        var device = json.RootElement.GetProperty("device");
        Assert.Equal("DRS-480-48", device.GetProperty("MFR_MODEL").GetString());
        Assert.True(device.TryGetProperty("MFR_SERIAL", out _));
        Assert.Equal("Backup before x", DeviceProfile.Read(path).Name);
        Assert.Empty(await d.FindFactMismatchesAsync(path, Ct));
    }

    [Fact]
    public async Task A_command_stays_out_of_profiles_and_an_old_file_holding_one_is_applied_without_it()
    {
        await using var d = await Drs();
        var backup = await ProfileBackups.SaveAsync(d, TempDir(), "Backup before x", Ct);
        Assert.DoesNotContain(DeviceProfile.Read(backup).Changes, c => c.Key == "OPERATION");
        var refused = await Assert.ThrowsAsync<PlanException>(() =>
            d.ExportAsync(Path.Combine(TempDir(), "x.json"), names: ["OPERATION"], cancellationToken: Ct)
        );
        Assert.Contains("OPERATION is a command", refused.Message);

        var old = Profile("""{ "target": "DRS-*-48", "set": { "OPERATION": "off", "CURVE_CV": 57 } }""");
        Assert.Equal(["CURVE_CV"], (await d.CompareAsync(old, Ct)).Select(r => r.Name));
        var result = await d.ApplyProfileAsync(old, new ProfileApplyOptions { NoBackup = true }, Ct);
        Assert.Contains(
            "Commands are not kept in a profile, left out: OPERATION",
            result.Warnings.Select(w => w.ToString())
        );
        Assert.Equal("on", (await d.ReadAsync(["OPERATION"], Ct))[0].Value);
        // The command itself still works, written on its own
        await d.SetValueAsync("OPERATION", "off", cancellationToken: Ct);
        Assert.Equal("off", (await d.ReadAsync(["OPERATION"], Ct))[0].Value);
    }

    [Fact]
    public async Task A_profile_from_another_unit_is_written_with_a_warning_naming_what_differs()
    {
        await using var d = await Drs();
        var model = (await d.ReadAsync(["MFR_MODEL"], Ct))[0].Value;
        var path = Profile(
            $$"""
            { "target": "DRS-*-48", "set": { "CURVE_CV": 57 },
              "device": { "MFR_MODEL": " {{model}} ", "MFR_REVISION_B0B5": "R00.1", "NOT_IN_MAP": 1 } }
            """
        );
        var m = Assert.Single(await d.FindFactMismatchesAsync(path, Ct));
        Assert.Equal(("MFR_REVISION_B0B5", "R00.1"), (m.Name, m.Profile.ToString()));
        var result = await d.ApplyProfileAsync(path, new ProfileApplyOptions { NoBackup = true }, Ct);
        Assert.Contains(result.Warnings, w =>
            w.ToString().StartsWith("Taken from another unit: MFR_REVISION_B0B5", StringComparison.Ordinal)
        );
        Assert.Equal(57.0, (await d.ReadAsync(["CURVE_CV"], Ct))[0].Value);
    }

    [Fact]
    public async Task Export_keeps_catalog_order_normalises_values_and_checks_the_target()
    {
        await using var d = await Drs();
        var path = Path.Combine(TempDir(), "edit.json");
        await d.ExportAsync(
            path,
            values: [Kv("CURVE_CONFIG.TCS", "OFF"), Kv("CURVE_FV", "52.404"), Kv("CURVE_CV", 54.5)],
            cancellationToken: Ct
        );
        var p = DeviceProfile.Read(path);
        Assert.Equal("CURVE_CV,CURVE_FV,CURVE_CONFIG.TCS", string.Join(',', p.Changes.Select(c => c.Key)));
        Assert.Equal(52.4, p.Changes[1].Value);
        Assert.Equal("off", p.Changes[2].Value);
        var several = Path.Combine(TempDir(), "several.json");
        await d.ExportAsync(several, names: ["CURVE_CV"], target: ["DRS-240-48", "DRS-480-48"], cancellationToken: Ct);
        Assert.Equal(new[] { "DRS-240-48", "DRS-480-48" }, DeviceProfile.Read(several).Target);
        Assert.Single(await d.CompareAsync(several, Ct));
        await Assert.ThrowsAsync<ChargerUpsException>(() =>
            d.ExportAsync(
                Path.Combine(TempDir(), "x.json"),
                names: ["CURVE_CV"],
                target: ["DRS-240-24"],
                cancellationToken: Ct
            )
        );
        var range = await Assert.ThrowsAsync<PlanException>(() =>
            d.ExportAsync(Path.Combine(TempDir(), "x.json"), values: [Kv("CURVE_CV", 70)], cancellationToken: Ct)
        );
        Assert.Contains("CURVE_CV = 70 is outside 36..60", range.Message);
        await Assert.ThrowsAsync<PlanException>(() =>
            d.ExportAsync(Path.Combine(TempDir(), "x.json"), names: ["READ_VBAT"], cancellationToken: Ct)
        );
    }

    [Fact]
    public async Task Fields_of_one_register_are_written_once_numbers_one_by_one()
    {
        await using var d = await Drs();
        var before = d.Emulator!.Writes.Count;
        var events = new List<string>();
        var result = await d.ApplyProfileAsync(
            Profile(
                """{ "target": "DRS-*-48", "set": { "CURVE_CONFIG.CUVS": "gel", "CURVE_CONFIG.TCS": "-5mV", "BAT_UVP_SET": 42 } }"""
            ),
            new ProfileApplyOptions
            {
                NoBackup = true,
                Progress = new SyncProgress(p => events.Add($"{string.Join('+', p.Names)}:{p.Status}")),
            },
            Ct
        );
        Assert.Equal(2, d.Emulator.Writes.Count - before);
        Assert.Equal(3, result.Rows.Count(r => r.Status == WriteStatus.Written));
        Assert.Single(events, e => e == "CURVE_CONFIG.CUVS+CURVE_CONFIG.TCS:Writing");
        Assert.Single(events, e => e == "BAT_UVP_SET:Ok");
    }

    [Fact]
    public async Task Curve_values_on_a_built_in_curve_are_a_problem_unless_the_change_returns_to_the_own_curve()
    {
        await using var d = await Drs();
        var e = await Assert.ThrowsAsync<PlanException>(() =>
            d.PlanAsync([Kv("CURVE_CV", 56), Kv("CURVE_CONFIG.CUVS", "gel")], cancellationToken: Ct)
        );
        Assert.Contains("With CURVE_CONFIG.CUVS = 'gel'", e.Message);

        await d.SetValueAsync("CURVE_CONFIG.CUVS", "agm", cancellationToken: Ct);
        var forced = await d.PlanAsync([Kv("CURVE_CV", 56), Kv("BAT_UVP_SET", 42)], force: true, cancellationToken: Ct);
        Assert.Equal(["CURVE_CV"], Assert.Single(forced.Problems).Names);
        Assert.Contains("'agm'", forced.Problems[0].Message.ToString());
        Assert.Empty((await d.PlanAsync([Kv("BAT_UVP_SET", 42)], cancellationToken: Ct)).Problems);
        Assert.Empty(
            (await d.PlanAsync([Kv("CURVE_CV", 56), Kv("CURVE_CONFIG.CUVS", "custom")], cancellationToken: Ct)).Problems
        );
    }

    [Fact]
    public async Task A_partial_pick_that_breaks_a_rule_against_device_values_is_refused_before_any_write()
    {
        await using var d = await Drs();
        await d.SetValueAsync("CURVE_FV", 45, cancellationToken: Ct);
        var p = Profile("""{ "target": "DRS-*-48", "set": { "BAT_UVP_SET": 47, "CURVE_FV": 50 } }""");
        var before = d.Emulator!.Writes.Count;
        var e = await Assert.ThrowsAsync<PlanException>(() =>
            d.ApplyProfileAsync(p, new ProfileApplyOptions { NoBackup = true, Names = ["BAT_UVP_SET"] }, Ct)
        );
        Assert.Contains("BAT_UVP_SET (47) must be < CURVE_FV (45)", e.Message);
        Assert.Equal(before, d.Emulator.Writes.Count);
        Assert.Equal(
            new[] { "BAT_UVP_SET (47) must be < CURVE_FV (45)" },
            (await d.CheckAsync(p, ["BAT_UVP_SET"], Ct)).Select(x => x.ToString())
        );
        Assert.Empty(await d.CheckAsync(p, cancellationToken: Ct));
        var writing = new List<string>();
        var both = await d.ApplyProfileAsync(
            p,
            new ProfileApplyOptions
            {
                NoBackup = true,
                Progress = new SyncProgress(x =>
                {
                    if (x.Status == ApplyStatus.Writing)
                    {
                        writing.Add(string.Join('+', x.Names));
                    }
                }),
            },
            Ct
        );
        Assert.Equal(2, both.Rows.Count(r => r.Status == WriteStatus.Written));
        Assert.Equal("CURVE_FV,BAT_UVP_SET", string.Join(',', writing));
    }

    [Fact]
    public async Task Force_goes_on_past_a_write_the_device_itself_refuses()
    {
        await using var d = await Drs();
        var result = await d.ApplyProfileAsync(
            Profile("""{ "target": "DRS-*-48", "set": { "CURVE_CV": 70, "CURVE_FV": 53 } }"""),
            new ProfileApplyOptions { NoBackup = true, Force = true },
            Ct
        );
        var st = result.Rows.ToDictionary(r => r.Name);
        Assert.Equal(WriteStatus.Error, st["CURVE_CV"].Status);
        Assert.Contains("illegal data value", st["CURVE_CV"].Message?.ToString());
        Assert.Equal(WriteStatus.Written, st["CURVE_FV"].Status);
        Assert.Single(result.Warnings, w =>
            w.ToString().StartsWith("Forced: CURVE_CV = 70 is outside", StringComparison.Ordinal)
        );
    }

    [Fact]
    public async Task Apply_backs_up_first_a_rollback_makes_no_backup_of_the_backup_and_NoBackup_makes_none()
    {
        await using var d = await Drs();
        var dir = TempDir();
        var p = Profile("""{ "target": "DRS-*-48", "set": { "CURVE_CV": 56, "CURVE_FV": 53 } }""");
        var first = await d.ApplyProfileAsync(p, new ProfileApplyOptions { BackupDir = dir }, Ct);
        Assert.NotNull(first.BackupFile);
        Assert.Equal(56.0, (await d.ReadAsync(["CURVE_CV"], Ct))[0].Value);
        var back = await d.ApplyProfileAsync(first.BackupFile, new ProfileApplyOptions { BackupDir = dir }, Ct);
        Assert.True(back.Rollback);
        Assert.Null(back.BackupFile);
        Assert.Equal(57.6, (await d.ReadAsync(["CURVE_CV"], Ct))[0].Value);
        Assert.Equal(55.2, (await d.ReadAsync(["CURVE_FV"], Ct))[0].Value);
        await d.ApplyProfileAsync(p, new ProfileApplyOptions { BackupDir = dir, NoBackup = true }, Ct);
        Assert.Single(Directory.GetFiles(dir, "*.json"));
        Assert.True(ProfileBackups.IsBackup(first.BackupFile, dir));
        Assert.False(ProfileBackups.IsBackup(p, dir));
    }
}

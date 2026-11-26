using ChargerUps.Battery.Library;
using ChargerUps.Battery.Plan;
using ChargerUps.Battery.Setting;
using ChargerUps.Core.Profiles;
using ChargerUps.ModbusMap.Driver;
using ChargerUps.Shared.Catalog;
using ChargerUps.Shared.Errors;
using Xunit;

namespace ChargerUps.Battery.Tests;

public class DrsSettingTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static async Task<(MapDevice Device, DeviceCatalog Catalog)> Drs()
    {
        var d = await MapDevice.ConnectAsync(
            new MapConnection("drs", LineAddress.Simulated("DRS-480-48"), SlaveId: 0x83, Language: "en"),
            null,
            Ct
        );
        return (d, d.Describe());
    }

    private static BatteryPlan Lgx(
        int series,
        double? chargeV = 2.6,
        double? floatV = 2.55,
        double? cutoffV = 1.6,
        double? taperA = 0.5
    ) =>
        BatteryPlanner.Plan(
            CellLibrary.Get("lg-lgx-l10d"),
            series,
            own: new PlanChoices(chargeV, floatV, cutoffV, null, taperA)
        );

    private static Dictionary<string, SettingRow> Rows(BatterySetting s) =>
        s.Rows.Where(r => r.Name is not null).ToDictionary(r => r.Name!);

    [Fact]
    public async Task LTO_20S_fits_with_current_and_cut_offs_moved_only_in_the_safe_direction()
    {
        var (d, cat) = await Drs();
        await using var _ = d;
        var s = BatteryMapper.ToDeviceSetting(cat, Lgx(20));
        var row = Rows(s);
        Assert.True(s.CanApply);
        Assert.Equal((52.0, 51.0), ((double)row["CURVE_CV"].Value!, (double)row["CURVE_FV"].Value!));
        Assert.Equal((SettingStatus.Clamped, 7.7), (row["CURVE_CC"].Status, (double)row["CURVE_CC"].Value!));
        Assert.Equal(
            (SettingStatus.Clamped, 38.4, 33.6),
            (row["BAT_UVP_SET"].Status, (double)row["BAT_UVP_SET"].Value!, (double)row["Force_BAT_UVP_SET"].Value!)
        );
        Assert.Equal(
            ("off", "on"),
            ((string)row["CURVE_CONFIG.TCS"].Value!, (string)row["UPS_CONFIG.Wake_Up_EN"].Value!)
        );
        Assert.DoesNotContain(s.Notes, n => n.Id == "tcs-ntc");
    }

    [Fact]
    public async Task What_the_model_cannot_do_in_the_unsafe_direction_is_refused_not_moved()
    {
        var (d, cat) = await Drs();
        await using var _ = d;
        var low = BatteryMapper.ToDeviceSetting(cat, Lgx(13, 2.7, 2.6, 2.0));
        var cv = Rows(low)["CURVE_CV"];
        Assert.False(low.CanApply);
        Assert.Equal((SettingStatus.Rejected, SettingReason.RangeMin, 36.0), (cv.Status, cv.Reason, (double)cv.Limit!));
        Assert.Null(cv.Value);
        var high = BatteryMapper.ToDeviceSetting(cat, Lgx(24, 2.4, 2.3, 2.1));
        Assert.Equal(SettingStatus.Rejected, Rows(high)["BAT_UVP_SET"].Status);
    }

    [Fact]
    public async Task Values_snap_to_the_register_step_in_the_safe_direction()
    {
        var (d, cat) = await Drs();
        await using var _ = d;
        var row = Rows(BatteryMapper.ToDeviceSetting(cat, Lgx(20, 2.6037, 2.55, 1.9541)));
        Assert.Equal(
            (52.07, SettingReason.Step, 39.09),
            ((double)row["CURVE_CV"].Value!, row["CURVE_CV"].Reason, (double)row["BAT_UVP_SET"].Value!)
        );
    }

    [Fact]
    public async Task A_value_already_on_the_step_is_not_marked_as_moved()
    {
        var (d, cat) = await Drs();
        await using var _ = d;
        var row = Rows(BatteryMapper.ToDeviceSetting(cat, Lgx(20)));
        Assert.Equal((52.0, null), ((double)row["CURVE_CV"].Value!, row["CURVE_CV"].Reason));
    }

    [Fact]
    public async Task Model_rules_are_checked_on_the_values_that_would_be_written()
    {
        var (d, cat) = await Drs();
        await using var _ = d;
        // A narrower CV range clamps the charge voltage below the float voltage
        var narrow = cat with
        {
            Parameters = [.. cat.Parameters.Select(p => p.Name == "CURVE_CV" ? p with { Max = 50 } : p)],
        };
        var s = BatteryMapper.ToDeviceSetting(narrow, Lgx(20, 2.6, 2.55, 1.9));
        var fv = Rows(s)["CURVE_FV"];
        Assert.Equal(
            (SettingStatus.Rejected, SettingReason.Rule, "CURVE_FV <= CURVE_CV"),
            (fv.Status, fv.Reason, (string)fv.Limit!)
        );
        Assert.False(s.CanApply);
    }

    [Fact]
    public async Task AGM_base_line_4_blocks_fits_with_lead_acid_settings_and_the_NTC_note()
    {
        var (d, cat) = await Drs();
        await using var _ = d;
        var s = BatteryMapper.ToDeviceSetting(
            cat,
            BatteryPlanner.Plan(CellLibrary.Get("base-agm-12v"), 4, capacityAh: 9, own: new PlanChoices(TaperA: 0.3))
        );
        var row = Rows(s);
        Assert.True(s.CanApply);
        Assert.Equal(
            (57.6, 54.6, 43.2, 1.8),
            (
                (double)row["CURVE_CV"].Value!,
                (double)row["CURVE_FV"].Value!,
                (double)row["BAT_UVP_SET"].Value!,
                (double)row["CURVE_CC"].Value!
            )
        );
        Assert.Equal("off", row["UPS_CONFIG.Wake_Up_EN"].Value);
        Assert.False(row.ContainsKey("CURVE_CONFIG.TCS"));
        Assert.Contains(s.Notes, n => n.Id == "tcs-ntc");
        Assert.DoesNotContain(s.Notes, n => n.Id == "no-cold-cutoff");
    }

    [Fact]
    public async Task LTO_base_line_20S_10Ah_raises_the_cut_off_to_the_model_minimum_and_caps_the_current()
    {
        var (d, cat) = await Drs();
        await using var _ = d;
        var s = BatteryMapper.ToDeviceSetting(
            cat,
            BatteryPlanner.Plan(CellLibrary.Get("base-lto"), 20, capacityAh: 10)
        );
        var row = Rows(s);
        Assert.True(s.CanApply);
        Assert.Equal(
            (53.0, 38.4, 36.0, 7.7, 1.0),
            (
                (double)row["CURVE_CV"].Value!,
                (double)row["BAT_UVP_SET"].Value!,
                (double)row["Force_BAT_UVP_SET"].Value!,
                (double)row["CURVE_CC"].Value!,
                (double)row["CURVE_TC"].Value!
            )
        );
        Assert.Equal(SettingStatus.Clamped, row["BAT_UVP_SET"].Status);
    }

    [Fact]
    public async Task Values_feed_an_export_that_compares_cleanly_and_missing_values_refuse()
    {
        var (d, cat) = await Drs();
        await using var _ = d;
        var e = Assert.Throws<ChargerUpsException>(() => BatteryMapper.ToValues(cat, Lgx(20, null, null, null, null)));
        Assert.Contains("CURVE_CV: missing", e.Message);
        var values = BatteryMapper.ToValues(cat, Lgx(20, 2.6, 2.55, 1.95));
        var path = Path.Combine(Path.GetTempPath(), $"chargerups-lto-{Guid.NewGuid():N}.json");
        await d.ExportAsync(path, values: values, target: ["DRS-*-48"], cancellationToken: Ct);
        var saved = DeviceProfile.Read(path).Changes.ToDictionary(c => c.Key, c => c.Value);
        Assert.Equal((52.0, 39.0), ((double)saved["CURVE_CV"], (double)saved["BAT_UVP_SET"]));
        Assert.True((await d.CompareAsync(path, Ct)).Single(r => r.Name == "CURVE_CV").Change);
    }
}

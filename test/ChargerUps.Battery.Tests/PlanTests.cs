using ChargerUps.Battery.Library;
using ChargerUps.Battery.Plan;
using ChargerUps.Shared.Catalog;
using Xunit;

namespace ChargerUps.Battery.Tests;

public class PlanTests
{
    [Fact]
    public void Own_values_outside_the_cell_limits_are_errors()
    {
        var p = BatteryPlanner.Plan(
            CellLibrary.Get("lg-lgx-l10d"),
            20,
            own: new PlanChoices(ChargeV: 2.8, FloatV: 2.75, CutoffV: 1.5)
        );
        Assert.Equal(2, p.Errors.Count(e => e.Code == PlanCode.AboveMax));
        Assert.Contains(p.Errors, e => e.Code == PlanCode.BelowMin);
    }

    [Fact]
    public void A_base_line_needs_the_capacity_before_C_rates_become_amps()
    {
        var cell = CellLibrary.Get("base-lto");
        var without = BatteryPlanner.Plan(cell, 20);
        var with = BatteryPlanner.Plan(cell, 20, capacityAh: 10);
        Assert.Null(without[ChargerRole.ChargeCurrent].Value);
        Assert.Contains(without.Warnings, w => w.Code == PlanCode.CapacityNeeded);
        Assert.Contains(without.Warnings, w => w.Code == PlanCode.Baseline);
        Assert.DoesNotContain(without.Warnings, w => w.Code == PlanCode.Unverified);
        Assert.Equal(
            (53.0, 10.0, 1.0, 10.0),
            (
                with[ChargerRole.BoostVoltage].Value!.Value,
                with[ChargerRole.ChargeCurrent].Value!.Value,
                with[ChargerRole.TaperCurrent].Value!.Value,
                with[ChargerRole.ChargeCurrent].Library!.Value
            )
        );
    }

    [Fact]
    public void Capacity_overrides_the_library_for_a_worn_cell() =>
        Assert.Equal(
            8.0,
            BatteryPlanner
                .Plan(CellLibrary.Get("lg-lgx-l10d"), 20, capacityAh: 8)[ChargerRole.ChargeCurrent]
                .Value!.Value
        );

    [Fact]
    public void Four_AGM_blocks_in_series_with_compensation_per_block_and_per_2V_element()
    {
        var p = BatteryPlanner.Plan(CellLibrary.Get("base-agm-12v"), 4, capacityAh: 9);
        Assert.Equal(
            (57.6, 54.6, 43.2),
            (
                p[ChargerRole.BoostVoltage].Value!.Value,
                p[ChargerRole.FloatVoltage].Value!.Value,
                p[ChargerRole.CutoffVoltage].Value!.Value
            )
        );
        Assert.Equal(
            (1.8, 0.18, 0.2),
            (
                p[ChargerRole.ChargeCurrent].Value!.Value,
                p[ChargerRole.TaperCurrent].Value!.Value,
                p[ChargerRole.ChargeCurrent].LibraryC!.Value
            )
        );
        Assert.Equal(
            (ChemistryClass.LeadAcid, -18.0, -3.0),
            (p.Class, p.TempComp!.PerUnit, p.TempComp.PerElement2V!.Value)
        );
    }

    [Fact]
    public void Missing_working_values_stay_empty_with_warnings_about_unverified_data_and_cold_charging()
    {
        var p = BatteryPlanner.Plan(CellLibrary.Get("lg-lgx-l10d"), 20);
        Assert.Null(p[ChargerRole.BoostVoltage].Value);
        Assert.Contains(p.Warnings, w => w.Code == PlanCode.Unverified);
        Assert.Contains(p.Warnings, w => w.Code == PlanCode.ChargeTempUnknown);
    }
}

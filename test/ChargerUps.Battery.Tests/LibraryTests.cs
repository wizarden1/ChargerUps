using ChargerUps.Battery.Library;
using ChargerUps.Battery.Plan;
using ChargerUps.Shared.Catalog;
using ChargerUps.Shared.Errors;
using Xunit;

namespace ChargerUps.Battery.Tests;

// Cell library, battery plan and mapping onto the DRS catalog; mirrors powershell\tests\Test-Battery.ps1
public sealed class LibraryTests : IDisposable
{
    private const string Good =
        """{ "id": "x-ok", "chemistry": "LFP", "manufacturer": "X", "model": "OK", "capacityAh": 100, "maxV": 3.65, "minV": 2.5, "chargeV": 3.5, "floatV": 3.4, "cutoffV": 2.8, "chargeC": 0.5, "maxChargeA": 100, "taperC": 0.05, "chargeTempMinC": 0, "chargeTempMaxC": 45, "source": { "verified": true, "note": "test" } }""";

    private readonly string _dir = Path.Combine(Path.GetTempPath(), $"chargerups-cells-{Guid.NewGuid():N}");

    public LibraryTests() => Directory.CreateDirectory(_dir);

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    private void Library(string cells, string file = "cells.json") =>
        File.WriteAllText(Path.Combine(_dir, file), $$"""{ "cells": [ {{cells}} ] }""");

    [Fact]
    public void The_shipped_library_has_no_problems() => Assert.Empty(CellLibrary.Check());

    [Fact]
    public void LGX_L10D_loads_as_an_unverified_LTO_with_a_1C_charge_rate()
    {
        var c = CellLibrary.Get("lg-lgx-l10d");
        Assert.Equal(
            (ChemistryClass.Lithium, 2.2, 2.7, 1.6, 1.0),
            (c.Class, c.NominalV!.Value, c.MaxV, c.MinV, c.ChargeC!.Value)
        );
        Assert.Null(c.ChargeA);
        Assert.Null(c.ChargeV);
        Assert.False(c.Verified || c.Baseline);
        Assert.Equal(2, c.Links.Count);
        Assert.Equal("LTO · LG Chem LGX L10D · 10 Ah", c.ToString());
        Assert.Equal(CellUnit.Cell, c.Unit);
    }

    [Fact]
    public void Base_lines_come_first_carry_currents_and_lead_acid_is_per_block()
    {
        var all = CellLibrary.Load();
        var base_ = all.Where(c => c.Baseline).ToList();
        Assert.Equal("AGM,GEL,LFP,Li-ion,LTO", string.Join(',', base_.Select(c => c.Chemistry)));
        Assert.All(base_, c =>
        {
            Assert.NotNull(c.ChargeC);
            Assert.NotNull(c.TaperC);
            Assert.Null(c.CapacityAh);
            Assert.NotEmpty(c.Links);
            Assert.NotEmpty(c.SourceNote);
        });
        Assert.True(all[0].Baseline && !all[^1].Baseline);
        var agm = all.Single(c => c.Id == "base-agm-12v");
        Assert.Equal((CellUnit.Block, 12.0, "AGM 12 V · Base line"), (agm.Unit, agm.NominalV!.Value, agm.ToString()));
    }

    [Fact]
    public void Currents_keep_the_unit_they_were_given_in()
    {
        Library(Good);
        var c = CellLibrary.Get("x-ok", _dir);
        Assert.Equal(
            (0.5, (double?)null, (double?)100, (double?)0.05),
            (c.ChargeC!.Value, c.ChargeA, c.MaxChargeA, c.TaperC)
        );
    }

    [Fact]
    public void Only_a_base_line_may_leave_capacity_out()
    {
        var noCap = Good.Replace("\"capacityAh\": 100, ", "");
        Library($"{noCap}, {noCap.Replace("\"x-ok\"", "\"x-base\", \"baseline\": true")}");
        var p = Assert.Single(CellLibrary.Check(_dir));
        Assert.Equal(("x-ok", "'capacityAh' is missing"), (p.Id, p.Problem));
    }

    [Fact]
    public void Typos_units_order_and_missing_source_are_all_reported()
    {
        Library(
            """
            { "id": "bad", "chemistry": "LiPo", "manufacturer": "X", "model": "B", "capacityAh": 10, "maxV": 2.7, "minV": 3.0,
              "chargV": 2.6, "chargeA": 5, "chargeC": 1, "floatV": 2.8, "chargeTempMinC": 10, "chargeTempMaxC": 0 },
            { "id": "bad", "chemistry": "LTO", "manufacturer": "X", "model": "C", "capacityAh": "10", "maxV": 2.7, "minV": 1.5, "source": { "verified": "yes" } }
            """
        );
        var all = string.Join('|', CellLibrary.Check(_dir).Select(p => p.Problem));
        foreach (
            var expected in new[]
            {
                "unknown field 'chargV'",
                "unknown chemistry 'LiPo'",
                "minV must be below maxV",
                "chargeA or chargeC, not both",
                "chargeTempMinC must be below",
                "'source' is missing",
                "capacityAh must be a number",
                "verified must be true or false",
                "duplicate id",
            }
        )
        {
            Assert.Contains(expected, all);
        }
    }

    [Fact]
    public void A_broken_entry_is_skipped_and_reported_the_rest_loads_and_files_are_one_library()
    {
        Library($"{Good}, {{ \"id\": \"broken\" }}");
        var skipped = new List<string>();
        var all = CellLibrary.Load(_dir, skipped);
        Assert.Equal("x-ok", Assert.Single(all).Id);
        Assert.Contains("'broken'", Assert.Single(skipped));
        Library(Good.Replace("x-ok", "x-two").Replace("\"OK\"", "\"TWO\""), "cells-more.json");
        Assert.Equal(2, CellLibrary.Load(_dir).Count);
        Assert.Throws<ChargerUpsException>(() => CellLibrary.Get("nope"));
    }

    [Fact]
    public void Plan_multiplies_volts_by_series_and_amps_by_parallel_and_records_sources()
    {
        Library(Good);
        var p = BatteryPlanner.Plan(CellLibrary.Get("x-ok", _dir), 16, 2, own: new PlanChoices(FloatV: 3.375));
        Assert.Equal(
            (56.0, PlanSource.Library),
            (p[ChargerRole.BoostVoltage].Value!.Value, p[ChargerRole.BoostVoltage].Source)
        );
        Assert.Equal(
            (54.0, PlanSource.Manual),
            (p[ChargerRole.FloatVoltage].Value!.Value, p[ChargerRole.FloatVoltage].Source)
        );
        Assert.Equal(44.8, p[ChargerRole.CutoffVoltage].Value!.Value);
        Assert.Equal(
            (100.0, 50.0),
            (p[ChargerRole.ChargeCurrent].Value!.Value, p[ChargerRole.ChargeCurrent].PerCell!.Value)
        );
        Assert.Equal(10.0, p[ChargerRole.TaperCurrent].Value!.Value);
        Assert.Equal(ChemistryClass.Lithium, p.Class);
        Assert.Empty(p.Errors);
    }
}

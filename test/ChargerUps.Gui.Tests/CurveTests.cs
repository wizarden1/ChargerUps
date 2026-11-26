using ChargerUps.Gui.ViewModels.Curve;
using ChargerUps.Shared.Catalog;
using Xunit;

namespace ChargerUps.Gui.Tests;

public sealed class CurveTests
{
    [Fact]
    public void Axis_steps_are_round()
    {
        Assert.Equal(new CurveAxis(52, 60, 2), CurveAxis.For(52.1, 58.3));
        Assert.Equal(new CurveAxis(0, 30, 10), CurveAxis.For(0, 22));
        Assert.Equal(new[] { 0.0, 10, 20, 30 }, CurveAxis.For(0, 22).Ticks());
    }

    [Fact]
    public void Shape_rises_to_cv_then_drops_to_float_and_current_decays_to_the_taper()
    {
        var s = CurveSnapshot.Shape(
            new Dictionary<ChargerRole, double?>
            {
                [ChargerRole.BoostVoltage] = 56,
                [ChargerRole.FloatVoltage] = 54,
                [ChargerRole.ChargeCurrent] = 20,
                [ChargerRole.TaperCurrent] = 2,
            }
        );
        Assert.Equal(0.0, s.Voltage[0].X);
        Assert.Equal(54 * 0.92, s.Voltage[0].Y, 9);
        Assert.Equal(new CurvePoint(2.0, 56), s.Voltage[13]);
        Assert.Equal(new CurvePoint(3.0, 54), s.Voltage[^1]);
        Assert.Equal(2, s.Current[13].Y, 9);
        Assert.Equal(new CurvePoint(3.0, 0), s.Current[^1]);
        Assert.Empty(
            CurveSnapshot.Shape(new Dictionary<ChargerRole, double?> { [ChargerRole.BoostVoltage] = 56 }).Voltage
        );
    }

    [Fact]
    public void A_built_in_curve_is_flagged_when_selected()
    {
        var curve = new CurveInfo(
            new Dictionary<ChargerRole, string> { [ChargerRole.BoostVoltage] = "CV" },
            "CUVS",
            "custom"
        );
        var snap = CurveSnapshot.From(
            curve,
            [new CurveInput("CV", "57.6", false, null), new CurveInput("CUVS", "custom", true, "gel")]
        );
        Assert.True(snap.PresetOverrides);
        Assert.Null(snap.New);
        Assert.Equal("57.6 V", snap.Pair(ChargerRole.BoostVoltage, "V"));
    }
}

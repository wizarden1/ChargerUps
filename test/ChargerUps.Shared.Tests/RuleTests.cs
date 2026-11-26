using ChargerUps.Shared.Rules;
using Xunit;

namespace ChargerUps.Shared.Tests;

public class RuleTests
{
    private static readonly Rule FloatBelowCharge = new("CURVE_FV", RuleOp.LessOrEqual, "CURVE_CV");

    [Fact]
    public void An_unknown_operator_fails_when_the_rule_is_made()
    {
        var e = Assert.Throws<FormatException>(() => Rule.ParseOp("=="));
        Assert.Contains("'=='", e.Message);
    }

    [Fact]
    public void A_broken_rule_says_which_values_break_it()
    {
        var state = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase)
        {
            ["curve_fv"] = 55.2,
            ["CURVE_CV"] = 54,
        };
        var v = Assert.Single(RuleSet.Check([FloatBelowCharge], state));
        Assert.Equal("CURVE_FV (55.2) must be <= CURVE_CV (54)", v.Message.ToString());
        Assert.Equal(new[] { "CURVE_FV", "CURVE_CV" }, v.Names);
    }

    [Fact]
    public void Rules_with_a_side_missing_or_outside_the_pick_are_skipped()
    {
        Assert.Empty(RuleSet.Check([FloatBelowCharge], new Dictionary<string, double> { ["CURVE_FV"] = 99 }));
        var state = new Dictionary<string, double> { ["CURVE_FV"] = 99, ["CURVE_CV"] = 1 };
        Assert.Empty(RuleSet.Check([FloatBelowCharge], state, ["BAT_UVP_SET"]));
    }

    [Fact]
    public void Values_match_within_half_a_step_and_names_exactly()
    {
        Assert.True(ValueCompare.Same(54.004, 54.0, 0.01));
        Assert.False(ValueCompare.Same(54.02, 54.0, 0.01));
        Assert.True(ValueCompare.Same("off", "off", null));
        Assert.False(ValueCompare.Same("off", "OFF", null));
    }

    [Fact]
    public void A_number_and_text_are_never_the_same_but_text_may_read_as_a_number()
    {
        Assert.False(ValueCompare.Same(1, "1", null));
        Assert.False(ValueCompare.Same(1, null, null));
        Assert.True(ValueCompare.TryNumber("52.404", out var parsed));
        Assert.Equal(52.404, parsed);
        Assert.False(ValueCompare.TryNumber("off", out _));
    }
}

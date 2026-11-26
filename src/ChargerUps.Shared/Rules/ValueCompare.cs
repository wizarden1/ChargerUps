using System.Globalization;
using ChargerUps.Shared.Device;

namespace ChargerUps.Shared.Rules;

public static class ValueCompare
{
    /// <summary>A device may store a number at its own resolution: equal within half a step. Text compares exactly.</summary>
    public static bool Same(ParameterValue? a, ParameterValue? b, double? step) =>
        (a, b) switch
        {
            (null, null) => true,
            (ParameterValue.Number x, ParameterValue.Number y) => Math.Abs(x.Value - y.Value) <= (step ?? 0) / 2,
            (ParameterValue.Text x, ParameterValue.Text y) => string.Equals(x.Value, y.Value, StringComparison.Ordinal),
            _ => false,
        };

    /// <summary>A number, or text that reads as one: a profile may quote its numbers.</summary>
    public static bool TryNumber(ParameterValue? value, out double number)
    {
        number = 0;
        switch (value)
        {
            case ParameterValue.Number n:
                number = n.Value;
                return true;
            case ParameterValue.Text t:
                return double.TryParse(t.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out number);
            default:
                return false;
        }
    }
}

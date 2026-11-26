using System.Globalization;

namespace ChargerUps.Shared.Device;

/// <summary>
/// A parameter's value as it travels between layers: a number, or text (the name of an enum value, an ASCII register).
/// A flag is the number 0 or 1. What kind a parameter is stays in the catalog.
/// </summary>
public abstract record ParameterValue
{
    private ParameterValue() { }

    public sealed record Number(double Value) : ParameterValue
    {
        public override string ToString() => Value.ToString(CultureInfo.InvariantCulture);
    }

    public sealed record Text(string Value) : ParameterValue
    {
        public override string ToString() => Value;
    }

    public static implicit operator ParameterValue(double value) => new Number(value);

    public static implicit operator ParameterValue(string value) => new Text(value);

    public static explicit operator double(ParameterValue value) =>
        value is Number n ? n.Value : throw new InvalidCastException($"'{value}' is text, not a number");

    public static explicit operator string(ParameterValue value) =>
        value is Text t ? t.Value : throw new InvalidCastException($"{value} is a number, not text");
}

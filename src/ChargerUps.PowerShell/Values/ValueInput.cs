using System.Globalization;
using System.Management.Automation;
using ChargerUps.Shared.Catalog;
using ChargerUps.Shared.Device;

namespace ChargerUps.PowerShell.Values;

/// <summary>A value as a script or a CSV gives it, made what the parameter takes: numbers stay numbers, value names stay text.</summary>
internal static class ValueInput
{
    public static ParameterValue Of(object value, Parameter? parameter)
    {
        var raw = value is PSObject wrapped ? wrapped.BaseObject : value;
        return raw switch
        {
            bool flag => new ParameterValue.Number(flag ? 1 : 0),
            sbyte or byte or short or ushort or int or uint or long or ulong or float or double or decimal =>
                new ParameterValue.Number(Convert.ToDouble(raw, CultureInfo.InvariantCulture)),
            string text when parameter?.Kind is ParameterKind.Number or ParameterKind.Flag && Number(text) is { } n =>
                new ParameterValue.Number(n),
            _ => new ParameterValue.Text(raw.ToString() ?? ""),
        };
    }

    // A script writes 56.5; a CSV exported on this machine holds its own separator, 56,5 here
    private static double? Number(string text) =>
        double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var n) ? n
        : double.TryParse(text, NumberStyles.Float, CultureInfo.CurrentCulture, out n) ? n
        : null;
}

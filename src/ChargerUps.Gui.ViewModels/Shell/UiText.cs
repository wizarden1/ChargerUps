using System.Globalization;
using ChargerUps.Shared.Device;

namespace ChargerUps.Gui.ViewModels.Shell;

/// <summary>How numbers look and are read in the window: invariant, and a comma is a decimal point too.</summary>
public static class UiText
{
    public static string Show(ParameterValue? value) =>
        value switch
        {
            ParameterValue.Number n => Show(n.Value),
            ParameterValue.Text t => t.Value,
            _ => "",
        };

    public static string Show(double value) => value.ToString("0.####", CultureInfo.InvariantCulture);

    public static string Show(double? value) => value is { } v ? Show(v) : "";

    public static string Number(double value, string format = "0.###") =>
        value.ToString(format, CultureInfo.InvariantCulture);

    public static double? ParseNumber(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        return double.TryParse(
            text.Trim().Replace(',', '.'),
            NumberStyles.Float,
            CultureInfo.InvariantCulture,
            out var v
        )
            ? v
            : null;
    }

    /// <summary>The log is one line per event: line breaks inside a message become separators.</summary>
    public static string OneLine(string text) =>
        string.Join(
            " · ",
            text.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        );
}

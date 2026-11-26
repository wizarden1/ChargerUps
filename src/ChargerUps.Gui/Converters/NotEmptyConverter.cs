using System.Globalization;
using System.Windows.Data;

namespace ChargerUps.Gui.Converters;

/// <summary>True for a non-empty string: an error text that should show.</summary>
public sealed class NotEmptyConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is string { Length: > 0 };

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

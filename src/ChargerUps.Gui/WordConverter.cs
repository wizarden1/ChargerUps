using System.Globalization;
using System.Windows.Data;
using ChargerUps.Shared.Text;

namespace ChargerUps.Gui;

internal sealed class WordConverter : IMultiValueConverter
{
    public static readonly WordConverter Instance = new();

    public object Convert(object[] values, Type targetType, object? parameter, CultureInfo culture)
    {
        var value = values.Length > 0 ? values[0]?.ToString() ?? "" : "";
        var id = $"{parameter}.{value}";
        return Lang.Current.Has(id) ? Lang.T(id) : value;
    }

    public object[] ConvertBack(object value, Type[] targetTypes, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

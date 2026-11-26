using System.Globalization;
using System.Windows.Data;
using System.Windows.Input;

namespace ChargerUps.Gui.Converters;

public sealed class BusyCursorConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is true ? Cursors.AppStarting : null;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using ChargerUps.Shared.Text;

namespace ChargerUps.Gui;

/// <summary>
/// A legend drawn by WPF beside or under the plots: one inside or on a plot's own edge would take a different width on
/// each plot and the two time axes would no longer line up.
/// </summary>
internal sealed class ChartLegend : StackPanel
{
    private const double Dimmed = 0.4;
    private readonly double _swatchHeight;

    private ChartLegend(Orientation orientation, double swatchHeight)
    {
        Orientation = orientation;
        _swatchHeight = swatchHeight;
    }

    /// <summary>An entry with a key was clicked: its key.</summary>
    public event EventHandler<string>? Toggled;

    /// <summary>A column of lines beside a plot.</summary>
    public static ChartLegend Beside() => new(Orientation.Vertical, 2) { Margin = new Thickness(8, 8, 4, 4) };

    /// <summary>A row of bands under the plots, starting where their data starts.</summary>
    public static ChartLegend Under(double left) =>
        new(Orientation.Horizontal, 10) { Margin = new Thickness(left, 0, 4, 4) };

    public void Show(IEnumerable<LegendItem> items)
    {
        Children.Clear();
        var gap = Orientation == Orientation.Vertical ? new Thickness(0, 1, 0, 1) : new Thickness(0, 0, 16, 0);
        foreach (var item in items)
        {
            var color = item.Color;
            var swatch = new Rectangle
            {
                Width = item.Upright ? 3 : 18,
                Height = item.Upright ? 12 : _swatchHeight,
                Fill = new SolidColorBrush(Color.FromArgb(color.A, color.R, color.G, color.B)),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(item.Upright ? 7 : 0, 0, item.Upright ? 14 : 6, 0),
            };
            var text = new TextBlock
            {
                Text = item.Text,
                TextDecorations = item.Off ? TextDecorations.Strikethrough : null,
            };
            var entry = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Margin = gap,
                Children = { swatch, text },
            };
            if (item.Key is { } key)
            {
                // Transparent, not null: the gaps between swatch and text take the click too
                entry.Background = Brushes.Transparent;
                entry.Cursor = Cursors.Hand;
                entry.ToolTip = Lang.T("chart.toggle-tip");
                entry.Opacity = item.Off ? Dimmed : 1;
                entry.MouseLeftButtonUp += (_, _) => Toggled?.Invoke(this, key);
            }
            Children.Add(entry);
        }
        Visibility = Children.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
    }
}

using System.Windows;
using System.Windows.Controls;

namespace ChargerUps.Gui.Views;

public partial class SettingsView : UserControl
{
    private const double MinCurveWidth = 400;

    // A width set by dragging the splitter holds until the window is resized
    private bool _dragged;

    public SettingsView()
    {
        InitializeComponent();
        Body.SizeChanged += (_, _) =>
        {
            _dragged = false;
            FitCurve();
        };
        Table.LayoutUpdated += (_, _) => FitCurve();
        Splitter.DragCompleted += (_, _) => _dragged = true;
    }

    // The curve takes what the table columns leave, but never less than a readable minimum
    private void FitCurve()
    {
        if (_dragged || Curve.Visibility != Visibility.Visible || Body.ActualWidth <= 0)
        {
            return;
        }

        var need = Table.Columns.Where(c => c.Visibility == Visibility.Visible).Sum(c => c.ActualWidth);
        var width = MinCurveWidth;
        if (need > 0)
        {
            width = Math.Max(
                MinCurveWidth,
                Body.ActualWidth - need - SystemParameters.VerticalScrollBarWidth - 4 - Splitter.ActualWidth
            );
        }

        if (Math.Abs(CurveColumn.ActualWidth - width) > 1)
        {
            CurveColumn.Width = new GridLength(width);
        }
    }
}

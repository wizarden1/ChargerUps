using System.ComponentModel;
using System.Windows;
using System.Windows.Media;
using ChargerUps.Gui.ViewModels.Curve;
using ChargerUps.Shared.Text;

namespace ChargerUps.Gui;

/// <summary>
/// Charge curve schematic beside the settings: the device curve solid, the profile dashed.
/// Everything is measured from the font, so it scales with the system font and DPI.
/// </summary>
public sealed class CurveView : FrameworkElement
{
    public static readonly DependencyProperty SnapshotProperty = DependencyProperty.Register(
        nameof(Snapshot),
        typeof(CurveSnapshot),
        typeof(CurveView),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender)
    );

    // Weak: the language outlives the view
    public CurveView() =>
        PropertyChangedEventManager.AddHandler(Lang.Current, (_, _) => InvalidateVisual(), nameof(Lang.Language));

    public CurveSnapshot? Snapshot
    {
        get => (CurveSnapshot?)GetValue(SnapshotProperty);
        set => SetValue(SnapshotProperty, value);
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        var dc = drawingContext;
        dc.DrawRectangle(SystemColors.WindowBrush, null, new Rect(0, 0, ActualWidth, ActualHeight));
        var text = new CurveText(this);
        var corner = new Point(text.LineHeight, text.LineHeight);
        if (Snapshot is not { } snap)
        {
            text.Draw(
                dc,
                Lang.T("curve.waiting"),
                corner,
                SystemColors.GrayTextBrush,
                maxWidth: ActualWidth - 2 * text.LineHeight
            );
            return;
        }
        var shapes = snap.Shapes().ToList();
        var volts = shapes.SelectMany(s => s.Voltage).Select(p => p.Y).ToList();
        var amps = shapes.SelectMany(s => s.Current).Select(p => p.Y).ToList();
        if (volts.Count == 0 && amps.Count == 0)
        {
            text.Draw(dc, Lang.T("curve.no-values"), corner, SystemColors.GrayTextBrush);
            return;
        }
        if (CurvePlot.Fit(new Size(ActualWidth, ActualHeight), text.LineHeight, volts, amps) is { } plot)
        {
            new CurveDrawing(dc, text, plot, snap).Draw(shapes, volts.Count > 0, amps.Count > 0);
        }
    }
}

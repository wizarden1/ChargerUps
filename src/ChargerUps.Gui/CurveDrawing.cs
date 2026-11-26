using System.Windows;
using System.Windows.Media;
using ChargerUps.Gui.ViewModels.Curve;
using ChargerUps.Shared.Catalog;
using ChargerUps.Shared.Text;

namespace ChargerUps.Gui;

/// <summary>One picture of the charge curve on a fitted plot: frame, stages, scales, lines, values, legend.</summary>
internal sealed class CurveDrawing(DrawingContext dc, CurveText text, CurvePlot plot, CurveSnapshot snap)
{
    private static readonly Brush VoltBrush = Frozen(new SolidColorBrush(Color.FromRgb(31, 102, 175)));
    private static readonly Brush AmpBrush = Frozen(new SolidColorBrush(Color.FromRgb(214, 110, 20)));

    // Where on the time axis each value is written
    private static readonly (ChargerRole Role, string Prefix, string Unit, double X)[] Labels =
    [
        (ChargerRole.BoostVoltage, "curve.cv", "V", 1.05),
        (ChargerRole.FloatVoltage, "curve.fv", "V", 2.15),
        (ChargerRole.ChargeCurrent, "curve.current", "A", 0.05),
        (ChargerRole.TaperCurrent, "curve.taper", "A", 1.45),
    ];

    private readonly double _line = text.LineHeight;
    private readonly Brush _grey = SystemColors.GrayTextBrush;

    // System colours are read on each picture, so a theme change shows at the next render
    private readonly Pen _framePen = Frozen(new Pen(SystemColors.ControlDarkDarkBrush, 1));
    private readonly Pen _gridPen = Frozen(new Pen(SystemColors.ControlDarkBrush, 1) { DashStyle = DashStyles.Dot });

    public void Draw(IReadOnlyList<CurveShape> shapes, bool hasVolts, bool hasAmps)
    {
        dc.DrawRectangle(null, _framePen, plot.Area);
        DrawStages();
        DrawScales(hasVolts, hasAmps);
        DrawCurves(shapes);
        DrawValues();
        DrawLegend();
    }

    // Name and timeout above each third; a narrow panel keeps only "CV" instead of cutting mid-word
    private void DrawStages()
    {
        var top = plot.Area.Top;
        var stages = CurveSnapshot.Stages;
        for (var s = 0; s < stages.Count; s++)
        {
            var (x0, x1) = (plot.X(s), plot.X(s + 1));
            if (s > 0)
            {
                dc.DrawLine(_gridPen, new Point(x0, top), new Point(x0, plot.Area.Bottom));
            }
            var name = stages[s];
            if (text.Width(name) > x1 - x0)
            {
                name = name.Split(" — ")[0];
            }
            text.Centered(dc, name, x0, x1, top - _line * 2.6, SystemColors.WindowTextBrush);
            var timeout = CurveSnapshot.StageTimeouts[s];
            if (snap.Has(timeout))
            {
                text.Centered(
                    dc,
                    Lang.T("curve.timeout", ("value", snap.Pair(timeout, Lang.T("curve.minutes")))),
                    x0,
                    x1,
                    top - _line * 1.4,
                    _grey,
                    small: true
                );
            }
        }
    }

    // Volts on the left, amps on the right
    private void DrawScales(bool hasVolts, bool hasAmps)
    {
        var (left, right, top) = (plot.Area.Left, plot.Area.Right, plot.Area.Top);
        foreach (var v in hasVolts ? plot.Volts.Ticks() : [])
        {
            text.Draw(
                dc,
                CurveSnapshot.Number(v),
                new Point(left - _line * 0.3, plot.YVolts(v) - _line / 2),
                VoltBrush,
                small: true,
                alignRight: true
            );
        }
        foreach (var i in hasAmps ? plot.Amps.Ticks() : [])
        {
            text.Draw(
                dc,
                CurveSnapshot.Number(i),
                new Point(right + _line * 0.3, plot.YAmps(i) - _line / 2),
                AmpBrush,
                small: true
            );
        }
        text.Draw(dc, "V", new Point(left - _line * 1.4, top - _line * 1.4), VoltBrush);
        text.Draw(dc, "A", new Point(right + _line * 0.4, top - _line * 1.4), AmpBrush);
    }

    // The device curve solid, the edits dashed on top
    private void DrawCurves(IReadOnlyList<CurveShape> shapes)
    {
        for (var n = 0; n < shapes.Count; n++)
        {
            DrawLine(shapes[n].Voltage, plot.YVolts, VoltBrush, dashed: n > 0);
            DrawLine(shapes[n].Current, plot.YAmps, AmpBrush, dashed: n > 0);
        }
    }

    // Values at the points they set: voltages above the higher line, currents below the lower one
    private void DrawValues()
    {
        foreach (var (role, prefix, unit, x) in Labels)
        {
            if (snap.Span(role) is not { } span)
            {
                continue;
            }
            var label = $"{Lang.T(prefix)} {snap.Pair(role, unit)}";
            var at =
                unit == "V"
                    ? new Point(plot.X(x), plot.YVolts(span.Max) - _line * 1.3)
                    : new Point(plot.X(x), plot.YAmps(span.Min) + _line * 0.2);
            text.Draw(dc, label, at, unit == "V" ? VoltBrush : AmpBrush);
        }
    }

    // The legend and the caveats that change how to read the picture
    private void DrawLegend()
    {
        var (left, bottom, width) = (plot.Area.Left, plot.Area.Bottom, plot.Area.Width);
        var legend = Lang.T(snap.New is null ? "curve.legend" : "curve.legend-profile");
        var top = bottom + _line * 0.3;
        // The note goes under the legend however many lines the legend wrapped into
        top += text.Draw(dc, legend, new Point(left, top), _grey, small: true, maxWidth: width);
        if (snap.PresetOverrides)
        {
            var note = Lang.T("curve.preset-note", ("preset", snap.Preset));
            text.Draw(dc, note, new Point(left, top + _line * 0.2), Brushes.Firebrick, small: true, maxWidth: width);
        }
    }

    private void DrawLine(IReadOnlyList<CurvePoint> points, Func<double, double> y, Brush brush, bool dashed)
    {
        if (points.Count < 2)
        {
            return;
        }
        var geometry = new StreamGeometry();
        using (var g = geometry.Open())
        {
            g.BeginFigure(new Point(plot.X(points[0].X), y(points[0].Y)), false, false);
            g.PolyLineTo([.. points.Skip(1).Select(p => new Point(plot.X(p.X), y(p.Y)))], true, true);
        }
        geometry.Freeze();
        var pen = new Pen(brush, 2) { LineJoin = PenLineJoin.Round };
        if (dashed)
        {
            pen.DashStyle = DashStyles.Dash;
        }
        pen.Freeze();
        dc.DrawGeometry(null, pen, geometry);
    }

    private static T Frozen<T>(T f)
        where T : Freezable
    {
        f.Freeze();
        return f;
    }
}

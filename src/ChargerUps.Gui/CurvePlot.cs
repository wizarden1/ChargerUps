using System.Windows;
using ChargerUps.Gui.ViewModels.Curve;

namespace ChargerUps.Gui;

/// <summary>Where the plot sits in the element and how values map onto it: time in stage thirds, volts on the left, amps on the right.</summary>
internal sealed class CurvePlot
{
    private const double StageCount = 3;
    private const double MinSide = 60;

    // Margins in text lines: axis text on both sides, stage names and timeouts above, legend and note below
    private const double SideMargin = 3.2;
    private const double TopMargin = 3.4;
    private const double BottomMargin = 3.6;

    // Room around the voltages, so a flat line does not lie on the frame
    private const double VoltPadShare = 0.08;
    private const double MinVoltPad = 0.3;
    private const double AmpHeadroom = 1.1;
    private const double MinAmpTop = 0.1;

    private CurvePlot(Rect area, CurveAxis volts, CurveAxis amps)
    {
        Area = area;
        Volts = volts;
        Amps = amps;
    }

    public Rect Area { get; }
    public CurveAxis Volts { get; }
    public CurveAxis Amps { get; }

    /// <summary>Null when the element is too small for a readable picture.</summary>
    public static CurvePlot? Fit(Size size, double lineHeight, IReadOnlyList<double> volts, IReadOnlyList<double> amps)
    {
        var (left, right) = (lineHeight * SideMargin, size.Width - lineHeight * SideMargin);
        var (top, bottom) = (lineHeight * TopMargin, size.Height - lineHeight * BottomMargin);
        if (right - left < MinSide || bottom - top < MinSide)
        {
            return null;
        }
        return new CurvePlot(new Rect(left, top, right - left, bottom - top), VoltAxis(volts), AmpAxis(amps));
    }

    public double X(double stage) => Area.Left + Area.Width * stage / StageCount;

    public double YVolts(double volts) => Area.Bottom - Area.Height * (volts - Volts.Min) / (Volts.Max - Volts.Min);

    public double YAmps(double amps) => Area.Bottom - Area.Height * amps / Amps.Max;

    private static CurveAxis VoltAxis(IReadOnlyList<double> volts)
    {
        if (volts.Count == 0)
        {
            return CurveAxis.For(0, 1);
        }
        var (low, high) = (volts.Min(), volts.Max());
        var pad = Math.Max((high - low) * VoltPadShare, MinVoltPad);
        return CurveAxis.For(low - pad, high + pad);
    }

    private static CurveAxis AmpAxis(IReadOnlyList<double> amps) =>
        amps.Count > 0 ? CurveAxis.For(0, Math.Max(amps.Max() * AmpHeadroom, MinAmpTop)) : CurveAxis.For(0, 1);
}

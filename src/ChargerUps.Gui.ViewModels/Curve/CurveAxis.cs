namespace ChargerUps.Gui.ViewModels.Curve;

/// <summary>Round steps (1, 2, 2.5, 5 × 10ⁿ), so the scale reads like a meter, not like 56.63.</summary>
public sealed record CurveAxis(double Min, double Max, double Step)
{
    public static CurveAxis For(double min, double max, int ticks = 4)
    {
        if (max <= min)
        {
            max = min + 1;
        }

        var raw = (max - min) / ticks;
        var magnitude = Math.Pow(10, Math.Floor(Math.Log10(raw)));
        var step = new[] { 1, 2, 2.5, 5, 10 }.Select(m => m * magnitude).First(s => s >= raw * 0.999);
        return new CurveAxis(Math.Floor(min / step) * step, Math.Ceiling(max / step) * step, step);
    }

    public IEnumerable<double> Ticks()
    {
        for (var v = Min; v <= Max + Step / 1000; v += Step)
        {
            yield return v;
        }
    }
}

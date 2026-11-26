namespace ChargerUps.Gui.ViewModels.Monitor;

/// <summary>One line of the monitoring chart. The chart control draws straight from the lists, so they are only appended to.</summary>
public sealed class ChartSeries(string name, string label, string unit)
{
    public string Name { get; } = name;
    public string Label { get; internal set; } = label;
    public string Unit { get; } = unit;

    /// <summary>Sample times as OLE dates, the x a clock axis takes.</summary>
    public List<double> Xs { get; } = [];
    public List<double> Ys { get; } = [];

    internal void Append(double x, double y)
    {
        Xs.Add(x);
        Ys.Add(y);
        if (Xs.Count > MonitorChart.MaxPoints)
        {
            Xs.RemoveAt(0);
            Ys.RemoveAt(0);
        }
    }
}

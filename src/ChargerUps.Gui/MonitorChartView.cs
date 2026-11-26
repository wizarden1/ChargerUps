using System.ComponentModel;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using ChargerUps.Gui.ViewModels.Monitor;
using ChargerUps.Shared.Catalog;
using ChargerUps.Shared.Text;
using ScottPlot;
using ScottPlot.TickGenerators;
using ScottPlot.WPF;

namespace ChargerUps.Gui;

/// <summary>
/// The monitoring chart: the two most used units share the upper plot (left and right axis), the rest go below on the
/// same clock; the charge stage shades the background and dashed lines mark where the mains went and came back.
/// A click on a line's legend entry hides or shows it. It follows the newest samples until the user zooms or pans.
/// </summary>
internal sealed class MonitorChartView : Grid
{
    private const double Pad = 0.05;
    private static readonly TimeSpan MinSpan = TimeSpan.FromSeconds(10);
    private const string Font = "Segoe UI";

    // The same frame on both plots, so their time axes line up: room for ticks and the unit on either side
    private static readonly PixelPadding Frame = new(70, 70, 30, 8);

    private static readonly Dictionary<ChargeStage, Color> StageColors = new()
    {
        [ChargeStage.Cc] = Color.FromHex("#F4B183").WithAlpha(0.35),
        [ChargeStage.Cv] = Color.FromHex("#9DC3E6").WithAlpha(0.35),
        [ChargeStage.Float] = Color.FromHex("#A9D18E").WithAlpha(0.35),
        [ChargeStage.Discharge] = Color.FromHex("#FF9999").WithAlpha(0.35),
    };
    private static readonly Color MainsLostColor = Color.FromHex("#B00020");
    private static readonly Color MainsBackColor = Color.FromHex("#1B7F3A");

    private readonly WpfPlot _upper = new();
    private readonly WpfPlot _lower = new();
    private readonly ChartLegend _upperLegend = ChartLegend.Beside();
    private readonly ChartLegend _lowerLegend = ChartLegend.Beside();

    // Under both plots: the bands cover both, and a column beside one plot runs out of room on a short chart
    private readonly ChartLegend _stageLegend = ChartLegend.Under(Frame.Left);
    private readonly List<(WpfPlot Control, IYAxis Axis, List<ChartSeries> Series)> _axes = [];
    private readonly List<(WpfPlot Control, IAxis Axis)> _extraAxes = [];
    private readonly List<(WpfPlot Control, IPlottable Span)> _spans = [];
    private readonly Dictionary<string, ScottPlot.Plottables.Scatter> _lines = new(StringComparer.OrdinalIgnoreCase);

    // Hidden by the user, by name: kept across new value sets, so a line ticked again comes back hidden
    private readonly HashSet<string> _hidden = new(StringComparer.OrdinalIgnoreCase);
    private MonitorViewModel? _monitor;

    public MonitorChartView()
    {
        RowDefinitions.Add(new RowDefinition { Height = new GridLength(2, GridUnitType.Star) });
        RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        ColumnDefinitions.Add(new ColumnDefinition());
        ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        SetRow(_lower, 1);
        SetColumn(_upperLegend, 1);
        SetRow(_lowerLegend, 1);
        SetColumn(_lowerLegend, 1);
        SetRow(_stageLegend, 2);
        SetColumnSpan(_stageLegend, 2);
        Children.Add(_upper);
        Children.Add(_lower);
        Children.Add(_upperLegend);
        Children.Add(_lowerLegend);
        Children.Add(_stageLegend);
        foreach (var control in Controls)
        {
            Prepare(control);
        }
        _upperLegend.Toggled += (_, name) => Toggle(name);
        _lowerLegend.Toggled += (_, name) => Toggle(name);
        _upper.Plot.Axes.Link(_lower, x: true, y: false);
        _lower.Plot.Axes.Link(_upper, x: true, y: false);
        Rebuild();
    }

    private WpfPlot[] Controls => [_upper, _lower];

    public bool IsHidden(string name) => _hidden.Contains(name);

    /// <summary>A line hidden or shown again; the axes fit only what is shown.</summary>
    public void Toggle(string name)
    {
        if (!_hidden.Remove(name))
        {
            _hidden.Add(name);
        }
        if (_lines.TryGetValue(name, out var line))
        {
            line.IsVisible = !_hidden.Contains(name);
        }
        ShowLegends();
        Redraw();
    }

    public void Attach(MonitorViewModel? monitor)
    {
        if (_monitor is not null)
        {
            _monitor.Chart.Reset -= OnReset;
            _monitor.Chart.Added -= OnAdded;
            _monitor.PropertyChanged -= OnMonitorChanged;
        }
        _monitor = monitor;
        if (_monitor is not null)
        {
            _monitor.Chart.Reset += OnReset;
            _monitor.Chart.Added += OnAdded;
            _monitor.PropertyChanged += OnMonitorChanged;
        }
        Rebuild();
    }

    // Following ends with the first wheel turn or drag; a double click brings it back
    private void Prepare(WpfPlot control)
    {
        control.Plot.Font.Set(Font);
        control.Plot.Layout.Fixed(Frame);
        if (control.Plot.Axes.DateTimeTicksBottom().TickGenerator is DateTimeAutomatic ticks)
        {
            ticks.LabelFormatter = Clock;
        }
        control.UserInputProcessor.DoubleLeftClickBenchmark(false);
        control.PreviewMouseWheel += (_, _) => StopFollowing();
        control.PreviewMouseMove += (_, e) =>
        {
            if (e.LeftButton == MouseButtonState.Pressed || e.RightButton == MouseButtonState.Pressed)
            {
                StopFollowing();
            }
        };
        control.MouseDoubleClick += (_, _) =>
        {
            if (_monitor is not null)
            {
                _monitor.FollowChart = true;
            }
        };
    }

    // Samples are seconds apart and a run rarely crosses midnight: the date is noise
    private static string Clock(DateTime time) =>
        time.ToString(time.Second == 0 ? "HH:mm" : "HH:mm:ss", CultureInfo.InvariantCulture);

    private void StopFollowing()
    {
        if (_monitor is { FollowChart: true })
        {
            _monitor.FollowChart = false;
        }
    }

    private void OnReset(object? sender, EventArgs e) => OnUiThread(Rebuild);

    private void OnAdded(object? sender, EventArgs e) =>
        OnUiThread(() =>
        {
            DrawStages();
            Redraw();
        });

    private void OnMonitorChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(MonitorViewModel.FollowChart) or nameof(MonitorViewModel.ChartSpan))
        {
            OnUiThread(Redraw);
        }
    }

    private void OnUiThread(Action action)
    {
        if (Dispatcher.CheckAccess())
        {
            action();
        }
        else
        {
            Dispatcher.BeginInvoke(action);
        }
    }

    // Lines grouped by unit: the first two units on the upper plot, the next two below, any more on extra right axes
    private void Rebuild()
    {
        _axes.Clear();
        _spans.Clear();
        _lines.Clear();
        foreach (var (control, axis) in _extraAxes)
        {
            control.Plot.Remove(axis);
        }
        _extraAxes.Clear();
        foreach (var control in Controls)
        {
            control.Plot.Clear();
            control.Plot.Axes.Left.Label.Text = "";
            control.Plot.Axes.Right.Label.Text = "";
        }
        var chart = _monitor?.Chart;
        var units = chart?.Units ?? [];
        for (var i = 0; i < units.Count; i++)
        {
            var control = i < 2 ? _upper : _lower;
            var axis = Axis(control, i);
            axis.Label.Text = units[i];
            var series = chart!.Series.Where(s => s.Unit == units[i]).ToList();
            foreach (var s in series)
            {
                var line = control.Plot.Add.ScatterLine(s.Xs, s.Ys);
                line.LineWidth = 1.5f;
                line.Axes.YAxis = axis;
                line.IsVisible = !_hidden.Contains(s.Name);
                _lines[s.Name] = line;
            }
            _axes.Add((control, axis, series));
        }
        ShowLegends();
        _lower.Visibility = _lowerLegend.Visibility = units.Count > 2 ? Visibility.Visible : Visibility.Collapsed;
        DrawStages();
        Redraw();
    }

    private IYAxis Axis(WpfPlot control, int unit)
    {
        if (unit < 4)
        {
            return unit % 2 == 0 ? control.Plot.Axes.Left : control.Plot.Axes.Right;
        }
        var extra = control.Plot.Axes.AddRightAxis();
        _extraAxes.Add((control, extra));
        return extra;
    }

    private void ShowLegends()
    {
        foreach (var (control, legend) in new[] { (_upper, _upperLegend), (_lower, _lowerLegend) })
        {
            legend.Show(
                _axes
                    .Where(a => a.Control == control)
                    .SelectMany(a => a.Series)
                    .Select(s => new LegendItem(
                        _lines[s.Name].Color,
                        $"{s.Label}, {s.Unit}",
                        s.Name,
                        _hidden.Contains(s.Name)
                    ))
            );
        }
    }

    // Stages behind the lines on both plots, outage marks over them; the row under the plots names what is seen
    private void DrawStages()
    {
        foreach (var (control, span) in _spans)
        {
            control.Plot.Remove(span);
        }
        _spans.Clear();
        var stages = _monitor?.Chart.Stages ?? [];
        foreach (var stage in stages)
        {
            foreach (var control in Controls)
            {
                var span = control.Plot.Add.HorizontalSpan(stage.Start, stage.End, StageColors[stage.Stage]);
                span.LineWidth = 0;
                control.Plot.MoveToBack(span);
                _spans.Add((control, span));
            }
        }
        var outages = _monitor?.Chart.Outages ?? [];
        foreach (var outage in outages)
        {
            Mark(outage.Start, MainsLostColor);
            if (outage.End is { } end)
            {
                Mark(end, MainsBackColor);
            }
        }
        List<LegendItem> items =
        [
            .. stages
                .Select(s => s.Stage)
                .Distinct()
                .Order()
                .Select(s => new LegendItem(StageColors[s], MonitorChart.StageText(s))),
        ];
        if (outages.Count > 0)
        {
            items.Add(new LegendItem(MainsLostColor, Lang.T("chart.mains-lost"), Upright: true));
        }
        if (outages.Any(o => o.End is not null))
        {
            items.Add(new LegendItem(MainsBackColor, Lang.T("chart.mains-back"), Upright: true));
        }
        _stageLegend.Show(items);
    }

    private void Mark(double x, Color color)
    {
        foreach (var control in Controls)
        {
            var line = control.Plot.Add.VerticalLine(x, 2, color, LinePattern.Dashed);
            _spans.Add((control, line));
        }
    }

    private void Redraw()
    {
        if (_monitor is { FollowChart: true })
        {
            Follow(_monitor);
        }
        foreach (var control in Controls)
        {
            control.Refresh();
        }
    }

    // The chosen stretch: a new run fills it from the left, then it moves with the newest sample.
    // Each axis fits what is visible on it.
    private void Follow(MonitorViewModel monitor)
    {
        var drawn = monitor.Chart.Series.Where(s => s.Xs.Count > 0).ToList();
        if (drawn.Count == 0)
        {
            return;
        }
        var oldest = drawn.Min(s => s.Xs[0]);
        var last = drawn.Max(s => s.Xs[^1]);
        var span = Math.Max(
            monitor.ChartSpan > TimeSpan.Zero ? monitor.ChartSpan.TotalDays : last - oldest,
            MinSpan.TotalDays
        );
        var first = Math.Max(oldest, last - span);
        foreach (var control in Controls)
        {
            control.Plot.Axes.SetLimitsX(first, first + span);
        }
        foreach (var (control, axis, series) in _axes)
        {
            if (Visible([.. series.Where(s => !_hidden.Contains(s.Name))], first, last) is { } range)
            {
                control.Plot.Axes.SetLimitsY(range.Min, range.Max, axis);
            }
        }
    }

    private static (double Min, double Max)? Visible(List<ChartSeries> series, double first, double last)
    {
        var ys = series.SelectMany(s => s.Xs.Select((x, i) => (x, y: s.Ys[i]))).Where(p => p.x >= first && p.x <= last);
        var (min, max, any) = (double.MaxValue, double.MinValue, false);
        foreach (var (_, y) in ys)
        {
            (min, max, any) = (Math.Min(min, y), Math.Max(max, y), true);
        }
        if (!any)
        {
            return null;
        }
        var room = max > min ? (max - min) * Pad : Math.Max(Math.Abs(max) * Pad, 0.1);
        return (min - room, max + room);
    }
}

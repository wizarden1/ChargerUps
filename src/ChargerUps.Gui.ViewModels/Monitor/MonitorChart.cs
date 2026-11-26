using ChargerUps.Shared.Catalog;
using ChargerUps.Shared.Text;

namespace ChargerUps.Gui.ViewModels.Monitor;

/// <summary>
/// The monitoring chart as data: a line per numeric value, an axis per unit, the charge stage over time and the stretches
/// without mains.
/// The window decides how to draw it; this decides what there is to draw.
/// </summary>
public sealed class MonitorChart
{
    // A day of samples every 2 s; older points fall off the front
    public const int MaxPoints = 43_200;

    private readonly List<ChartSeries> _series = [];
    private readonly List<StageSpan> _stages = [];
    private readonly List<OutageSpan> _outages = [];
    private double? _lastX;
    private ChargeStage? _lastStage;

    public IReadOnlyList<ChartSeries> Series => _series;
    public IReadOnlyList<StageSpan> Stages => _stages;
    public IReadOnlyList<OutageSpan> Outages => _outages;

    /// <summary>Units by how many lines use them, then by first use: the first two share the upper chart.</summary>
    public IReadOnlyList<string> Units =>
        [
            .. _series
                .Select((s, i) => (s.Unit, Index: i))
                .GroupBy(x => x.Unit)
                .OrderByDescending(g => g.Count())
                .ThenBy(g => g.Min(x => x.Index))
                .Select(g => g.Key),
        ];

    /// <summary>The lines changed: a new set of values, new labels, or nothing at all.</summary>
    public event EventHandler? Reset;

    /// <summary>A sample went onto the lines already there.</summary>
    public event EventHandler? Added;

    public static string StageText(ChargeStage stage) =>
        stage switch
        {
            ChargeStage.Cc => Lang.T("stage.cc"),
            ChargeStage.Cv => Lang.T("stage.cv"),
            ChargeStage.Float => Lang.T("stage.float"),
            _ => Lang.T("stage.discharge"),
        };

    internal void Start(IEnumerable<ChartSeries> series)
    {
        _series.Clear();
        _series.AddRange(series);
        _stages.Clear();
        _outages.Clear();
        _lastX = null;
        _lastStage = null;
        Reset?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Another set of values: lines already drawn carry on, new ones start empty, the rest go; stages and outages stay.</summary>
    internal void Keep(IEnumerable<ChartSeries> wanted)
    {
        var drawn = _series.ToDictionary(s => s.Name, StringComparer.OrdinalIgnoreCase);
        var next = wanted.Select(s => drawn.GetValueOrDefault(s.Name) ?? s).ToList();
        _series.Clear();
        _series.AddRange(next);
        Reset?.Invoke(this, EventArgs.Empty);
    }

    internal void Relabel(Func<string, string> labelOf)
    {
        foreach (var s in _series)
        {
            s.Label = labelOf(s.Name);
        }
        Reset?.Invoke(this, EventArgs.Empty);
    }

    /// <param name="mainsLost">Null when the sample does not say: an outage open so far stays open.</param>
    internal void Add(
        DateTime time,
        IReadOnlyDictionary<string, double> values,
        ChargeStage? stage,
        bool? mainsLost = null
    )
    {
        var x = time.ToOADate();
        foreach (var s in _series)
        {
            if (values.TryGetValue(s.Name, out var y))
            {
                s.Append(x, y);
            }
        }
        Hold(x);
        Mark(x, mainsLost);
        _lastX = x;
        _lastStage = stage;
        // Stages and outages older than every line fall off with them
        var drawn = _series.Where(s => s.Xs.Count > 0).ToList();
        if (drawn.Count > 0)
        {
            var first = drawn.Min(s => s.Xs[0]);
            _stages.RemoveAll(s => s.End < first);
            _outages.RemoveAll(o => o.End < first);
        }
        Added?.Invoke(this, EventArgs.Empty);
    }

    private void Mark(double x, bool? mainsLost)
    {
        var open = _outages.Count > 0 && _outages[^1].End is null;
        if (mainsLost == true && !open)
        {
            _outages.Add(new OutageSpan(x, null));
        }
        else if (mainsLost == false && open)
        {
            _outages[^1] = _outages[^1] with { End = x };
        }
    }

    // What the flags said at the last sample holds until this one
    private void Hold(double x)
    {
        if (_lastX is not { } from || _lastStage is not { } held)
        {
            return;
        }
        if (_stages.Count > 0 && _stages[^1].Stage == held && _stages[^1].End == from)
        {
            _stages[^1] = _stages[^1] with { End = x };
        }
        else
        {
            _stages.Add(new StageSpan(held, from, x));
        }
    }
}

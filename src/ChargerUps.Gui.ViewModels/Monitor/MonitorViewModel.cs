using System.Collections.ObjectModel;
using ChargerUps.Core.Monitor;
using ChargerUps.Gui.ViewModels.Shell;
using ChargerUps.Shared.Catalog;
using ChargerUps.Shared.Device;
using ChargerUps.Shared.Errors;
using ChargerUps.Shared.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using static ChargerUps.Shared.Text.Lang;

namespace ChargerUps.Gui.ViewModels.Monitor;

/// <summary>«Monitoring»: pick values in the tree, sample them on a timer into a chart and a table, optionally into CSV.</summary>
public sealed partial class MonitorViewModel : ObservableObject, IDisposable
{
    public const int MaxRows = 500;
    internal const string TimeColumn = "Time";
    private const int MinInterval = 1;
    private const int MaxInterval = 3600;

    private readonly MainViewModel _shell;

    // A sample in flight when another device is loaded belongs to the old one and is dropped
    private int _version;
    private IReadOnlyList<string> _csvNames = [];
    private bool _loading;
    private CancellationTokenSource? _cts;
    private Dictionary<string, MonitorItem> _items = new(StringComparer.OrdinalIgnoreCase);

    public ObservableCollection<MonitorSection> Sections { get; } = [];
    public ObservableCollection<MonitorRow> Rows { get; } = [];
    public MonitorChart Chart { get; } = new();

    public const string WholeRun = "all";

    public IReadOnlyList<string> ChartWindows { get; } = ["5m", "15m", "1h", WholeRun];

    /// <summary>How far back the chart looks while it follows the newest samples.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ChartSpan))]
    private string _chartWindow = "15m";

    /// <summary>Zero: everything kept.</summary>
    public TimeSpan ChartSpan =>
        ChartWindow switch
        {
            "5m" => TimeSpan.FromMinutes(5),
            "15m" => TimeSpan.FromMinutes(15),
            "1h" => TimeSpan.FromHours(1),
            _ => TimeSpan.Zero,
        };

    /// <summary>«follow»: the chart moves with the newest samples; zooming or panning by hand turns it off.</summary>
    [ObservableProperty]
    private bool _followChart = true;

    /// <summary>The running sample loop, so a script can wait for it to end.</summary>
    public Task Loop { get; private set; } = Task.CompletedTask;

    [ObservableProperty]
    private IReadOnlyList<MonitorColumn> _columns = [];

    [ObservableProperty]
    private int _interval = 2;

    [ObservableProperty]
    private bool _writeCsv;

    /// <summary>«ride out link loss»: a lost link pauses sampling instead of stopping it.</summary>
    [ObservableProperty]
    private bool _waitForLink;

    [ObservableProperty]
    private string? _csvPath;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(WatchText))]
    private bool _isRunning;

    public string WatchText => T(IsRunning ? "monitor.stop" : "monitor.start");

    public IReadOnlyList<string> CheckedNames =>
        [.. Sections.SelectMany(s => s.Items).Where(i => i.IsChecked).Select(i => i.Name)];

    public MonitorViewModel(MainViewModel shell) => _shell = shell;

    internal static string SectionLabel(DeviceCatalog catalog, string? id) =>
        id is null ? T("monitor.other") : catalog.Sections.FirstOrDefault(s => s.Id == id)?.Label ?? id;

    /// <summary>Builds the tree for the connected device, the driver's suggested values ticked.</summary>
    internal void Load()
    {
        var catalog = (_shell.Session ?? throw MainViewModel.NotConnected()).Catalog;
        var items = catalog.MonitorItems().ToList();
        _items = items.ToDictionary(i => i.Name, StringComparer.OrdinalIgnoreCase);
        _loading = true;
        Sections.Clear();
        // Sections in the driver's order, then any a value names that the driver did not list
        var ids = catalog.Sections.Select(s => (string?)s.Id).Concat(items.Select(i => i.Section)).Distinct();
        foreach (var id in ids)
        {
            var inSection = items.Where(i => i.Section == id).ToList();
            if (inSection.Count == 0)
            {
                continue;
            }

            var section = new MonitorSection(this, id ?? "", SectionLabel(catalog, id));
            foreach (var i in inSection)
            {
                section.Items.Add(new MonitorNode(section, i) { IsChecked = i.Default });
            }

            Sections.Add(section);
        }
        _loading = false;
        _version++;
        Rows.Clear();
        Chart.Start([]);
        CsvPath = null;
        Reshape();
    }

    internal void Relabel()
    {
        var catalog = (_shell.Session ?? throw MainViewModel.NotConnected()).Catalog;
        _items = catalog.MonitorItems().ToDictionary(i => i.Name, StringComparer.OrdinalIgnoreCase);
        foreach (var s in Sections)
        {
            s.Label = SectionLabel(catalog, s.Id.Length == 0 ? null : s.Id);
            foreach (var n in s.Items)
            {
                if (!_items.TryGetValue(n.Name, out var item))
                {
                    continue;
                }

                n.Item = item;
                n.Label = item.Label;
            }
        }
        if (Columns.Count > 0)
        {
            Columns = [.. Columns.Select(c => c with { Header = HeaderOf(c.Name) })];
        }
        Chart.Relabel(HeaderOf);
    }

    internal void Reword() => OnPropertyChanged(nameof(WatchText));

    internal void SelectionChanged()
    {
        if (!_loading)
        {
            Reshape();
        }
    }

    // Rows and lines already there stay: a ticked value gets its column and line from the next sample on,
    // an unticked one leaves the view
    private void Reshape()
    {
        var names = CheckedNames;
        Columns =
            names.Count == 0
                ? []
                :
                [
                    new MonitorColumn(TimeColumn, HeaderOf(TimeColumn)),
                    .. names.Select(n => new MonitorColumn(n, HeaderOf(n))),
                ];
        Chart.Keep(SeriesOf(names));
    }

    // Numbers only: flags and value names have no line, the stage band says what they mean
    private IEnumerable<ChartSeries> SeriesOf(IReadOnlyList<string> names) =>
        _shell.Session?.Catalog is { } catalog
            ? names
                .Select(n =>
                    catalog.Find(n) is { Kind: ParameterKind.Number } p
                        ? new ChartSeries(n, HeaderOf(n), p.Unit ?? "")
                        : null
                )
                .OfType<ChartSeries>()
            : Chart.Series.Where(s => names.Contains(s.Name, StringComparer.OrdinalIgnoreCase));

    private string HeaderOf(string name) =>
        name == TimeColumn ? T("monitor.time")
        : _items.TryGetValue(name, out var i) ? i.Label
        : name;

    [RelayCommand]
    private void ToggleWatch()
    {
        if (IsRunning)
        {
            Stop();
        }
        else
        {
            Start();
        }
    }

    public void Start()
    {
        if (_shell.Session is null || IsRunning)
        {
            return;
        }

        if (CheckedNames.Count == 0)
        {
            _shell.ShowError(T("tab.monitor"), T("monitor.nothing-ticked"));
            return;
        }
        if (_shell.LinkLost)
        {
            _shell.ShowError(T("tab.monitor"), T("monitor.no-link"));
            return;
        }
        _cts = new CancellationTokenSource();
        IsRunning = true;
        _shell.Log(T("status.monitoring", ("interval", Interval)));
        _shell.UpdateBusy();
        Loop = RunLoopAsync(_cts.Token);
    }

    public void Stop()
    {
        if (_cts is null)
        {
            return;
        }

        _cts.Cancel();
        _cts.Dispose();
        _cts = null;
        IsRunning = false;
        CsvPath = null;
        _shell.Log(T("log.monitoring-stopped"));
        _shell.UpdateBusy();
    }

    public void Dispose() => Stop();

    /// <summary>The window learnt the link is down: monitoring stops unless it was told to wait.</summary>
    internal void OnLinkLost()
    {
        if (IsRunning && !WaitForLink)
        {
            Stop();
        }
    }

    // One sample at a time: a slow line stretches the period instead of piling up requests
    private async Task RunLoopAsync(CancellationToken cancellationToken)
    {
        try
        {
            while (true)
            {
                if (!_shell.LinkLost)
                {
                    await SampleWhileLinkHoldsAsync(cancellationToken);
                }
                await Task.Delay(
                    TimeSpan.FromSeconds(Math.Clamp(Interval, MinInterval, MaxInterval)),
                    cancellationToken
                );
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { }
        catch (Exception e)
        {
            // Stop first, so no more failures stack up behind the dialog
            Stop();
            if (e is ChargerUpsException)
            {
                _shell.ShowError(T("tab.monitor"), e.Message);
            }
            else
            {
                _shell.ShowInternalError(T("tab.monitor"), e);
            }
        }
    }

    // A sample the device did not answer is the link's news: the window says it once and stops or pauses us
    private async Task SampleWhileLinkHoldsAsync(CancellationToken cancellationToken)
    {
        try
        {
            await SampleOnceAsync(cancellationToken);
        }
        catch (DeviceException) when (_shell.Session?.Device.Link == LinkState.Down) { }
    }

    public async Task SampleOnceAsync(CancellationToken cancellationToken = default)
    {
        var session = _shell.Session ?? throw MainViewModel.NotConnected();
        var names = CheckedNames;
        if (names.Count == 0)
        {
            throw new ChargerUpsException(new Phrase("monitor.nothing-ticked"));
        }

        var version = _version;
        var sample = await session.RunAsync((d, ct) => d.SampleAsync(names, ct), cancellationToken);
        if (version != _version || session != _shell.Session)
        {
            return;
        }

        Add(sample, session);
    }

    private void Add(MonitorSample sample, DeviceSession session)
    {
        var catalog = session.Catalog;
        var numbers = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        foreach (var (name, value) in sample.Values)
        {
            if (value is ParameterValue.Number n)
            {
                numbers[name] = n.Value;
            }
        }
        Chart.Add(sample.Time, numbers, StageOf(catalog, sample), MainsLostOf(catalog, sample));

        var cells = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            [TimeColumn] = MonitorCsv.TimeOf(sample),
        };
        foreach (var (name, value) in sample.Values)
        {
            cells[name] =
                _items.TryGetValue(name, out var item) && item.Kind == MonitorKind.Flags
                    ? FlagText(catalog, name, (value as ParameterValue.Text)?.Value)
                    : UiText.Show(value);
        }

        Rows.Insert(0, new MonitorRow(cells));
        while (Rows.Count > MaxRows)
        {
            Rows.RemoveAt(Rows.Count - 1);
        }

        if (WriteCsv)
        {
            AppendCsv(sample, session.Device.Model);
        }
    }

    // The map names the flag of each stage; a discharge outranks the curve stage it happens in
    internal static ChargeStage? StageOf(DeviceCatalog catalog, MonitorSample sample)
    {
        if (catalog.Curve?.Stages is not { Count: > 0 } stages)
        {
            return null;
        }
        var raised = Raised(sample);
        foreach (var stage in (ChargeStage[])[ChargeStage.Discharge, ChargeStage.Cc, ChargeStage.Cv, ChargeStage.Float])
        {
            if (stages.TryGetValue(stage, out var flag) && raised.Contains(flag))
            {
                return stage;
            }
        }
        return null;
    }

    // The map names the flag; a sample without its group says nothing either way
    internal static bool? MainsLostOf(DeviceCatalog catalog, MonitorSample sample)
    {
        if (catalog.MainsLost is not { } flag)
        {
            return null;
        }
        var group = flag.Split('.')[0];
        return sample.Values.Any(v => string.Equals(v.Key, group, StringComparison.OrdinalIgnoreCase))
            ? Raised(sample).Contains(flag)
            : null;
    }

    // Every raised flag as GROUP.FLAG
    private static HashSet<string> Raised(MonitorSample sample) =>
        sample
            .Values.Where(v => v.Value is ParameterValue.Text)
            .SelectMany(v =>
                v.Value.ToString().Split(',', StringSplitOptions.RemoveEmptyEntries).Select(id => $"{v.Key}.{id}")
            )
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

    // "FVM,DCM" -> readable flag names for the grid; the CSV keeps the ids
    internal static string FlagText(DeviceCatalog catalog, string group, string? ids) =>
        string.Join(
            ", ",
            (ids ?? "")
                .Split(',', StringSplitOptions.RemoveEmptyEntries)
                .Select(id => catalog.Find($"{group}.{id}")?.Label ?? id)
        );

    // A CSV cannot change its columns midway: a sample with another set of values starts a new file
    private void AppendCsv(MonitorSample sample, string model)
    {
        string[] names = [.. sample.Values.Select(v => v.Key)];
        if (CsvPath is not null && !names.SequenceEqual(_csvNames, StringComparer.OrdinalIgnoreCase))
        {
            _shell.Log(T("log.csv-new-set"));
            CsvPath = null;
        }
        var header = CsvPath is null;
        var path = CsvPath ?? MonitorCsv.NewFile(_shell.Paths.LogDir, model);
        if (header)
        {
            CsvPath = path;
            _csvNames = names;
            _shell.Log(T("log.csv", ("path", path)));
        }
        MonitorCsv.Append(path, sample, header);
    }
}

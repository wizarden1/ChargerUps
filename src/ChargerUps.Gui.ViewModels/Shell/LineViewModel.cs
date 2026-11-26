using System.ComponentModel;
using System.Globalization;
using ChargerUps.Shared.Device;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using static ChargerUps.Shared.Text.Lang;

namespace ChargerUps.Gui.ViewModels.Shell;

/// <summary>
/// The line square in the status bar: the percent of recent requests answered at the first try, coloured by level.
/// A click runs a test of single requests with no retry and shows it in a panel beside the square.
/// </summary>
public sealed partial class LineViewModel : ObservableObject
{
    // A sound RS485 line loses nothing: 100 is green, a lost request now and then is yellow, a steady loss red
    private const int FairFrom = 95;

    private readonly MainViewModel _shell;
    private ILineHealth? _health;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Level), nameof(QualityText))]
    private int? _quality;

    [ObservableProperty]
    private bool _isPanelOpen;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TestStatus))]
    private int _done;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TestStatus))]
    private bool _isTesting;

    [ObservableProperty]
    [NotifyPropertyChangedFor(
        nameof(HasResult),
        nameof(TestStatus),
        nameof(TestLost),
        nameof(TestTime),
        nameof(Verdict),
        nameof(VerdictLevel)
    )]
    private LineTestResult? _result;

    public LineViewModel(MainViewModel shell)
    {
        _shell = shell;
        _shell.PropertyChanged += OnShellChanged;
    }

    /// <summary>Grey while the link is lost: the last percent is about a device that does not answer now.</summary>
    public LineLevel Level => _shell.LinkLost ? LineLevel.None : LevelOf(Quality);

    public string QualityText => Quality is { } q && !_shell.LinkLost ? q.ToString(CultureInfo.InvariantCulture) : "—";

    /// <summary>What the number means; with a device whose line is not judged, that it is not.</summary>
    public string Tip =>
        _health is { } h ? T("line.tip", ("count", h.LineWindow))
        : _shell.IsConnected ? T("line.tip-none")
        : T("line.tip-idle");

    /// <summary>A test sends as many requests as the square covers, so afterwards the square shows just the test.</summary>
    public int Count => _health?.LineWindow ?? 0;

    public bool HasResult => Result is not null;

    public string TestStatus =>
        IsTesting ? T("line.progress", ("done", Done), ("count", Count))
        : Result is { } r ? T("line.answered", ("answered", r.Answered), ("count", r.Count), ("percent", r.Percent))
        : "";

    public string TestLost => Result is { } r ? T("line.lost", ("lost", r.Lost)) : "";

    public string TestTime =>
        Result switch
        {
            null => "",
            { Answered: 0 } => T("line.time-none"),
            var r => T("line.time", ("min", Ms(r.Fastest)), ("avg", Ms(r.Average)), ("max", Ms(r.Slowest))),
        };

    public LineLevel VerdictLevel => Result is { } r ? LevelOf(r.Percent) : LineLevel.None;

    public string Verdict =>
        VerdictLevel switch
        {
            LineLevel.None => "",
            LineLevel.Good => T("line.good"),
            LineLevel.Fair => T("line.fair"),
            _ => T("line.poor"),
        };

    public static LineLevel LevelOf(int? percent) =>
        percent switch
        {
            null => LineLevel.None,
            100 => LineLevel.Good,
            >= FairFrom => LineLevel.Fair,
            _ => LineLevel.Poor,
        };

    private bool CanTest => _health is not null && _shell.CanTalk;

    [RelayCommand(CanExecute = nameof(CanTest))]
    private Task Test() => _shell.RunAsync(T("op.line-test"), RunTestAsync);

    private async Task RunTestAsync()
    {
        var session = _shell.Session ?? throw MainViewModel.NotConnected();
        if (_health is not { } health)
        {
            return;
        }
        IsPanelOpen = true;
        Result = null;
        Done = 0;
        IsTesting = true;
        var times = new List<TimeSpan>();
        try
        {
            // One request per turn of the session: monitoring samples fit in between
            for (var i = 0; i < Count; i++)
            {
                var time = await session.RunAsync((_, ct) => health.ProbeLineAsync(ct));
                if (session != _shell.Session)
                {
                    return;
                }
                if (time is { } t)
                {
                    times.Add(t);
                }
                Done = i + 1;
            }
        }
        finally
        {
            IsTesting = false;
        }
        Result = new LineTestResult(Count, times);
        _shell.Log(T("log.line-test", ("result", TestStatus), ("time", TestTime)));
    }

    internal void Attach(IDevice device)
    {
        Detach();
        _health = device as ILineHealth;
        if (_health is { } h)
        {
            h.LineQualityChanged += OnQualityChanged;
            Quality = h.LineQuality;
        }
        OnPropertyChanged(nameof(Tip));
        TestCommand.NotifyCanExecuteChanged();
    }

    internal void Detach()
    {
        if (_health is { } h)
        {
            h.LineQualityChanged -= OnQualityChanged;
        }
        _health = null;
        Quality = null;
        Result = null;
        IsPanelOpen = false;
        OnPropertyChanged(nameof(Tip));
        TestCommand.NotifyCanExecuteChanged();
    }

    internal void Reword() => OnPropertyChanged(string.Empty);

    // The driver reports from the thread of the request; only the current device counts
    private void OnQualityChanged(object? sender, int? percent) =>
        _shell.OnUi(() =>
        {
            if (ReferenceEquals(sender, _health))
            {
                Quality = percent;
            }
        });

    private void OnShellChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.LinkLost))
        {
            OnPropertyChanged(nameof(Level));
            OnPropertyChanged(nameof(QualityText));
        }
        else if (e.PropertyName == nameof(MainViewModel.CanTalk))
        {
            TestCommand.NotifyCanExecuteChanged();
        }
        else if (e.PropertyName == nameof(MainViewModel.IsConnected))
        {
            OnPropertyChanged(nameof(Tip));
        }
    }

    private static string Ms(TimeSpan time) =>
        Math.Round(time.TotalMilliseconds).ToString(CultureInfo.InvariantCulture);
}

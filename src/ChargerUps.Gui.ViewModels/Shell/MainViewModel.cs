using System.Collections.ObjectModel;
using System.Text.Json;
using ChargerUps.Gui.ViewModels.Control;
using ChargerUps.Gui.ViewModels.Info;
using ChargerUps.Gui.ViewModels.Monitor;
using ChargerUps.Gui.ViewModels.Profile;
using ChargerUps.Gui.ViewModels.Settings;
using ChargerUps.ModbusMap.Driver;
using ChargerUps.Shared.Device;
using ChargerUps.Shared.Errors;
using ChargerUps.Shared.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.Extensions.Logging;
using static ChargerUps.Shared.Text.Lang;

namespace ChargerUps.Gui.ViewModels.Shell;

/// <summary>
/// The window as a whole: connection, log, status bar, busy state and error handling shared by the tabs.
/// Every user action runs through <see cref="RunAsync"/>, so a failure lands in the log and one dialog instead of killing the window:
/// an <see cref="ChargerUpsException"/> with its own text, anything else as an internal error with the stack in the log.
/// </summary>
public sealed partial class MainViewModel : ObservableObject
{
    // WPF hands out a new context object per dispatcher operation, so "on the UI thread" is a thread check, not a context check
    private readonly SynchronizationContext? _ui = SynchronizationContext.Current;
    private readonly int _uiThread = Environment.CurrentManagedThreadId;

    // Foreground operations, oldest first: the status bar shows the oldest, buttons lock while any runs
    private readonly List<string> _operations = [];
    private int _writes;
    private bool _showingError;

    public MainViewModel(IDialogs dialogs, AppPaths? paths = null, Func<IEnumerable<ComPort>>? listPorts = null)
    {
        Dialogs = dialogs;
        Paths = paths ?? AppPaths.Default;
        Logger = new UiLogger(this);
        Monitor = new MonitorViewModel(this);
        Settings = new SettingsViewModel(this);
        Profile = new ProfileViewModel(this);
        Write = new WriteViewModel(this);
        Control = new ControlViewModel(this);
        Info = new InfoViewModel(this);
        Line = new LineViewModel(this);
        Connection = new ConnectionViewModel(this, listPorts ?? ComPorts.List);
    }

    public IDialogs Dialogs { get; }
    public AppPaths Paths { get; }

    /// <summary>Driver warnings go to the window log.</summary>
    public ILogger Logger { get; }
    public MonitorViewModel Monitor { get; }
    public SettingsViewModel Settings { get; }
    public ProfileViewModel Profile { get; }
    public WriteViewModel Write { get; }
    public ControlViewModel Control { get; }
    public InfoViewModel Info { get; }
    public LineViewModel Line { get; }
    public ConnectionViewModel Connection { get; }
    public ObservableCollection<string> LogLines { get; } = [];

    /// <summary>Errors shown since start; scripted runs check it.</summary>
    public int Errors { get; private set; }

    /// <summary>Shown in the status bar when nothing runs, until the next action.</summary>
    public string? StatusNote { get; set; }

    [ObservableProperty]
    private DeviceSession? _session;

    [ObservableProperty]
    private bool _isBusy;

    [ObservableProperty]
    private string _operation = T("status.ready");

    /// <summary>Technical ids next to readable labels, for debugging.</summary>
    [ObservableProperty]
    private bool _techNames;

    /// <summary>The driver says the device stopped answering: the session stays, only exchanges with it are off.</summary>
    [ObservableProperty]
    private bool _linkLost;

    private string? _lastError;

    public bool IsConnected => Session is not null;
    public bool CanUseDevice => IsConnected && !IsBusy;

    /// <summary>Reading from and writing to the device; editing tables and saving profiles needs only the session.</summary>
    public bool CanTalk => CanUseDevice && !LinkLost;
    public bool CanEditConnection => !IsConnected && !IsBusy;
    public bool CanToggleConnection => !IsBusy;

    /// <summary>A write is running: closing now could leave the curve half-applied.</summary>
    public bool IsWriting => _writes > 0;
    public string Title =>
        Session is { } s ? $"Charger & UPS Configurator — {s.Device.Model}" : "Charger & UPS Configurator";
    public string ConnectText => T(IsConnected ? "conn.disconnect" : "conn.connect");
    public string StatusConnection =>
        T(
            !IsConnected ? "status.disconnected"
            : LinkLost ? "status.link-lost"
            : "status.connected"
        );
    public string StatusVia => T("status.via", ("via", Session?.Device.Connection ?? "—"));
    public string StatusAddress => T("status.address", ("address", Session?.Device.Address ?? "—"));
    public string StatusLine => T("status.line", ("line", Session?.Device.Line ?? "—"));
    public string StatusModel => Session?.Device.Model ?? "—";

    /// <summary>The program's own version; a picture run shows the bare number.</summary>
    public AppVersion Version { get; init; } = AppVersion.Current;
    public string StatusVersion => $"v{Version.Version}";
    public string VersionTip => T("status.version-tip", ("version", Version));

    partial void OnSessionChanged(DeviceSession? value) => RaiseState();

    partial void OnIsBusyChanged(bool value) => RaiseState();

    partial void OnLinkLostChanged(bool value) => RaiseState();

    private void RaiseState()
    {
        foreach (
            var name in new[]
            {
                nameof(IsConnected),
                nameof(CanUseDevice),
                nameof(CanTalk),
                nameof(CanEditConnection),
                nameof(CanToggleConnection),
                nameof(Title),
                nameof(ConnectText),
                nameof(StatusConnection),
                nameof(StatusVia),
                nameof(StatusAddress),
                nameof(StatusLine),
                nameof(StatusModel),
            }
        )
        {
            OnPropertyChanged(name);
        }
    }

    /// <summary>The first line of the log: which build wrote the rest.</summary>
    public void LogVersion() => Log(T("log.version", ("version", Version)));

    /// <summary>One line per event; safe to call from any thread.</summary>
    public void Log(string text)
    {
        if (_ui is not null && Environment.CurrentManagedThreadId != _uiThread)
        {
            _ui.Post(_ => Log(text), null);
            return;
        }
        LogLines.Add($"{DateTime.Now:HH:mm:ss}  {UiText.OneLine(text)}");
    }

    /// <summary>
    /// The last run's language and connection, each where it still fits; the window takes its size from the result.
    /// An unreadable file is skipped with a line in the log.
    /// </summary>
    public AppSettings LoadSettings()
    {
        if (Paths.Settings is not { } path)
        {
            return new AppSettings();
        }
        try
        {
            var settings = AppSettings.Load(path);
            Connection.Apply(settings);
            return settings;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            Log(T("log.settings-unread", ("file", path), ("message", e.Message)));
            return new AppSettings();
        }
    }

    /// <summary>A read-only folder keeps the old settings: the window goes on, the log says why.</summary>
    public void SaveSettings(WindowSize? window = null)
    {
        if (Paths.Settings is not { } path)
        {
            return;
        }
        try
        {
            (Connection.CurrentSettings() with { Window = window }).Save(path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Log(T("log.settings-unsaved", ("file", path), ("message", e.Message)));
        }
    }

    /// <summary>On the UI thread: at once when already there, else posted.</summary>
    internal void OnUi(Action action)
    {
        if (_ui is not null && Environment.CurrentManagedThreadId != _uiThread)
        {
            _ui.Post(_ => action(), null);
            return;
        }
        action();
    }

    /// <summary>Runs one user action: busy while it lasts, errors to the log and a dialog.</summary>
    public async Task<bool> RunAsync(string title, Func<Task> action, bool writes = false)
    {
        _lastError = null;
        StatusNote = null;
        _operations.Add(title);
        if (writes)
        {
            _writes++;
        }

        UpdateBusy();
        try
        {
            await action();
            return true;
        }
        catch (ChargerUpsException e)
        {
            ShowError(title, e.Message);
            return false;
        }
        catch (Exception e)
        {
            ShowInternalError(title, e);
            return false;
        }
        finally
        {
            _operations.Remove(title);
            if (writes)
            {
                _writes--;
            }

            UpdateBusy();
        }
    }

    public void ShowError(string title, string message) =>
        ShowError(title, message, T("log.error", ("title", title), ("message", message)));

    /// <summary>A bug, not something the user did: one line in the dialog, the stack in the log only.</summary>
    public void ShowInternalError(string title, Exception e) =>
        ShowError(
            title,
            T("error.internal", ("message", e.Message)),
            T("log.internal-error", ("title", title), ("error", e))
        );

    private void ShowError(string title, string message, string logLine)
    {
        Errors++;
        _lastError = T("status.error", ("title", title));
        Log(logLine);
        // One dialog at a time: a dead line fails every queued step, the log keeps the rest
        if (_showingError)
        {
            return;
        }

        _showingError = true;
        try
        {
            Dialogs.ShowError(title, message);
        }
        finally
        {
            _showingError = false;
        }
        UpdateBusy();
    }

    public bool Confirm(string text, string title)
    {
        Operation = T("status.waiting-answer", ("title", title));
        return Dialogs.Confirm(text, title);
    }

    /// <summary>Status text follows the oldest running action; idle shows the last error, a note, or monitoring.</summary>
    public void UpdateBusy()
    {
        IsBusy = _operations.Count > 0;
        Operation =
            _operations.Count > 0
                ? $"{_operations[0]}…"
                : _lastError
                    ?? StatusNote
                    ?? (Monitor.IsRunning ? T("status.monitoring", ("interval", Monitor.Interval)) : T("status.ready"));
    }

    /// <summary>Window closing: monitoring stops, the port is released once the running step ends.</summary>
    public async Task ShutdownAsync()
    {
        Monitor.Stop();
        var session = Session;
        Unwatch(session);
        Session = null;
        await Connection.Closing;
        if (session is not null)
        {
            await session.DisposeAsync();
        }
    }

    /// <summary>A new session: every tab reads what it shows.</summary>
    internal async Task OpenAsync(DeviceSession session)
    {
        Session = session;
        LinkLost = false;
        var device = session.Device;
        device.LinkChanged += OnLinkChanged;
        device.KeepAlive = true;
        Line.Attach(device);
        Log(
            T("log.connected", ("model", device.Model), ("connection", device.Connection), ("address", device.Address))
        );
        Monitor.Load();
        Settings.Load();
        Profile.Load();
        Control.Load();
        await Settings.ReadAsync();
        await Control.ReadAsync();
        await Info.ReadAsync();
    }

    /// <summary>Monitoring stops and the window lets go of the session; the caller closes it.</summary>
    internal DeviceSession? Release()
    {
        Monitor.Stop();
        if (Session is not { } session)
        {
            return null;
        }
        Unwatch(session);
        Session = null;
        Log(T("log.disconnected", ("model", session.Device.Model)));
        return session;
    }

    private void Unwatch(DeviceSession? session)
    {
        if (session is not null)
        {
            session.Device.KeepAlive = false;
            session.Device.LinkChanged -= OnLinkChanged;
        }
        Line.Detach();
        LinkLost = false;
    }

    // The driver reports from its own thread; the window changes on the UI thread, and only for the current device
    private void OnLinkChanged(object? sender, LinkState state)
    {
        if (_ui is not null && Environment.CurrentManagedThreadId != _uiThread)
        {
            _ui.Post(_ => OnLinkChanged(sender, state), null);
            return;
        }
        if (Session is not { } session || sender != session.Device)
        {
            return;
        }
        if (state == LinkState.Up)
        {
            LinkLost = false;
            return;
        }
        if (LinkLost)
        {
            return;
        }
        LinkLost = true;
        var d = session.Device;
        (string, object?)[] where = [("model", d.Model), ("connection", d.Connection), ("address", d.Address)];
        Log(T("log.link-lost", where));
        Monitor.OnLinkLost();
        Dialogs.ShowInfo(T("dialog.link-lost.title"), T("dialog.link-lost", where));
    }

    // Display only: the window rewords at once; with a device the driver renames without touching the bus
    // and every tab relabels in place
    internal Task SwitchLanguageAsync(string language) => RunAsync(T("op.language"), async () =>
        {
            Lang.Current.Use(language);
            Reword();
            if (Session is not { } session)
            {
                return;
            }
            await session.SetLanguageAsync(Lang.Current.Language);
            if (session != Session)
            {
                return;
            }
            Monitor.Relabel();
            Settings.Relabel();
            Control.Relabel();
            Info.Relabel();
            Log(T("log.language", ("language", session.Device.Language)));
        });

    // Texts the models put together themselves follow the language; the log keeps what it said
    private void Reword()
    {
        OnPropertyChanged(string.Empty);
        UpdateBusy();
        Monitor.Reword();
        Settings.Reword();
        Profile.Reword();
        Info.Reword();
        Line.Reword();
        Connection.Reword();
    }

    internal static ChargerUpsException NotConnected() => new(new Phrase("error.not-connected"));
}

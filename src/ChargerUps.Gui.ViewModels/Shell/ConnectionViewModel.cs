using System.Collections.ObjectModel;
using System.Globalization;
using ChargerUps.ModbusMap.Driver;
using ChargerUps.ModbusMap.Map;
using ChargerUps.Shared.Errors;
using ChargerUps.Shared.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using static ChargerUps.Shared.Text.Lang;

namespace ChargerUps.Gui.ViewModels.Shell;

/// <summary>
/// The connection bar: map, kind of line and its address (a port, or the model a simulator plays), address on the bus,
/// language of names, connect and disconnect.
/// </summary>
public sealed partial class ConnectionViewModel : ObservableObject
{
    private readonly MainViewModel _shell;
    private readonly Func<IEnumerable<string>> _portNames;
    private DeviceMap? _map;
    private IReadOnlyList<MapAddressInfo> _addresses = [];
    private IReadOnlyList<FoundDevice> _found = [];

    [ObservableProperty]
    private MapInfo? _selectedMap;

    [ObservableProperty]
    private string? _selectedPort;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsSerial), nameof(IsSimulated))]
    private LineKind _selectedKind = LineKind.Serial;

    [ObservableProperty]
    private string? _selectedModel;

    [ObservableProperty]
    private AddressItem? _selectedAddress;

    [ObservableProperty]
    private bool _manualAddress;

    [ObservableProperty]
    private string _manualAddressText = "";

    [ObservableProperty]
    private string? _selectedLanguage = Lang.Auto;

    public ConnectionViewModel(MainViewModel shell, Func<IEnumerable<string>> portNames)
    {
        _shell = shell;
        _portNames = portNames;
        Maps = [.. DeviceMap.List()];
        Languages = [Lang.Auto, .. Lang.Current.Available];
        RefreshPorts();
        // No map is preferred: the saved settings bring back the one last used
        SelectedMap = Maps is [var first, ..] ? first : null;
    }

    public IReadOnlyList<MapInfo> Maps { get; }

    /// <summary>What the driver can open; the fields for the line's address follow the choice.</summary>
    public IReadOnlyList<LineKind> Kinds { get; } = MapDevice.LineKinds;
    public bool IsSerial => SelectedKind == LineKind.Serial;
    public bool IsSimulated => SelectedKind == LineKind.Simulated;
    public ObservableCollection<string> Ports { get; } = [];
    public ObservableCollection<string> Models { get; } = [];

    /// <summary>The window's languages; parameter names follow, from the map when it has them.</summary>
    public IReadOnlyList<string> Languages { get; }
    public ObservableCollection<AddressItem> AddressItems { get; } = [];

    /// <summary>The last language switch, so a script can wait for it.</summary>
    public Task LanguageChange { get; private set; } = Task.CompletedTask;

    /// <summary>The port of a dropped session is released in the background; opening it again waits for that.</summary>
    internal Task Closing { get; private set; } = Task.CompletedTask;

    /// <summary>The address field's tip: how the chosen map's device is given an address, and what each one means.</summary>
    public string AddressTip
    {
        get
        {
            var language = Lang.Current.Language;
            var addresses = _map
                ?.Addresses(language)
                .Select(a => a.Hint is null ? a.Address : $"{a.Address} — {a.Hint}");
            return T(
                "conn.address-tip",
                ("set", _map?.AddressSetting(language) ?? ""),
                ("addresses", string.Join("\n", addresses ?? []))
            );
        }
    }

    private string AllowedAddresses => string.Join(", ", _addresses.OrderBy(a => a.SlaveId).Select(a => a.Address));

    private Phrase Nobody => new("conn.nobody", ("addresses", AllowedAddresses));

    /// <summary>"0x83" or "131"; empty or auto means no address.</summary>
    public static int? ParseSlaveId(string? text)
    {
        var t = (text ?? "").Trim().Split(' ', 2)[0];
        if (t.Length == 0 || t == Lang.Auto || t == T("address.auto"))
        {
            return null;
        }
        if (
            t.StartsWith("0x", StringComparison.OrdinalIgnoreCase)
            && int.TryParse(t[2..], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var hex)
        )
        {
            return hex;
        }
        if (int.TryParse(t, NumberStyles.None, CultureInfo.InvariantCulture, out var dec))
        {
            return dec;
        }
        throw new ChargerUpsException(new Phrase("error.address-unparsed", ("text", text)));
    }

    public async Task FindAsync() => await SearchAsync();

    /// <summary>Each choice of a past run only where it still fits: a port that is gone stays unpicked.</summary>
    internal void Apply(AppSettings settings)
    {
        if (Maps.FirstOrDefault(m => m.Name == settings.Map) is { } map)
        {
            SelectedMap = map;
        }
        if (Enum.TryParse<LineKind>(settings.Connection, ignoreCase: true, out var kind) && Kinds.Contains(kind))
        {
            SelectedKind = kind;
        }
        if (settings.Port is { } port && Ports.Contains(port))
        {
            SelectedPort = port;
        }
        if (settings.SimulatorModel is { } model && Models.Contains(model))
        {
            SelectedModel = model;
        }
        if (settings.Language is { } language && Languages.Contains(language))
        {
            SelectedLanguage = language;
        }
        // Last: turning manual on empties the field
        if (settings.Address is { } address)
        {
            ManualAddress = true;
            ManualAddressText = address;
        }
    }

    /// <summary>
    /// The chosen kind with its own address only, the other kinds' fields are not in use;
    /// an address on the bus only when typed by hand, a found one belongs to that search.
    /// </summary>
    internal AppSettings CurrentSettings() =>
        new(
            SelectedLanguage,
            SelectedMap?.Name,
            SelectedKind.ToString(),
            IsSerial ? SelectedPort : null,
            IsSimulated ? SelectedModel : null,
            ManualAddress && ManualAddressText.Trim().Length > 0 ? ManualAddressText.Trim() : null
        );

    /// <summary>[search the bus] → connect → read settings and passport.</summary>
    public async Task ConnectAsync()
    {
        var (map, line) = Target();
        var slaveId = SelectedSlaveId();
        if (slaveId is null)
        {
            if (!await FoundOneAsync())
            {
                return;
            }
            slaveId = SelectedSlaveId();
        }
        await Closing;
        var device = await MapDevice.ConnectAsync(
            new MapConnection(map, line, slaveId, Lang.Current.Language),
            _shell.Logger
        );
        await _shell.OpenAsync(new DeviceSession(device, device.SetLanguage));
    }

    /// <summary>The window lets go at once; the port closes after whatever step is running.</summary>
    public Task DisconnectAsync()
    {
        if (_shell.Release() is { } session)
        {
            Closing = CloseQuietlyAsync(session);
        }
        return Task.CompletedTask;
    }

    partial void OnSelectedMapChanged(MapInfo? value)
    {
        Models.Clear();
        foreach (var m in value?.Models ?? [])
        {
            Models.Add(m);
        }
        SelectedModel = Models.FirstOrDefault();
        _map = value is null ? null : DeviceMap.Load(value.Name);
        _addresses = _map is null ? [] : [.. _map.Addresses()];
        OnPropertyChanged(nameof(AddressTip));
        ResetFound();
    }

    internal void Reword() => OnPropertyChanged(nameof(AddressTip));

    // Every input that describes the line makes search results stale
    partial void OnSelectedPortChanged(string? value) => ResetFound();

    partial void OnSelectedKindChanged(LineKind value) => ResetFound();

    partial void OnSelectedModelChanged(string? value) => ResetFound();

    partial void OnManualAddressChanged(bool value)
    {
        if (value)
        {
            ManualAddressText = "";
        }
        else
        {
            SetAddressItems();
        }
    }

    partial void OnSelectedLanguageChanged(string? value)
    {
        if (value is not null)
        {
            LanguageChange = _shell.SwitchLanguageAsync(value);
        }
    }

    [RelayCommand]
    private void RefreshPorts()
    {
        var keep = SelectedPort;
        Ports.Clear();
        foreach (var p in _portNames().Order())
        {
            Ports.Add(p);
        }
        SelectedPort = keep is not null && Ports.Contains(keep) ? keep : Ports.FirstOrDefault();
    }

    [RelayCommand]
    private Task Find() => _shell.RunAsync(T("op.find"), FindAsync);

    [RelayCommand]
    private Task ToggleConnection() =>
        _shell.IsConnected
            ? _shell.RunAsync(T("op.disconnect"), DisconnectAsync)
            : _shell.RunAsync(T("op.connect"), ConnectAsync);

    private void ResetFound()
    {
        _found = [];
        SetAddressItems();
    }

    // Auto, then every block that answered and is in the map: nothing else can be connected
    private void SetAddressItems()
    {
        if (ManualAddress)
        {
            return;
        }
        AddressItems.Clear();
        AddressItems.Add(new AddressItem(Lang.Auto, null));
        foreach (var f in _found.Where(f => f.Known))
        {
            AddressItems.Add(new AddressItem($"{f.Address} — {f.Model}", f.SlaveId));
        }
        // The first found block becomes the choice; with nothing found the field stays on auto
        SelectedAddress = AddressItems[Math.Min(1, AddressItems.Count - 1)];
    }

    private (string Map, LineAddress Line) Target()
    {
        var map = SelectedMap?.Name ?? throw new ChargerUpsException(new Phrase("error.pick-map"));
        var line = SelectedKind switch
        {
            LineKind.Serial => LineAddress.Serial(
                SelectedPort ?? throw new ChargerUpsException(new Phrase("error.no-port"))
            ),
            LineKind.Simulated => LineAddress.Simulated(
                SelectedModel ?? throw new ChargerUpsException(new Phrase("error.pick-model"))
            ),
            _ => throw new NotSupportedException($"No address fields for {SelectedKind} lines"),
        };
        return (map, line);
    }

    private int? SelectedSlaveId()
    {
        if (!ManualAddress)
        {
            return SelectedAddress?.SlaveId;
        }
        var id = ParseSlaveId(ManualAddressText) ?? throw new ChargerUpsException(new Phrase("error.address-needed"));
        if (!_addresses.Any(a => a.SlaveId == id))
        {
            throw new ChargerUpsException(
                new Phrase(
                    "error.address-outside",
                    ("address", DeviceMap.FormatAddress(id)),
                    ("allowed", AllowedAddresses)
                )
            );
        }
        return id;
    }

    private async Task<IReadOnlyList<FoundDevice>> SearchAsync()
    {
        var (map, line) = Target();
        await Closing;
        var found = await MapDevice.FindAsync(map, line);
        _found = found;
        // Unticking manual rebuilds the list by itself
        if (ManualAddress)
        {
            ManualAddress = false;
        }
        else
        {
            SetAddressItems();
        }
        _shell.Log(
            found.Count > 0
                ? T(
                    "log.found",
                    (
                        "list",
                        string.Join(", ", found.Select(f => $"{f.Address} {(f.Known ? f.Model : T("conn.unknown"))}"))
                    )
                )
                : Nobody.ToString()
        );
        return found;
    }

    // Auto searches the bus: one known block is taken, several are left to the user to pick from
    private async Task<bool> FoundOneAsync()
    {
        var found = await SearchAsync();
        var known = found.Count(f => f.Known);
        if (known > 1)
        {
            _shell.Dialogs.ShowInfo(T("op.connect"), T("dialog.several"));
            return false;
        }
        if (known == 0)
        {
            throw new ChargerUpsException(found.Count > 0 ? new Phrase("error.only-unknown") : Nobody);
        }
        return true;
    }

    private async Task CloseQuietlyAsync(DeviceSession session)
    {
        try
        {
            await session.DisposeAsync();
        }
        catch (Exception e)
        {
            _shell.Log(T("log.port-close-failed", ("message", e.Message)));
        }
    }
}

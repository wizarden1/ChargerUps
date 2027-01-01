using System.Collections.ObjectModel;
using System.Globalization;
using ChargerUps.Can;
using ChargerUps.ModbusMap.Driver;
using ChargerUps.ModbusMap.Map;
using ChargerUps.ModbusMap.Schema;
using ChargerUps.Shared.Errors;
using ChargerUps.Shared.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using static ChargerUps.Shared.Text.Lang;

namespace ChargerUps.Gui.ViewModels.Shell;

/// <summary>
/// The connection bar: map, how the unit is wired (one of the map's buses or the simulator), the port or the model
/// to play, address on the bus, language of names, connect and disconnect.
/// </summary>
public sealed partial class ConnectionViewModel : ObservableObject
{
    private readonly MainViewModel _shell;
    private readonly Func<IEnumerable<ComPort>> _listPorts;
    private DeviceMap? _map;
    private IReadOnlyList<MapAddressInfo> _addresses = [];
    private IReadOnlyList<FoundDevice> _found = [];

    // The port the user picked or connected through. While its adapter is unplugged another one is shown, but this one
    // is saved, and taken again once it is back
    private string? _ownPort;
    private bool _pickingForUser;

    [ObservableProperty]
    private MapInfo? _selectedMap;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SelectedPort))]
    private PortItem? _selectedPortItem;

    /// <summary>The port list is open in the window: opening it reads the ports anew.</summary>
    [ObservableProperty]
    private bool _portListOpen;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsSerial), nameof(IsCan), nameof(IsSimulated))]
    private ConnectionKind? _selectedKind;

    [ObservableProperty]
    private CanAdapter _selectedAdapter = MapDevice.CanAdapters[0];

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

    public ConnectionViewModel(MainViewModel shell, Func<IEnumerable<ComPort>> listPorts)
    {
        _shell = shell;
        _listPorts = listPorts;
        Maps = [.. DeviceMap.List()];
        Languages = [Lang.Auto, .. Lang.Current.Available];
        ReadPorts();
        // No map is preferred: the saved settings bring back the one last used
        SelectedMap = Maps is [var first, ..] ? first : null;
    }

    public IReadOnlyList<MapInfo> Maps { get; }

    /// <summary>The map's buses, then the simulator; the fields beside it follow the choice.</summary>
    public IReadOnlyList<ConnectionKind> Kinds { get; private set; } = [];

    /// <summary>What can be on the port of a CAN line. RS485 has no such choice: any adapter is just a port.</summary>
    public IReadOnlyList<CanAdapter> Adapters { get; } = MapDevice.CanAdapters;
    public bool IsSerial => SelectedKind is ConnectionKind.Modbus or ConnectionKind.Can;
    public bool IsCan => SelectedKind == ConnectionKind.Can;
    public bool IsSimulated => SelectedKind == ConnectionKind.Simulated;

    /// <summary>Never empty: with no port in the computer it holds the entry that says so.</summary>
    public IReadOnlyList<PortItem> Ports { get; private set; } = [];

    /// <summary>The chosen port's name; null while there is none.</summary>
    public string? SelectedPort
    {
        get => SelectedPortItem?.Name;
        set => SelectedPortItem = Ports.FirstOrDefault(p => p.Name == value);
    }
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
                ?.Addresses(language, Bus)
                .Select(a => a.Hint is null ? a.Address : $"{a.Address} — {a.Hint}");
            return T(
                "conn.address-tip",
                ("set", _map?.AddressSetting(language, Bus) ?? ""),
                ("addresses", string.Join("\n", addresses ?? []))
            );
        }
    }

    private string AllowedAddresses => string.Join(", ", _addresses.OrderBy(a => a.SlaveId).Select(a => a.Address));

    private Phrase Nobody =>
        new("conn.nobody", ("addresses", AllowedAddresses), ("check", MapDevice.WhatToCheck(Bus ?? MapBus.Modbus)));

    // None for the simulator: it plays the unit on the map's first bus
    private MapBus? Bus =>
        SelectedKind switch
        {
            ConnectionKind.Modbus => MapBus.Modbus,
            ConnectionKind.Can => MapBus.Can,
            _ => null,
        };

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
        if (KindOf(settings.Connection) is { } kind && Kinds.Contains(kind))
        {
            SelectedKind = kind;
        }
        if (settings.Port is { } port)
        {
            _ownPort = port;
            SelectedPortItem = Ports.FirstOrDefault(p => p.Name == port) ?? SelectedPortItem;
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
            SelectedKind?.ToString(),
            IsSerial ? _ownPort : null,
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
        if (IsSerial)
        {
            _ownPort = SelectedPort;
        }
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
        // CAN of an NPB says nothing about a DRS, so another map starts on its first bus; only the simulator stays.
        // Asked before the list changes: the box empties its choice with it
        var simulated = IsSimulated;
        Kinds = [.. (_map?.Buses ?? []).Select(KindOf), ConnectionKind.Simulated];
        OnPropertyChanged(nameof(Kinds));
        SelectedKind = simulated ? ConnectionKind.Simulated : Kinds[0];
        FollowBus();
    }

    private static ConnectionKind KindOf(MapBus bus) => bus == MapBus.Can ? ConnectionKind.Can : ConnectionKind.Modbus;

    // "Serial" is from before the bus was a choice: the COM port of whatever the map speaks
    private ConnectionKind? KindOf(string? saved) =>
        string.Equals(saved, nameof(LineKind.Serial), StringComparison.OrdinalIgnoreCase) ? Kinds[0]
        : Enum.TryParse<ConnectionKind>(saved, ignoreCase: true, out var kind) ? kind
        : null;

    // A unit's addresses differ from bus to bus, and what was found on one is not on the other
    private void FollowBus()
    {
        _addresses = _map is null ? [] : [.. _map.Addresses(bus: Bus)];
        OnPropertyChanged(nameof(AddressTip));
        ResetFound();
    }

    internal void Reword() => OnPropertyChanged(nameof(AddressTip));

    // Every input that describes the line makes search results stale
    partial void OnSelectedPortItemChanged(PortItem? value)
    {
        if (!_pickingForUser && value?.Name is { } port)
        {
            _ownPort = port;
        }
        ResetFound();
    }

    partial void OnPortListOpenChanged(bool value)
    {
        if (value)
        {
            ReadPorts();
        }
    }

    partial void OnSelectedKindChanged(ConnectionKind? value) => FollowBus();

    partial void OnSelectedAdapterChanged(CanAdapter value) => ResetFound();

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

    // Asked anew each time the list is opened: an adapter plugged in meanwhile is there without a button for it
    private void ReadPorts()
    {
        List<PortItem> now =
        [
            .. _listPorts().Select(p => new PortItem(p.Name, p.Device)).DefaultIfEmpty(PortItem.None),
        ];
        if (now.SequenceEqual(Ports))
        {
            return;
        }
        // Asked before the list changes: the box empties its choice with it
        var chosen = SelectedPort;
        Ports = now;
        OnPropertyChanged(nameof(Ports));
        _pickingForUser = true;
        SelectedPortItem = now.FirstOrDefault(p => p.Name == _ownPort)
            ?? now.FirstOrDefault(p => p.Name == chosen)
            ?? now[0];
        _pickingForUser = false;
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
        // The adapter plugged in and «Connect» pressed at once, the list not opened in between
        if (IsSerial && (SelectedPort is null || SelectedPort != _ownPort))
        {
            ReadPorts();
        }
        var line = SelectedKind switch
        {
            ConnectionKind.Modbus or ConnectionKind.Can => LineAddress.Serial(
                SelectedPort ?? throw new ChargerUpsException(new Phrase("error.no-port")),
                Bus,
                SelectedAdapter
            ),
            ConnectionKind.Simulated => LineAddress.Simulated(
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

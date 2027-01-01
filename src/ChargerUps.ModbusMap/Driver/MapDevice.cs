using ChargerUps.Can;
using ChargerUps.ModbusMap.Emulator;
using ChargerUps.ModbusMap.Import;
using ChargerUps.ModbusMap.Map;
using ChargerUps.ModbusMap.Schema;
using ChargerUps.Shared.Catalog;
using ChargerUps.Shared.Device;
using ChargerUps.Shared.Errors;
using ChargerUps.Shared.Lines;
using ChargerUps.Shared.Text;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace ChargerUps.ModbusMap.Driver;

/// <summary>
/// The driver for any device described by a map, over whatever line the map speaks. Implements the device contract
/// and hands the work out: finding the device to <see cref="MapConnector"/>, the exchange to an
/// <see cref="IRegisterLine"/>, words to values to <see cref="ValueDecoder"/>, writes to <see cref="RegisterWriter"/>,
/// the catalog to <see cref="CatalogBuilder"/>.
/// </summary>
public sealed partial class MapDevice : IDevice, ILineHealth, IProfileImport
{
    private const int ReadRetries = 2;

    private readonly DeviceMap _map;
    private readonly IRegisterLine _line;
    private readonly int _address;
    private readonly MapModel _modelDef;
    private readonly FactorTable _factors;
    private readonly ILogger _log;
    private readonly RegisterWriter _writer;
    private readonly ValueDecoder _decoder;
    private readonly LinkKeeper _keeper;
    private readonly MapRef _probe;
    private DeviceCatalog _catalog;

    internal MapDevice(
        DeviceMap map,
        IRegisterLine line,
        int address,
        string model,
        MapModel modelDef,
        string language,
        MapEmulator? emulator,
        FactorTable factors,
        ILogger log
    )
    {
        _map = map;
        _line = line;
        _address = address;
        _modelDef = modelDef;
        _factors = factors;
        _log = log;
        _writer = new RegisterWriter(map, line, address, factors);
        _decoder = new ValueDecoder(map.Data, factors);
        _probe = map.Resolve(map.Data.Identify.Model[0]);
        _keeper = new LinkKeeper(line, address, _probe);
        _keeper.Changed += (_, state) => LinkChanged?.Invoke(this, state);
        line.Quality.Changed += (_, percent) => LineQualityChanged?.Invoke(this, percent);
        Model = model;
        Language = language;
        Emulator = emulator;
        _catalog = BuildCatalog();
        var leftOut = map.Data.Registers.Where(r => !factors.Supports(r.Value)).Select(r => r.Key).ToList();
        if (leftOut.Count > 0)
        {
            LogLeftOut(log, leftOut);
        }
    }

    public string Model { get; }
    public string Family => _map.Data.Family;
    public string Driver => "Map";

    /// <summary>The CAN adapters this driver can work through, in the order a window offers them.</summary>
    public static IReadOnlyList<CanAdapter> CanAdapters { get; } = Enum.GetValues<CanAdapter>();

    /// <summary>The COM port; a simulated line goes nowhere, so it says so in the window's language.</summary>
    public string Connection => Emulator is not null ? new Phrase("line.simulator").ToString() : _line.Name;
    public string Address => DeviceMap.FormatAddress(_address);

    /// <summary>Settings the line opens with, in short.</summary>
    public string Line => _line.Settings;
    public string Language { get; private set; }
    public string MapPath => _map.Path;

    /// <summary>The emulator behind a simulated line, so tests can look at the register image; null on hardware.</summary>
    public MapEmulator? Emulator { get; }

    public bool KeepAlive
    {
        get => _keeper.Running;
        set
        {
            if (value)
            {
                _keeper.Start();
            }
            else
            {
                _keeper.Stop();
            }
        }
    }

    /// <summary>How long the line may stay quiet before the driver asks the device itself.</summary>
    public TimeSpan KeepAliveInterval
    {
        get => _keeper.Interval;
        set => _keeper.Interval = value;
    }

    public LinkState Link => _keeper.State;

    public event EventHandler<LinkState>? LinkChanged;

    public int LineWindow => _line.Quality.Size;
    public int? LineQuality => _line.Quality.Percent;

    public event EventHandler<int?>? LineQualityChanged;

    private Phrase Where => LineWords.Where(Address, Emulator is not null ? new Phrase("line.simulated") : Connection);

    public static Task<MapDevice> ConnectAsync(
        MapConnection connection,
        ILogger? logger = null,
        CancellationToken cancellationToken = default
    )
    {
        object address = connection.SlaveId is { } id ? DeviceMap.FormatAddress(id) : new Phrase("line.the-device");
        var where = LineWords.Where(address, Port(connection.Line));
        return LineBoundary.RunAsync(where, () =>
            MapConnector.ConnectAsync(connection, logger ?? NullLogger.Instance, cancellationToken)
        );
    }

    private static Phrase Port(LineAddress line) =>
        line.Kind == LineKind.Simulated ? new Phrase("line.simulated") : new Phrase("line.port", ("port", line.Target));

    /// <summary>What to look at when no unit answers: it depends on what stands between the COM port and the unit.</summary>
    public static Phrase WhatToCheck(MapBus bus) =>
        new(bus == MapBus.Modbus ? "connect.check-modbus" : "connect.check-can");

    /// <summary>Asks every candidate address for its model; silence means nobody is there.</summary>
    public static Task<IReadOnlyList<FoundDevice>> FindAsync(
        string map,
        LineAddress line,
        IReadOnlyList<int>? slaveIds = null,
        CancellationToken cancellationToken = default
    ) =>
        LineBoundary.RunAsync(Port(line), () =>
            MapConnector.FindAsync(new MapConnection(map, line), slaveIds, cancellationToken)
        );

    public DeviceCatalog Describe() => _catalog;

    public IReadOnlyList<ImportKind> ImportKinds => SbpFile.Kinds(_map.Data);

    public ImportedProfile Import(string path) => SbpFile.Read(_map, path);

    /// <summary>Names are presentation only: the catalog is rebuilt from the map, the bus is not touched. Empty follows regional settings.</summary>
    public void SetLanguage(string? language)
    {
        Language = PickLanguage(_map, language, _log);
        _catalog = BuildCatalog();
    }

    public Task<IReadOnlyList<DeviceValue>> ReadAsync(
        IReadOnlyList<string> names,
        CancellationToken cancellationToken = default
    ) => TalkAsync(() => ReadCoreAsync(names, cancellationToken));

    /// <summary>
    /// One 0x06 write at a time, and the device checks its rules on each, so the shared sequential apply fits.
    /// Fields of one register share a step.
    /// </summary>
    public Task<IReadOnlyList<ApplyResult>> ApplyAsync(
        IReadOnlyDictionary<string, ParameterValue> changes,
        bool force,
        IProgress<ApplyProgress>? progress = null,
        CancellationToken cancellationToken = default
    ) =>
        SequentialApply.RunAsync(
            this,
            changes,
            WriteRegisterAsync,
            name => _map.Resolve(name).Register,
            force,
            progress,
            cancellationToken
        );

    /// <summary>The keeper's probe: the first identity register, which every device of the map has.</summary>
    public Task<TimeSpan?> ProbeLineAsync(CancellationToken cancellationToken = default) =>
        LineBoundary.RunAsync(Where, async () =>
        {
            try
            {
                var time = await _line.PingAsync(_address, _probe, cancellationToken).ConfigureAwait(false);
                _keeper.Answered();
                return (TimeSpan?)time;
            }
            // A lost request is what a test measures, not a lost link
            catch (Exception e) when (e is TimeoutException or LineException { Fault: LineFault.Garbled })
            {
                return null;
            }
            catch (LineException)
            {
                _keeper.PortFailed();
                throw;
            }
        });

    public ValueTask DisposeAsync()
    {
        _keeper.Dispose();
        return _line.DisposeAsync();
    }

    internal Task WriteRegisterAsync(
        IReadOnlyDictionary<string, ParameterValue> values,
        CancellationToken cancellationToken = default
    ) =>
        TalkAsync(async () =>
        {
            await _writer.WriteAsync(values, cancellationToken).ConfigureAwait(false);
            return true;
        });

    /// <summary>The asked language when the map has it, else English with a warning.</summary>
    internal static string PickLanguage(DeviceMap map, string? asked, ILogger log)
    {
        var language = map.ResolveLanguage(asked, out var fellBack);
        if (fellBack)
        {
            LogNoLabels(log, asked);
        }
        return language;
    }

    private async Task<IReadOnlyList<DeviceValue>> ReadCoreAsync(
        IReadOnlyList<string> names,
        CancellationToken cancellationToken
    )
    {
        var refs = names.Select(_map.Resolve).ToList();
        var registers = refs.SelectMany(r => r.Parts ?? [r]);
        var words = await _line.ReadAsync(_address, registers, ReadRetries, cancellationToken).ConfigureAwait(false);
        return
        [
            .. refs.SelectMany(r =>
                r.Parts is null ? _decoder.Decode(r, words[r.Register]) : [ValueDecoder.Composite(r, words)]
            ),
        ];
    }

    // Every exchange tells the link keeper how the line is, so a loss shows even between its own checks
    private async Task<T> TalkAsync<T>(Func<Task<T>> work)
    {
        try
        {
            var result = await LineBoundary.RunAsync(Where, work).ConfigureAwait(false);
            _keeper.Answered();
            return result;
        }
        catch (DeviceException e) when (e.InnerException is TimeoutException)
        {
            _keeper.Silent();
            throw;
        }
        // A refusal is an answer: the device is there
        catch (DeviceException e) when (e.InnerException is LineException { Fault: LineFault.Refused })
        {
            _keeper.Answered();
            throw;
        }
        catch (DeviceException e) when (e.InnerException is LineException)
        {
            _keeper.PortFailed();
            throw;
        }
    }

    private DeviceCatalog BuildCatalog() =>
        new CatalogBuilder(_map, Model, _modelDef, _factors, _map.LoadLabels(Language)).Build(Driver);

    [LoggerMessage(Level = LogLevel.Warning, Message = "No '{Language}' labels for this map, using English")]
    private static partial void LogNoLabels(ILogger logger, string? language);

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "The device reports no scale for {Registers}: they are left out"
    )]
    private static partial void LogLeftOut(ILogger logger, IEnumerable<string> registers);
}

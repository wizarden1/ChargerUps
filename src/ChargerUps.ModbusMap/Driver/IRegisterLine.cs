using ChargerUps.ModbusMap.Map;
using ChargerUps.ModbusMap.Schema;
using ChargerUps.Shared.Lines;

namespace ChargerUps.ModbusMap.Driver;

/// <summary>
/// A line as the map logic sees it: registers by name, the words they hold, a device by its address. Frames, ports and
/// how registers are put into requests are the line's own: one class per transport.
/// </summary>
internal interface IRegisterLine : IAsyncDisposable
{
    /// <summary>Where it goes: the COM port, or "simulated".</summary>
    string Name { get; }

    /// <summary>Its settings in short, for the status bar.</summary>
    string Settings { get; }

    /// <summary>The bus it is: a unit's addresses differ from bus to bus.</summary>
    MapBus Bus { get; }

    LineQuality Quality { get; }

    /// <summary>
    /// Words of every register, by name. Silence is a TimeoutException; a refusal or a failed port is a LineException.
    /// </summary>
    Task<Dictionary<string, ushort[]>> ReadAsync(
        int address,
        IEnumerable<MapRef> refs,
        int retries,
        CancellationToken cancellationToken
    );

    Task WriteAsync(int address, MapRef register, ushort word, CancellationToken cancellationToken);

    /// <summary>One request with no retry, counted in Quality even when lost: the time it took, a refusal included.</summary>
    Task<TimeSpan> PingAsync(int address, MapRef probe, CancellationToken cancellationToken);

    /// <summary>The port closed and opened from scratch, as after its adapter came back.</summary>
    Task ReopenAsync(CancellationToken cancellationToken);
}

using ChargerUps.ModbusMap.Map;
using ChargerUps.ModbusMap.Schema;
using ChargerUps.ModbusRtu;
using ChargerUps.Shared.Lines;
using Microsoft.Extensions.Logging;

namespace ChargerUps.ModbusMap.Driver;

/// <summary>The Modbus RTU line under the map logic: neighbouring registers in one request, one word per write.</summary>
/// <param name="limit">How many words a read may cover, for the whole session: a refused block lowers it.</param>
internal sealed class ModbusRegisterLine(ModbusLine line, string settings, ReadLimit limit, ILogger log) : IRegisterLine
{
    public string Name => line.Name;

    public string Settings => settings;

    public MapBus Bus => MapBus.Modbus;

    public LineQuality Quality => line.Quality;

    public Task<Dictionary<string, ushort[]>> ReadAsync(
        int address,
        IEnumerable<MapRef> refs,
        int retries,
        CancellationToken cancellationToken
    ) => new RegisterReader(line, (byte)address, limit, log).ReadAsync(refs, retries, cancellationToken);

    public Task WriteAsync(int address, MapRef register, ushort word, CancellationToken cancellationToken) =>
        line.WriteRegisterAsync((byte)address, register.Address, word, cancellationToken: cancellationToken);

    public Task<TimeSpan> PingAsync(int address, MapRef probe, CancellationToken cancellationToken) =>
        line.PingAsync((byte)address, probe.Address, probe.Table, cancellationToken);

    public Task ReopenAsync(CancellationToken cancellationToken) => line.ReopenAsync(cancellationToken);

    public ValueTask DisposeAsync() => line.DisposeAsync();
}

using ChargerUps.Can;
using ChargerUps.ModbusMap.Emulator;
using ChargerUps.ModbusMap.Map;
using ChargerUps.ModbusMap.Schema;
using ChargerUps.ModbusRtu;
using ChargerUps.Shared.Errors;
using ChargerUps.Shared.Lines;
using ChargerUps.Shared.Text;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace ChargerUps.ModbusMap.Driver;

/// <summary>Gets from a map and a port to a working driver: opens the line, finds the device, reads its model and factors.</summary>
internal static class MapConnector
{
    public static async Task<MapDevice> ConnectAsync(
        MapConnection connection,
        ILogger log,
        CancellationToken cancellationToken
    )
    {
        var map = DeviceMap.Load(connection.Map);
        var language = MapDevice.PickLanguage(map, connection.Language, log);
        var bus = BusOf(map, connection.Line);
        var candidates = map.SlaveIds(bus);
        if (connection.SlaveId is { } asked && !candidates.Contains(asked))
        {
            throw new ChargerUpsException(
                new Phrase(
                    "connect.address-outside",
                    ("address", DeviceMap.FormatAddress(asked)),
                    ("map", connection.Map),
                    ("range", RangeText(candidates))
                )
            );
        }

        var (line, emulator) = await OpenLineAsync(
                map,
                bus,
                connection.Line,
                connection.SlaveId ?? candidates[0],
                log,
                cancellationToken
            )
            .ConfigureAwait(false);
        return await ConnectOnLineAsync(line, map, connection.SlaveId, language, emulator, log, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>The device on a line already open: its model at the address given or found, its factors. The line is
    /// the driver's from here, or closed again when that fails.</summary>
    internal static async Task<MapDevice> ConnectOnLineAsync(
        IRegisterLine line,
        DeviceMap map,
        int? address,
        string language,
        MapEmulator? emulator,
        ILogger log,
        CancellationToken cancellationToken
    )
    {
        try
        {
            var (slaveId, model) = await IdentifyAsync(line, map, address, cancellationToken).ConfigureAwait(false);
            var modelDef = map.Data.Models.GetValueOrDefault(model)
                ?? throw new ChargerUpsException(
                    new Phrase("connect.unknown-model", ("model", model), ("map", map.Name))
                );
            var factors = await ReadFactorsAsync(line, map, slaveId, cancellationToken).ConfigureAwait(false);
            return new MapDevice(map, line, slaveId, model, modelDef, language, emulator, factors, log);
        }
        catch
        {
            await line.DisposeAsync().ConfigureAwait(false);
            throw;
        }
    }

    /// <summary>Asks every candidate address for its model; silence means nobody is there.</summary>
    public static async Task<IReadOnlyList<FoundDevice>> FindAsync(
        MapConnection connection,
        IReadOnlyList<int>? slaveIds,
        CancellationToken cancellationToken
    )
    {
        var map = DeviceMap.Load(connection.Map);
        var bus = BusOf(map, connection.Line);
        var candidates = map.SlaveIds(bus);
        var (line, _) = await OpenLineAsync(
                map,
                bus,
                connection.Line,
                candidates[0],
                NullLogger.Instance,
                cancellationToken
            )
            .ConfigureAwait(false);
        await using (line.ConfigureAwait(false))
        {
            return await FindOnLineAsync(line, map, slaveIds ?? candidates, cancellationToken).ConfigureAwait(false);
        }
    }

    internal static async Task<IReadOnlyList<FoundDevice>> FindOnLineAsync(
        IRegisterLine line,
        DeviceMap map,
        IReadOnlyList<int> slaveIds,
        CancellationToken cancellationToken
    )
    {
        var found = new List<FoundDevice>();
        foreach (var id in slaveIds)
        {
            try
            {
                // One retry only: most addresses on a bus are silent, each costs a timeout
                var model = await ReadModelAsync(line, map, id, retries: 1, cancellationToken).ConfigureAwait(false);
                found.Add(
                    new FoundDevice(id, DeviceMap.FormatAddress(id), model, map.Data.Models.ContainsKey(model), null)
                );
            }
            catch (TimeoutException) { }
            catch (LineException e)
            {
                found.Add(new FoundDevice(id, DeviceMap.FormatAddress(id), null, false, e.Message));
            }
        }
        return found;
    }

    // The address given is asked directly; without one the bus is probed and must hold exactly one known device
    private static async Task<(byte SlaveId, string Model)> IdentifyAsync(
        IRegisterLine line,
        DeviceMap map,
        int? slaveId,
        CancellationToken cancellationToken
    )
    {
        if (slaveId is { } given)
        {
            return (
                (byte)given,
                await ReadModelAsync(line, map, given, retries: 2, cancellationToken).ConfigureAwait(false)
            );
        }
        var candidates = map.SlaveIds(line.Bus);
        var found = await FindOnLineAsync(line, map, candidates, cancellationToken).ConfigureAwait(false);
        var known = found.Where(f => f.Known).ToList();
        var answered = string.Join(
            ", ",
            found.Select(f => $"{f.Address} {f.Model ?? new Phrase("connect.unknown").ToString()}")
        );
        return known.Count switch
        {
            // The probe has read the model already
            1 => ((byte)known[0].SlaveId, known[0].Model ?? ""),
            > 1 => throw new ChargerUpsException(new Phrase("connect.several", ("answered", answered))),
            _ when found.Count > 0 => throw new ChargerUpsException(
                new Phrase("connect.only-unknown", ("answered", answered))
            ),
            _ => throw new DeviceException(
                new Phrase(
                    "connect.nobody",
                    ("range", RangeText(candidates)),
                    ("check", MapDevice.WhatToCheck(line.Bus))
                )
            ),
        };
    }

    // The identity registers spell the model name
    private static async Task<string> ReadModelAsync(
        IRegisterLine line,
        DeviceMap map,
        int slaveId,
        int retries,
        CancellationToken cancellationToken
    )
    {
        var refs = map.Data.Identify.Model.Select(map.Resolve).ToList();
        var words = await line.ReadAsync(slaveId, refs, retries, cancellationToken).ConfigureAwait(false);
        return MapCodec.Text(refs.SelectMany(r => words[r.Register]));
    }

    // The device says at which scale it reports each group of values
    private static async Task<FactorTable> ReadFactorsAsync(
        IRegisterLine line,
        DeviceMap map,
        byte slaveId,
        CancellationToken cancellationToken
    )
    {
        if (map.Data.Scaling is not { } scaling)
        {
            return FactorTable.Nominal;
        }
        var r = map.Resolve(scaling.Register);
        var words = await line.ReadAsync(slaveId, [r], retries: 2, cancellationToken).ConfigureAwait(false);
        return new FactorTable(MapCodec.ScalingFactors(map.Data, r.Reg, words[r.Register]));
    }

    // The bus asked for, if the map describes it; its first when nobody says which
    private static MapBus BusOf(DeviceMap map, LineAddress line)
    {
        var bus = line.Bus ?? map.Buses[0];
        return map.Buses.Contains(bus)
            ? bus
            : throw new ChargerUpsException(
                new Phrase("connect.no-bus", ("map", map.Name), ("bus", bus), ("buses", string.Join(", ", map.Buses)))
            );
    }

    // The one place a line address becomes a line. A new kind of line is a new case in each
    private static Task<(IRegisterLine Line, MapEmulator? Emulator)> OpenLineAsync(
        DeviceMap map,
        MapBus bus,
        LineAddress address,
        int emulatorId,
        ILogger log,
        CancellationToken cancellationToken
    ) =>
        (bus, map.Data.Transport) switch
        {
            (MapBus.Modbus, { Modbus: { } modbus }) => OpenModbusAsync(
                map,
                modbus,
                address,
                emulatorId,
                log,
                cancellationToken
            ),
            (MapBus.Can, { Can: { } can }) => OpenCanAsync(map, can, address, emulatorId, cancellationToken),
            _ => throw new InvalidOperationException($"Map {map.Name} does not describe {bus}"),
        };

    private static async Task<(IRegisterLine Line, MapEmulator? Emulator)> OpenModbusAsync(
        DeviceMap map,
        MapLine settings,
        LineAddress address,
        int emulatorId,
        ILogger log,
        CancellationToken cancellationToken
    )
    {
        var minInterval = TimeSpan.FromMilliseconds(settings.Timing.MinRequestPeriodMs);
        switch (address.Kind)
        {
            case LineKind.Simulated:
                var emulator = new MapEmulator(map, address.Target, emulatorId);
                var simulated = ModbusLine.OpenSimulated(emulator.Respond, gone: () => emulator.Unplugged);
                // A simulated line has no port settings, only the frames, RTU as on the wire
                return (new ModbusRegisterLine(simulated, "RTU", ReadLimit.For(map), log), emulator);
            case LineKind.Serial:
                var serial = await ModbusLine
                    .OpenSerialAsync(
                        address.Target,
                        settings.Settings,
                        minInterval,
                        cancellationToken: cancellationToken
                    )
                    .ConfigureAwait(false);
                return (new ModbusRegisterLine(serial, settings.Shorthand, ReadLimit.For(map), log), null);
            default:
                throw new ArgumentOutOfRangeException(nameof(address), address.Kind, "No such kind of line");
        }
    }

    // On a COM port there is an adapter; the status bar shows it as it names itself
    private static async Task<(IRegisterLine Line, MapEmulator? Emulator)> OpenCanAsync(
        DeviceMap map,
        MapCanLine can,
        LineAddress address,
        int emulatorId,
        CancellationToken cancellationToken
    )
    {
        switch (address.Kind)
        {
            case LineKind.Simulated:
                var emulator = new MapEmulator(map, address.Target, emulatorId);
                return (new CanRegisterLine(CanLine.OpenSimulated(emulator.Answer), can, "CAN"), emulator);
            case LineKind.Serial:
                var minInterval = TimeSpan.FromMilliseconds(can.Timing.MinRequestPeriodMs);
                var line = await CanLine
                    .OpenAsync(
                        address.Target,
                        address.Adapter,
                        minInterval: minInterval,
                        cancellationToken: cancellationToken
                    )
                    .ConfigureAwait(false);
                return (new CanRegisterLine(line, can, line.Bridge), null);
            default:
                throw new ArgumentOutOfRangeException(nameof(address), address.Kind, "No such kind of line");
        }
    }

    private static string RangeText(IEnumerable<int> ids) =>
        string.Join(", ", ids.Order().Select(DeviceMap.FormatAddress));
}

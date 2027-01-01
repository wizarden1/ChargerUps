using System.Text.Json.Serialization;

namespace ChargerUps.ModbusMap.Schema;

/// <summary>The buses the family speaks. One unit has one of them, by its order code: which, only its owner knows.</summary>
public sealed class MapTransport
{
    public MapLine? Modbus { get; init; }
    public MapCanLine? Can { get; init; }

    /// <summary>What the map describes, Modbus first: it is what a plain model has, CAN is the option.</summary>
    [JsonIgnore]
    public IReadOnlyList<MapBus> Buses =>
        [.. Modbus is null ? [] : new[] { MapBus.Modbus }, .. Can is null ? [] : new[] { MapBus.Can }];

    /// <summary>The addresses a unit can have on this bus.</summary>
    public MapSlaveIds AddressesOn(MapBus bus) => (bus == MapBus.Can ? Can?.Address : Modbus?.SlaveId) ?? new();
}

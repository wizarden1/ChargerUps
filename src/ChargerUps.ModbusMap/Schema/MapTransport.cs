using System.Text.Json.Serialization;

namespace ChargerUps.ModbusMap.Schema;

/// <summary>The lines a device speaks: Modbus when the map describes it, else CAN.</summary>
public sealed class MapTransport
{
    public MapLine? Modbus { get; init; }
    public MapCanLine? Can { get; init; }

    /// <summary>The addresses a device can have on the line the map is spoken over.</summary>
    [JsonIgnore]
    public MapSlaveIds Addresses => Modbus?.SlaveId ?? Can?.Address ?? new();
}

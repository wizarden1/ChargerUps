using System.Text.Json.Serialization;

namespace ChargerUps.ModbusMap.Schema;

/// <summary>A register on the CAN side: the command code that opens each frame, and how many value bytes follow it.</summary>
public sealed class MapCanCommand
{
    [JsonConverter(typeof(HexAddressConverter))]
    public required ushort Code { get; init; }
    public required int Bytes { get; init; }
}

using System.Text.Json.Serialization;
using ChargerUps.ModbusRtu;

namespace ChargerUps.ModbusMap.Schema;

public sealed class MapAddress
{
    [JsonPropertyName("addr"), JsonConverter(typeof(HexAddressConverter))]
    public required ushort Address { get; init; }
    public required int Words { get; init; }

    [JsonPropertyName("fc")]
    public required RegisterTable Table { get; init; }
}

using System.Text.Json.Serialization;
using ChargerUps.Shared.Catalog;

namespace ChargerUps.ModbusMap.Schema;

/// <summary>Bits of a bit register, or a byte/nibble of the scaling register.</summary>
public sealed class MapField
{
    public int Pos { get; init; }
    public int Len { get; init; }
    public bool? Supported { get; init; }
    public bool? Writable { get; init; }
    public string? Desc { get; init; }
    public string? Label { get; init; }
    public ParameterRole? Role { get; init; }
    public OrderedDictionary<string, int>? Values { get; init; }
    public int? Default { get; init; }
    public int Byte { get; init; }
    public Nibble? Nibble { get; init; }

    [JsonIgnore]
    public int Mask => ((1 << Len) - 1) << Pos;

    [JsonIgnore]
    public bool IsSupported => Supported != false;
}

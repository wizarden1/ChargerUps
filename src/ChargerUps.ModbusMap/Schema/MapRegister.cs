using System.Text.Json.Serialization;
using ChargerUps.Shared.Catalog;

namespace ChargerUps.ModbusMap.Schema;

public sealed class MapRegister
{
    public MapAddress? Modbus { get; init; }
    public MapCanCommand? Can { get; init; }
    public required RegisterType Type { get; init; }
    public required RegisterAccess Access { get; init; }
    public string? Section { get; init; }
    public ParameterRole? Role { get; init; }
    public bool Protect { get; init; }
    public string? Desc { get; init; }
    public string? Label { get; init; }
    public OrderedDictionary<string, MapField>? Fields { get; init; }
    public OrderedDictionary<string, int>? Values { get; init; }
    public double[]? Range { get; init; }
    public MapFactor? Factor { get; init; }
    public string? Unit { get; init; }
    public List<string>? Aliases { get; init; }
    public double? Default { get; init; }

    [JsonIgnore]
    public bool IsNumber => Type is RegisterType.U16 or RegisterType.S16;

    [JsonIgnore]
    public bool IsWritable => Access == RegisterAccess.RW;

    [JsonIgnore]
    public double NominalFactor => Factor?.Nominal ?? 1;

    /// <summary>How many words the map logic holds it in: as on Modbus, or the CAN value's bytes two to a word.</summary>
    [JsonIgnore]
    public int Words => Modbus?.Words ?? ((Can?.Bytes ?? 2) + 1) / 2;

    /// <summary>Where it stands in lists: by its Modbus address, else by its CAN code.</summary>
    [JsonIgnore]
    public int SortKey => Modbus?.Address ?? Can?.Code ?? 0;
}

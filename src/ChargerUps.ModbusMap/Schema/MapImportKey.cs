namespace ChargerUps.ModbusMap.Schema;

/// <summary>One key of a foreign file: the parameter it sets and, for a word or a code, the value name each one means.</summary>
public sealed class MapImportKey
{
    public string Name { get; init; } = "";

    public Dictionary<string, string>? Values { get; init; }
}

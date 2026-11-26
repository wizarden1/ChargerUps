namespace ChargerUps.ModbusMap.Schema;

/// <summary>How the map reads another program's settings file: which of the file's models are its own, which key is which parameter.</summary>
public sealed class MapImport
{
    public string? Desc { get; init; }

    /// <summary>The file's series code and the model name it starts, such as "20" and "DRS-480".</summary>
    public Dictionary<string, string> Series { get; init; } = new();

    /// <summary>The file's voltage code and the model name's end, such as "3" and "48".</summary>
    public Dictionary<string, string> Voltages { get; init; } = new();

    public OrderedDictionary<string, MapImportKey> Keys { get; init; } = new();
}

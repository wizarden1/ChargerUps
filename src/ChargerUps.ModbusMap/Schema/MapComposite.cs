namespace ChargerUps.ModbusMap.Schema;

/// <summary>A read-only text assembled from several registers, e.g. a 12-character model name.</summary>
public sealed class MapComposite
{
    public string? Label { get; init; }
    public string? Section { get; init; }
    public List<string> Parts { get; init; } = [];
}

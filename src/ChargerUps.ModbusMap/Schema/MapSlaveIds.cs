namespace ChargerUps.ModbusMap.Schema;

public sealed class MapSlaveIds
{
    public List<string> Range { get; init; } = [];
    public string? Default { get; init; }
    public Dictionary<string, string>? Hints { get; init; }

    /// <summary>How the device is given its address, such as the jumpers on a connector; the window's tip.</summary>
    public string? Set { get; init; }
}

namespace ChargerUps.ModbusMap.Schema;

public sealed class MapSimulation
{
    public Dictionary<string, string>? Ascii { get; init; }
    public Dictionary<string, string>? Bytes { get; init; }
    public Dictionary<string, int>? FactorCodes { get; init; }
    public Dictionary<string, double>? Readings { get; init; }
    public Dictionary<string, string>? Mirror { get; init; }
    public Dictionary<string, List<string>>? Flags { get; init; }
}

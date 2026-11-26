namespace ChargerUps.ModbusMap.Schema;

public sealed class MapFactor
{
    public string? Group { get; init; }
    public required double Nominal { get; init; }
    public string? Source { get; init; }
}

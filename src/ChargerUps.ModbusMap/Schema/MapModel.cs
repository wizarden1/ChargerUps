namespace ChargerUps.ModbusMap.Schema;

public sealed class MapModel
{
    public double? VoltageClass { get; init; }
    public Dictionary<string, double[]>? Ranges { get; init; }
    public Dictionary<string, double>? Defaults { get; init; }
}

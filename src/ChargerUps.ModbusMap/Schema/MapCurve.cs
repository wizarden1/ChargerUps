using ChargerUps.Shared.Catalog;

namespace ChargerUps.ModbusMap.Schema;

public sealed class MapCurve
{
    public Dictionary<ChargerRole, string> Roles { get; init; } = new();
    public MapCurvePreset? Preset { get; init; }
    public Dictionary<ChargeStage, string> Stages { get; init; } = new();
}

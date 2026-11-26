using ChargerUps.Shared.Catalog;

namespace ChargerUps.ModbusMap.Schema;

public sealed class MapBattery
{
    public Dictionary<ChargerRole, List<string>> Roles { get; init; } = new();
    public Dictionary<ChemistryClass, Dictionary<string, string>> Fixed { get; init; } = new();
    public List<MapNote> Notes { get; init; } = [];
}

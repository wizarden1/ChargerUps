using ChargerUps.Shared.Catalog;

namespace ChargerUps.ModbusMap.Schema;

public sealed class MapNote
{
    public string Id { get; init; } = "";
    public ChemistryClass? Class { get; init; }
    public string Text { get; init; } = "";
}

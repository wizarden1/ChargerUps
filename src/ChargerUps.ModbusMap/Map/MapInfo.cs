using ChargerUps.ModbusMap.Schema;

namespace ChargerUps.ModbusMap.Map;

public sealed record MapInfo(
    string Name,
    string Family,
    IReadOnlyList<MapBus> Buses,
    IReadOnlyList<string> Models,
    IReadOnlyList<string> Languages,
    string Path
);

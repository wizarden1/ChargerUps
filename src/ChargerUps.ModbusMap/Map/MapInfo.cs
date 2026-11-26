namespace ChargerUps.ModbusMap.Map;

public sealed record MapInfo(
    string Name,
    string Family,
    IReadOnlyList<string> Models,
    IReadOnlyList<string> Languages,
    string Path
);

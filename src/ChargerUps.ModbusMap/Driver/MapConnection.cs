namespace ChargerUps.ModbusMap.Driver;

/// <summary>How to reach a device: a map and a line; no SlaveId means probe the map's addresses.</summary>
public sealed record MapConnection(string Map, LineAddress Line, int? SlaveId = null, string? Language = null);

namespace ChargerUps.ModbusMap.Driver;

public sealed record FoundDevice(int SlaveId, string Address, string? Model, bool Known, string? Error);

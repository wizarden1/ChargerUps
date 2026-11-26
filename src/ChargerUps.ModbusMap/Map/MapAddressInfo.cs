namespace ChargerUps.ModbusMap.Map;

public sealed record MapAddressInfo(int SlaveId, string Address, string? Hint, bool IsDefault);

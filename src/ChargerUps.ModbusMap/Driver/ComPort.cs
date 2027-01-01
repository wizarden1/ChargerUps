namespace ChargerUps.ModbusMap.Driver;

/// <summary>A COM port and what is on it: the name alone does not tell an adapter from the port on the motherboard.</summary>
/// <param name="Device">As Windows names it, in Windows' own language; empty when it does not.</param>
public sealed record ComPort(string Name, string Device);

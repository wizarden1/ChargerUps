namespace ChargerUps.ModbusRtu;

/// <summary>How a serial line is set up. Data bits are not here: Modbus RTU always has 8.</summary>
public sealed record SerialSettings(int BaudRate, LineParity Parity = LineParity.None, int StopBits = 1);

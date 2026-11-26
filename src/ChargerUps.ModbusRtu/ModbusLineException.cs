using ChargerUps.Shared.Lines;

namespace ChargerUps.ModbusRtu;

/// <summary>A failure of the Modbus line; what it carries is <see cref="LineException"/>'s.</summary>
public class ModbusLineException(LineFault fault, string port, string detail, Exception? innerException = null)
    : LineException(fault, port, detail, innerException);

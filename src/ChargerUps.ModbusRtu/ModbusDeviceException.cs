using System.Globalization;
using ChargerUps.Shared.Lines;

namespace ChargerUps.ModbusRtu;

/// <summary>The device heard the request and refused it with a Modbus exception code.</summary>
public sealed class ModbusDeviceException(int code, int function, int address, Exception? innerException = null)
    : ModbusLineException(
        LineFault.Refused,
        "",
        string.Create(CultureInfo.InvariantCulture, $"code {code}, function 0x{function:X2}, address 0x{address:X4}"),
        innerException
    )
{
    public int Code { get; } = code;
    public int Function { get; } = function;
    public int Address { get; } = address;
}

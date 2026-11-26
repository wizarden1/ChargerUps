using ChargerUps.ModbusRtu;
using ChargerUps.Shared.Lines;
using ChargerUps.Shared.Text;

namespace ChargerUps.ModbusMap.Driver;

/// <summary>The transport's failures in the user's words; the transport itself speaks only to developers.</summary>
internal static class LineWords
{
    public static Phrase Of(LineException e) =>
        e switch
        {
            ModbusDeviceException d => new Phrase(
                "line.refused",
                ("code", d.Code),
                ("meaning", new Phrase(d.Code is >= 1 and <= 6 ? $"modbus.code.{d.Code}" : "modbus.code.other")),
                ("function", $"0x{d.Function:X2}"),
                ("address", $"0x{d.Address:X4}")
            ),
            _ => new Phrase(
                e.Fault switch
                {
                    LineFault.CannotOpen => "line.cannot-open",
                    LineFault.PortFailed => "line.port-failed",
                    LineFault.NoBridge => "line.no-bridge",
                    _ => "line.garbled",
                },
                ("port", e.Port),
                ("detail", e.Detail)
            ),
        };

    /// <summary>Address and port, for the message when nobody answers.</summary>
    public static Phrase Where(object address, object port) => new("line.where", ("address", address), ("port", port));
}

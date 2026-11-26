using ChargerUps.Shared.Lines;

namespace ChargerUps.Can;

/// <summary>A failure of the CAN line or the bridge it goes through; what it carries is <see cref="LineException"/>'s.</summary>
public class CanLineException(LineFault fault, string port, string detail, Exception? innerException = null)
    : LineException(fault, port, detail, innerException);

namespace ChargerUps.Shared.Lines;

/// <summary>
/// A line failed: the port would not open or went away, the far end refused, or the answer stayed garbled. Silence is a
/// TimeoutException. The message is for the developer; Fault, Port and Detail are what a caller words for its user.
/// </summary>
public class LineException(LineFault fault, string port, string detail, Exception? innerException = null)
    : Exception($"{fault} on {port}: {detail}", innerException)
{
    public LineFault Fault { get; } = fault;
    public string Port { get; } = port;

    /// <summary>The system's or the device's own words about it.</summary>
    public string Detail { get; } = detail;
}

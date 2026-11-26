namespace ChargerUps.Shared.Lines;

/// <summary>How a line failed, so a caller can say it in its own words.</summary>
public enum LineFault
{
    CannotOpen,
    PortFailed,
    Garbled,
    Refused,

    // The adapter between the port and the bus does not answer as it should: unplugged, another device, or hung
    NoBridge,
}

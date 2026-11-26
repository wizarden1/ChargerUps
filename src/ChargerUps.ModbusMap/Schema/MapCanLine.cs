namespace ChargerUps.ModbusMap.Schema;

/// <summary>A device's CAN side: the identifiers of its frames and the byte order of its numbers.</summary>
public sealed class MapCanLine
{
    public MapCanIds MessageId { get; init; } = new();

    /// <summary>The address in the identifiers' place of XX, as the device is set to.</summary>
    public MapSlaveIds Address { get; init; } = new();

    /// <summary>"little-endian" or "big-endian", for numbers; text and bytes go in their own order.</summary>
    public string? ByteOrder { get; init; }

    public MapTiming Timing { get; init; } = new();
}

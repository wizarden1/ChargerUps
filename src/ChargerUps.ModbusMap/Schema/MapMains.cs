namespace ChargerUps.ModbusMap.Schema;

/// <summary>What the map knows about the device's mains input.</summary>
public sealed class MapMains
{
    /// <summary>The flag raised while the mains are gone or out of range.</summary>
    public string? Lost { get; init; }
}

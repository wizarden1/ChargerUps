namespace ChargerUps.ModbusMap.Schema;

/// <summary>Identifier templates, the device's address in place of XX: "0x000C01XX".</summary>
public sealed class MapCanIds
{
    public string FromMaster { get; init; } = "";
    public string FromDevice { get; init; } = "";
}

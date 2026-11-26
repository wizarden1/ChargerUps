using ChargerUps.ModbusMap.Map;

namespace ChargerUps.ModbusMap.Driver;

/// <summary>How many words one read may cover; dropped to one register per request when the device refuses a block.</summary>
internal sealed class ReadLimit(int maxWords)
{
    public int MaxWords { get; set; } = maxWords;

    public static ReadLimit For(DeviceMap map) => new(map.Data.Transport.Modbus?.MaxReadWords ?? 1);
}

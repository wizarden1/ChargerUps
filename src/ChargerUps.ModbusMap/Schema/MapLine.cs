using System.Text.Json.Serialization;
using ChargerUps.ModbusRtu;

namespace ChargerUps.ModbusMap.Schema;

public sealed class MapLine
{
    public int Baud { get; init; }
    public int DataBits { get; init; }
    public LineParity? Parity { get; init; }
    public int StopBits { get; init; }
    public MapSlaveIds SlaveId { get; init; } = new();
    public MapTiming Timing { get; init; } = new();

    /// <summary>How many words one read may cover; absent means one register per request.</summary>
    public int? MaxReadWords { get; init; }

    /// <summary>The line is the map's too: a device set to even parity is described there, not in code.</summary>
    [JsonIgnore]
    public SerialSettings Settings => new(Baud, Parity ?? LineParity.None, StopBits);

    /// <summary>The usual shorthand: 115200 8N1.</summary>
    [JsonIgnore]
    public string Shorthand => $"{Baud} {DataBits}{Settings.Parity.ToString()[0]}{StopBits}";
}

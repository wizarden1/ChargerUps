using System.Text.Json.Serialization;
using ChargerUps.Shared.Rules;

namespace ChargerUps.ModbusMap.Schema;

public sealed class MapRule
{
    public required string Left { get; init; }

    [JsonConverter(typeof(RuleOpConverter))]
    public required RuleOp Op { get; init; }
    public required string Right { get; init; }
    public string? Source { get; init; }
}

using System.Text.Json;
using System.Text.Json.Serialization;
using ChargerUps.Shared.Rules;

namespace ChargerUps.ModbusMap.Schema;

internal sealed class RuleOpConverter : JsonConverter<RuleOp>
{
    public override RuleOp Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        var text = reader.TokenType == JsonTokenType.String ? reader.GetString() : null;
        try
        {
            return Rule.ParseOp(text ?? "");
        }
        catch (FormatException e)
        {
            throw new JsonException(e.Message);
        }
    }

    public override void Write(Utf8JsonWriter writer, RuleOp value, JsonSerializerOptions options) =>
        writer.WriteStringValue(Rule.OpToText(value));
}

using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ChargerUps.ModbusMap.Schema;

/// <summary>Register addresses are written as hex text in the map: "0x00B1".</summary>
internal sealed class HexAddressConverter : JsonConverter<ushort>
{
    public override ushort Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        var text = reader.TokenType == JsonTokenType.String ? reader.GetString() : null;
        if (
            text is not null
            && text.StartsWith("0x", StringComparison.OrdinalIgnoreCase)
            && ushort.TryParse(text.AsSpan(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var address)
        )
        {
            return address;
        }

        throw new JsonException($"'{text}' is not a register address such as 0x00B1");
    }

    public override void Write(Utf8JsonWriter writer, ushort value, JsonSerializerOptions options) =>
        writer.WriteStringValue($"0x{value:X4}");
}

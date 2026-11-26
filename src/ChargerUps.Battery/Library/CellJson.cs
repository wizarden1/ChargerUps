using System.Text.Json;

namespace ChargerUps.Battery.Library;

/// <summary>A property of a library entry, or null when it is absent or of another kind.</summary>
internal static class CellJson
{
    public static string? Text(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    public static double? Number(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDouble() : null;
}

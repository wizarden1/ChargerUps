using System.Text.Json;

namespace ChargerUps.Battery.Library;

/// <summary>One entry of a library file as written, with what is wrong with it.</summary>
internal sealed record CellEntry(string File, string Id, JsonElement Raw, List<string> Problems);

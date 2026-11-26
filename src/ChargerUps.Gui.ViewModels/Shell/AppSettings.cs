using System.Text.Json;
using System.Text.Json.Serialization;

namespace ChargerUps.Gui.ViewModels.Shell;

/// <summary>
/// What the window keeps between runs: its language, how it last connected (only the chosen kind's own address,
/// and an address on the bus only when typed by hand) and its size. Any field may be missing; missing ones are not written.
/// </summary>
public sealed record AppSettings(
    string? Language = null,
    string? Map = null,
    string? Connection = null,
    string? Port = null,
    string? SimulatorModel = null,
    string? Address = null,
    WindowSize? Window = null
)
{
    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    /// <summary>A missing or empty file is no settings, so an empty file is enough to make a copy portable.</summary>
    public static AppSettings Load(string path)
    {
        var text = File.Exists(path) ? File.ReadAllText(path) : "";
        return string.IsNullOrWhiteSpace(text)
            ? new AppSettings()
            : JsonSerializer.Deserialize<AppSettings>(text, Json) ?? new AppSettings();
    }

    public void Save(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        File.WriteAllText(path, JsonSerializer.Serialize(this, Json) + "\n");
    }
}

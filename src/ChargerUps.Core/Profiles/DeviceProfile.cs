using System.IO.Enumeration;
using System.Text.Json;
using ChargerUps.Shared.Data;
using ChargerUps.Shared.Device;
using ChargerUps.Shared.Errors;
using ChargerUps.Shared.Text;

namespace ChargerUps.Core.Profiles;

/// <summary>What to write into a device (target + set) and what the source unit was; the file format is shared with PowerShell.</summary>
public sealed record DeviceProfile(
    string Path,
    string? Name,
    IReadOnlyList<string> Target,
    IReadOnlyList<KeyValuePair<string, ParameterValue>> Changes
)
{
    public static DeviceProfile Read(string path) => DataFile.Load(path, "file.profile", text =>
        {
            using var doc = JsonDocument.Parse(text);
            var root = doc.RootElement;
            if (
                root.ValueKind != JsonValueKind.Object
                || !root.TryGetProperty("target", out var target)
                || target.ValueKind is JsonValueKind.Null
            )
            {
                throw new ChargerUpsException(new Phrase("profile.no-target", ("path", path)));
            }

            IEnumerable<JsonElement> listed =
                target.ValueKind == JsonValueKind.Array ? target.EnumerateArray() : [target];
            var targets = listed
                .Select(t =>
                    t.ValueKind == JsonValueKind.String
                        ? t.GetString()!
                        : throw new ChargerUpsException(new Phrase("profile.bad-target", ("path", path)))
                )
                .ToList();
            if (
                !root.TryGetProperty("set", out var set)
                || set.ValueKind != JsonValueKind.Object
                || !set.EnumerateObject().Any()
            )
            {
                throw new ChargerUpsException(new Phrase("profile.empty-set", ("path", path)));
            }

            return new DeviceProfile(path, Text(root, "name"), targets, Values(set))
            {
                Facts = SourceFacts(root),
                Description = Text(root, "description"),
            };
        });

    /// <summary>Why the values are what they are, in the author's words; the program only carries it.</summary>
    public string? Description { get; init; }

    /// <summary>What the unit the profile was taken from said about itself (firmware, region…); empty when not recorded.</summary>
    public IReadOnlyList<KeyValuePair<string, ParameterValue>> Facts { get; init; } = [];

    private static string? Text(JsonElement root, string key) =>
        root.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    private static List<KeyValuePair<string, ParameterValue>> SourceFacts(JsonElement root) =>
        root.TryGetProperty("device", out var device) && device.ValueKind == JsonValueKind.Object ? Values(device) : [];

    private static List<KeyValuePair<string, ParameterValue>> Values(JsonElement block) =>
        [
            .. block
                .EnumerateObject()
                .Select(p => new KeyValuePair<string, ParameterValue>(
                    p.Name,
                    p.Value.ValueKind switch
                    {
                        JsonValueKind.Number => p.Value.GetDouble(),
                        _ => p.Value.ToString(),
                    }
                )),
        ];

    /// <summary>A target is a model or a wildcard pattern such as DRS-*-48.</summary>
    public bool Fits(string model) => Target.Any(t => Like(model, t));

    // * and ? as in file names: a linear match, no regex built from what a file says
    internal static bool Like(string value, string pattern) =>
        FileSystemName.MatchesSimpleExpression(pattern, value, ignoreCase: true);
}

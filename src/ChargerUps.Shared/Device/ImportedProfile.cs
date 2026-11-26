using ChargerUps.Shared.Text;

namespace ChargerUps.Shared.Device;

/// <summary>A foreign file read as a profile: what to write, for which model, and what was left out and why.</summary>
public sealed record ImportedProfile(
    string? Name,
    IReadOnlyList<string> Target,
    IReadOnlyList<KeyValuePair<string, ParameterValue>> Changes,
    IReadOnlyList<Phrase> Notes
);

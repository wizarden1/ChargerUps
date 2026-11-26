using ChargerUps.Shared.Device;
using ChargerUps.Shared.Text;

namespace ChargerUps.Core.Profiles;

public sealed record CompareRow(
    string Name,
    string Label,
    ParameterValue? Current,
    ParameterValue Desired,
    string? Unit,
    bool Change,
    IReadOnlyList<Phrase> Problems
);

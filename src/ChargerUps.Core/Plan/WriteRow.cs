using ChargerUps.Shared.Device;
using ChargerUps.Shared.Text;

namespace ChargerUps.Core.Plan;

public sealed record WriteRow(
    string Name,
    string Label,
    ParameterValue? Current,
    ParameterValue Desired,
    string? Unit,
    WriteStatus Status,
    Phrase? Message
);

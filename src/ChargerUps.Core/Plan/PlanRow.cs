using ChargerUps.Shared.Catalog;
using ChargerUps.Shared.Device;

namespace ChargerUps.Core.Plan;

public sealed record PlanRow(
    string Name,
    string Label,
    ParameterKind Kind,
    ParameterValue? Current,
    ParameterValue Desired,
    string? Unit,
    double? Step,
    bool Changed
);

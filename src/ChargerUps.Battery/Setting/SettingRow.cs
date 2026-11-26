using ChargerUps.Shared.Catalog;
using ChargerUps.Shared.Device;

namespace ChargerUps.Battery.Setting;

/// <summary>
/// One charger parameter for one battery target; a fixed setting of the chemistry class has no role.
/// Value is what would be written; Limit is the range end or the rule that Reason points at.
/// </summary>
public sealed record SettingRow(
    ChargerRole? Role,
    string? Name,
    string? Label,
    ParameterValue? Wanted,
    ParameterValue? Value,
    string? Unit,
    SettingStatus Status,
    SettingReason? Reason,
    ParameterValue? Limit
);

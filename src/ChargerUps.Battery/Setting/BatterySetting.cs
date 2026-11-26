using ChargerUps.Battery.Plan;
using ChargerUps.Shared.Catalog;
using ChargerUps.Shared.Device;

namespace ChargerUps.Battery.Setting;

public sealed record BatterySetting(
    BatteryPlan Plan,
    IReadOnlyList<SettingRow> Rows,
    bool CanApply,
    IReadOnlyList<KeyValuePair<string, ParameterValue>> Values,
    IReadOnlyList<BatteryNote> Notes
);

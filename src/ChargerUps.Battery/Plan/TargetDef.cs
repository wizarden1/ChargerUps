using ChargerUps.Battery.Library;
using ChargerUps.Shared.Catalog;

namespace ChargerUps.Battery.Plan;

/// <summary>Where a target's value comes from: the user's own choice, the library's figure, and for currents its C-rate.</summary>
internal sealed record TargetDef(
    ChargerRole Role,
    TargetKind Kind,
    SafeDirection Safe,
    Func<PlanChoices, double?> Own,
    Func<CellSpec, double?> Given,
    Func<CellSpec, double?>? Rate = null
);

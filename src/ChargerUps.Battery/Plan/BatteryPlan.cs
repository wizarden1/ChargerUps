using ChargerUps.Battery.Library;
using ChargerUps.Shared.Catalog;

namespace ChargerUps.Battery.Plan;

public sealed record BatteryPlan(
    CellSpec Cell,
    int Series,
    int Parallel,
    ChemistryClass Class,
    double? CapacityAh,
    TempComp? TempComp,
    IReadOnlyList<PlanItem> Items,
    IReadOnlyList<PlanMessage> Errors,
    IReadOnlyList<PlanMessage> Warnings
)
{
    public PlanItem this[ChargerRole role] => Items.Single(i => i.Role == role);
}

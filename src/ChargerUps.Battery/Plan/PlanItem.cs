using ChargerUps.Shared.Catalog;

namespace ChargerUps.Battery.Plan;

/// <summary>One battery-level target. Value is for the whole battery; Library is what the library alone would give.</summary>
public sealed record PlanItem(
    ChargerRole Role,
    TargetKind Kind,
    double? PerCell,
    double? Value,
    double? Library,
    double? LibraryC,
    string Unit,
    PlanSource? Source,
    SafeDirection Safe
);

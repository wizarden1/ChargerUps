namespace ChargerUps.Battery.Plan;

/// <summary>Own choices instead of the library: volts per cell, amps for the whole battery.</summary>
public sealed record PlanChoices(
    double? ChargeV = null,
    double? FloatV = null,
    double? CutoffV = null,
    double? ChargeA = null,
    double? TaperA = null
);

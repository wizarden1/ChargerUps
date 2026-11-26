namespace ChargerUps.Shared.Catalog;

/// <summary>Which parameter is which point of the charge curve.</summary>
public sealed record CurveInfo(IReadOnlyDictionary<ChargerRole, string> Roles, string? Preset, string? Programmable)
{
    /// <summary>The flag that says the charger is in each stage; empty when the driver cannot tell.</summary>
    public IReadOnlyDictionary<ChargeStage, string> Stages { get; init; } = new Dictionary<ChargeStage, string>();
}

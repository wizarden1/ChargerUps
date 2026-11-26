namespace ChargerUps.Shared.Catalog;

/// <summary>Battery wizard: extra roles, fixed settings per chemistry class, hardware notes.</summary>
public sealed record BatteryInfo(
    IReadOnlyDictionary<ChargerRole, IReadOnlyList<string>> Roles,
    IReadOnlyDictionary<ChemistryClass, IReadOnlyDictionary<string, string>> Fixed,
    IReadOnlyList<BatteryNote> Notes
);

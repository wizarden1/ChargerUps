namespace ChargerUps.Shared.Catalog;

/// <summary>Models a profile saved from this device may target.</summary>
public sealed record ProfileTarget(IReadOnlyList<string> Models);

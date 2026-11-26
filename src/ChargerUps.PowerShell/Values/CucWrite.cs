using ChargerUps.Core.Plan;

namespace ChargerUps.PowerShell.Values;

/// <summary>One parameter of a write: what the unit held, what was asked, and how it went.</summary>
public sealed record CucWrite(string Name, object? Before, object After, WriteStatus Status, string? Message);

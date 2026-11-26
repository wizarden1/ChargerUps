namespace ChargerUps.Shared.Device;

/// <summary>A kind of foreign file: its name as the other program calls it and the pattern its files match.</summary>
public sealed record ImportKind(string Name, string Pattern);

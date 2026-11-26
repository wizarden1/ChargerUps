namespace ChargerUps.Gui.ViewModels.Profile;

/// <summary>Models a profile saved from this device may target.</summary>
public sealed record TargetItem(string Text, IReadOnlyList<string> Models);

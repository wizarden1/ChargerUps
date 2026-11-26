namespace ChargerUps.Gui.ViewModels.Monitor;

/// <summary>A stretch without mains, from the first sample that saw it gone to the first that saw it back; open while it lasts.</summary>
public sealed record OutageSpan(double Start, double? End);

namespace ChargerUps.Gui.ViewModels.Curve;

/// <summary>One settings row as the curve sees it.</summary>
public sealed record CurveInput(string Name, string? Value, bool Picked, string? Proposed);

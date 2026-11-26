namespace ChargerUps.Gui.ViewModels.Curve;

/// <summary>Schematic in data units: X is stage time, one unit per stage (not to scale), Y is volts or amps.</summary>
public sealed record CurveShape(IReadOnlyList<CurvePoint> Voltage, IReadOnlyList<CurvePoint> Current);

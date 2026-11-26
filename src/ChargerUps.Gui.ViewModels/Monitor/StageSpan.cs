using ChargerUps.Shared.Catalog;

namespace ChargerUps.Gui.ViewModels.Monitor;

/// <summary>A stretch of time the charger spent in one stage, from sample to sample, as OLE dates.</summary>
public sealed record StageSpan(ChargeStage Stage, double Start, double End);

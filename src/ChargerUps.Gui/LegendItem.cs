namespace ChargerUps.Gui;

/// <summary>
/// One entry of a chart legend. One with a key can be clicked to hide or show what it names; an upright swatch stands
/// for a marker line rather than a band.
/// </summary>
internal sealed record LegendItem(
    ScottPlot.Color Color,
    string Text,
    string? Key = null,
    bool Off = false,
    bool Upright = false
);

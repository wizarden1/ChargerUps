using ChargerUps.Shared.Rules;

namespace ChargerUps.Shared.Catalog;

/// <summary>Everything a driver says about the connected device. Optional blocks default to empty.</summary>
public sealed record DeviceCatalog
{
    private readonly IReadOnlyList<ProfileTarget>? _targets;

    public required string Driver { get; init; }
    public required string Family { get; init; }
    public required string Model { get; init; }
    public required IReadOnlyList<Parameter> Parameters { get; init; }
    public IReadOnlyList<ProfileTarget> Targets
    {
        get => _targets ?? [new ProfileTarget([Model])];
        init => _targets = value;
    }
    public IReadOnlyList<CatalogSection> Sections { get; init; } = [];
    public IReadOnlyList<CatalogGroup> Groups { get; init; } = [];
    public IReadOnlyList<Rule> Rules { get; init; } = [];
    public IReadOnlyList<string> Monitor { get; init; } = [];
    public CurveInfo? Curve { get; init; }

    /// <summary>The flag raised while the mains are gone or out of range; the monitoring chart marks those stretches.</summary>
    public string? MainsLost { get; init; }
    public BatteryInfo? Battery { get; init; }

    public Parameter? Find(string name) => Parameters.FirstOrDefault(p => p.Answers(name));
}

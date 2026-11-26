using ChargerUps.Shared.Device;

namespace ChargerUps.Shared.Catalog;

/// <summary>
/// One parameter as a driver describes it. What a driver leaves out has its default built into the type,
/// so nobody downstream guesses: label and group fall back to the name, the role follows from access and kind.
/// </summary>
public sealed record Parameter
{
    private readonly string? _label;
    private readonly string? _group;
    private readonly ParameterRole? _role;

    public required string Name { get; init; }
    public required ParameterKind Kind { get; init; }
    public string Label
    {
        get => string.IsNullOrEmpty(_label) ? Name : _label;
        init => _label = value;
    }
    public string Group
    {
        get => string.IsNullOrEmpty(_group) ? Name : _group;
        init => _group = value;
    }
    public bool Writable { get; init; }
    public bool Protected { get; init; }
    public ParameterRole Role
    {
        get =>
            _role
            ?? (
                Writable && !Protected ? ParameterRole.Setting
                : Kind == ParameterKind.Text ? ParameterRole.Info
                : ParameterRole.Telemetry
            );
        init => _role = value;
    }
    public string? Section { get; init; }
    public IReadOnlyList<string> Aliases { get; init; } = [];
    public string? Unit { get; init; }
    public double? Min { get; init; }
    public double? Max { get; init; }
    public double? Step { get; init; }
    public IReadOnlyList<string> Values { get; init; } = [];
    public ParameterValue? Default { get; init; }
    public string? Description { get; init; }

    public bool Answers(string name) =>
        string.Equals(Name, name, StringComparison.OrdinalIgnoreCase)
        || Aliases.Contains(name, StringComparer.OrdinalIgnoreCase);
}

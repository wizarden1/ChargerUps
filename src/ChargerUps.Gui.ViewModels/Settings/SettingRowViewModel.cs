using ChargerUps.Gui.ViewModels.Curve;
using ChargerUps.Gui.ViewModels.Shell;
using ChargerUps.Shared.Catalog;
using ChargerUps.Shared.Device;
using ChargerUps.Shared.Text;
using CommunityToolkit.Mvvm.ComponentModel;

namespace ChargerUps.Gui.ViewModels.Settings;

/// <summary>
/// A device setting: its value in the device («Device») and in the open profile («In profile»),
/// whether to write the difference and how the write went.
/// </summary>
public sealed partial class SettingRowViewModel : ObservableObject
{
    public const string Unknown = "Unknown";
    public const string Waiting = "Waiting";

    /// <summary>Every status a row can hold; the window shows each through its word.</summary>
    public static IReadOnlyList<string> Statuses { get; } =
    [Unknown, .. Enum.GetValues<ApplyStatus>().Select(StatusOf)];

    /// <summary>The list's way to take a parameter out of the profile; no enum value is a dash.</summary>
    public const string NotInProfile = "—";

    // Value names, not parameter names: any driver's off/on list reads as a tick
    private const string On = "on";
    private const string Off = "off";

    private readonly SettingsViewModel _owner;

    /// <summary>A driver step as a row's status; OK and ERROR also color the cell.</summary>
    public static string StatusOf(ApplyStatus step) =>
        step switch
        {
            ApplyStatus.Ok => "OK",
            ApplyStatus.Error => "ERROR",
            _ => step.ToString(),
        };

    internal SettingRowViewModel(SettingsViewModel owner, Parameter parameter, string section)
    {
        _owner = owner;
        Parameter = parameter;
        Relabel(parameter, section);
    }

    public Parameter Parameter { get; private set; }
    public string Name => Parameter.Name;
    public string? Unit => Parameter.Unit;
    public bool IsEnum => Parameter.Kind == ParameterKind.Enum;

    /// <summary>A list of exactly off and on shows as a tick; any other list, save/nosave among them, stays a list.</summary>
    public bool IsSwitch =>
        IsEnum && Parameter.Values.Count == 2 && Spelled(On) is not null && Spelled(Off) is not null;

    public bool IsList => IsEnum && !IsSwitch;

    /// <summary>«Device» as a tick once the device answered; until then an empty text like any other row.</summary>
    public bool ShowValueTick => IsSwitch && OnOff(Value) is not null;

    public bool ValueOn => OnOff(Value) == true;

    // «In profile» shows one editor once the parameter is in the profile, a «+» until then
    public bool ShowProfileText => !IsEnum && InProfileSet;
    public bool ShowProfileList => IsList && InProfileSet;
    public bool ShowProfileTick => IsSwitch && InProfileSet;

    /// <summary>Not in the profile: a click brings it in as the device holds it, then the editor changes it.</summary>
    public bool ShowProfileAdd => !InProfileSet;

    /// <summary>Only a value the device answered can be brought in.</summary>
    public bool CanAdd => !string.IsNullOrEmpty(Value);

    public bool ProfileOn
    {
        get => OnOff(InProfile) == true;
        set => InProfile = Spelled(value ? On : Off);
    }

    public IReadOnlyList<string> Options => [NotInProfile, .. Parameter.Values];

    /// <summary>
    /// «In profile» of a list parameter. Always one of the options, never null: a list box handed a value it does not hold
    /// pushes null back. The closed box shows «not in the profile» as empty, like an empty text cell.
    /// </summary>
    public string? ProfileChoice
    {
        get => InProfileSet ? InProfile : NotInProfile;
        set => InProfile = value == NotInProfile ? null : value;
    }
    public string LabelTip => string.IsNullOrEmpty(Description) ? Name : $"{Name}\n{Description}";

    public string Range =>
        Parameter.Kind == ParameterKind.Enum ? string.Join(" | ", Parameter.Values)
        : Parameter.Min is { } min ? $"{UiText.Show(min)} .. {UiText.Show(Parameter.Max)}"
        : "";

    [ObservableProperty]
    private string _section = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(LabelTip))]
    private string _label = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(LabelTip))]
    private string? _description;

    /// <summary>«Device»: what the device holds, as last read.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Change), nameof(ShowValueTick), nameof(ValueOn), nameof(CanAdd))]
    private string? _value;

    /// <summary>«In profile»: empty means the parameter is not in the profile.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(
        nameof(Change),
        nameof(InProfileSet),
        nameof(ProfileChoice),
        nameof(ShowProfileText),
        nameof(ShowProfileList),
        nameof(ShowProfileTick),
        nameof(ShowProfileAdd),
        nameof(ProfileOn)
    )]
    private string? _inProfile;

    /// <summary>Why «In profile» is not acceptable as typed; checked on every edit.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Problem))]
    private string? _profileError;

    /// <summary>What the map's rules say about the profile as a whole, from the core's check against the device.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Problem), nameof(RuleProblem))]
    private IReadOnlyList<Phrase>? _ruleProblems;

    /// <summary>«Write»: only a row with something to write can be ticked.</summary>
    [ObservableProperty]
    private bool _select;

    /// <summary>
    /// Empty when not in the profile; Unknown while nothing was done with the value, then Waiting, Writing, Reading, OK or ERROR.
    /// </summary>
    [ObservableProperty]
    private string _status = "";

    /// <summary>Why the write failed, as the tooltip of the status.</summary>
    [ObservableProperty]
    private string? _error;

    public bool InProfileSet => !string.IsNullOrWhiteSpace(InProfile);

    /// <summary>The profile holds a value the device does not.</summary>
    public bool Change => InProfileSet && !Same(Value, InProfile);

    public string Problem =>
        string.Join("; ", new[] { ProfileError, RuleProblem }.Where(p => !string.IsNullOrEmpty(p)));

    /// <summary>The rules' objections, said in the window's language when shown.</summary>
    public string? RuleProblem => RuleProblems is { Count: > 0 } said ? string.Join("; ", said) : null;

    partial void OnInProfileChanged(string? value)
    {
        ProfileError = InProfileSet ? Check(Parameter, value) : null;
        RuleProblems = null;
        Status = InProfileSet ? Unknown : "";
        Error = null;
        _owner.InProfileEdited(this);
    }

    partial void OnValueChanged(string? value)
    {
        if (!Change)
        {
            Select = false;
        }
    }

    partial void OnSelectChanged(bool value)
    {
        if (value && !Change)
        {
            Select = false;
        }
    }

    public static string? Check(Parameter parameter, string? text)
    {
        if (parameter.Kind == ParameterKind.Enum)
        {
            return parameter.Values.Contains(text ?? "")
                ? null
                : Lang.T("settings.allowed", ("values", string.Join(", ", parameter.Values)));
        }

        if (UiText.ParseNumber(text) is not { } v)
        {
            return Lang.T("settings.need-number");
        }

        if (parameter.Min is { } min && parameter.Max is { } max && (v < min || v > max))
        {
            return Lang.T("settings.out-of-range", ("min", UiText.Show(min)), ("max", UiText.Show(max)));
        }

        return null;
    }

    // Numbers by value, so 54 and 54,0 match; names of values regardless of case
    internal static bool Same(string? a, string? b) =>
        UiText.ParseNumber(a) is { } x && UiText.ParseNumber(b) is { } y
            ? x == y
            : string.Equals(a?.Trim(), b?.Trim(), StringComparison.OrdinalIgnoreCase);

    /// <summary>What goes into the profile file: a number for numbers, the value name otherwise.</summary>
    internal ParameterValue ProfileValue() =>
        Parameter.Kind == ParameterKind.Number && UiText.ParseNumber(InProfile) is { } number
            ? number
            : (InProfile ?? "").Trim();

    /// <summary>A profile value as the cell shows it: an enum name in the map's spelling, a number the window's way.</summary>
    internal string Shown(ParameterValue value) =>
        value is ParameterValue.Text t && IsEnum
            ? Parameter.Values.FirstOrDefault(v => string.Equals(v, t.Value, StringComparison.OrdinalIgnoreCase))
                ?? t.Value
            : UiText.Show(value);

    private string? Spelled(string name) =>
        Parameter.Values.FirstOrDefault(v => string.Equals(v, name, StringComparison.OrdinalIgnoreCase));

    private static bool? OnOff(string? text) =>
        string.Equals(text?.Trim(), On, StringComparison.OrdinalIgnoreCase) ? true
        : string.Equals(text?.Trim(), Off, StringComparison.OrdinalIgnoreCase) ? false
        : null;

    internal void Reword() => OnPropertyChanged(nameof(Problem));

    internal CurveInput ToCurveInput() => new(Name, Value, InProfileSet, InProfile);

    internal void Relabel(Parameter parameter, string section)
    {
        Parameter = parameter;
        Label = parameter.Label;
        Section = section;
        Description = parameter.Description;
    }
}

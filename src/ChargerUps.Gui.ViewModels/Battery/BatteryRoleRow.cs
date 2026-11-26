using ChargerUps.Battery.Plan;
using ChargerUps.Shared.Catalog;
using CommunityToolkit.Mvvm.ComponentModel;

namespace ChargerUps.Gui.ViewModels.Battery;

/// <summary>One battery target: library value, own entry, battery value, what goes to the device.</summary>
public sealed partial class BatteryRoleRow : ObservableObject
{
    private readonly BatteryViewModel _owner;

    internal BatteryRoleRow(BatteryViewModel owner, ChargerRole role, string text, string unit, TargetKind kind)
    {
        _owner = owner;
        Role = role;
        Text = text;
        BaseUnit = unit;
        Kind = kind;
        Unit = unit;
    }

    public ChargerRole Role { get; }
    public string Text { get; }
    public string BaseUnit { get; }
    public TargetKind Kind { get; }

    [ObservableProperty]
    private string _library = "";

    /// <summary>«Own»: overrides the library; volts per cell or block, amps for the whole battery.</summary>
    [ObservableProperty]
    private string? _own;

    [ObservableProperty]
    private string? _ownError;

    [ObservableProperty]
    private string _unit = "";

    [ObservableProperty]
    private string _battery = "";

    [ObservableProperty]
    private string _device = "";

    /// <summary>Which parameters take this value, as the tooltip of «To the unit».</summary>
    [ObservableProperty]
    private string _deviceNames = "";

    [ObservableProperty]
    private string _status = "";

    /// <summary>Something here stops the pick from being used.</summary>
    [ObservableProperty]
    private bool _blocks;

    partial void OnOwnChanged(string? value) => _owner.Update();
}

using ChargerUps.Shared.Catalog;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ChargerUps.Gui.ViewModels.Control;

/// <summary>One command of the driver: what the device holds now and a button per value it can be given.</summary>
public sealed partial class CommandRowViewModel : ObservableObject
{
    public CommandRowViewModel(ControlViewModel owner, Parameter p)
    {
        Name = p.Name;
        _label = p.Label;
        _description = p.Description ?? "";
        Choices = [.. p.Values.Select(v => new CommandChoice(v, new AsyncRelayCommand(() => owner.RunAsync(this, v))))];
    }

    public string Name { get; }
    public IReadOnlyList<CommandChoice> Choices { get; }

    /// <summary>A command that is not a list of values: shown, not offered, until the window learns its kind.</summary>
    public bool Unsupported => Choices.Count == 0;

    [ObservableProperty]
    private string _label;

    [ObservableProperty]
    private string _description;

    [ObservableProperty]
    private string _value = "";

    partial void OnValueChanged(string value)
    {
        foreach (var c in Choices)
        {
            c.IsCurrent = string.Equals(c.Value, value, StringComparison.OrdinalIgnoreCase);
        }
    }
}

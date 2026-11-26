using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ChargerUps.Gui.ViewModels.Control;

/// <summary>One value a command can be given, as a button; the value the device holds now is not offered.</summary>
public sealed partial class CommandChoice(string value, IAsyncRelayCommand run) : ObservableObject
{
    public string Value { get; } = value;
    public IAsyncRelayCommand Run { get; } = run;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanRun))]
    private bool _isCurrent;

    public bool CanRun => !IsCurrent;
}

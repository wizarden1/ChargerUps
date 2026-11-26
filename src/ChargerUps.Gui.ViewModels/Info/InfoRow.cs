using CommunityToolkit.Mvvm.ComponentModel;

namespace ChargerUps.Gui.ViewModels.Info;

/// <summary>A passport line; Name is empty for facts about the connection rather than the device.</summary>
public sealed partial class InfoRow : ObservableObject
{
    public InfoRow(string label, string value, string name = "")
    {
        Label = label;
        Value = value;
        Name = name;
    }

    public string Name { get; }

    /// <summary>The window's own word for a connection fact, so a language switch rewords it.</summary>
    public string? TextId { get; init; }

    [ObservableProperty]
    private string _label = "";

    [ObservableProperty]
    private string _value = "";
}

using ChargerUps.Core.Monitor;
using CommunityToolkit.Mvvm.ComponentModel;

namespace ChargerUps.Gui.ViewModels.Monitor;

/// <summary>A value to watch in the tree.</summary>
public sealed partial class MonitorNode : ObservableObject
{
    internal MonitorNode(MonitorSection section, MonitorItem item)
    {
        Section = section;
        Item = item;
        Label = item.Label;
    }

    public MonitorSection Section { get; }
    public MonitorItem Item { get; internal set; }
    public string Name => Item.Name;

    [ObservableProperty]
    private string _label = "";

    [ObservableProperty]
    private bool _isChecked;

    partial void OnIsCheckedChanged(bool value) => Section.ChildChanged();
}

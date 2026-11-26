using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;

namespace ChargerUps.Gui.ViewModels.Monitor;

/// <summary>A section of the tree: ticked when all its values are, ticking it ticks them all.</summary>
public sealed partial class MonitorSection : ObservableObject
{
    private readonly MonitorViewModel _owner;
    private bool _updating;

    internal MonitorSection(MonitorViewModel owner, string id, string label)
    {
        _owner = owner;
        Id = id;
        Label = label;
    }

    public string Id { get; }
    public ObservableCollection<MonitorNode> Items { get; } = [];

    [ObservableProperty]
    private string _label = "";

    /// <summary>Null when only some values are ticked.</summary>
    public bool? IsChecked
    {
        get =>
            Items.All(i => i.IsChecked) ? true
            : Items.Any(i => i.IsChecked) ? null
            : false;
        set
        {
            _updating = true;
            foreach (var i in Items)
            {
                i.IsChecked = value == true;
            }

            _updating = false;
            OnPropertyChanged();
            _owner.SelectionChanged();
        }
    }

    internal void ChildChanged()
    {
        if (_updating)
        {
            return;
        }

        OnPropertyChanged(nameof(IsChecked));
        _owner.SelectionChanged();
    }
}

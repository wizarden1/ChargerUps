using System.Collections.ObjectModel;
using ChargerUps.Gui.ViewModels.Shell;
using ChargerUps.Shared.Catalog;
using ChargerUps.Shared.Device;
using ChargerUps.Shared.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ChargerUps.Gui.ViewModels.Info;

/// <summary>«Device»: identity and connection facts.</summary>
public sealed partial class InfoViewModel : ObservableObject
{
    private readonly MainViewModel _shell;

    private InfoRow? _language;

    public ObservableCollection<InfoRow> Rows { get; } = [];

    public InfoViewModel(MainViewModel shell) => _shell = shell;

    [RelayCommand]
    private Task Read() => _shell.RunAsync(Lang.T("op.read-info"), ReadAsync);

    public async Task ReadAsync()
    {
        var session = _shell.Session ?? throw MainViewModel.NotConnected();
        var info = session.Catalog.Parameters.Where(p => p.Role == ParameterRole.Info).ToList();
        var values = await session.RunAsync((d, ct) => d.ReadAsync([.. info.Select(p => p.Name)], ct));
        if (session != _shell.Session)
        {
            return;
        }

        var byName = new Dictionary<string, DeviceValue>(StringComparer.OrdinalIgnoreCase);
        foreach (var v in values)
        {
            byName.TryAdd(v.Name, v);
        }

        Rows.Clear();
        foreach (var p in info)
        {
            Rows.Add(new InfoRow(p.Label, byName.TryGetValue(p.Name, out var v) ? UiText.Show(v.Value) : "", p.Name));
        }

        var d = session.Device;
        Rows.Add(Fact("conn.map", _shell.Connection.SelectedMap?.Name ?? ""));
        Rows.Add(Fact("info.driver", d.Driver));
        Rows.Add(Fact("conn.connection", d.Connection));
        Rows.Add(Fact("conn.address", d.Address));
        Rows.Add(Fact("info.line", d.Line));
        _language = Fact("info.language", d.Language);
        Rows.Add(_language);
    }

    private static InfoRow Fact(string id, string value) => new(Lang.T(id), value) { TextId = id };

    internal void Reword()
    {
        foreach (var r in Rows)
        {
            if (r.TextId is { } id)
            {
                r.Label = Lang.T(id);
            }
        }
    }

    internal void Relabel()
    {
        var session = _shell.Session ?? throw MainViewModel.NotConnected();
        foreach (var r in Rows)
        {
            if (r.Name.Length > 0 && session.Catalog.Find(r.Name) is { } p)
            {
                r.Label = p.Label;
            }
        }

        if (_language is not null)
        {
            _language.Value = session.Device.Language;
        }
    }
}

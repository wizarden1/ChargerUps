using System.Collections.ObjectModel;
using ChargerUps.Core.Plan;
using ChargerUps.Gui.ViewModels.Shell;
using ChargerUps.Shared.Catalog;
using ChargerUps.Shared.Device;
using ChargerUps.Shared.Errors;
using ChargerUps.Shared.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ChargerUps.Gui.ViewModels.Control;

/// <summary>«Control»: the driver's commands (output on/off…). They act at once and no profile keeps them.</summary>
public sealed partial class ControlViewModel : ObservableObject
{
    private readonly MainViewModel _shell;

    public ObservableCollection<CommandRowViewModel> Rows { get; } = [];

    [ObservableProperty]
    private bool _hasCommands;

    public ControlViewModel(MainViewModel shell) => _shell = shell;

    /// <summary>A row per command of the connected device; none when its driver names none.</summary>
    internal void Load()
    {
        var catalog = (_shell.Session ?? throw MainViewModel.NotConnected()).Catalog;
        Rows.Clear();
        foreach (var p in catalog.Parameters.Where(p => p.Role == ParameterRole.Command && p.Writable))
        {
            Rows.Add(new CommandRowViewModel(this, p));
        }
        HasCommands = Rows.Count > 0;
    }

    [RelayCommand]
    private Task Read() => _shell.RunAsync(Lang.T("op.read-state"), ReadAsync);

    public async Task ReadAsync()
    {
        var session = _shell.Session ?? throw MainViewModel.NotConnected();
        if (Rows.Count == 0)
        {
            return;
        }
        var values = await session.RunAsync((d, ct) => d.ReadAsync([.. Rows.Select(r => r.Name)], ct));
        if (session != _shell.Session)
        {
            return;
        }
        foreach (var r in Rows)
        {
            var v = values.FirstOrDefault(v => string.Equals(v.Name, r.Name, StringComparison.OrdinalIgnoreCase));
            r.Value = v is null ? "" : Shown(v);
        }
    }

    // Asked first: the description says what the command does to the unit
    internal Task RunAsync(CommandRowViewModel row, string value) =>
        _shell.RunAsync(
            row.Label,
            async () =>
            {
                var session = _shell.Session ?? throw MainViewModel.NotConnected();
                var about = row.Description.Length > 0 ? $"\n\n{row.Description}" : "";
                var question = Lang.T(
                    "control.confirm",
                    ("label", row.Label),
                    ("from", row.Value),
                    ("to", value),
                    ("about", about)
                );
                if (!_shell.Confirm(question, Lang.T("tab.control")))
                {
                    return;
                }
                var report = await session.RunAsync((d, ct) => d.SetValueAsync(row.Name, value, cancellationToken: ct));
                foreach (var warning in report.Warnings)
                {
                    _shell.Log(warning.ToString());
                }
                await ReadAsync();
                if (report.Rows.FirstOrDefault(r => r.Status == WriteStatus.Error) is { } failed)
                {
                    throw new ChargerUpsException(
                        new Phrase("error.command-failed", ("label", row.Label), ("message", failed.Message))
                    );
                }
                _shell.Log($"{row.Label}: {value}");
            },
            writes: true
        );

    // A number with its unit; a value name has none, and the buttons compare against it as it is
    private static string Shown(DeviceValue v) =>
        v.Unit is { Length: > 0 } unit ? $"{UiText.Show(v.Value)} {unit}" : UiText.Show(v.Value);

    internal void Relabel()
    {
        var catalog = (_shell.Session ?? throw MainViewModel.NotConnected()).Catalog;
        foreach (var r in Rows)
        {
            if (catalog.Find(r.Name) is { } p)
            {
                r.Label = p.Label;
                r.Description = p.Description ?? "";
            }
        }
    }
}

using System.Collections.ObjectModel;
using ChargerUps.Battery.Library;
using ChargerUps.Battery.Setting;
using ChargerUps.Core.Plan;
using ChargerUps.Gui.ViewModels.Battery;
using ChargerUps.Gui.ViewModels.Curve;
using ChargerUps.Gui.ViewModels.Monitor;
using ChargerUps.Gui.ViewModels.Shell;
using ChargerUps.Shared.Catalog;
using ChargerUps.Shared.Device;
using ChargerUps.Shared.Errors;
using ChargerUps.Shared.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using static ChargerUps.Shared.Text.Lang;

namespace ChargerUps.Gui.ViewModels.Settings;

/// <summary>
/// «Settings»: every setting of the device beside the open profile, the difference ticked for writing,
/// the charge curve of both.
/// </summary>
public sealed partial class SettingsViewModel : ObservableObject
{
    // Filter values, not text: the window words them; no section is called *
    public const string AllSections = "*";
    public const string ShowAll = "all";
    public const string ShowInProfile = "profile";
    public const string ShowDiffering = "differ";

    private readonly MainViewModel _shell;
    private bool _loading;

    public ObservableCollection<SettingRowViewModel> Rows { get; } = [];

    /// <summary>Rows that pass both filters; an edit does not refilter, so a row never vanishes while typed in.</summary>
    public ObservableCollection<SettingRowViewModel> VisibleRows { get; } = [];
    public ObservableCollection<string> Sections { get; } = [];
    public IReadOnlyList<string> Shows { get; } = [ShowAll, ShowInProfile, ShowDiffering];

    [ObservableProperty]
    private string? _selectedSection;

    [ObservableProperty]
    private string _selectedShow = ShowAll;

    /// <summary>Curve of the device and of the profile; null when the map has no curve or there are no rows.</summary>
    [ObservableProperty]
    private CurveSnapshot? _curve;

    [ObservableProperty]
    private bool _hasCurve;

    public SettingsViewModel(MainViewModel shell) => _shell = shell;

    partial void OnSelectedSectionChanged(string? value) => ApplyFilter();

    partial void OnSelectedShowChanged(string value) => ApplyFilter();

    // What is on screen; a tick follows only a row with something to write
    [RelayCommand]
    private void SelectAll() => Tick(VisibleRows, true);

    // Every row, shown or not: nothing hidden stays ticked by surprise
    [RelayCommand]
    private void SelectNone() => Tick(Rows, false);

    [RelayCommand]
    private void SelectSection(SettingRowViewModel? row) => Tick(InSection(row), true);

    [RelayCommand]
    private void UnselectSection(SettingRowViewModel? row) => Tick(InSection(row), false);

    [RelayCommand]
    private void TakeAll() => Take(VisibleRows);

    [RelayCommand]
    private void TakeSection(SettingRowViewModel? row) => Take(InSection(row));

    [RelayCommand]
    private void TakeRow(SettingRowViewModel? row) => Take(Only(row));

    [RelayCommand]
    private void DropRow(SettingRowViewModel? row) => Drop(Only(row));

    [RelayCommand]
    private void DropSection(SettingRowViewModel? row) => Drop(InSection(row));

    [RelayCommand]
    private void DropAll() => Drop(Rows);

    [RelayCommand]
    private Task Read() => _shell.RunAsync(T("op.read-settings"), ReadAsync);

    [RelayCommand]
    private Task PickBattery() => _shell.RunAsync(T("op.pick-battery"), () =>
        {
            PickBatteryCore();
            return Task.CompletedTask;
        });

    private static List<SettingRowViewModel> Only(SettingRowViewModel? row) => row is null ? [] : [row];

    private List<SettingRowViewModel> InSection(SettingRowViewModel? row) =>
        [.. Rows.Where(r => r.Section == row?.Section)];

    private static void Tick(IEnumerable<SettingRowViewModel> rows, bool on)
    {
        foreach (var r in rows.ToList())
        {
            r.Select = on && r.Change && r.Problem.Length == 0;
        }
    }

    // The device's own value becomes the profile's, the quick way to start a profile from what is set now
    private void Take(IEnumerable<SettingRowViewModel> rows)
    {
        foreach (var r in rows.Where(r => !string.IsNullOrEmpty(r.Value)).ToList())
        {
            r.InProfile = r.Value;
        }
        ApplyFilter();
    }

    private void Drop(IEnumerable<SettingRowViewModel> rows)
    {
        foreach (var r in rows.ToList())
        {
            r.InProfile = null;
        }
        ApplyFilter();
    }

    /// <summary>A new session: a row per setting of its catalog; profile values stay on rows the new catalog still has.</summary>
    internal void Load()
    {
        var catalog = (_shell.Session ?? throw MainViewModel.NotConnected()).Catalog;
        var kept = Rows.Where(r => r.InProfileSet).ToDictionary(r => r.Name, r => r.InProfile);
        var order = catalog.Sections.Select(s => s.Id).ToList();
        var settings = catalog
            .Parameters.Where(p => p.Role == ParameterRole.Setting)
            .OrderBy(p => SectionRank(order, p.Section));
        _loading = true;
        Rows.Clear();
        foreach (var p in settings)
        {
            var row = new SettingRowViewModel(this, p, MonitorViewModel.SectionLabel(catalog, p.Section));
            row.InProfile = kept.GetValueOrDefault(p.Name);
            Rows.Add(row);
        }
        _loading = false;
        HasCurve = catalog.Curve is not null;
        UpdateSections();
        RowChanged();
    }

    /// <summary>«Device» from the device, in place: profile values, ticks and write statuses stay.</summary>
    public async Task ReadAsync()
    {
        var session = _shell.Session ?? throw MainViewModel.NotConnected();
        if (Rows.Count == 0)
        {
            Load();
        }
        var names = Rows.Select(r => r.Name).ToList();
        var values = await session.RunAsync((d, ct) => d.ReadAsync(names, ct));
        if (session != _shell.Session)
        {
            return;
        }

        var byName = new Dictionary<string, DeviceValue>(StringComparer.OrdinalIgnoreCase);
        foreach (var v in values)
        {
            byName.TryAdd(v.Name, v);
        }
        foreach (var r in Rows)
        {
            r.Value = byName.TryGetValue(r.Name, out var v) ? UiText.Show(v.Value) : null;
        }
        RowChanged();
        _shell.Log(T("log.settings-read", ("count", Rows.Count)));
        await CheckRulesAsync();
    }

    /// <summary>
    /// The profile's values in «In profile», replacing what was there; what differs is ticked unless something
    /// is wrong with it. Nothing changes when the profile names a setting the table does not have.
    /// </summary>
    internal void ShowProfile(IReadOnlyList<KeyValuePair<string, ParameterValue>> values)
    {
        var catalog = (_shell.Session ?? throw MainViewModel.NotConnected()).Catalog;
        var found = new List<(SettingRowViewModel Row, ParameterValue Value)>();
        var missing = new List<string>();
        foreach (var (key, value) in values)
        {
            var row = catalog.Find(key) is { } p ? Rows.FirstOrDefault(r => r.Name == p.Name) : null;
            if (row is null)
            {
                missing.Add(key);
            }
            else
            {
                found.Add((row, value));
            }
        }
        if (missing.Count > 0)
        {
            throw new ChargerUpsException(new Phrase("error.profile-unknown", ("names", string.Join(", ", missing))));
        }

        _loading = true;
        foreach (var r in Rows)
        {
            r.InProfile = null;
            r.Status = "";
        }
        foreach (var (row, value) in found)
        {
            row.InProfile = row.Shown(value);
        }
        _loading = false;
        foreach (var r in Rows)
        {
            r.Select = r.Change && r.Problem.Length == 0;
        }
        ApplyFilter();
        RowChanged();
    }

    /// <summary>What the profile holds, in table order; empty «In profile» stays out.</summary>
    internal List<KeyValuePair<string, ParameterValue>> ProfileValues() =>
        [
            .. Rows.Where(r => r.InProfileSet)
                .Select(r => new KeyValuePair<string, ParameterValue>(r.Name, r.ProfileValue())),
        ];

    /// <summary>
    /// The core's verdict on the profile as a whole: rules between parameters need the device's other values,
    /// so it waits for the link. A row a rule objects to loses its tick.
    /// </summary>
    internal async Task CheckRulesAsync()
    {
        var session = _shell.Session ?? throw MainViewModel.NotConnected();
        var rows = Rows.Where(r => r.InProfileSet && r.ProfileError is null).ToList();
        if (rows.Count == 0 || _shell.LinkLost)
        {
            return;
        }
        var values = rows.Select(r => new KeyValuePair<string, ParameterValue>(r.Name, r.ProfileValue())).ToList();
        var plan = await session.RunAsync((d, ct) => d.PlanAsync(values, force: true, cancellationToken: ct));
        foreach (var r in rows)
        {
            var said = plan
                .Problems.Where(p => p.Names.Contains(r.Name, StringComparer.OrdinalIgnoreCase))
                .Select(p => p.Message)
                .ToList();
            r.RuleProblems = said.Count > 0 ? said : null;
            if (r.RuleProblem is not null)
            {
                r.Select = false;
            }
        }
    }

    /// <summary>A typed value: ticked when it differs and is acceptable, the profile marked as edited, the curve redrawn.</summary>
    internal void InProfileEdited(SettingRowViewModel row)
    {
        if (_loading)
        {
            return;
        }
        row.Select = row.Change && row.ProfileError is null;
        _shell.Profile.Edited();
        RowChanged();
    }

    private static int SectionRank(List<string> order, string? section)
    {
        var i = section is null ? -1 : order.IndexOf(section);
        return i < 0 ? int.MaxValue : i;
    }

    internal void Relabel()
    {
        var catalog = (_shell.Session ?? throw MainViewModel.NotConnected()).Catalog;
        foreach (var r in Rows)
        {
            if (catalog.Find(r.Name) is { } p)
            {
                r.Relabel(p, MonitorViewModel.SectionLabel(catalog, p.Section));
            }
        }

        UpdateSections();
        RowChanged();
    }

    // The rows' own complaints are the window's words; the curve redraws its labels
    internal void Reword()
    {
        foreach (var r in Rows.Where(r => r.InProfileSet))
        {
            r.ProfileError = SettingRowViewModel.Check(r.Parameter, r.InProfile);
            r.Reword();
        }
        RowChanged();
    }

    // Same sections under new names after a language switch keep their position
    private void UpdateSections()
    {
        var current = SelectedSection;
        var index = current is null ? 0 : Sections.IndexOf(current);
        Sections.Clear();
        Sections.Add(AllSections);
        foreach (var s in Rows.Select(r => r.Section).Distinct())
        {
            Sections.Add(s);
        }

        var i = current is null ? -1 : Sections.IndexOf(current);
        if (i < 0)
        {
            i = index;
        }

        SelectedSection = Sections[Math.Clamp(i, 0, Sections.Count - 1)];
        ApplyFilter();
    }

    internal void ApplyFilter()
    {
        VisibleRows.Clear();
        foreach (var r in Rows.Where(Shown))
        {
            VisibleRows.Add(r);
        }
    }

    private bool Shown(SettingRowViewModel r) =>
        (SelectedSection is null or AllSections || r.Section == SelectedSection)
        && SelectedShow switch
        {
            ShowInProfile => r.InProfileSet,
            ShowDiffering => r.Change,
            _ => true,
        };

    /// <summary>Any profile value or device read redraws the curve.</summary>
    internal void RowChanged()
    {
        if (_loading)
        {
            return;
        }

        var curve = _shell.Session?.Catalog.Curve;
        Curve = curve is null || Rows.Count == 0 ? null : CurveSnapshot.From(curve, Rows.Select(r => r.ToCurveInput()));
    }

    private void PickBatteryCore()
    {
        var session = _shell.Session ?? throw MainViewModel.NotConnected();
        var catalog = session.Catalog;
        if (catalog.Battery is null)
        {
            throw new ChargerUpsException(new Phrase("error.no-battery-block"));
        }

        var skipped = new List<string>();
        var cells = CellLibrary.Load(null, skipped);
        foreach (var s in skipped)
        {
            _shell.Log(T("log.library-skipped", ("entry", s)));
        }

        if (cells.Count == 0)
        {
            throw new ChargerUpsException(new Phrase("error.library-empty"));
        }

        var dialog = new BatteryViewModel(catalog, cells);
        if (_shell.Dialogs.PickBattery(dialog))
        {
            Fill(dialog.Result ?? throw new ChargerUpsException(new Phrase("error.pick-not-ready")));
        }
    }

    /// <summary>Puts the battery pick into «In profile»; saving and writing go the usual way.</summary>
    public void Fill(BatterySetting setting)
    {
        if (!setting.CanApply)
        {
            throw new ChargerUpsException(new Phrase("error.pick-incomplete"));
        }

        SelectedSection = AllSections;
        var done = 0;
        foreach (var (name, value) in setting.Values)
        {
            var row = Rows.FirstOrDefault(r => string.Equals(r.Name, name, StringComparison.OrdinalIgnoreCase));
            if (row is null)
            {
                _shell.Log(T("log.pick-skipped", ("name", name)));
                continue;
            }
            row.InProfile = value is ParameterValue.Number n ? UiText.Number(n.Value) : row.Shown(value);
            done++;
        }
        ApplyFilter();
        var p = setting.Plan;
        _shell.Log(T("log.picked", ("battery", $"{p.Cell.Model} {p.Series}S{p.Parallel}P"), ("count", done)));
    }
}

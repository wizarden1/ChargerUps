using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using ChargerUps.Battery.Library;
using ChargerUps.Gui.ViewModels.Battery;
using ChargerUps.Gui.ViewModels.Monitor;
using ChargerUps.Gui.ViewModels.Settings;
using ChargerUps.Gui.ViewModels.Shell;
using ChargerUps.ModbusMap.Driver;
using ChargerUps.Shared.Text;

namespace ChargerUps.Gui;

/// <summary>The steps of a picture run, each noted in trace.txt as it goes, so a hang shows where it stopped.</summary>
internal sealed class PictureSteps
{
    // An edit a few percent below the device value fits any model's range and stays above float
    private const double EditShare = 0.97;
    private const double WideWidth = 2200;
    private const int SettingsTab = 1;
    private const int Samples = 3;
    private const int NoiseEvery = 10;

    private readonly MainWindow _window;
    private readonly MainViewModel _vm;
    private readonly string _shots;
    private readonly string _trace;
    private bool _barPassed;

    public PictureSteps(MainWindow window, MainViewModel vm, string shots)
    {
        _window = window;
        _vm = vm;
        _shots = shots;
        Directory.CreateDirectory(shots);
        _trace = Path.Combine(shots, "trace.txt");
        File.WriteAllText(_trace, "");
    }

    /// <summary>True when connected, the bar followed the map and the ports, without an error in the log, every sample kept, and the saved pick was written.</summary>
    public async Task<bool> RunAsync()
    {
        Trace($"connected: {_vm.IsConnected}");
        var picked = true;
        var switched = true;
        var emptied = true;
        var kept = true;
        if (_vm.IsConnected)
        {
            await FillTabsAsync();
            kept = _vm.Monitor.Rows.Count == Samples;
            Trace($"samples kept: {_vm.Monitor.Rows.Count} of {Samples}");
            picked = await PickFromListAsync();
            switched = await PickSwitchAsync();
            emptied = await EmptyTextAsync();
        }
        await ShootTabsAsync();
        var hid = _vm.IsConnected && await HideLineAsync();
        await ShootWideSettingsAsync();
        await ShootBatteryAsync();
        var tested = await TestLineAsync();
        var reworded = await SwitchLanguageAsync();
        // The pictures are taken; now the write itself, through the real dispatcher
        var written = _vm.IsConnected ? await ApplyAsync() : 0;
        await File.WriteAllLinesAsync(Shot("log.txt"), _vm.LogLines);
        Trace("done");
        return _vm.Errors == 0
            && _vm.IsConnected
            && _barPassed
            && kept
            && hid
            && _vm.Monitor.Chart.Outages is [{ End: not null }]
            && picked
            && switched
            && emptied
            && tested
            && reworded
            && written > 0;
    }

    // The bar as the window opens, before the simulator is chosen: a COM port to pick
    public async Task ShootConnectionAsync()
    {
        Trace($"connection bar: {_vm.Connection.SelectedKind}, idle {await WindowShot.SettleAsync(_window)}");
        WindowShot.Save(_window, Shot("0-connection.png"));
        var followed = await FollowMapsAsync();
        _barPassed = await OpenPortsAsync() && followed;
    }

    // The list as a user opens it: the ports with their devices, then none at all, then an adapter plugged in
    private async Task<bool> OpenPortsAsync()
    {
        var all = PictureRun.Ports;
        var listed = await OpenPortListAsync("0-ports") == all.Count;
        PictureRun.Ports = [];
        var told = await OpenPortListAsync("0-ports-none") == 1 && _vm.Connection.SelectedPort is null;
        WindowShot.Save(_window, Shot("0-connection-no-ports.png"));
        PictureRun.Ports = [all[^1]];
        var found = await OpenPortListAsync("0-ports-one") == 1 && _vm.Connection.SelectedPort == all[^1].Name;
        PictureRun.Ports = all;
        await OpenPortListAsync("0-ports");
        Trace($"ports: all listed {listed}, none told {told}, one plugged in is taken {found}");
        return listed && told && found;
    }

    private async Task<int> OpenPortListAsync(string shot)
    {
        _window.PortBox.IsDropDownOpen = true;
        await WindowShot.SettleAsync(_window);
        if (_window.PortBox.Template.FindName("PART_Popup", _window.PortBox) is Popup { Child: FrameworkElement list })
        {
            WindowShot.Save(list, Shot($"{shot}.png"));
        }
        var shown = _window.PortBox.Items.Count;
        _window.PortBox.IsDropDownOpen = false;
        await WindowShot.SettleAsync(_window);
        return shown;
    }

    // Another map brings another list of ways to connect; the box must not be left empty by it
    private async Task<bool> FollowMapsAsync()
    {
        var (first, kind) = (_vm.Connection.SelectedMap, _vm.Connection.SelectedKind);
        var shown = true;
        foreach (var map in _vm.Connection.Maps.Where(m => m != first).Append(first))
        {
            _window.MapBox.SelectedItem = map;
            await WindowShot.SettleAsync(_window);
            shown &= _window.KindBox.SelectedItem is ConnectionKind now && now == _vm.Connection.SelectedKind;
            Trace($"map {map?.Name}: connects by {_window.KindBox.SelectedItem ?? "nothing"}");
            WindowShot.Save(_window, Shot($"0-connection-{map?.Name}.png"));
        }
        _vm.Connection.SelectedKind = kind;
        return shown;
    }

    public void Trace(string step) =>
        File.AppendAllText(_trace, $"{DateTime.Now:HH:mm:ss.fff} {step}{Environment.NewLine}");

    private async Task FillTabsAsync()
    {
        if (
            _vm.Settings.Rows.FirstOrDefault(r => r.Name == "CURVE_CV") is { } cv
            && UiText.ParseNumber(cv.Value) is { } now
        )
        {
            cv.InProfile = UiText.Number(Math.Round(now * EditShare, 1));
        }
        // A second apart, so the chart has lines to draw and not dots; the whole run fits the picture
        _vm.Monitor.ChartWindow = MonitorViewModel.WholeRun;
        var emulator = (_vm.Session?.Device as MapDevice)?.Emulator;
        var mains = _vm.Session?.Catalog.MainsLost;
        await _vm.RunAsync(Lang.T("tab.monitor"), async () =>
        {
            for (var i = 0; i < Samples; i++)
            {
                // The mains go for the middle sample: the chart marks where they went and came back
                if (emulator is not null && mains is not null)
                {
                    emulator.Flag(mains, i == 1);
                }
                // A value ticked midway gets a column blank in the rows before; nothing starts over
                if (
                    i == 1
                    && _vm.Monitor.Sections.SelectMany(s => s.Items).FirstOrDefault(n => !n.IsChecked) is { } extra
                )
                {
                    extra.IsChecked = true;
                }
                await _vm.Monitor.SampleOnceAsync();
                await Task.Delay(TimeSpan.FromSeconds(1));
            }
        });
        await _vm.RunAsync(Lang.T("op.save-profile"), () => _vm.Profile.SaveAsync(Shot("picture-profile.json")));
        Trace(
            $"tabs filled; outages {string.Join(" ", _vm.Monitor.Chart.Outages.Select(o => o.End is null ? "open" : "closed"))}"
        );
    }

    // Through the «+» and the list box themselves, as clicks would: the row's binding group must not hold the value back
    private async Task<bool> PickFromListAsync()
    {
        _window.TabPages.SelectedIndex = SettingsTab;
        await WindowShot.SettleAsync(_window);
        // Not the curve choice: a built-in curve would make the curve edit a problem and stop the write below
        var preset = _vm.Session?.Catalog.Curve?.Preset;
        var row = await AddAsync(r => r.IsList && r.Name != preset);
        if (row is null)
        {
            Trace("list pick: no list row out of the profile");
            return false;
        }
        var added = row.InProfile;
        var box = Descendants<ComboBox>(_window).FirstOrDefault(b => b.IsVisible && b.DataContext == row);
        if (box is null)
        {
            Trace($"list pick: {row.Name} shows no list once added");
            return false;
        }
        box.SelectedItem = row.Parameter.Values.First(v =>
            !string.Equals(v, row.Value, StringComparison.OrdinalIgnoreCase)
        );
        await WindowShot.SettleAsync(_window);
        Trace($"list pick: {row.Name} {row.Value}, added as {added}, picked {row.InProfile}, ticked {row.Select}");
        return Same(added, row.Value) && row.Change && row.Select;
    }

    // An off/on row the same way: the «+» brings it in, the tick flips it
    private async Task<bool> PickSwitchAsync()
    {
        var row = await AddAsync(r => r.IsSwitch);
        if (row is null)
        {
            Trace("switch pick: no off/on row out of the profile");
            return false;
        }
        var added = row.InProfile;
        var tick = Descendants<CheckBox>(_window)
            .FirstOrDefault(c =>
                c.IsVisible && c.DataContext == row && AutomationProperties.GetAutomationId(c) == "ProfileTick"
            );
        if (tick is null)
        {
            Trace($"switch pick: {row.Name} shows no tick once added");
            return false;
        }
        ((IToggleProvider)new CheckBoxAutomationPeer(tick).GetPattern(PatternInterface.Toggle)).Toggle();
        await WindowShot.SettleAsync(_window);
        Trace(
            $"switch pick: {row.Name} {row.Value}, added as {added}, flipped to {row.InProfile}, ticked {row.Select}"
        );
        return Same(added, row.Value) && row.Change && row.Select;
    }

    // A number the same way, then emptied to type anew: the box stays while it has the focus, and leaving it
    // empty takes the parameter out of the profile
    private async Task<bool> EmptyTextAsync()
    {
        var row = await AddAsync(r => !r.IsEnum);
        var box = Descendants<TextBox>(_window).FirstOrDefault(b => b.IsVisible && b.DataContext == row);
        if (row is null || box is null)
        {
            Trace("text pick: no number row out of the profile, or no box once added");
            return false;
        }
        var added = row.InProfile;
        Keyboard.Focus(box);
        box.Clear();
        await WindowShot.SettleAsync(_window);
        var kept = box.IsVisible && box.IsKeyboardFocusWithin && !row.InProfileSet;
        Keyboard.Focus(_window.TabPages);
        await WindowShot.SettleAsync(_window);
        Trace($"text pick: {row.Name} added as {added}, emptied box kept {kept}, gone once left {!box.IsVisible}");
        return Same(added, row.Value) && kept && !box.IsVisible && row.ShowProfileAdd;
    }

    // The other language and back while the window is up: what the controls show follows at once
    private async Task<bool> SwitchLanguageAsync()
    {
        var was = _vm.Connection.SelectedLanguage;
        var other = Lang.Current.Language == "en" ? "ru" : "en";
        var tab = (TabItem)_window.TabPages.Items[0];
        var before = tab.Header as string;
        _vm.Connection.SelectedLanguage = other;
        await _vm.Connection.LanguageChange;
        await WindowShot.SettleAsync(_window);
        var after = tab.Header as string;
        var expected = Lang.T("tab.monitor");
        var button = _vm.ConnectText;
        _vm.Connection.SelectedLanguage = was;
        await _vm.Connection.LanguageChange;
        await WindowShot.SettleAsync(_window);
        var back = tab.Header as string;
        Trace($"language: {before} → {after} ({other}, «{button}») → {back}");
        return after != before && after == expected && back == before;
    }

    // The line square pressed as a click would, on a clean line and then with every tenth request lost to noise
    private async Task<bool> TestLineAsync()
    {
        if (_vm.Session?.Device is not MapDevice { Emulator: { } emulator })
        {
            Trace("line test: no simulator");
            return false;
        }
        var clean = await PressLineSquareAsync("6-line");
        emulator.DropEvery = NoiseEvery;
        var noisy = await PressLineSquareAsync("6-line-noisy");
        var level = _vm.Line.Level;
        emulator.DropEvery = 0;
        _vm.Line.IsPanelOpen = false;
        return clean is { Percent: 100 } && noisy is { Percent: 100 - (100 / NoiseEvery) } && level == LineLevel.Poor;
    }

    private async Task<LineTestResult?> PressLineSquareAsync(string shot)
    {
        var before = _vm.Line.Result;
        ((IInvokeProvider)new ButtonAutomationPeer(_window.LineSquare).GetPattern(PatternInterface.Invoke)).Invoke();
        for (
            var i = 0;
            i < 300 && (_vm.Line.IsTesting || _vm.Line.Result is null || ReferenceEquals(_vm.Line.Result, before));
            i++
        )
        {
            await Task.Delay(100);
        }
        await WindowShot.SettleAsync(_window);
        WindowShot.Save(_window, Shot($"{shot}.png"));
        if (_window.LinePopup.Child is FrameworkElement panel)
        {
            WindowShot.Save(panel, Shot($"{shot}-panel.png"));
        }
        Trace(
            $"line test: {_vm.Line.TestStatus}; {_vm.Line.TestTime}; square {_vm.Line.QualityText} {_vm.Line.Level}, panel open {_window.LinePopup.IsOpen}"
        );
        return _vm.Line.Result;
    }

    // The «+» of the first shown row that fits, pressed as a click would
    private async Task<SettingRowViewModel?> AddAsync(Func<SettingRowViewModel, bool> fits)
    {
        var add = Descendants<Button>(_window)
            .FirstOrDefault(b =>
                b.IsVisible
                && b.IsEnabled
                && AutomationProperties.GetAutomationId(b) == "ProfileAdd"
                && b.DataContext is SettingRowViewModel r
                && fits(r)
            );
        if (add?.DataContext is not SettingRowViewModel row)
        {
            return null;
        }
        ((IInvokeProvider)new ButtonAutomationPeer(add).GetPattern(PatternInterface.Invoke)).Invoke();
        await WindowShot.SettleAsync(_window);
        return row;
    }

    private static bool Same(string? a, string? b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    private static IEnumerable<T> Descendants<T>(DependencyObject root)
        where T : DependencyObject
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is T found)
            {
                yield return found;
            }
            foreach (var deeper in Descendants<T>(child))
            {
                yield return deeper;
            }
        }
    }

    // The first line's legend entry clicked: the line hides, a second click brings it back
    private async Task<bool> HideLineAsync()
    {
        _window.TabPages.SelectedIndex = 0;
        await WindowShot.SettleAsync(_window);
        var chart = Descendants<MonitorChartView>(_window).FirstOrDefault();
        var name = _vm.Monitor.Chart.Series is [var first, ..] ? first.Name : null;
        if (chart is null || name is null)
        {
            Trace("hide line: no chart or no line");
            return false;
        }
        chart.Toggle(name);
        await WindowShot.SettleAsync(_window);
        var hidden = chart.IsHidden(name);
        WindowShot.Save(_window, Shot("1-tab-hidden-line.png"));
        chart.Toggle(name);
        Trace($"hide line: {name} hidden {hidden}, back {!chart.IsHidden(name)}");
        return hidden && !chart.IsHidden(name);
    }

    private async Task ShootTabsAsync()
    {
        var tabs = _window.TabPages;
        for (var i = 0; i < tabs.Items.Count; i++)
        {
            tabs.SelectedIndex = i;
            Trace($"tab {i + 1}: idle {await WindowShot.SettleAsync(_window)}");
            WindowShot.Save(_window, Shot($"{i + 1}-tab.png"));
        }
    }

    // A wide window: the curve should take the width the table leaves, not sit in a narrow strip
    private async Task ShootWideSettingsAsync()
    {
        var width = _window.Width;
        _window.Width = WideWidth;
        _window.TabPages.SelectedIndex = SettingsTab;
        Trace($"wide settings: idle {await WindowShot.SettleAsync(_window)}");
        WindowShot.Save(_window, Shot("2-tab-wide.png"));
        _window.Width = width;
    }

    private async Task ShootBatteryAsync()
    {
        if (_vm.Session is not { } session)
        {
            return;
        }
        var dialog = new BatteryViewModel(session.Catalog, CellLibrary.Load()) { Series = 20 };
        dialog.SelectedCell = dialog.Cells.FirstOrDefault(c => c.Id == "base-lto") ?? dialog.SelectedCell;
        dialog.Capacity = "10";
        var battery = new BatteryWindow { Owner = _window, DataContext = dialog };
        battery.Show();
        Trace($"battery: idle {await WindowShot.SettleAsync(battery)}");
        WindowShot.Save(battery, Shot("5-battery.png"));
        battery.Close();
    }

    // No backup: a run leaves nothing behind
    private async Task<int> ApplyAsync()
    {
        _vm.Write.Backup = false;
        await _vm.Write.ApplyCommand.ExecuteAsync(null);
        var done = _vm.Settings.Rows.Where(r => r.Status.Length > 0).Select(r => $"{r.Name} {r.Status}");
        Trace($"applied: {string.Join(", ", done)}");
        return _vm.Settings.Rows.Count(r => r.Status == "OK");
    }

    private string Shot(string name) => Path.Combine(_shots, name);
}

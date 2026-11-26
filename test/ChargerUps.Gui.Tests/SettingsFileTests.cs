using ChargerUps.Gui.ViewModels.Shell;
using ChargerUps.ModbusMap.Driver;
using ChargerUps.Shared.Data;
using Xunit;

namespace ChargerUps.Gui.Tests;

public sealed class SettingsFileTests
{
    [Fact]
    public void The_last_connection_comes_back()
    {
        var (vm, _) = Window(
            """
            { "map": "drs", "connection": "Simulated", "port": "COM7", "simulatorModel": "DRS-240-24", "address": "0x85",
              "window": { "width": 1300, "height": 900, "maximized": true } }
            """
        );
        var window = vm.LoadSettings().Window;
        var c = vm.Connection;
        Assert.Equal((LineKind.Simulated, "COM7", "DRS-240-24"), (c.SelectedKind, c.SelectedPort, c.SelectedModel));
        Assert.Equal((true, "0x85"), (c.ManualAddress, c.ManualAddressText));
        Assert.Equal(new WindowSize(1300, 900, true), window);
    }

    [Fact]
    public void What_no_longer_fits_is_left_as_it_is()
    {
        var (vm, _) = Window("""{ "connection": "Tcp", "port": "COM9", "simulatorModel": "NO-SUCH" }""");
        var c = vm.Connection;
        var before = (c.SelectedKind, c.SelectedPort, c.SelectedModel);
        vm.LoadSettings();
        Assert.Equal(before, (c.SelectedKind, c.SelectedPort, c.SelectedModel));
        Assert.Empty(vm.LogLines);
    }

    [Fact]
    public void Saved_settings_read_back_and_an_empty_file_is_none()
    {
        var (vm, path) = Window("");
        vm.LoadSettings();
        Assert.Empty(vm.LogLines);
        vm.Connection.SelectedPort = "COM7";
        vm.SaveSettings(new WindowSize(1200, 800, false));
        var saved = AppSettings.Load(path);
        Assert.Equal(("drs", "Serial", "COM7"), (saved.Map, saved.Connection, saved.Port));
        Assert.Equal(new WindowSize(1200, 800, false), saved.Window);
        // Only what is in use: no simulator model on a COM port, no address left on auto
        var text = File.ReadAllText(path);
        Assert.DoesNotContain("simulatorModel", text);
        Assert.DoesNotContain("address", text);

        vm.Connection.SelectedKind = LineKind.Simulated;
        vm.Connection.ManualAddress = true;
        vm.Connection.ManualAddressText = " 131 ";
        vm.SaveSettings();
        saved = AppSettings.Load(path);
        Assert.Equal(((string?)null, "DRS-240-12", "131"), (saved.Port, saved.SimulatorModel, saved.Address));
    }

    [Fact]
    public void A_broken_file_is_skipped_and_the_log_names_it()
    {
        var (vm, path) = Window("{ not json");
        vm.LoadSettings();
        Assert.Contains(vm.LogLines, l => l.Contains(path, StringComparison.Ordinal));
    }

    // A read-only stick: the window goes on with what it has
    [Fact]
    public void A_place_that_cannot_be_written_is_told_in_the_log()
    {
        var dir = Folder();
        var blocker = Path.Combine(dir, "blocker");
        File.WriteAllText(blocker, "");
        var path = Path.Combine(blocker, UserPaths.SettingsName);
        var vm = new MainViewModel(new FakeDialogs(), new AppPaths(dir, dir, dir, path), () => []);
        vm.SaveSettings();
        Assert.Contains(vm.LogLines, l => l.Contains(path, StringComparison.Ordinal));
    }

    [Fact]
    public void A_settings_file_next_to_the_program_makes_the_copy_portable()
    {
        var dir = Folder();
        var user = UserPaths.SettingsFile(dir);
        Assert.False(user.StartsWith(dir, StringComparison.OrdinalIgnoreCase));
        Assert.EndsWith(Path.Combine("ChargerUps", UserPaths.SettingsName), user, StringComparison.Ordinal);

        var beside = Path.Combine(dir, UserPaths.SettingsName);
        File.WriteAllText(beside, "");
        Assert.Equal(beside, UserPaths.SettingsFile(dir));
    }

    private static (MainViewModel Vm, string Path) Window(string json)
    {
        var dir = Folder();
        var path = Path.Combine(dir, UserPaths.SettingsName);
        File.WriteAllText(path, json);
        return (new MainViewModel(new FakeDialogs(), new AppPaths(dir, dir, dir, path), () => ["COM3", "COM7"]), path);
    }

    private static string Folder()
    {
        var dir = Path.Combine(Path.GetTempPath(), "chargerups-settings-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        return dir;
    }
}

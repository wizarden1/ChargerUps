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
        Assert.Equal(
            (ConnectionKind.Simulated, "COM7", "DRS-240-24"),
            (c.SelectedKind!.Value, c.SelectedPort, c.SelectedModel)
        );
        Assert.Equal((true, "0x85"), (c.ManualAddress, c.ManualAddressText));
        Assert.Equal(new WindowSize(1300, 900, true), window);
    }

    // Files from before the bus was a choice say Serial: the COM port of whatever the map speaks
    [Theory]
    [InlineData("drs", "Serial", ConnectionKind.Modbus)]
    [InlineData("npb", "Serial", ConnectionKind.Can)]
    [InlineData("drs", "Can", ConnectionKind.Can)]
    [InlineData("npb", "Modbus", ConnectionKind.Can)]
    public void The_bus_comes_back_where_the_map_has_it(string map, string saved, ConnectionKind expected)
    {
        var (vm, _) = Window($$"""{ "map": "{{map}}", "connection": "{{saved}}", "port": "COM7" }""");
        vm.LoadSettings();
        Assert.Equal((expected, "COM7"), (vm.Connection.SelectedKind!.Value, vm.Connection.SelectedPort));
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

    // Started without its adapter, the program shows what there is, but the port in the file stays the user's
    [Fact]
    public async Task A_port_that_is_away_is_not_forgotten_and_is_taken_when_it_is_back()
    {
        List<ComPort> ports = [new("COM3", "")];
        var (vm, path) = Window("""{ "map": "drs", "connection": "Modbus", "port": "COM250" }""", () => ports);
        vm.LoadSettings();
        Assert.Equal("COM3", vm.Connection.SelectedPort);
        vm.SaveSettings();
        Assert.Equal("COM250", AppSettings.Load(path).Port);

        // Plugged in, and the search started without opening the list
        ports.Add(new("COM250", ""));
        await vm.Connection.FindCommand.ExecuteAsync(null);
        Assert.Equal("COM250", vm.Connection.SelectedPort);

        // Another one picked by hand is the user's from then on
        vm.Connection.SelectedPort = "COM3";
        vm.SaveSettings();
        Assert.Equal("COM3", AppSettings.Load(path).Port);
    }

    [Fact]
    public void A_port_the_program_took_by_itself_is_not_saved_as_the_users()
    {
        var (vm, path) = Window("");
        vm.LoadSettings();
        Assert.Equal("COM3", vm.Connection.SelectedPort);
        vm.SaveSettings();
        Assert.Null(AppSettings.Load(path).Port);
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
        Assert.Equal(("drs", "Modbus", "COM7"), (saved.Map, saved.Connection, saved.Port));
        Assert.Equal(new WindowSize(1200, 800, false), saved.Window);
        // Only what is in use: no simulator model on a COM port, no address left on auto
        var text = File.ReadAllText(path);
        Assert.DoesNotContain("simulatorModel", text);
        Assert.DoesNotContain("address", text);

        vm.Connection.SelectedKind = ConnectionKind.Simulated;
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

    private static (MainViewModel Vm, string Path) Window(string json, Func<IEnumerable<ComPort>>? ports = null)
    {
        var dir = Folder();
        var path = Path.Combine(dir, UserPaths.SettingsName);
        File.WriteAllText(path, json);
        return (
            new MainViewModel(
                new FakeDialogs(),
                new AppPaths(dir, dir, dir, path),
                ports ?? (() => [new("COM3", ""), new("COM7", "")])
            ),
            path
        );
    }

    private static string Folder()
    {
        var dir = Path.Combine(Path.GetTempPath(), "chargerups-settings-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        return dir;
    }
}

using ChargerUps.ModbusMap.Driver;
using Xunit;

namespace ChargerUps.Gui.Tests;

public sealed class LinkTests
{
    [Fact]
    public Task A_lost_link_is_told_once_and_leaves_editing_on() =>
        GuiHarness.Run(async g =>
        {
            var device = Simulated(g);
            device.Emulator!.Silent = true;
            await Until(() => g.Vm.LinkLost);
            Assert.Equal("⚠ связь потеряна", g.Vm.StatusConnection);
            Assert.False(g.Vm.CanTalk);
            Assert.True(g.Vm.CanUseDevice);
            await Task.Delay(300, GuiHarness.Ct);
            Assert.Single(g.Dialogs.Infos, i => i.StartsWith("Связь потеряна", StringComparison.Ordinal));
            Assert.Empty(g.Dialogs.Errors);

            // The profile is a file: saving and opening it need no device, the rules wait for the link
            g.Setting("CURVE_CV").InProfile = "57";
            g.Dialogs.SavePath = Path.Combine(g.Dir, "offline.json");
            await g.Vm.Profile.SaveAsCommand.ExecuteAsync(null);
            Assert.True(File.Exists(g.Dialogs.SavePath));
            g.Dialogs.Opens.Enqueue(g.WriteProfile("""{ "target": "DRS-*-48", "set": { "CURVE_FV": 53 } }"""));
            await g.Vm.Profile.OpenCommand.ExecuteAsync(null);
            Assert.Equal("53", g.Setting("CURVE_FV").InProfile);
            Assert.False(g.Setting("CURVE_CV").InProfileSet);
            Assert.Empty(g.Dialogs.Errors);

            device.Emulator.Silent = false;
            await Until(() => !g.Vm.LinkLost);
            Assert.Equal("● подключено", g.Vm.StatusConnection);
            Assert.Single(g.Dialogs.Infos);
        });

    [Fact]
    public Task Monitoring_stops_on_a_lost_link_unless_told_to_wait() =>
        GuiHarness.Run(async g =>
        {
            var device = Simulated(g);
            var m = g.Vm.Monitor;
            m.Interval = 1;
            m.Start();
            device.Emulator!.Silent = true;
            await Until(() => !m.IsRunning);
            device.Emulator.Silent = false;
            await Until(() => !g.Vm.LinkLost);

            m.WaitForLink = true;
            m.Start();
            device.Emulator.Silent = true;
            await Until(() => g.Vm.LinkLost);
            Assert.True(m.IsRunning);
            var rows = m.Rows.Count;
            device.Emulator.Silent = false;
            await Until(() => m.Rows.Count > rows);
            Assert.True(m.IsRunning);
            m.Stop();
        });

    private static MapDevice Simulated(GuiHarness g)
    {
        var device = (MapDevice)g.Vm.Session!.Device;
        device.KeepAliveInterval = TimeSpan.FromMilliseconds(50);
        return device;
    }

    private static async Task Until(Func<bool> condition)
    {
        for (var i = 0; i < 300 && !condition(); i++)
        {
            await Task.Delay(20, GuiHarness.Ct);
        }
        Assert.True(condition());
    }
}

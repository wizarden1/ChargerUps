using Xunit;

namespace ChargerUps.Gui.Tests;

public sealed class SwitchTests
{
    [Fact]
    public Task Only_an_off_on_list_is_a_tick() =>
        GuiHarness.Run(g =>
        {
            Assert.True(g.Setting("UPS_CONFIG.Life_Test_EN").IsSwitch);
            Assert.True(g.Setting("CURVE_CONFIG.CCTOE").IsSwitch);
            // save/nosave says nothing a tick could show without guessing; longer lists and numbers are not ticks
            Assert.True(g.Setting("SYSTEM_CONFIG.EEP_OFF").IsList);
            Assert.True(g.Setting("SYSTEM_CONFIG.OPERATION_INIT").IsList);
            Assert.True(g.Setting("CURVE_CONFIG.TCS").IsList);
            Assert.False(g.Setting("CURVE_CV").IsEnum);
            return Task.CompletedTask;
        });

    [Fact]
    public Task A_tick_comes_into_the_profile_as_the_device_holds_it_then_flips_into_a_change() =>
        GuiHarness.Run(g =>
        {
            var row = g.Setting("UPS_CONFIG.Life_Test_EN");
            Assert.True(row.ShowValueTick);
            Assert.True(row.ShowProfileAdd);
            Assert.False(row.ShowProfileTick);

            g.Vm.Settings.TakeRowCommand.Execute(row);
            Assert.Equal(row.Value, row.InProfile);
            Assert.Equal(row.ValueOn, row.ProfileOn);
            Assert.True(row.ShowProfileTick);
            Assert.False(row.Change);

            row.ProfileOn = !row.ProfileOn;
            Assert.Equal(row.ValueOn ? "off" : "on", row.InProfile);
            Assert.True(row.Change);
            Assert.True(row.Select);

            g.Vm.Settings.DropRowCommand.Execute(row);
            Assert.True(row.ShowProfileAdd);
            Assert.False(row.Change);
            return Task.CompletedTask;
        });
}

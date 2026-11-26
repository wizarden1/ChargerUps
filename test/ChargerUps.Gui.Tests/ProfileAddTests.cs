using Xunit;

namespace ChargerUps.Gui.Tests;

public sealed class ProfileAddTests
{
    [Fact]
    public Task Any_parameter_out_of_the_profile_shows_a_plus_and_comes_in_as_the_device_holds_it() =>
        GuiHarness.Run(g =>
        {
            foreach (var name in (string[])["CURVE_CV", "CURVE_CONFIG.TCS", "UPS_CONFIG.Life_Test_EN"])
            {
                var row = g.Setting(name);
                Assert.True(row.ShowProfileAdd && row.CanAdd);
                Assert.False(row.ShowProfileText || row.ShowProfileList || row.ShowProfileTick);

                g.Vm.Settings.TakeRowCommand.Execute(row);
                Assert.Equal(row.Value, row.InProfile);
                Assert.False(row.ShowProfileAdd);
                Assert.Equal(1, new[] { row.ShowProfileText, row.ShowProfileList, row.ShowProfileTick }.Count(s => s));
                Assert.False(row.Change);
            }
            return Task.CompletedTask;
        });

    [Fact]
    public Task A_value_the_device_did_not_answer_cannot_be_brought_in() =>
        GuiHarness.Run(g =>
        {
            var row = g.Setting("CURVE_CV");
            row.Value = null;
            Assert.False(row.CanAdd);
            return Task.CompletedTask;
        });
}

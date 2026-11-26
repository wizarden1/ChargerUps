using Xunit;

namespace ChargerUps.Gui.Tests;

public sealed class ControlTests
{
    [Fact]
    public Task A_command_is_on_its_own_tab_with_its_state_and_not_among_the_settings() =>
        GuiHarness.Run(g =>
        {
            Assert.DoesNotContain(g.Vm.Settings.Rows, r => r.Name == "OPERATION");
            var row = Assert.Single(g.Vm.Control.Rows);
            Assert.Equal(("OPERATION", "on"), (row.Name, row.Value));
            Assert.Equal(["off", "on"], row.Choices.Select(c => c.Value));
            Assert.Equal([true, false], row.Choices.Select(c => c.CanRun));
            Assert.NotEmpty(row.Description);
            return Task.CompletedTask;
        });

    [Fact]
    public Task A_command_runs_only_when_confirmed_and_the_tab_shows_what_the_device_holds_after() =>
        GuiHarness.Run(async g =>
        {
            var row = g.Vm.Control.Rows.Single();
            var off = row.Choices.Single(c => c.Value == "off");

            g.Dialogs.Answers.Enqueue(false);
            await off.Run.ExecuteAsync(null);
            Assert.Equal("on", row.Value);

            await off.Run.ExecuteAsync(null);
            Assert.Equal("off", row.Value);
            Assert.False(off.CanRun);
            Assert.Contains("on → off", g.Dialogs.Confirms[^1]);
            Assert.Contains(row.Description, g.Dialogs.Confirms[^1]);
            Assert.Empty(g.Dialogs.Errors);
            // The settings did not take part: no backup, nothing marked as changed
            Assert.Equal(0, g.Backups);
            Assert.DoesNotContain(g.Vm.Settings.Rows, r => r.Change);
        });

    [Fact]
    public Task An_old_profile_holding_a_command_opens_without_it_and_says_so() =>
        GuiHarness.Run(async g =>
        {
            var path = Path.Combine(g.Dir, "old.json");
            await File.WriteAllTextAsync(
                path,
                """{ "target": "DRS-*-48", "set": { "OPERATION": "off", "CURVE_CV": 57 } }""",
                GuiHarness.Ct
            );
            g.Dialogs.Opens.Enqueue(path);
            await g.Vm.Profile.OpenCommand.ExecuteAsync(null);
            Assert.Empty(g.Dialogs.Errors);
            Assert.Equal("57", g.Setting("CURVE_CV").InProfile);
            Assert.Contains("пропущены: Выход вкл/выкл", g.Log);
        });

    [Fact]
    public Task A_number_a_command_holds_shows_with_its_unit() =>
        GuiHarness.Run(
            async g =>
            {
                var c = g.Vm.Connection;
                c.SelectedMap = c.Maps.Single(m => m.Name == "npb");
                c.SelectedModel = "NPB-1700-48";
                await c.ToggleConnectionCommand.ExecuteAsync(null);
                Assert.Equal(["on", "0 V", "0 A"], g.Vm.Control.Rows.Select(r => r.Value));
            },
            connect: false
        );
}

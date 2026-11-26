using ChargerUps.Gui.ViewModels.Settings;
using Xunit;

namespace ChargerUps.Gui.Tests;

// Every other test runs off any context, where reports arrive at once. In the window the driver works on pool
// threads and its progress is posted to the UI thread: this is that path.
public sealed class UiThreadTests
{
    [Fact]
    public void A_write_changes_the_rows_on_the_ui_thread_only_and_leaves_none_in_flight() =>
        PumpContext.Run(async ui =>
        {
            await using var g = GuiHarness.Disconnected();
            await g.Vm.Connection.ToggleConnectionCommand.ExecuteAsync(null);
            Assert.True(g.Vm.IsConnected);
            await g.Vm.Profile.OpenAsync(
                g.WriteProfile("""{ "target": "DRS-*-48", "set": { "CURVE_CV": 57, "CURVE_FV": 54 } }""")
            );
            var threads = new HashSet<int>();
            var seen = new List<string>();
            var picked = g.Vm.Settings.Rows.Where(r => r.Name is "CURVE_CV" or "CURVE_FV").ToList();
            foreach (var row in g.Vm.Settings.Rows)
            {
                row.PropertyChanged += (_, e) =>
                {
                    threads.Add(Environment.CurrentManagedThreadId);
                    if (e.PropertyName == nameof(SettingRowViewModel.Status))
                    {
                        seen.Add(row.Status);
                    }
                };
            }

            await g.Vm.Write.ApplyCommand.ExecuteAsync(null);

            Assert.Empty(g.Dialogs.Errors);
            Assert.Equal(ui.Thread, Assert.Single(threads));
            Assert.Contains("Writing", seen);
            Assert.All(picked, r => Assert.Equal(("OK", false), (r.Status, r.Change)));
            Assert.Equal("57", g.Setting("CURVE_CV").Value);
        });
}

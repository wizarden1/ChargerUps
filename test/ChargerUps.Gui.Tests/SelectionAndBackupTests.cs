using System.Text.Json;
using ChargerUps.Core.Profiles;
using ChargerUps.Gui.ViewModels.Settings;
using Xunit;

namespace ChargerUps.Gui.Tests;

public sealed class SelectionAndBackupTests
{
    [Fact]
    public Task Backup_saves_every_writable_setting_where_the_user_says() =>
        GuiHarness.Run(async g =>
        {
            await g.Vm.Write.SaveBackupCommand.ExecuteAsync(null);
            Assert.Equal(0, g.Backups);

            g.Dialogs.SavePath = Path.Combine(g.Dir, "factory.json");
            await g.Vm.Write.SaveBackupCommand.ExecuteAsync(null);
            Assert.Empty(g.Dialogs.Errors);
            var saved = DeviceProfile.Read(g.Dialogs.SavePath);
            Assert.Equal(ProfileBackups.ManualName, saved.Name);
            // The unit's own facts travel with its settings: firmware and serial say which device they came from
            using (var json = JsonDocument.Parse(File.ReadAllText(g.Dialogs.SavePath)))
            {
                var device = json.RootElement.GetProperty("device");
                Assert.Equal("DRS-480-48", device.GetProperty("MFR_MODEL").GetString());
                Assert.True(device.TryGetProperty("MFR_REVISION_B0B5", out _));
            }
            var names = saved.Changes.Select(c => c.Key).ToList();
            Assert.Contains("CURVE_CC", names);
            Assert.Contains("BAT_UVP_SET", names);
            Assert.Contains("CURVE_CONFIG.CUVS", names);
            Assert.Equal(0.77, (double)saved.Changes.Single(c => c.Key == "CURVE_TC").Value);
            Assert.Contains("Бэкап:", g.Log);
            Assert.Null(g.Vm.Profile.Path);
        });

    [Fact]
    public Task Menu_ticks_only_differences_shown_a_section_or_nothing() =>
        GuiHarness.Run(async g =>
        {
            await g.Vm.Profile.OpenAsync(
                g.WriteProfile(
                    """{ "name": "t", "target": "DRS-480-48", "set": { "CURVE_CV": 56, "CURVE_FV": 55.2, "BAT_UVP_SET": 42 } }"""
                )
            );
            var s = g.Vm.Settings;
            var cv = g.Setting("CURVE_CV");

            s.SelectNoneCommand.Execute(null);
            Assert.All(s.Rows, r => Assert.False(r.Select));
            s.SelectAllCommand.Execute(null);
            Assert.All(s.Rows, r => Assert.Equal(r.Change, r.Select));
            Assert.Contains(s.Rows, r => r.Select);

            s.SelectNoneCommand.Execute(null);
            s.SelectSectionCommand.Execute(cv);
            Assert.All(s.Rows, r => Assert.Equal(r.Change && r.Section == cv.Section, r.Select));
            Assert.False(g.Setting("BAT_UVP_SET").Select);

            s.SelectAllCommand.Execute(null);
            s.UnselectSectionCommand.Execute(cv);
            Assert.All(s.Rows, r => Assert.Equal(r.Change && r.Section != cv.Section, r.Select));

            // What is shown: with a section picked above the table, its rows only
            s.SelectNoneCommand.Execute(null);
            s.SelectedSection = cv.Section;
            s.SelectAllCommand.Execute(null);
            Assert.All(s.Rows.Except(s.VisibleRows), r => Assert.False(r.Select));
        });

    [Fact]
    public Task Menu_takes_device_values_into_the_profile_and_removes_them() =>
        GuiHarness.Run(g =>
        {
            var s = g.Vm.Settings;
            var cv = g.Setting("CURVE_CV");
            s.TakeRowCommand.Execute(cv);
            Assert.Equal(cv, Assert.Single(s.Rows, r => r.InProfileSet));
            s.DropRowCommand.Execute(cv);
            Assert.DoesNotContain(s.Rows, r => r.InProfileSet);

            s.TakeSectionCommand.Execute(cv);
            Assert.All(s.Rows, r => Assert.Equal(r.Section == cv.Section, r.InProfileSet));
            Assert.Equal(cv.Value, cv.InProfile);
            Assert.DoesNotContain(s.Rows, r => r.Change || r.Select);
            Assert.True(g.Vm.Profile.IsDirty);

            s.SelectedShow = SettingsViewModel.ShowInProfile;
            Assert.All(s.VisibleRows, r => Assert.Equal(cv.Section, r.Section));
            s.SelectedShow = SettingsViewModel.ShowDiffering;
            Assert.Empty(s.VisibleRows);

            s.DropAllCommand.Execute(null);
            Assert.DoesNotContain(s.Rows, r => r.InProfileSet);
            Assert.Null(s.Curve?.New);

            s.SelectedShow = SettingsViewModel.ShowAll;
            s.TakeAllCommand.Execute(null);
            Assert.All(s.Rows.Where(r => r.Value is not null), r => Assert.True(r.InProfileSet));
            return Task.CompletedTask;
        });
}

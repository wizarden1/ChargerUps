using ChargerUps.Battery.Library;
using ChargerUps.Core.Profiles;
using ChargerUps.Gui.ViewModels.Battery;
using ChargerUps.Gui.ViewModels.Settings;
using ChargerUps.Gui.ViewModels.Shell;
using ChargerUps.Shared.Catalog;
using Xunit;

namespace ChargerUps.Gui.Tests;

public sealed class SettingsAndProfileTests
{
    [Fact]
    public Task Editing_the_profile_column_ticks_the_difference_redraws_the_curve_and_checks_the_range() =>
        GuiHarness.Run(async g =>
        {
            var cv = g.Setting("CURVE_CV");
            cv.InProfile = "57,5";
            Assert.Null(cv.ProfileError);
            Assert.True(cv.Change && cv.Select);
            Assert.Equal(57.5, g.Vm.Settings.Curve?.New?[ChargerRole.BoostVoltage]);
            Assert.Equal($"{cv.Value} → 57.5 V", g.Vm.Settings.Curve?.Pair(ChargerRole.BoostVoltage, "V"));
            Assert.Equal("новый профиль *", g.Vm.Profile.Title);

            cv.InProfile = "70";
            Assert.StartsWith("Вне диапазона", cv.ProfileError);
            Assert.False(cv.Select);
            g.Dialogs.SavePath = Path.Combine(g.Dir, "never.json");
            await g.Vm.Profile.SaveAsCommand.ExecuteAsync(null);
            Assert.Contains(g.Dialogs.Errors, e => e.Contains("Исправь колонку «В профиле»"));
            Assert.False(File.Exists(g.Dialogs.SavePath));

            cv.InProfile = "";
            Assert.Null(cv.ProfileError);
            Assert.False(cv.Change);
            Assert.Null(g.Vm.Settings.Curve?.New);
            await g.Vm.Profile.SaveAsCommand.ExecuteAsync(null);
            Assert.Contains(g.Dialogs.Errors, e => e.Contains("Профиль пуст"));
        });

    [Fact]
    public Task Reading_refreshes_the_device_column_and_keeps_the_profile() =>
        GuiHarness.Run(async g =>
        {
            var cv = g.Setting("CURVE_CV");
            cv.InProfile = "57";
            await g.Vm.Settings.ReadCommand.ExecuteAsync(null);
            Assert.Same(cv, g.Setting("CURVE_CV"));
            Assert.Equal("57", cv.InProfile);
            Assert.True(cv.Select);
        });

    [Fact]
    public Task Section_filter_shows_one_section() =>
        GuiHarness.Run(g =>
        {
            var s = g.Vm.Settings;
            s.SelectedSection = s.Sections[1];
            Assert.All(s.VisibleRows, r => Assert.Equal(s.Sections[1], r.Section));
            Assert.True(s.VisibleRows.Count < s.Rows.Count);
            return Task.CompletedTask;
        });

    [Fact]
    public Task A_file_of_the_sbp_001_program_opens_as_a_new_profile_to_save() =>
        GuiHarness.Run(async g =>
        {
            var path = Path.Combine(g.Dir, "lfp.csv");
            await File.WriteAllTextAsync(
                path,
                "Software Name=,SBP-001,\nSeries=,20,\nModel=,3,\nStage=,3,\nCV Setting=,56.0,\n",
                GuiHarness.Ct
            );
            var p = g.Vm.Profile;
            await p.OpenAsync(path);
            Assert.Equal("56", g.Setting("CURVE_CV").InProfile);
            // Nothing of it is a profile file yet: the next save asks where
            Assert.Null(p.Path);
            Assert.True(p.IsDirty);
            Assert.Equal("lfp", p.About);
            g.Dialogs.SavePath = Path.Combine(g.Dir, "lfp.json");
            await p.SaveCommand.ExecuteAsync(null);
            Assert.Equal(56.0, (double)DeviceProfile.Read(g.Dialogs.SavePath).Changes.Single().Value);
        });

    [Fact]
    public Task An_opened_profile_saves_back_with_its_name_description_target_and_device_facts() =>
        GuiHarness.Run(async g =>
        {
            var path = g.WriteProfile(
                """
                { "name": "LTO test", "description": "Why 57 V", "target": ["DRS-240-48", "DRS-480-48"],
                  "device": { "MFR_REVISION_B0B5": "R00.1" },
                  "set": { "CURVE_CV": 57, "CURVE_CONFIG.CUVS": "CUSTOM" } }
                """
            );
            var p = g.Vm.Profile;
            await p.OpenAsync(path);
            Assert.Equal(("57", "custom"), (g.Setting("CURVE_CV").InProfile, g.Setting("CURVE_CONFIG.CUVS").InProfile));
            Assert.Equal(path, p.Title);
            Assert.Equal("LTO test\nWhy 57 V", p.About);
            Assert.Equal(["DRS-240-48", "DRS-480-48"], p.SelectedTarget?.Models);

            g.Setting("CURVE_CV").InProfile = "56";
            Assert.Equal(path + " *", p.Title);
            // Back to what the file holds, in the window's spelling: nothing is unsaved
            g.Setting("CURVE_CV").InProfile = "57,0";
            Assert.False(p.IsDirty);
            g.Setting("CURVE_CONFIG.CUVS").ProfileChoice = SettingRowViewModel.NotInProfile;
            g.Setting("CURVE_CONFIG.CUVS").ProfileChoice = "custom";
            Assert.Equal(path, p.Title);
            g.Setting("CURVE_CV").InProfile = "56";
            await p.SaveCommand.ExecuteAsync(null);
            Assert.Empty(g.Dialogs.SaveAsked);
            Assert.False(p.IsDirty);
            var saved = DeviceProfile.Read(path);
            Assert.Equal(
                ("LTO test", "Why 57 V", 56.0),
                (saved.Name, saved.Description, (double)saved.Changes.Single(c => c.Key == "CURVE_CV").Value)
            );
            Assert.Equal(["DRS-240-48", "DRS-480-48"], saved.Target);
            Assert.Equal("R00.1", saved.Facts.Single().Value.ToString());

            g.Dialogs.SavePath = Path.Combine(g.Dir, "copy.json");
            await p.SaveAsCommand.ExecuteAsync(null);
            Assert.Equal(path, Assert.Single(g.Dialogs.SaveAsked));
            Assert.Equal(g.Dialogs.SavePath, p.Path);
            Assert.Equal("LTO test", DeviceProfile.Read(g.Dialogs.SavePath).Name);
        });

    [Fact]
    public Task Opening_refuses_another_model_or_a_setting_the_table_lacks_and_changes_nothing() =>
        GuiHarness.Run(async g =>
        {
            g.Setting("CURVE_CV").InProfile = "57";
            g.Dialogs.Answers.Enqueue(true);
            g.Dialogs.Opens.Enqueue(g.WriteProfile("""{ "target": "DRS-240-24", "set": { "CURVE_CV": 27 } }"""));
            await g.Vm.Profile.OpenCommand.ExecuteAsync(null);
            Assert.Contains(g.Dialogs.Errors, e => e.Contains("а подключён DRS-480-48"));

            g.Dialogs.Answers.Enqueue(true);
            g.Dialogs.Opens.Enqueue(
                g.WriteProfile("""{ "target": "DRS-*-48", "set": { "CURVE_FV": 53, "NOPE": 1 } }""")
            );
            await g.Vm.Profile.OpenCommand.ExecuteAsync(null);
            Assert.Contains(g.Dialogs.Errors, e => e.Contains("нет среди настроек блока: NOPE"));
            Assert.Equal("57", g.Setting("CURVE_CV").InProfile);
            Assert.False(g.Setting("CURVE_FV").InProfileSet);
            Assert.Null(g.Vm.Profile.Path);
        });

    [Fact]
    public Task Unsaved_edits_are_asked_about_before_another_file_and_saved_before_a_write() =>
        GuiHarness.Run(async g =>
        {
            g.Setting("CURVE_CV").InProfile = "57";
            g.Dialogs.Answers.Enqueue(false);
            g.Dialogs.Opens.Enqueue(g.WriteProfile("""{ "target": "DRS-*-48", "set": { "CURVE_FV": 53 } }"""));
            await g.Vm.Profile.OpenCommand.ExecuteAsync(null);
            Assert.StartsWith("Несохранённые правки", Assert.Single(g.Dialogs.Confirms));
            Assert.Equal("57", g.Setting("CURVE_CV").InProfile);

            g.Dialogs.Answers.Enqueue(false);
            await g.Vm.Write.ApplyCommand.ExecuteAsync(null);
            Assert.StartsWith("Сохранить профиль", g.Dialogs.Confirms[^1]);
            Assert.Contains("Применение отменено", g.Log);
            Assert.Equal(0, g.Backups);

            g.Dialogs.SavePath = Path.Combine(g.Dir, "new.json");
            await g.Vm.Write.ApplyCommand.ExecuteAsync(null);
            Assert.Empty(g.Dialogs.Errors);
            Assert.True(File.Exists(g.Dialogs.SavePath));
            Assert.StartsWith("Применить профиль", g.Dialogs.Confirms[^1]);
            Assert.Equal("57", g.Setting("CURVE_CV").Value);
        });

    [Fact]
    public Task Saved_profile_is_applied_with_a_backup() =>
        GuiHarness.Run(async g =>
        {
            var vm = g.Vm;
            var cv = g.Setting("CURVE_CV");
            cv.InProfile = "57";
            g.Dialogs.SavePath = Path.Combine(g.Dir, "pick.json");
            await vm.Profile.SaveAsCommand.ExecuteAsync(null);
            Assert.Empty(g.Dialogs.Errors);
            Assert.True(File.Exists(g.Dialogs.SavePath));
            Assert.StartsWith("Профиль сохранён: pick.json", vm.Operation);
            Assert.True(cv.Change && cv.Select);

            await vm.Write.ApplyCommand.ExecuteAsync(null);
            Assert.Empty(g.Dialogs.Errors);
            var text = Assert.Single(g.Dialogs.Confirms);
            Assert.Matches(@"будет записано:\nCURVE_CV: \S+ → 57 V\n\nЗаписать\?$", text);
            Assert.DoesNotContain("бэкап", text, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("другого блока", text);
            Assert.Equal(("OK", "57", false, false), (cv.Status, cv.Value, cv.Change, cv.Select));
            Assert.Equal(1, g.Backups);
            Assert.Contains("Записано: 1 из 1", g.Log);
            Assert.False(vm.IsWriting);
        });

    [Fact]
    public Task A_profile_from_another_unit_is_named_first_in_the_confirmation() =>
        GuiHarness.Run(async g =>
        {
            var vm = g.Vm;
            await vm.Profile.OpenAsync(
                g.WriteProfile(
                    """{ "target": "DRS-*-48", "device": { "MFR_REVISION_B0B5": "R00.1" }, "set": { "CURVE_CV": 57 } }"""
                )
            );
            g.Dialogs.ConfirmAnswer = false;
            await vm.Write.ApplyCommand.ExecuteAsync(null);
            var text = Assert.Single(g.Dialogs.Confirms);
            var foreign = text.IndexOf("Профиль снят с другого блока:", StringComparison.Ordinal);
            Assert.InRange(foreign, 0, text.IndexOf("CURVE_CV:", StringComparison.Ordinal));
            Assert.Contains(": в профиле R00.1, у блока ", text);
        });

    [Fact]
    public Task Without_backup_once_then_rollback_makes_no_backup_of_the_backup() =>
        GuiHarness.Run(async g =>
        {
            var vm = g.Vm;
            var original = g.Setting("CURVE_CV").Value;
            await vm.Profile.OpenAsync(g.WriteProfile("""{ "target": "DRS-*-48", "set": { "CURVE_CV": 57 } }"""));
            await vm.Write.ApplyCommand.ExecuteAsync(null);
            Assert.Equal(1, g.Backups);
            var backup = Directory.GetFiles(g.BackupDir)[0];

            await vm.Profile.OpenAsync(g.WriteProfile("""{ "target": "DRS-*-48", "set": { "CURVE_CV": 58 } }"""));
            vm.Write.Backup = false;
            await vm.Write.ApplyCommand.ExecuteAsync(null);
            Assert.Equal(1, g.Backups);
            Assert.True(vm.Write.Backup);
            Assert.Equal("58", g.Setting("CURVE_CV").Value);

            g.Dialogs.Opens.Enqueue(backup);
            await vm.Write.RollbackCommand.ExecuteAsync(null);
            Assert.Empty(g.Dialogs.Errors);
            Assert.Equal(1, g.Backups);
            Assert.Equal(original, g.Setting("CURVE_CV").Value);
            Assert.Contains("новый бэкап не делается", g.Log);
        });

    [Fact]
    public Task A_pick_that_breaks_a_rule_is_refused_until_forced_and_declining_writes_nothing() =>
        GuiHarness.Run(async g =>
        {
            var vm = g.Vm;
            await vm.Profile.OpenAsync(
                g.WriteProfile("""{ "target": "DRS-*-48", "set": { "CURVE_CV": 50, "CURVE_FV": 58 } }""")
            );
            var rows = vm.Settings.Rows.Where(r => r.InProfileSet).ToList();
            Assert.Equal(2, rows.Count);
            Assert.All(rows, r => Assert.NotEmpty(r.Problem));
            Assert.All(rows, r => Assert.False(r.Select));
            await vm.Write.ApplyCommand.ExecuteAsync(null);
            Assert.Contains(g.Dialogs.Errors, e => e.Contains("Отметь в колонке «Записать»"));

            foreach (var r in rows)
            {
                r.Select = true;
            }

            await vm.Write.ApplyCommand.ExecuteAsync(null);
            Assert.Contains(g.Dialogs.Errors, e => e.Contains("Так записать нельзя") && e.Contains("без проверок"));
            Assert.Empty(g.Dialogs.Confirms);

            vm.Write.Force = true;
            g.Dialogs.ConfirmAnswer = false;
            await vm.Write.ApplyCommand.ExecuteAsync(null);
            Assert.StartsWith("Применить БЕЗ ПРОВЕРОК", Assert.Single(g.Dialogs.Confirms));
            Assert.Contains("Применение отменено", g.Log);
            Assert.Equal(0, g.Backups);
            Assert.All(rows, r => Assert.Equal(SettingRowViewModel.Unknown, r.Status));
        });

    [Fact]
    public Task Profile_rows_are_unknown_until_written_and_closing_empties_the_profile() =>
        GuiHarness.Run(async g =>
        {
            var p = g.Vm.Profile;
            var path = g.WriteProfile("""{ "target": "DRS-*-48", "set": { "CURVE_CV": 57 } }""");
            await p.OpenAsync(path);
            Assert.All(g.Vm.Settings.Rows, r =>
                Assert.Equal(r.InProfileSet ? SettingRowViewModel.Unknown : "", r.Status)
            );

            g.Setting("CURVE_FV").InProfile = "54";
            g.Dialogs.Answers.Enqueue(false);
            await p.CloseCommand.ExecuteAsync(null);
            Assert.EndsWith("Закрыть без них?", Assert.Single(g.Dialogs.Confirms));
            Assert.Equal(path, p.Path);

            await p.CloseCommand.ExecuteAsync(null);
            Assert.DoesNotContain(g.Vm.Settings.Rows, r => r.InProfileSet || r.Status.Length > 0 || r.Select);
            Assert.Equal(("новый профиль", false), (p.Title, p.IsDirty));
            Assert.Contains("Профиль закрыт: ", g.Log);
        });

    [Fact]
    public Task A_list_parameter_leaves_the_profile_through_its_own_item() =>
        GuiHarness.Run(g =>
        {
            var row = g.Vm.Settings.Rows.First(r => r.IsEnum);
            var other = row.Parameter.Values.First(v => v != row.Value);
            row.ProfileChoice = other;
            Assert.Equal((other, true, true), (row.InProfile, row.Change, row.Select));
            Assert.Equal(SettingRowViewModel.NotInProfile, row.Options[0]);
            row.ProfileChoice = SettingRowViewModel.NotInProfile;
            Assert.Null(row.InProfile);
            Assert.Equal(SettingRowViewModel.NotInProfile, row.ProfileChoice);
            return Task.CompletedTask;
        });

    [Fact]
    public Task Battery_pick_fills_the_profile_column() =>
        GuiHarness.Run(async g =>
        {
            BatteryViewModel? seen = null;
            g.Dialogs.Battery = d =>
            {
                seen = d;
                d.SelectedCell = d.Cells.Single(c => c.Id == "base-lto");
                d.Series = 20;
                Assert.False(d.CanFill);
                d.Capacity = "10";
                return d.CanFill;
            };
            await g.Vm.Settings.PickBatteryCommand.ExecuteAsync(null);
            Assert.Empty(g.Dialogs.Errors);
            Assert.NotNull(seen);
            Assert.Contains("базовый стандарт химии", seen.Messages);
            Assert.Contains("Вручную:", seen.Messages);
            Assert.All(seen.Roles, r => Assert.False(r.Blocks));
            var cv = g.Setting("CURVE_CV");
            Assert.True(cv.InProfileSet);
            Assert.Equal(
                (double)seen.Result!.Values.Single(v => v.Key == "CURVE_CV").Value,
                UiText.ParseNumber(cv.InProfile)
            );
            Assert.Equal("custom", g.Setting("CURVE_CONFIG.CUVS").InProfile);
            Assert.NotNull(g.Vm.Settings.Curve?.New);
            Assert.Contains("Подобрано по батарее: LTO 20S1P", g.Log);
        });

    [Fact]
    public Task Own_battery_values_override_the_library_and_bad_ones_are_flagged() =>
        GuiHarness.Run(g =>
        {
            var d = new BatteryViewModel(g.Vm.Session!.Catalog, CellLibrary.Load());
            d.SelectedCell = d.Cells.Single(c => c.Id == "lg-lgx-l10d");
            d.Series = 20;
            Assert.Equal("10", d.Capacity);
            Assert.False(d.CanFill);
            Assert.Contains("введи своё значение", d.Roles.Single(r => r.Role == ChargerRole.FloatVoltage).Status);
            foreach (
                var (role, own) in new[]
                {
                    (ChargerRole.FloatVoltage, "2.55"),
                    (ChargerRole.CutoffVoltage, "1.6"),
                    (ChargerRole.TaperCurrent, "0.5"),
                }
            )
            {
                d.Roles.Single(r => r.Role == role).Own = own;
            }

            var charge = d.Roles.Single(r => r.Role == ChargerRole.BoostVoltage);
            charge.Own = "abc";
            Assert.Equal("Нужно положительное число", charge.OwnError);
            charge.Own = "2,65";
            Assert.Null(charge.OwnError);
            Assert.Equal("53 V", charge.Battery);
            Assert.Equal("53", charge.Device);
            Assert.True(d.CanFill);
            charge.Own = "3.5";
            Assert.False(d.CanFill);
            Assert.Contains("выше предела ячейки", d.Messages);
            return Task.CompletedTask;
        });
}

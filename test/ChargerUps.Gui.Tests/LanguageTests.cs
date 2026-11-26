using Xunit;

namespace ChargerUps.Gui.Tests;

[Collection(nameof(LanguageSwitching))]
public sealed class LanguageTests
{
    [Fact]
    public Task The_language_switches_the_window_and_the_names_at_once_without_losing_edits() =>
        GuiHarness.Run(async g =>
        {
            var vm = g.Vm;
            var cv = g.Setting("CURVE_CV");
            var russian = cv.Label;
            cv.InProfile = "57";
            try
            {
                vm.Connection.SelectedLanguage = "en";
                await vm.Connection.LanguageChange;
                Assert.Empty(g.Dialogs.Errors);
                Assert.Equal("Charge voltage (CV)", cv.Label);
                Assert.Equal("57", cv.InProfile);
                Assert.Equal(("Disconnect", "Start"), (vm.ConnectText, vm.Monitor.WatchText));
                Assert.Contains(vm.Info.Rows, r => r.Label == "Parameter names" && r.Value == "en");
                Assert.Contains("Parameter names: en", g.Log);
            }
            finally
            {
                vm.Connection.SelectedLanguage = "ru";
                await vm.Connection.LanguageChange;
            }
            Assert.Equal(russian, cv.Label);
            Assert.Equal("Отключить", vm.ConnectText);
        });

    [Fact]
    public Task What_the_core_objects_to_is_said_in_the_window_language_and_follows_a_switch() =>
        GuiHarness.Run(async g =>
        {
            var vm = g.Vm;
            await vm.Profile.OpenAsync(
                g.WriteProfile("""{ "target": "DRS-*-48", "set": { "CURVE_CV": 50, "CURVE_FV": 58 } }""")
            );
            var fv = g.Setting("CURVE_FV");
            Assert.Contains("должно быть", fv.Problem);
            try
            {
                vm.Connection.SelectedLanguage = "en";
                await vm.Connection.LanguageChange;
                Assert.Contains("must be", fv.Problem);
            }
            finally
            {
                vm.Connection.SelectedLanguage = "ru";
                await vm.Connection.LanguageChange;
            }
        });

    [Fact]
    public Task The_window_switches_before_connecting_too() =>
        GuiHarness.Run(
            async g =>
            {
                try
                {
                    g.Vm.Connection.SelectedLanguage = "en";
                    await g.Vm.Connection.LanguageChange;
                    Assert.Equal(("Connect", "○ not connected"), (g.Vm.ConnectText, g.Vm.StatusConnection));
                }
                finally
                {
                    g.Vm.Connection.SelectedLanguage = "ru";
                    await g.Vm.Connection.LanguageChange;
                }
                Assert.Equal("Подключить", g.Vm.ConnectText);
            },
            connect: false
        );
}

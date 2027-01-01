using ChargerUps.Gui.ViewModels.Shell;
using Xunit;

namespace ChargerUps.Gui.Tests;

public sealed class VersionTests
{
    [Theory]
    [InlineData("1.1.0+ffe6674198a4d4393bfadd6c71f6feb3c4c1cd13", "1.1.0", "ffe6674", "1.1.0")]
    [InlineData("1.1.1-2-dirty+ffe6674198a4", "1.1.1-2-dirty", "ffe6674", "1.1.1")]
    [InlineData("0.0.0-local", "0.0.0-local", "", "0.0.0")]
    public void A_build_says_its_version_and_commit(string informational, string version, string commit, string number)
    {
        var v = AppVersion.Parse(informational);
        Assert.Equal((version, commit, number), (v.Version, v.Commit, v.Number));
    }

    [Fact]
    public Task The_status_bar_and_the_log_show_it() =>
        GuiHarness.Run(
            async g =>
            {
                await g.Vm.Connection.LanguageChange;
                var vm = new MainViewModel(new FakeDialogs()) { Version = new("1.1.0", "ffe6674") };
                vm.LogVersion();
                Assert.Equal("v1.1.0", vm.StatusVersion);
                Assert.Equal("Версия программы 1.1.0 (ffe6674)", vm.VersionTip);
                Assert.EndsWith("Charger & UPS Configurator 1.1.0 (ffe6674)", vm.LogLines[0], StringComparison.Ordinal);
            },
            connect: false
        );
}

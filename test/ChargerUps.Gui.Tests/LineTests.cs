using System.Reflection;
using ChargerUps.Gui.ViewModels.Shell;
using ChargerUps.ModbusMap.Driver;
using ChargerUps.Shared.Device;
using Xunit;

namespace ChargerUps.Gui.Tests;

public sealed class LineTests
{
    [Theory]
    [InlineData(null, LineLevel.None)]
    [InlineData(100, LineLevel.Good)]
    [InlineData(99, LineLevel.Fair)]
    [InlineData(95, LineLevel.Fair)]
    [InlineData(94, LineLevel.Poor)]
    [InlineData(0, LineLevel.Poor)]
    public void The_square_is_green_only_with_nothing_lost(int? percent, LineLevel level) =>
        Assert.Equal(level, LineViewModel.LevelOf(percent));

    [Fact]
    public Task Without_a_device_the_square_is_grey_and_does_nothing() =>
        GuiHarness.Run(
            g =>
            {
                var line = g.Vm.Line;
                Assert.Equal(("—", LineLevel.None), (line.QualityText, line.Level));
                Assert.False(line.TestCommand.CanExecute(null));
                Assert.Contains("после подключения", line.Tip);
                return Task.CompletedTask;
            },
            connect: false
        );

    [Fact]
    public Task A_device_whose_line_is_not_judged_leaves_the_square_grey_and_inactive() =>
        GuiHarness.Run(g =>
        {
            var line = g.Vm.Line;
            line.Attach(DispatchProxy.Create<IDevice, NoLineDevice>());
            Assert.Equal(("—", LineLevel.None), (line.QualityText, line.Level));
            Assert.False(line.TestCommand.CanExecute(null));
            Assert.Contains("не оценивается", line.Tip);
            return Task.CompletedTask;
        });

    [Fact]
    public Task A_clean_line_is_green_and_a_test_fills_the_panel() =>
        GuiHarness.Run(async g =>
        {
            var line = g.Vm.Line;
            Assert.Equal(("100", LineLevel.Good), (line.QualityText, line.Level));
            Assert.Contains("последних 100 запросов", line.Tip);

            await line.TestCommand.ExecuteAsync(null);
            Assert.True(line.IsPanelOpen);
            Assert.Equal((100, 100), (line.Result!.Count, line.Result.Answered));
            Assert.Equal("Ответил на 100 из 100 запросов (100%)", line.TestStatus);
            Assert.Equal("Без ответа: 0", line.TestLost);
            Assert.StartsWith("Время ответа, мс: мин ", line.TestTime);
            Assert.Equal(("Линия в порядке.", LineLevel.Good), (line.Verdict, line.VerdictLevel));
            Assert.Contains("Проверка линии — Ответил на 100 из 100", g.Log);
            Assert.Empty(g.Dialogs.Errors);
        });

    [Fact]
    public Task Noise_turns_the_square_red_and_the_verdict_says_what_to_check() =>
        GuiHarness.Run(async g =>
        {
            var line = g.Vm.Line;
            ((MapDevice)g.Vm.Session!.Device).Emulator!.DropEvery = 10;
            await line.TestCommand.ExecuteAsync(null);
            Assert.Equal(90, line.Result!.Percent);
            Assert.Equal(("90", LineLevel.Poor), (line.QualityText, line.Level));
            Assert.Equal(LineLevel.Poor, line.VerdictLevel);
            Assert.Contains("терминатор", line.Verdict);
            // Lost test requests are what the test measures: the link stays, no dialog
            Assert.False(g.Vm.LinkLost);
            Assert.Empty(g.Dialogs.Infos);
        });

    [Fact]
    public Task No_test_while_another_action_runs() =>
        GuiHarness.Run(async g =>
        {
            var hold = new TaskCompletionSource();
            var write = g.Vm.RunAsync("write", () => hold.Task, writes: true);
            Assert.False(g.Vm.Line.TestCommand.CanExecute(null));
            hold.SetResult();
            await write;
            Assert.True(g.Vm.Line.TestCommand.CanExecute(null));
        });

    [Fact]
    public Task A_lost_link_greys_the_square() =>
        GuiHarness.Run(async g =>
        {
            var device = (MapDevice)g.Vm.Session!.Device;
            device.KeepAliveInterval = TimeSpan.FromMilliseconds(50);
            device.Emulator!.Silent = true;
            for (var i = 0; i < 300 && !g.Vm.LinkLost; i++)
            {
                await Task.Delay(20, GuiHarness.Ct);
            }
            Assert.Equal(("—", LineLevel.None), (g.Vm.Line.QualityText, g.Vm.Line.Level));
            Assert.False(g.Vm.Line.TestCommand.CanExecute(null));
        });
}

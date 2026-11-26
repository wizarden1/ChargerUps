using ChargerUps.ModbusMap.Driver;
using Xunit;

namespace ChargerUps.Gui.Tests;

// What the user is told when something fails: their own mistakes and the line's in plain words, a bug as a bug
public sealed class ErrorTests
{
    [Fact]
    public Task A_dead_line_is_an_ordinary_error_in_the_drivers_words() =>
        GuiHarness.Run(async g =>
        {
            ((MapDevice)g.Vm.Session!.Device).Emulator!.Silent = true;
            await g.Vm.Settings.ReadCommand.ExecuteAsync(null);
            var shown = Assert.Single(g.Dialogs.Errors);
            Assert.Contains("Нет ответа от 0x83 на симулированной линии", shown);
            Assert.DoesNotContain("Внутренняя ошибка", shown);
        });

    [Fact]
    public Task A_bug_is_an_internal_error_with_its_stack_in_the_log_only() =>
        GuiHarness.Run(async g =>
        {
            g.Dialogs.Buggy = true;
            g.Setting("CURVE_CV").InProfile = "57";
            await g.Vm.Profile.SaveAsCommand.ExecuteAsync(null);
            var shown = Assert.Single(g.Dialogs.Errors);
            Assert.Contains("Внутренняя ошибка: a bug in the dialog", shown);
            Assert.DoesNotContain("FakeDialogs", shown);
            Assert.Contains("Внутренняя ошибка (Сохранение профиля): System.InvalidOperationException", g.Log);
            Assert.Contains("FakeDialogs.SaveProfile", g.Log);
        });
}

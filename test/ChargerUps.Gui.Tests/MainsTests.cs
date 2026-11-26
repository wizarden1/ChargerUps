using ChargerUps.Core.Monitor;
using ChargerUps.Gui.ViewModels.Monitor;
using ChargerUps.ModbusMap.Driver;
using ChargerUps.Shared.Device;
using Xunit;

namespace ChargerUps.Gui.Tests;

public sealed class MainsTests
{
    [Fact]
    public Task The_chart_marks_where_the_mains_went_and_where_they_came_back() =>
        GuiHarness.Run(async g =>
        {
            var emulator = ((MapDevice)g.Vm.Session!.Device).Emulator!;
            var flag = g.Vm.Session.Catalog.MainsLost!;
            var m = g.Vm.Monitor;
            await m.SampleOnceAsync(GuiHarness.Ct);
            Assert.Empty(m.Chart.Outages);

            emulator.Flag(flag, true);
            await m.SampleOnceAsync(GuiHarness.Ct);
            Assert.Null(Assert.Single(m.Chart.Outages).End);

            emulator.Flag(flag, false);
            await m.SampleOnceAsync(GuiHarness.Ct);
            var outage = Assert.Single(m.Chart.Outages);
            // Samples from the simulator can share a clock tick, so the end may equal the start
            Assert.True(outage.End >= outage.Start);
        });

    [Fact]
    public Task A_sample_without_the_flags_group_says_nothing_about_the_mains() =>
        GuiHarness.Run(g =>
        {
            var catalog = g.Vm.Session!.Catalog;
            Assert.Equal("FAULT_STATUS.AC_FAIL", catalog.MainsLost);
            MonitorSample Sample(string name, ParameterValue value) => new(DateTime.Now, [new(name, value)]);
            Assert.Null(MonitorViewModel.MainsLostOf(catalog, Sample("READ_VOUT", new ParameterValue.Number(48))));
            Assert.True(
                MonitorViewModel.MainsLostOf(catalog, Sample("FAULT_STATUS", new ParameterValue.Text("AC_FAIL,OP_OFF")))
            );
            Assert.False(MonitorViewModel.MainsLostOf(catalog, Sample("FAULT_STATUS", new ParameterValue.Text(""))));
            return Task.CompletedTask;
        });
}

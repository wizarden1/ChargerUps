using ChargerUps.Shared.Catalog;
using ChargerUps.Shared.Errors;
using Xunit;

namespace ChargerUps.Gui.Tests;

public sealed class MonitorTests
{
    [Fact]
    public Task A_sample_fills_one_row_and_the_csv() =>
        GuiHarness.Run(async g =>
        {
            var m = g.Vm.Monitor;
            m.WriteCsv = true;
            await m.SampleOnceAsync(GuiHarness.Ct);
            await m.SampleOnceAsync(GuiHarness.Ct);
            Assert.Equal(m.CheckedNames.Count + 1, m.Columns.Count);
            Assert.Equal("Время", m.Columns[0].Header);
            Assert.Equal(2, m.Rows.Count);
            Assert.All(m.Rows, r => Assert.Equal(m.Columns.Count, r.Cells.Count));
            Assert.NotNull(m.CsvPath);
            var lines = File.ReadAllLines(m.CsvPath);
            Assert.Equal(3, lines.Length);
            Assert.StartsWith("\"Time\",", lines[0]);
        });

    [Fact]
    public Task The_chart_gets_a_line_per_number_an_axis_per_unit_and_the_charge_stage() =>
        GuiHarness.Run(async g =>
        {
            var m = g.Vm.Monitor;
            await m.SampleOnceAsync(GuiHarness.Ct);
            await m.SampleOnceAsync(GuiHarness.Ct);
            var vbat = m.Chart.Series.Single(s => s.Name == "READ_VBAT");
            Assert.Equal(("V", 2), (vbat.Unit, vbat.Ys.Count));
            // Flags and value names are not lines: the stage band says what the flags mean
            Assert.DoesNotContain(m.Chart.Series, s =>
                s.Name is "CHG_STATUS" or "FAULT_STATUS" or "SYSTEM_STATUS.CHG_UPS"
            );
            Assert.Equal(["V", "A"], m.Chart.Units.Take(2));
            var stage = Assert.Single(m.Chart.Stages);
            Assert.Equal((ChargeStage.Float, vbat.Xs[0], vbat.Xs[1]), (stage.Stage, stage.Start, stage.End));

            // The band is the flags' news, not a line's: it stays when the numbers are unticked
            m.Sections[0].IsChecked = false;
            Assert.Empty(m.Chart.Series);
            Assert.Single(m.Chart.Stages);
        });

    [Fact]
    public Task Changing_the_selection_keeps_the_rows_and_lines_and_starts_a_new_csv() =>
        GuiHarness.Run(async g =>
        {
            var m = g.Vm.Monitor;
            m.WriteCsv = true;
            var items = m.Sections.SelectMany(s => s.Items).ToList();
            var vin = items.Single(i => i.Name == "READ_VIN");
            vin.IsChecked = false;
            await m.SampleOnceAsync(GuiHarness.Ct);
            var first = m.CsvPath;
            var vbat = m.Chart.Series.Single(s => s.Name == "READ_VBAT");

            vin.IsChecked = true;
            items.Single(i => i.Name == "READ_IOUT").IsChecked = false;
            Assert.Contains(m.Columns, c => c.Name == "READ_VIN");
            Assert.DoesNotContain(m.Columns, c => c.Name == "READ_IOUT");
            var old = Assert.Single(m.Rows);
            Assert.Equal("", old["READ_VIN"]);
            Assert.Same(vbat, m.Chart.Series.Single(s => s.Name == "READ_VBAT"));
            Assert.Empty(m.Chart.Series.Single(s => s.Name == "READ_VIN").Xs);
            Assert.DoesNotContain(m.Chart.Series, s => s.Name == "READ_IOUT");

            await m.SampleOnceAsync(GuiHarness.Ct);
            Assert.Equal(2, m.Rows.Count);
            Assert.NotEqual("", m.Rows[0]["READ_VIN"]);
            Assert.Equal(2, vbat.Ys.Count);
            Assert.Single(m.Chart.Series.Single(s => s.Name == "READ_VIN").Ys);
            Assert.NotEqual(first, m.CsvPath);
            Assert.Equal(2, File.ReadAllLines(first!).Length);
            Assert.Equal(2, File.ReadAllLines(m.CsvPath!).Length);
        });

    [Fact]
    public Task Unticking_everything_leaves_no_columns_and_nothing_to_sample() =>
        GuiHarness.Run(async g =>
        {
            var m = g.Vm.Monitor;
            var section = m.Sections[0];
            section.IsChecked = false;
            Assert.All(section.Items, i => Assert.False(i.IsChecked));
            section.Items[0].IsChecked = true;
            Assert.Equal(section.Items.Count == 1 ? true : null, section.IsChecked);
            foreach (var s in m.Sections)
            {
                s.IsChecked = false;
            }

            Assert.Empty(m.Columns);
            await Assert.ThrowsAsync<ChargerUpsException>(() => m.SampleOnceAsync(GuiHarness.Ct));
        });

    [Fact]
    public Task Monitoring_runs_until_stopped() =>
        GuiHarness.Run(async g =>
        {
            var m = g.Vm.Monitor;
            m.Interval = 1;
            m.Start();
            Assert.Equal("Мониторинг: каждые 1 с", g.Vm.Operation);
            for (var i = 0; i < 100 && m.Rows.Count < 2; i++)
            {
                await Task.Delay(50, GuiHarness.Ct);
            }

            m.Stop();
            await m.Loop;
            Assert.True(m.Rows.Count >= 2);
            Assert.Equal("Старт", m.WatchText);
            Assert.Equal("Готово", g.Vm.Operation);
        });
}

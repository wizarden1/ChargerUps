using ChargerUps.Gui.ViewModels.Settings;
using ChargerUps.Gui.ViewModels.Shell;
using ChargerUps.ModbusMap.Driver;
using ChargerUps.Shared.Errors;
using Xunit;

namespace ChargerUps.Gui.Tests;

public sealed class ConnectionTests
{
    [Fact]
    public Task Connecting_by_search_fills_every_tab() =>
        GuiHarness.Run(g =>
        {
            var vm = g.Vm;
            Assert.Equal(0x83, vm.Connection.SelectedAddress?.SlaveId);
            Assert.Equal("Charger & UPS Configurator — DRS-480-48", vm.Title);
            Assert.Equal("Адрес: 0x83", vm.StatusAddress);
            Assert.Contains("Подключено: DRS-480-48", g.Log);
            Assert.True(vm.Settings.Rows.Count > 10);
            Assert.True(vm.Settings.HasCurve);
            Assert.NotNull(vm.Settings.Curve);
            Assert.Null(vm.Settings.Curve.New);
            Assert.Equal(vm.Settings.Rows.Count, vm.Settings.VisibleRows.Count);
            Assert.Equal(SettingsViewModel.AllSections, vm.Settings.Sections[0]);
            Assert.Contains(vm.Info.Rows, r => r.Label == "Карта" && r.Value == "drs");
            Assert.Contains(vm.Info.Rows, r => r.Value.Contains("DRS-480-48"));
            // DIP 1 is read back, not set: it shows with the device's facts, not among the settings
            Assert.Contains(vm.Info.Rows, r => r.Label == "Число стадий заряда (DIP 1)" && r.Value == "3stage");
            Assert.DoesNotContain(vm.Settings.Rows, r => r.Name == "CURVE_CONFIG.STGS");
            Assert.NotEmpty(vm.Monitor.Sections);
            Assert.NotEmpty(vm.Monitor.CheckedNames);
            Assert.False(vm.CanEditConnection);
            Assert.True(vm.CanUseDevice);
            // The simulator once, the model once
            Assert.Equal(
                ("Подключение: симулятор", "Адрес: 0x83", "Линия: RTU", "DRS-480-48"),
                (vm.StatusVia, vm.StatusAddress, vm.StatusLine, vm.StatusModel)
            );
            return Task.CompletedTask;
        });

    [Fact]
    public Task Disconnect_lets_go_and_stops_monitoring() =>
        GuiHarness.Run(async g =>
        {
            g.Vm.Monitor.Start();
            Assert.True(g.Vm.Monitor.IsRunning);
            await g.Vm.Connection.ToggleConnectionCommand.ExecuteAsync(null);
            Assert.False(g.Vm.IsConnected);
            Assert.False(g.Vm.Monitor.IsRunning);
            Assert.Equal("Подключение: —", g.Vm.StatusVia);
            Assert.Contains("Отключено: DRS-480-48", g.Log);
            // The port is free again: the next search opens it
            await g.Vm.Connection.FindCommand.ExecuteAsync(null);
            Assert.Empty(g.Dialogs.Errors);
            Assert.Equal(2, g.Vm.Connection.AddressItems.Count);
        });

    [Fact]
    public Task A_manual_address_must_be_in_the_map() =>
        GuiHarness.Run(
            async g =>
            {
                var vm = g.Vm;
                vm.Connection.ManualAddress = true;
                vm.Connection.ManualAddressText = "0x10";
                await vm.Connection.ToggleConnectionCommand.ExecuteAsync(null);
                Assert.False(vm.IsConnected);
                Assert.Contains(g.Dialogs.Errors, e => e.Contains("0x10 вне диапазона карты"));
                vm.Connection.ManualAddressText = "131";
                await vm.Connection.ToggleConnectionCommand.ExecuteAsync(null);
                Assert.True(vm.IsConnected);
                Assert.Equal("Адрес: 0x83", vm.StatusAddress);
            },
            connect: false
        );

    [Fact]
    public Task What_was_found_belongs_to_the_way_it_was_searched() =>
        GuiHarness.Run(
            async g =>
            {
                var c = g.Vm.Connection;
                await c.FindCommand.ExecuteAsync(null);
                Assert.Equal(2, c.AddressItems.Count);

                c.SelectedKind = ConnectionKind.Modbus;
                Assert.True(c.IsSerial);
                Assert.False(c.IsSimulated);
                Assert.Single(c.AddressItems);
                await c.FindCommand.ExecuteAsync(null);
                Assert.Contains(g.Dialogs.Errors, e => e.Contains("Нет COM-порта"));
            },
            connect: false
        );

    // A DRS is built for one bus or the other, so the user says which; an NPB has CAN alone
    [Fact]
    public Task The_ways_to_connect_are_the_maps_buses_and_the_simulator() =>
        GuiHarness.Run(
            g =>
            {
                var c = g.Vm.Connection;
                Assert.Equal([ConnectionKind.Modbus, ConnectionKind.Can, ConnectionKind.Simulated], c.Kinds);
                c.SelectedKind = ConnectionKind.Modbus;
                Assert.False(c.IsCan);

                // Each map starts on its first bus: an NPB on CAN does not make the next DRS a CAN one
                c.SelectedMap = c.Maps.Single(m => m.Name == "npb");
                Assert.Equal([ConnectionKind.Can, ConnectionKind.Simulated], c.Kinds);
                Assert.Equal(ConnectionKind.Can, c.SelectedKind);
                Assert.True(c.IsCan);
                Assert.True(c.IsSerial);
                c.SelectedMap = c.Maps.Single(m => m.Name == "drs");
                Assert.Equal(ConnectionKind.Modbus, c.SelectedKind);

                // The simulator plays any map
                c.SelectedKind = ConnectionKind.Simulated;
                c.SelectedMap = c.Maps.Single(m => m.Name == "npb");
                Assert.Equal(ConnectionKind.Simulated, c.SelectedKind);
                return Task.CompletedTask;
            },
            connect: false
        );

    [Fact]
    public void Opening_the_port_list_reads_the_ports_anew()
    {
        List<ComPort> ports = [];
        var c = new MainViewModel(new FakeDialogs(), listPorts: () => ports).Connection;
        Assert.Equal([PortItem.None], c.Ports);
        Assert.Null(c.SelectedPort);

        void Open()
        {
            c.PortListOpen = true;
            c.PortListOpen = false;
        }

        // The one there is needs no choosing
        ports.Add(new("COM5", "Prolific USB-to-Serial Comm Port"));
        Open();
        Assert.Equal("COM5", c.SelectedPort);

        // More of them leave the choice alone, a lost one goes to what is left
        ports.Insert(0, new("COM1", "Communications Port"));
        Open();
        Assert.Equal((2, "COM5"), (c.Ports.Count, c.SelectedPort));
        ports.RemoveAt(1);
        Open();
        Assert.Equal("COM1", c.SelectedPort);
        ports.Clear();
        Open();
        Assert.Null(c.SelectedPort);
    }

    // How a unit is given its address is the map's: the field's tip changes with the map and the bus
    [Fact]
    public Task The_address_tip_follows_the_map() =>
        GuiHarness.Run(
            async g =>
            {
                var c = g.Vm.Connection;
                await c.LanguageChange;
                Assert.Contains(
                    "разъёме CN12:\n0x83 — без перемычек, заводской",
                    c.AddressTip,
                    StringComparison.Ordinal
                );
                c.SelectedKind = ConnectionKind.Can;
                Assert.Contains(
                    "разъёме CN12:\n0x03 — без перемычек, заводской",
                    c.AddressTip,
                    StringComparison.Ordinal
                );
                c.SelectedMap = c.Maps.Single(m => m.Name == "npb");
                Assert.Contains(
                    "разъёме CN71:\n0x03 — без перемычек, заводской",
                    c.AddressTip,
                    StringComparison.Ordinal
                );
                Assert.DoesNotContain("RS485", c.AddressTip, StringComparison.Ordinal);
            },
            connect: false
        );

    [Fact]
    public Task An_NPB_connects_over_CAN_at_its_own_default_address() =>
        GuiHarness.Run(
            async g =>
            {
                var c = g.Vm.Connection;
                c.SelectedMap = c.Maps.Single(m => m.Name == "npb");
                c.SelectedModel = "NPB-1700-48";
                await c.ToggleConnectionCommand.ExecuteAsync(null);
                Assert.Empty(g.Dialogs.Errors);
                Assert.Equal(
                    ("Адрес: 0x03", "Линия: CAN", "NPB-1700-48"),
                    (g.Vm.StatusAddress, g.Vm.StatusLine, g.Vm.StatusModel)
                );
                Assert.Equal(["OPERATION", "VOUT_SET", "IOUT_SET"], g.Vm.Control.Rows.Select(r => r.Name));
            },
            connect: false
        );

    // WPF gives every dispatcher operation its own context object: comparing objects re-posted each log line forever
    [Fact]
    public void Log_on_the_ui_thread_appends_at_once_whatever_context_object_is_current()
    {
        var original = SynchronizationContext.Current;
        var first = new CountingContext();
        try
        {
            SynchronizationContext.SetSynchronizationContext(first);
            var vm = new MainViewModel(new FakeDialogs(), new AppPaths("p", "b", "l"), () => []);
            SynchronizationContext.SetSynchronizationContext(new CountingContext());
            vm.Log("one");
            Assert.Single(vm.LogLines);
            Assert.Equal(0, first.Posts);
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(original);
        }
    }

    [Theory]
    [InlineData("0x83", 0x83)]
    [InlineData("131", 131)]
    [InlineData("0x80 — DRS-480-48", 0x80)]
    [InlineData("auto", null)]
    [InlineData("", null)]
    public void Addresses_are_read_as_hex_or_decimal(string text, int? expected) =>
        Assert.Equal(expected, ConnectionViewModel.ParseSlaveId(text));

    [Fact]
    public void An_address_that_is_not_a_number_is_refused() =>
        Assert.Throws<ChargerUpsException>(() => ConnectionViewModel.ParseSlaveId("x83"));
}

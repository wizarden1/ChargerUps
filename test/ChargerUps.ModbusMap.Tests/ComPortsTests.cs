using System.IO.Ports;
using ChargerUps.ModbusMap.Driver;
using Xunit;

namespace ChargerUps.ModbusMap.Tests;

public sealed class ComPortsTests
{
    [Fact]
    public void Ports_go_by_number_each_with_its_device()
    {
        var devices = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["COM10"] = "Standard Serial over Bluetooth link (COM10)",
            ["COM5"] = "Prolific USB-to-Serial Comm Port (COM5)",
        };
        Assert.Equal(
            [
                new("COM3", ""),
                new("COM5", "Prolific USB-to-Serial Comm Port"),
                new("COM10", "Standard Serial over Bluetooth link"),
            ],
            ComPorts.Named(["COM10", "COM3", "COM5", "COM3"], devices)
        );
    }

    // Whatever this computer has: every port is listed, a device named or not
    [Fact]
    public void The_ports_of_this_computer_are_all_there() =>
        Assert.Equal(SerialPort.GetPortNames().Distinct().Order(), ComPorts.List().Select(p => p.Name).Order());
}

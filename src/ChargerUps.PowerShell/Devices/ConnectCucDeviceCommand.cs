using System.Management.Automation;
using ChargerUps.ModbusMap.Driver;
using ChargerUps.Shared.Text;

namespace ChargerUps.PowerShell.Devices;

/// <summary>
/// Opens the line and finds the unit; the map decides Modbus RTU or CAN through the SBP-001. The only cmdlet that
/// knows the driver: the others work with any device through the core.
/// </summary>
[Cmdlet(VerbsCommunications.Connect, "CucDevice", DefaultParameterSetName = PortSet)]
[OutputType(typeof(CucDevice))]
public sealed class ConnectCucDeviceCommand : CucCmdlet
{
    private const string PortSet = "Port";
    private const string SimulatorSet = "Simulator";

    /// <summary>The map that describes the unit: drs, npb, or a path to a *.map.json.</summary>
    [Parameter(Mandatory = true, Position = 0)]
    public string Map { get; set; } = "";

    /// <summary>The COM port of the RS485 adapter or of the SBP-001.</summary>
    [Parameter(Mandatory = true, Position = 1, ParameterSetName = PortSet)]
    public string Port { get; set; } = "";

    /// <summary>A simulated unit of this model instead of a port.</summary>
    [Parameter(Mandatory = true, ParameterSetName = SimulatorSet)]
    public string Simulate { get; set; } = "";

    /// <summary>The unit's address on the bus, 0x83 or 131; without it the map's addresses are polled for the one unit there.</summary>
    [Parameter]
    [ValidateRange(0, 255)]
    public int? Address { get; set; }

    protected override void Process()
    {
        var line = ParameterSetName == SimulatorSet ? LineAddress.Simulated(Simulate) : LineAddress.Serial(Port);
        var connection = new MapConnection(Map, line, Address, Lang.Current.Language);
        var device = Wait(MapDevice.ConnectAsync(connection, cancellationToken: Cancellation));
        // drs.map.json is the map drs, whether it was named or given as a path
        var map = Path.GetFileName(device.MapPath).Replace(".map.json", "", StringComparison.OrdinalIgnoreCase);
        var unit = new CucDevice(device, map);
        DeviceRegistry.Add(unit);
        WriteObject(unit);
    }
}

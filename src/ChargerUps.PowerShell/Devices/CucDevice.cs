using ChargerUps.Shared.Device;
using ChargerUps.Shared.Errors;
using ChargerUps.Shared.Text;

namespace ChargerUps.PowerShell.Devices;

/// <summary>A unit connected in this session: what Connect-CucDevice returns and the other cmdlets take with -Device.</summary>
public sealed class CucDevice
{
    private readonly IDevice _device;
    private int _closed;

    internal CucDevice(IDevice device, string map)
    {
        _device = device;
        Model = device.Model;
        Map = map;
        Connection = device.Connection;
        Address = device.Address;
        Line = device.Line;
    }

    public string Model { get; }
    public string Map { get; }
    public string Connection { get; }
    public string Address { get; }
    public string Line { get; }

    /// <summary>False once Disconnect-CucDevice ran or the session that opened it closed.</summary>
    public bool Connected => Volatile.Read(ref _closed) == 0;

    /// <summary>The driver, while the unit is connected.</summary>
    internal IDevice Open =>
        Connected
            ? _device
            : throw new ChargerUpsException(new Phrase("ps.disconnected", ("model", Model), ("address", Address)));

    /// <summary>Closes the line once; what went wrong closing it, if anything, for the caller to warn about.</summary>
    internal Exception? Close()
    {
        if (Interlocked.Exchange(ref _closed, 1) == 1)
        {
            return null;
        }
        try
        {
            _device.DisposeAsync().AsTask().GetAwaiter().GetResult();
            return null;
        }
        // The SBP may be gone with its USB cable; the port is released all the same
        catch (Exception e)
        {
            return e;
        }
    }

    public override string ToString() => $"{Model} {Address} {Connection}";
}

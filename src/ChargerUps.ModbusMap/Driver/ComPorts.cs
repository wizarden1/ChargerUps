using System.IO.Ports;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Security;
using Microsoft.Win32;

namespace ChargerUps.ModbusMap.Driver;

/// <summary>The COM ports the computer has now. Quick enough to ask each time a list is opened, however many there are.</summary>
public static class ComPorts
{
    // Windows' setup class of COM and LPT ports
    private const string PortsClass = "{4d36e978-e325-11ce-bfc1-08002be10318}";
    private const string DevicesKey = @"SYSTEM\CurrentControlSet\Enum\";
    private const uint OfClass = 0x200;
    private const uint Present = 0x100;

    public static IReadOnlyList<ComPort> List() =>
        Named(SerialPort.GetPortNames(), OperatingSystem.IsWindows() ? DeviceNames() : []);

    /// <summary>COM3 before COM10; the device's name without the port's, which Windows puts at its end.</summary>
    internal static IReadOnlyList<ComPort> Named(IEnumerable<string> ports, Dictionary<string, string> devices) =>
        [
            .. ports
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(p => p.Length)
                .ThenBy(p => p, StringComparer.OrdinalIgnoreCase)
                .Select(p => new ComPort(
                    p,
                    devices.GetValueOrDefault(p, "").Replace($"({p})", "", StringComparison.OrdinalIgnoreCase).Trim()
                )),
        ];

    // Only the devices plugged in: the registry keeps every adapter there ever was, often under the same port
    [SupportedOSPlatform("windows")]
    private static Dictionary<string, string> DeviceNames()
    {
        var names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var id in PresentDevices())
        {
            try
            {
                using var device = Registry.LocalMachine.OpenSubKey(DevicesKey + id);
                using var parameters = device?.OpenSubKey("Device Parameters");
                if (parameters?.GetValue("PortName") is string port && device?.GetValue("FriendlyName") is string name)
                {
                    names[port] = name;
                }
            }
            // A port without a name is still a port
            catch (Exception e) when (e is SecurityException or UnauthorizedAccessException or IOException) { }
        }
        return names;
    }

    [SupportedOSPlatform("windows")]
    private static string[] PresentDevices()
    {
        const uint Filter = OfClass | Present;
        if (CM_Get_Device_ID_List_SizeW(out var length, PortsClass, Filter) != 0)
        {
            return [];
        }
        var ids = new char[length];
        return CM_Get_Device_ID_ListW(PortsClass, ids, length, Filter) == 0
            ? new string(ids).Split('\0', StringSplitOptions.RemoveEmptyEntries)
            : [];
    }

    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern int CM_Get_Device_ID_List_SizeW(out uint length, string filter, uint flags);

    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern int CM_Get_Device_ID_ListW(string filter, [Out] char[] ids, uint length, uint flags);
}

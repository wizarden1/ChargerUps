#:project ../src/ChargerUps.ModbusMap/ChargerUps.ModbusMap.csproj
// The maps load by reflection; a file-based app turns it off for native publishing unless told otherwise
#:property PublishAot=false

// Checks a map's guesses against a real unit, reading only: the byte order, the factors the map only infers, and
// whether the unit reads neighbouring registers in one request. A mismatch is fixed in the map, not in the code.
// Run from the repository root: dotnet run tools/check-device.cs -- COM5 [ADDRESS] [MAP]; sim:MODEL is a dry run
using System.Globalization;
using ChargerUps.ModbusMap.Driver;
using ChargerUps.ModbusMap.Emulator;
using ChargerUps.ModbusMap.Map;
using ChargerUps.ModbusMap.Schema;
using ChargerUps.ModbusRtu;
using ChargerUps.Shared.Catalog;
using ChargerUps.Shared.Device;
using ChargerUps.Shared.Errors;

if (args.Length == 0)
{
    Console.Error.WriteLine(
        "Usage: dotnet run tools/check-device.cs -- COM5 [ADDRESS] [MAP]   (sim:DRS-480-48 for a dry run)"
    );
    return 2;
}
var line = args[0].StartsWith("sim:", StringComparison.OrdinalIgnoreCase)
    ? LineAddress.Simulated(args[0][4..])
    : LineAddress.Serial(args[0]);
int? asked = args.Length > 1 ? Check.ParseAddress(args[1]) : null;
var mapName = args.Length > 2 ? args[2] : "drs";
try
{
    var map = DeviceMap.Load(mapName);
    Console.WriteLine($"Map {mapName} {map.Data.MapVersion}, line {args[0]}");

    byte slaveId;
    string model;
    HashSet<string> live;
    await using (var device = await MapDevice.ConnectAsync(new MapConnection(mapName, line, asked, "en")))
    {
        slaveId = (byte)Check.ParseAddress(device.Address);
        model = device.Model;
        Console.WriteLine($"Connected: {model} at {device.Address}, {device.Line}");
        var catalog = device.Describe();
        await Check.Passport(device, catalog);
        await Check.InferredFactors(device, map);
        live = new(
            catalog.Parameters.Where(p => p.Role == ParameterRole.Telemetry).Select(p => p.Group),
            StringComparer.OrdinalIgnoreCase
        );
    }
    var problems = 0;
    if (map.Data.Transport.Modbus is { } modbus)
    {
        using var raw = Check.OpenLine(modbus, map, line, model, slaveId);
        problems = Check.BlockReads(modbus, map, raw, slaveId, live);
    }
    else
    {
        Console.WriteLine();
        Console.WriteLine("Block reads: the map speaks CAN, one register per request, nothing to check");
    }
    Console.WriteLine();
    Console.WriteLine(problems == 0 ? "Result: nothing to look at" : $"Result: {problems} to look at");
    return problems == 0 ? 0 : 1;
}
// A port that will not open, a unit that does not answer, a broken map: said in one line, not a stack
catch (Exception e) when (e is ChargerUpsException or ModbusLineException or TimeoutException)
{
    Console.Error.WriteLine(e.Message);
    return 1;
}

// The steps, apart from the run: each its own method
internal static class Check
{
    public static int ParseAddress(string text) =>
        text.StartsWith("0x", StringComparison.OrdinalIgnoreCase)
            ? Convert.ToInt32(text[2..], 16)
            : int.Parse(text, CultureInfo.InvariantCulture);

    // Text read from ASCII registers: readable text means the byte order is right
    public static async Task Passport(MapDevice device, DeviceCatalog catalog)
    {
        var values = await device.ReadAsync([
            .. catalog.Parameters.Where(p => p.Role == ParameterRole.Info).Select(p => p.Name),
        ]);
        Console.WriteLine();
        Console.WriteLine("Passport — readable text means the byte order is right:");
        foreach (var v in values)
        {
            Console.WriteLine($"  {catalog.Find(v.Name)?.Label ?? v.Name, -30} {v.Value}");
        }
    }

    // On a unit with factory values each equals the map's default; a factor off by ten shows at once
    public static async Task InferredFactors(MapDevice device, DeviceMap map)
    {
        var inferred = map.Data.Registers.Where(r => r.Value.Factor?.Source == "inferred").Select(r => r.Key).ToList();
        if (inferred.Count == 0)
        {
            return;
        }
        Console.WriteLine();
        Console.WriteLine("Factors the map only infers — on a unit with factory values each equals its default:");
        foreach (var v in await device.ReadAsync(inferred))
        {
            var known = map.Data.Registers[v.Name].Default;
            var verdict =
                known is not { } d ? "no default to compare with"
                : v.Value is ParameterValue.Number n && Math.Abs(n.Value - d) < 1e-6 ? "matches the default"
                : $"differs from the default {d.ToString(CultureInfo.InvariantCulture)}: not factory, or the factor is wrong";
            Console.WriteLine($"  {v.Name, -22} raw {v.Raw, -6} = {v.Value} {v.Unit}  {verdict}");
        }
    }

    public static ModbusLine OpenLine(MapLine modbus, DeviceMap map, LineAddress line, string model, byte slaveId)
    {
        return line.Kind == LineKind.Simulated
            ? ModbusLine.OpenSimulated(new MapEmulator(map, model, slaveId).Respond)
            : ModbusLine.OpenSerial(
                line.Target,
                modbus.Settings,
                TimeSpan.FromMilliseconds(modbus.Timing.MinRequestPeriodMs)
            );
    }

    // Settings and passport only: live values may change between the block read and the single ones
    public static int BlockReads(MapLine modbus, DeviceMap map, ModbusLine line, byte slaveId, HashSet<string> live)
    {
        var limit = modbus.MaxReadWords ?? 125;
        Console.WriteLine();
        if (limit < 2)
        {
            Console.WriteLine("Block reads: the map says one register per request (maxReadWords: 1), nothing to check");
            return 0;
        }
        Console.WriteLine("Block reads — neighbours in one request against one by one:");
        var singles = new Dictionary<(RegisterTable, int), ushort[]>();
        var readable = new List<MapAddress>();
        var registers = map
            .Data.Registers.Where(r => !live.Contains(r.Key))
            .Select(r => r.Value.Modbus!)
            .OrderBy(a => a.Table)
            .ThenBy(a => a.Address);
        foreach (var a in registers)
        {
            try
            {
                singles[(a.Table, a.Address)] = line.ReadRegisters(slaveId, a.Address, (ushort)a.Words, a.Table);
                readable.Add(a);
            }
            catch (ModbusDeviceException) { }
        }
        var problems = 0;
        foreach (var run in Runs(readable, limit))
        {
            var first = run[0];
            var words = run.Sum(a => a.Words);
            var where = $"  {first.Table} 0x{first.Address:X4} x{words}";
            try
            {
                var block = line.ReadRegisters(slaveId, first.Address, (ushort)words, first.Table);
                if (block.SequenceEqual(run.SelectMany(a => singles[(a.Table, a.Address)])))
                {
                    Console.WriteLine($"{where}  same");
                }
                else
                {
                    Console.WriteLine(
                        $"{where}  DIFFERS: the unit does not read these as a block; set maxReadWords: 1 in the map"
                    );
                    problems++;
                }
            }
            catch (ModbusDeviceException e)
            {
                Console.WriteLine($"{where}  refused as a block (code {e.Code}): the driver reads these one by one");
            }
        }
        return problems;
    }

    // Registers that follow one another in the same table, as long as the unit takes them in one request
    private static IEnumerable<List<MapAddress>> Runs(List<MapAddress> registers, int limit)
    {
        var run = new List<MapAddress>();
        foreach (var a in registers)
        {
            var last = run.Count > 0 ? run[^1] : null;
            var follows = last is not null && a.Table == last.Table && a.Address == last.Address + last.Words;
            if (!follows || run.Sum(r => r.Words) + a.Words > limit)
            {
                if (run.Count > 1)
                {
                    yield return run;
                }
                run = [];
            }
            run.Add(a);
        }
        if (run.Count > 1)
        {
            yield return run;
        }
    }
}

using System.Text.Json.Nodes;
using ChargerUps.ModbusMap.Driver;
using ChargerUps.Shared.Device;
using Xunit;
using static ChargerUps.ModbusMap.Tests.TestHelpers;

namespace ChargerUps.ModbusMap.Tests;

// A map that speaks CAN alone, as an NPB map does: no Modbus addresses at all, the line chosen by the map
public sealed class CanOnlyMapTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), $"chargerups-can-{Guid.NewGuid():N}");

    public CanOnlyMapTests() => Directory.CreateDirectory(_dir);

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    // The DRS map with its Modbus side taken away and CAN addresses given
    private string CanOnly() => EditedMap(_dir, m =>
        {
            m["transport"]!.AsObject().Remove("modbus");
            m["transport"]!["can"]!["address"] = JsonNode.Parse("""{ "range": ["0x00", "0x03"], "default": "0x03" }""");
            foreach (var (_, register) in m["registers"]!.AsObject())
            {
                register!.AsObject().Remove("modbus");
            }
        });

    [Fact]
    public async Task It_is_found_over_CAN_at_its_default_address_and_reads_as_the_Modbus_map_does()
    {
        await using var can = await MapDevice.ConnectAsync(
            new MapConnection(CanOnly(), LineAddress.Simulated("DRS-480-48"), Language: "en"),
            null,
            Ct
        );
        await using var modbus = await Connect();
        Assert.Equal(("0x03", "CAN"), (can.Address, can.Line));
        var names = modbus.Describe().Parameters.Select(p => p.Name).ToList();
        Assert.Equal(names, can.Describe().Parameters.Select(p => p.Name));
        var overModbus = await modbus.ReadAsync(names, Ct);
        var overCan = await can.ReadAsync(names, Ct);
        Assert.Equal(overModbus.Select(v => $"{v.Name}={v.Value}"), overCan.Select(v => $"{v.Name}={v.Value}"));
    }

    [Fact]
    public async Task Its_emulator_keeps_what_was_written_though_no_register_has_a_Modbus_address()
    {
        await using var d = await MapDevice.ConnectAsync(
            new MapConnection(CanOnly(), LineAddress.Simulated("DRS-480-48"), SlaveId: 3, Language: "en"),
            null,
            Ct
        );
        await d.WriteRegisterAsync(new Dictionary<string, ParameterValue> { ["CURVE_CV"] = 56.0 }, Ct);
        Assert.Equal(56.0, d.Emulator!.ValueOf("CURVE_CV"));
        Assert.Equal<ParameterValue>(56.0, await ReadOne(d, "CURVE_CV"));
    }
}

using ChargerUps.ModbusMap.Driver;
using ChargerUps.Shared.Device;
using Xunit;
using static ChargerUps.ModbusMap.Tests.TestHelpers;

namespace ChargerUps.ModbusMap.Tests;

// The device's own scaling register decides, the map's nominal factors only stand in for it
public sealed class ScalingTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), $"chargerups-scaling-{Guid.NewGuid():N}");

    public ScalingTests() => Directory.CreateDirectory(_dir);

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    // The simulator reports the mains group with the code given
    private Task<MapDevice> ConnectReporting(int mainsCode, ListLogger? log = null) =>
        MapDevice.ConnectAsync(
            new MapConnection(
                EditedMap(_dir, m => m["simulation"]!["factorCodes"]!["VIN"] = mainsCode),
                LineAddress.Simulated("DRS-480-48"),
                SlaveId: 0x83,
                Language: "en"
            ),
            log,
            Ct
        );

    [Fact]
    public async Task A_group_the_device_reports_without_a_factor_is_left_out()
    {
        var log = new ListLogger();
        await using var d = await ConnectReporting(0, log);
        var c = d.Describe();
        Assert.Null(c.Find("READ_VIN"));
        Assert.Null(c.Find("AC_OK_HL_SET"));
        Assert.DoesNotContain("READ_VIN", c.Monitor);
        Assert.NotNull(c.Find("READ_VOUT"));
        Assert.Equal(3, c.Rules.Count);
        Assert.Contains(log.Messages, m => m.Contains("READ_VIN", StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_code_the_map_does_not_know_falls_back_to_the_nominal_factor()
    {
        await using var d = await ConnectReporting(2);
        Assert.NotNull(d.Describe().Find("READ_VIN"));
        Assert.Equal<ParameterValue>(230.0, await ReadOne(d, "READ_VIN"));
    }
}

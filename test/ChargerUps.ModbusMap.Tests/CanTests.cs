using System.Globalization;
using ChargerUps.Can;
using ChargerUps.ModbusMap.Driver;
using ChargerUps.ModbusMap.Emulator;
using ChargerUps.ModbusMap.Map;
using ChargerUps.ModbusMap.Schema;
using ChargerUps.Shared.Device;
using ChargerUps.Shared.Errors;
using ChargerUps.Shared.Lines;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
using static ChargerUps.ModbusMap.Tests.TestHelpers;

namespace ChargerUps.ModbusMap.Tests;

// The map logic over a CAN line, by the DRS map's CAN codes: against answers a live NPB-1700 gave, then the emulator
public class CanTests
{
    private const int Npb = 3;
    private static readonly DeviceMap Map = DeviceMap.Load("drs");

    private static CanRegisterLine Over(Func<CanFrame, CanFrame?> node) =>
        new(CanLine.OpenSimulated(node), Map.Data.Transport.Can!, "CAN");

    private static byte[] Bytes(string hex) => [.. hex.Split(' ').Select(h => Convert.ToByte(h, 16))];

    private static string Hex(ReadOnlyMemory<byte> data) =>
        string.Join(' ', data.ToArray().Select(b => b.ToString("X2", CultureInfo.InvariantCulture)));

    // What the NPB-1700 at address 3 answered on 22.11.2026, by the request it was given
    private static CanFrame? LiveNpb(CanFrame request)
    {
        var answer =
            request.Id == 0x000C0103
                ? Hex(request.Data) switch
                {
                    "00 00" => "00 00 01",
                    "62 00" => "62 00 71 01",
                    "82 00" => "82 00 4E 50 42 2D 31 37",
                    "83 00" => "83 00 30 30 2D 34 38 20",
                    "85 00" => "85 00 43 48 4E",
                    "B1 00" => "B1 00 D0 16",
                    "C0 00" => "C0 00 55 06 76 00 00 00",
                    _ => null,
                }
                : null;
        return answer is null ? null : new CanFrame(0x000C0003, Bytes(answer));
    }

    private static Task<MapDevice> ConnectCan(MapEmulator emulator) =>
        MapConnector.ConnectOnLineAsync(
            Over(emulator.Answer),
            Map,
            emulator.SlaveId,
            "en",
            emulator,
            NullLogger.Instance,
            Ct
        );

    [Fact]
    public async Task Answers_of_a_live_NPB_1700_read_as_the_words_the_map_logic_decodes()
    {
        await using var line = Over(LiveNpb);
        var names = new[]
        {
            "OPERATION",
            "READ_TEMPERATURE_1",
            "MFR_MODEL_B0B5",
            "MFR_MODEL_B6B11",
            "MFR_LOCATION_B0B2",
            "CURVE_CV",
            "SCALING_FACTOR",
        };
        var refs = names.Select(Map.Resolve).ToList();
        var words = await line.ReadAsync(Npb, refs, 0, Ct);
        Assert.Equal(1, words["OPERATION"][0]);
        Assert.Equal(369, words["READ_TEMPERATURE_1"][0]);
        Assert.Equal("NPB-1700-48", MapCodec.Text([.. words["MFR_MODEL_B0B5"], .. words["MFR_MODEL_B6B11"]]));
        Assert.Equal("CHN", MapCodec.Text(words["MFR_LOCATION_B0B2"]));
        Assert.Equal(5840, words["CURVE_CV"][0]);
        var factors = MapCodec.ScalingFactors(Map.Data, Map.Data.Registers["SCALING_FACTOR"], words["SCALING_FACTOR"]);
        var groups = new[] { "VOUT", "IOUT", "VIN", "TEMPERATURE_1", "CURVE_TIMEOUT", "FAN_SPEED" };
        Assert.Equal(
            "0.01 0.01 0.1 0.1 1 none",
            string.Join(' ', groups.Select(g => factors[g]?.ToString(CultureInfo.InvariantCulture) ?? "none"))
        );
    }

    [Fact]
    public async Task A_value_of_another_length_than_the_map_says_is_garbled()
    {
        await using var line = Over(_ => new CanFrame(0x000C0003, Bytes("B1 00 D0")));
        var e = await Assert.ThrowsAsync<LineException>(() => line.ReadAsync(Npb, [Map.Resolve("CURVE_CV")], 0, Ct));
        Assert.Equal(LineFault.Garbled, e.Fault);
        Assert.Contains("CURVE_CV: 1 value bytes, the map says 2", e.Detail, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_write_goes_out_as_the_code_then_the_value_low_byte_first()
    {
        var sent = new List<CanFrame>();
        await using (
            var line = Over(f =>
            {
                sent.Add(f);
                return null;
            })
        )
        {
            await line.WriteAsync(Npb, Map.Resolve("CURVE_CV"), 5840, Ct);
            await line.WriteAsync(Npb, Map.Resolve("OPERATION"), 1, Ct);
        }
        Assert.Equal(new[] { "000C0103 [4] B1 00 D0 16", "000C0103 [3] 00 00 01" }, sent.Select(f => f.ToString()));
    }

    [Fact]
    public async Task The_same_unit_reads_the_same_over_Modbus_and_over_CAN()
    {
        await using var modbus = await Connect();
        await using var can = await ConnectCan(modbus.Emulator!);
        var names = modbus.Describe().Parameters.Select(p => p.Name).ToList();
        var overModbus = await modbus.ReadAsync(names, Ct);
        var overCan = await can.ReadAsync(names, Ct);
        Assert.Equal(overModbus.Select(v => $"{v.Name}={v.Value}"), overCan.Select(v => $"{v.Name}={v.Value}"));
    }

    // As a DRS-...CAN is reached: the same map, the bus said, an address of that bus
    [Fact]
    public async Task A_map_of_two_buses_is_spoken_on_the_one_asked_for()
    {
        await using var can = await MapDevice.ConnectAsync(
            new MapConnection("drs", LineAddress.Simulated("DRS-480-48", MapBus.Can), Language: "en"),
            null,
            Ct
        );
        await using var first = await MapDevice.ConnectAsync(
            new MapConnection("drs", LineAddress.Simulated("DRS-480-48"), Language: "en"),
            null,
            Ct
        );
        Assert.Equal(("0x03", "CAN"), (can.Address, can.Line));
        Assert.Equal(("0x83", "RTU"), (first.Address, first.Line));
    }

    [Fact]
    public async Task A_bus_the_map_does_not_describe_is_refused_by_name()
    {
        var e = await Assert.ThrowsAsync<ChargerUpsException>(() =>
            MapDevice.ConnectAsync(
                new MapConnection("npb", LineAddress.Simulated("NPB-1700-48", MapBus.Modbus)),
                null,
                Ct
            )
        );
        Assert.Equal("Map npb does not describe the bus Modbus; it has Can", e.Message);
    }

    [Fact]
    public async Task Writes_over_CAN_change_the_unit_and_one_it_would_refuse_is_ignored()
    {
        var emulator = new MapEmulator(Map, "DRS-480-48", 0x83);
        await using var d = await ConnectCan(emulator);
        await d.WriteRegisterAsync(new Dictionary<string, ParameterValue> { ["CURVE_CV"] = 58.0 }, Ct);
        await d.WriteRegisterAsync(new Dictionary<string, ParameterValue> { ["CURVE_CONFIG.TCS"] = "off" }, Ct);
        Assert.Equal(58.0, emulator.ValueOf("CURVE_CV"));
        Assert.Equal("off", await ReadOne(d, "CURVE_CONFIG.TCS"));
        await d.WriteRegisterAsync(new Dictionary<string, ParameterValue> { ["CURVE_CV"] = 70.0 }, Ct);
        Assert.Equal(58.0, emulator.ValueOf("CURVE_CV"));
    }

    [Fact]
    public async Task A_probe_over_CAN_answers_with_its_time_and_a_lost_one_counts()
    {
        var emulator = new MapEmulator(Map, "DRS-480-48", 0x83);
        await using var d = await ConnectCan(emulator);
        Assert.NotNull(await d.ProbeLineAsync(Ct));
        emulator.Silent = true;
        Assert.Null(await d.ProbeLineAsync(Ct));
        Assert.True(d.LineQuality < 100);
    }
}

using ChargerUps.Can;
using ChargerUps.ModbusMap.Driver;
using ChargerUps.ModbusMap.Import;
using ChargerUps.ModbusMap.Map;
using ChargerUps.Shared.Catalog;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
using static ChargerUps.ModbusMap.Tests.TestHelpers;

namespace ChargerUps.ModbusMap.Tests;

// The shipped NPB map: its models on the simulated CAN line, the answers of a live NPB-1700-48, SBP-001 files
public sealed class NpbMapTests : IDisposable
{
    private static readonly DeviceMap Map = DeviceMap.Load("npb");

    // As the SBP-001 program writes it, with the LiFePO4 curve backed up from an NPB-1700-48
    private const string Npb170048 = """
        Software Name=,SBP-001,
        Software Version=,V1.6_2022-12-28
        Series=,18,
        Model=,3,
        Client Name=,MEANWELL,
        Project Name=,Battery Charger,
        Stage=,2,
        CC Setting=,014.00,
        TC Setting=,007.50,
        CV Setting=,58.4,
        FV Setting=,54.4,
        CC Timeout Check=,False,
        CC Timeout=,600,
        CV Timeout Check=,False,
        CV Timeout=,600,
        FV Timeout Check=,False,
        FV Timeout=,600,
        Temperature Compensation=,0,
        Curve Define=,0,
        Curve Disable=,0,
        """;

    private readonly string _dir = Path.Combine(Path.GetTempPath(), $"chargerups-npb-{Guid.NewGuid():N}");

    public NpbMapTests() => Directory.CreateDirectory(_dir);

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    private static Task<MapDevice> Simulated(string model) =>
        MapDevice.ConnectAsync(new MapConnection("npb", LineAddress.Simulated(model), Language: "en"), null, Ct);

    private static byte[] Bytes(string hex) => [.. hex.Split(' ').Select(h => Convert.ToByte(h, 16))];

    // The NPB-1700-48 at address 3 on 22.11.2026; the curve, mains and fault answers re-encoded from what it showed
    private static CanFrame? LiveNpb(CanFrame request)
    {
        var answer =
            request.Id == 0x000C0103
                ? Convert.ToHexString(request.Data.Span) switch
                {
                    "0000" => "00 00 01",
                    "4000" => "40 00 40 00",
                    "5000" => "50 00 37 09",
                    "6200" => "62 00 71 01",
                    "8200" => "82 00 4E 50 42 2D 31 37",
                    "8300" => "83 00 30 30 2D 34 38 20",
                    "B000" => "B0 00 C4 09",
                    "B100" => "B1 00 D0 16",
                    "B200" => "B2 00 40 15",
                    "B300" => "B3 00 EE 02",
                    "B400" => "B4 00 84 00",
                    "C000" => "C0 00 55 06 76 00 00 00",
                    _ => null,
                }
                : null;
        return answer is null ? null : new CanFrame(0x000C0003, Bytes(answer));
    }

    [Theory]
    [InlineData("NPB-450-72")]
    [InlineData("NPB-750-12")]
    [InlineData("NPB-1200-24")]
    [InlineData("NPB-1700-48")]
    public async Task A_simulated_unit_is_found_at_address_3_and_reads_whole_with_the_factory_curve(string model)
    {
        await using var d = await Simulated(model);
        Assert.Equal((model, "0x03", "CAN"), (d.Model, d.Address, d.Line));
        var names = d.Describe().Parameters.Select(p => p.Name).ToList();
        var values = (await d.ReadAsync(names, Ct)).ToDictionary(v => v.Name, v => v.Value);
        var factory = Map.Data.Models[model].Defaults!;
        Assert.Equal(
            (factory["CURVE_CV"], factory["CURVE_CC"]),
            ((double)values["CURVE_CV"], (double)values["CURVE_CC"])
        );
        Assert.Equal(("custom", "curve"), ((string)values["CURVE_CONFIG.CUVS"], (string)values["CURVE_CONFIG.CUVE"]));
    }

    [Fact]
    public async Task Answers_of_the_live_NPB_1700_read_by_its_own_map()
    {
        await using var d = await MapConnector.ConnectOnLineAsync(
            new CanRegisterLine(CanLine.OpenSimulated(LiveNpb), Map.Data.Transport.Can!, "CAN"),
            Map,
            3,
            "en",
            null,
            NullLogger.Instance,
            Ct
        );
        Assert.Equal("NPB-1700-48", d.Model);
        string[] names =
        [
            "READ_VIN",
            "READ_TEMPERATURE_1",
            "CURVE_CC",
            "CURVE_CV",
            "CURVE_FV",
            "CURVE_TC",
            "CURVE_CONFIG",
            "OPERATION",
            "FAULT_STATUS.OP_OFF",
        ];
        var values = await d.ReadAsync(names, Ct);
        Assert.Equal(
            [
                "READ_VIN=235.9",
                "READ_TEMPERATURE_1=36.9",
                "CURVE_CC=25",
                "CURVE_CV=58.4",
                "CURVE_FV=54.4",
                "CURVE_TC=7.5",
                "CURVE_CONFIG.CUVS=custom",
                "CURVE_CONFIG.TCS=-3mV",
                "CURVE_CONFIG.CUVE=curve",
                "CURVE_CONFIG.CCTOE=off",
                "CURVE_CONFIG.CVTOE=off",
                "CURVE_CONFIG.FVTOE=off",
                "OPERATION=on",
                "FAULT_STATUS.OP_OFF=1",
            ],
            values.Select(v => $"{v.Name}={v.Value}")
        );
    }

    // Set at once and lost on a restart: state of the moment, as the output switch is, not a profile's
    [Fact]
    public async Task Output_voltage_and_current_are_commands_no_profile_keeps()
    {
        await using var d = await Simulated("NPB-1700-48");
        var commands = d.Describe().Parameters.Where(p => p.Role == ParameterRole.Command).Select(p => p.Name);
        Assert.Equal(["OPERATION", "VOUT_SET", "IOUT_SET"], commands);
    }

    [Theory]
    [InlineData("18", "3", "NPB-1700-48")]
    [InlineData("17", "1", "NPB-1200-12")]
    [InlineData("15", "5", "NPB-450-72")]
    public void An_SBP_001_file_becomes_a_profile_of_the_model_it_names(string series, string volts, string model)
    {
        var text = Npb170048.Replace("Series=,18,", $"Series=,{series},").Replace("Model=,3,", $"Model=,{volts},");
        var path = Path.Combine(_dir, "lfp.csv");
        File.WriteAllText(path, text);
        var p = SbpFile.Read(Map, path);
        Assert.Equal([model], p.Target);
        var v = p.Changes.ToDictionary(c => c.Key, c => c.Value);
        Assert.Equal(
            (14.0, 7.5, 58.4, 54.4),
            ((double)v["CURVE_CC"], (double)v["CURVE_TC"], (double)v["CURVE_CV"], (double)v["CURVE_FV"])
        );
        // The curve mode is a register bit on NPB; the stage count is DIP switch 1 and no key of the map
        Assert.Equal(("curve", "off"), ((string)v["CURVE_CONFIG.CUVE"], (string)v["CURVE_CONFIG.TCS"]));
        Assert.Empty(p.Notes);
    }
}

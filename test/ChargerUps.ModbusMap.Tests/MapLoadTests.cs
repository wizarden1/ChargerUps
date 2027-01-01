using System.Text.Json.Nodes;
using ChargerUps.ModbusMap.Driver;
using ChargerUps.ModbusMap.Map;
using ChargerUps.ModbusRtu;
using ChargerUps.Shared.Device;
using ChargerUps.Shared.Errors;
using Xunit;
using static ChargerUps.ModbusMap.Tests.TestHelpers;

namespace ChargerUps.ModbusMap.Tests;

// A map edited by hand: a wrong word or a name that points nowhere stops the load and says where.
// Mirrors the map checks in powershell\tests\Test-Driver.ps1
public sealed class MapLoadTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), $"chargerups-map-{Guid.NewGuid():N}");

    public MapLoadTests() => Directory.CreateDirectory(_dir);

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    private string Edited(Action<JsonNode> edit) => EditedMap(_dir, edit);

    private static string Problems(string path) =>
        Assert.Throws<ChargerUpsException>(() => DeviceMap.Load(path)).Message;

    [Fact]
    public void The_shipped_map_loads() => Assert.Equal("drs", DeviceMap.Load("drs").Name);

    [Theory]
    [InlineData("type", "u32", "$.registers.CURVE_CV.type")]
    [InlineData("access", "write", "$.registers.CURVE_CV.access")]
    public void A_word_outside_its_list_stops_the_load_and_names_the_place(string key, string word, string where)
    {
        var message = Problems(Edited(m => m["registers"]!["CURVE_CV"]![key] = word));
        Assert.Contains(where, message);
    }

    [Fact]
    public void A_wrong_table_address_or_operator_stops_the_load()
    {
        Assert.Contains(
            "$.registers.CURVE_CV.modbus.fc",
            Problems(Edited(m => m["registers"]!["CURVE_CV"]!["modbus"]!["fc"] = "coil"))
        );
        Assert.Contains(
            "'B1' is not a register address",
            Problems(Edited(m => m["registers"]!["CURVE_CV"]!["modbus"]!["addr"] = "B1"))
        );
        Assert.Contains("Unknown rule operator '=<'", Problems(Edited(m => m["rules"]![0]!["op"] = "=<")));
    }

    [Fact]
    public void A_missing_word_is_not_filled_with_a_guess()
    {
        var message = Problems(Edited(m => m["registers"]!["CURVE_CV"]!.AsObject().Remove("access")));
        Assert.Contains("missing required properties including: 'Access'", message);
        Assert.Contains("$.registers.CURVE_CV", message);
    }

    [Fact]
    public async Task Letter_case_does_not_matter_as_in_PowerShell()
    {
        var path = Edited(m =>
        {
            m["registers"]!["CURVE_CV"]!["access"] = "RW";
            m["registers"]!["CURVE_CV"]!["type"] = "U16";
            m["registers"]!["CURVE_CV"]!["modbus"]!["fc"] = "Holding";
        });
        await using var d = await MapDevice.ConnectAsync(
            new MapConnection(path, LineAddress.Simulated("DRS-480-48"), SlaveId: 0x83, Language: "en"),
            null,
            Ct
        );
        Assert.True(d.Describe().Find("CURVE_CV")!.Writable);
        Assert.Equal<ParameterValue>(57.6, await ReadOne(d, "CURVE_CV"));
    }

    [Fact]
    public void The_serial_line_is_set_up_as_the_map_says()
    {
        var shipped = DeviceMap.Load("drs").Data.Transport.Modbus!;
        Assert.Equal(new SerialSettings(115200, LineParity.None, 1), shipped.Settings);
        Assert.Equal("115200 8N1", shipped.Shorthand);
        var other = DeviceMap
            .Load(
                Edited(m =>
                {
                    m["transport"]!["modbus"]!["baud"] = 9600;
                    m["transport"]!["modbus"]!["parity"] = "even";
                    m["transport"]!["modbus"]!["stopBits"] = 2;
                })
            )
            .Data.Transport.Modbus!;
        Assert.Equal(new SerialSettings(9600, LineParity.Even, 2), other.Settings);
        Assert.Equal("9600 8E2", other.Shorthand);
    }

    [Fact]
    public void A_line_the_transport_cannot_set_up_stops_the_load()
    {
        var message = Problems(
            Edited(m =>
            {
                m["transport"]!["modbus"]!["dataBits"] = 7;
                m["transport"]!["modbus"]!["stopBits"] = 3;
                m["transport"]!["modbus"]!.AsObject().Remove("parity");
            })
        );
        Assert.Contains("transport.modbus.dataBits must be 8", message);
        Assert.Contains("transport.modbus.stopBits must be 1 or 2", message);
        Assert.Contains("transport.modbus.parity is missing", message);
        Assert.Contains(
            "$.transport.modbus.parity",
            Problems(Edited(m => m["transport"]!["modbus"]!["parity"] = "mark"))
        );
    }

    [Fact]
    public void Every_bus_of_the_map_needs_its_addresses()
    {
        var message = Problems(Edited(m => m["transport"]!["can"]!.AsObject().Remove("address")));
        Assert.Contains("transport.can.address", message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_rule_that_names_no_register_is_not_silently_dropped()
    {
        var message = Problems(Edited(m => m["rules"]![0]!["right"] = "CURVE_CW"));
        Assert.Contains("rule CURVE_FV <= CURVE_CW: 'CURVE_CW' is not a numeric register", message);
    }

    [Fact]
    public void A_role_or_a_chemistry_class_the_program_does_not_know_stops_the_load()
    {
        Assert.Contains("boostVolatge", Problems(Edited(m => m["curve"]!["roles"]!["boostVolatge"] = "CURVE_CV")));
        Assert.Contains(
            "equalize",
            Problems(Edited(m => m["battery"]!["roles"]!["equalize"] = new JsonArray("CURVE_CV")))
        );
        Assert.Contains("nickel", Problems(Edited(m => m["battery"]!["fixed"]!["nickel"] = new JsonObject())));
        Assert.Contains("$.battery.notes", Problems(Edited(m => m["battery"]!["notes"]![0]!["class"] = "nickel")));
    }

    [Fact]
    public void An_import_key_or_value_that_points_nowhere_stops_the_load()
    {
        var message = Problems(
            Edited(m =>
            {
                var keys = m["imports"]!["sbp001"]!["keys"]!;
                keys["CV Setting"]!["name"] = "CURVE_CW";
                keys["Curve Define"]!["values"]!["1"] = "jelly";
            })
        );
        Assert.Contains("imports.sbp001.keys.CV Setting: unknown name 'CURVE_CW'", message);
        Assert.Contains("imports.sbp001.keys.Curve Define: 'jelly' is not a value of CURVE_CONFIG.CUVS", message);
    }

    [Fact]
    public void Every_problem_is_listed_at_once()
    {
        var message = Problems(
            Edited(m =>
            {
                m["monitor"]!.AsArray().Add("READ_NOPE");
                m["curve"]!["roles"]!["boostVoltage"] = "CURVE_CW";
                m["battery"]!["fixed"]!["lithium"]!["CURVE_CONFIG.TCS"] = "of";
                m["registers"]!["CURVE_FV"]!["modbus"]!["addr"] = m["registers"]!["CURVE_CV"]!["modbus"]![
                    "addr"
                ]!.GetValue<string>();
                m["registers"]!["CURVE_CC"]!["factor"]!["group"] = "IOUTT";
                m["models"]!["DRS-480-48"]!["ranges"]!["CURVE_CV"] = new JsonArray(60, 36);
                m["transport"]!["modbus"]!["slaveId"]!["default"] = "0x90";
                m["identify"]!["model"]!.AsArray().Add("CURVE_CV");
            })
        );
        Assert.Contains("monitor: unknown name 'READ_NOPE'", message);
        Assert.Contains("curve.roles.boostVoltage: 'CURVE_CW' is not a numeric register", message);
        Assert.Contains("battery.fixed.lithium.CURVE_CONFIG.TCS: 'of' is not one of its values", message);
        Assert.Contains("CURVE_CV and CURVE_FV overlap at 0x00B1", message);
        Assert.Contains("CURVE_CC: factor group 'IOUTT' is not a field of SCALING_FACTOR", message);
        Assert.Contains("model DRS-480-48: range of CURVE_CV must be [min, max]", message);
        Assert.Contains("transport.modbus.slaveId.default '0x90' is not an address inside the range", message);
        Assert.Contains("identify.model: 'CURVE_CV' is not an ASCII register", message);
    }

    [Fact]
    public void A_map_needs_a_transport_and_an_address_on_it_for_every_register()
    {
        Assert.Contains("transport needs modbus or can", Problems(Edited(m => m.AsObject().Remove("transport"))));
        Assert.Contains(
            "CURVE_CV: no modbus address, though the map speaks Modbus",
            Problems(Edited(m => m["registers"]!["CURVE_CV"]!.AsObject().Remove("modbus")))
        );
        var canOnly = Problems(
            Edited(m =>
            {
                m["transport"]!.AsObject().Remove("modbus");
                m["transport"]!["can"]!["address"] = JsonNode.Parse("""{ "range": ["0x03"] }""");
            })
        );
        Assert.Contains("transport.can.address.range must be two addresses", canOnly);
    }

    [Fact]
    public void A_map_that_speaks_CAN_needs_identifier_templates_and_a_code_per_register()
    {
        var message = Problems(
            Edited(m =>
            {
                m["transport"]!["can"]!["messageId"]!["fromMaster"] = "0x000C01";
                m["transport"]!["can"]!["byteOrder"] = "middle";
                m["registers"]!["CURVE_CV"]!.AsObject().Remove("can");
                m["registers"]!["CURVE_FV"]!["can"]!["bytes"] = 3;
                m["registers"]!["CURVE_TC"]!["can"]!["code"] = "0x00B0";
            })
        );
        Assert.Contains("transport.can.messageId.fromMaster '0x000C01' is not an identifier template", message);
        Assert.Contains("transport.can.byteOrder must be little-endian or big-endian", message);
        Assert.Contains("CURVE_CV: no can code, though the map speaks CAN", message);
        Assert.Contains("CURVE_FV: can.bytes must be 1..2", message);
        Assert.Contains("CURVE_TC: can.code 0x00B0 is CURVE_CC's too", message);
    }

    [Fact]
    public void A_bit_field_must_fit_its_register_and_a_scaling_field_needs_its_nibble()
    {
        var message = Problems(
            Edited(m =>
            {
                m["registers"]!["CURVE_CONFIG"]!["fields"]!["TCS"]!["pos"] = 15;
                m["registers"]!["SCALING_FACTOR"]!["fields"]!["VOUT"]!.AsObject().Remove("nibble");
            })
        );
        Assert.Contains("CURVE_CONFIG.TCS: bits from 15, 2 long, do not fit a 16-bit register", message);
        Assert.Contains("SCALING_FACTOR.VOUT: nibble is missing (low or high)", message);
    }
}

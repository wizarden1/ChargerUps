using System.Text.Json;
using ChargerUps.Can;
using ChargerUps.ModbusMap.Driver;
using ChargerUps.ModbusMap.Emulator;
using ChargerUps.ModbusMap.Map;
using ChargerUps.ModbusMap.Schema;
using ChargerUps.ModbusRtu;
using ChargerUps.Shared.Catalog;
using ChargerUps.Shared.Data;
using ChargerUps.Shared.Device;
using ChargerUps.Shared.Errors;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
using static ChargerUps.ModbusMap.Tests.TestHelpers;

namespace ChargerUps.ModbusMap.Tests;

// The map driver through its contract, against the map-driven emulator; mirrors powershell\tests\Test-Driver.ps1
public class DriverTests
{
    private static readonly DeviceMap Map = DeviceMap.Load("drs");

    private static ModbusRegisterLine Modbus(ModbusLine line) =>
        new(line, "RTU", ReadLimit.For(Map), NullLogger.Instance);

    public static TheoryData<string> Models()
    {
        var data = new TheoryData<string>();
        foreach (var m in Map.Data.Models.Keys)
        {
            data.Add(m);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(Models))]
    public async Task Every_model_is_identified_and_reads_its_factory_defaults(string model)
    {
        await using var d = await Connect(model);
        Assert.Equal(model, d.Model);
        foreach (var (name, value) in Map.Data.Models[model].Defaults ?? new Dictionary<string, double>())
        {
            Assert.Equal(value, await ReadOne(d, name));
        }
    }

    [Fact]
    public async Task Catalog_describes_ranges_rules_monitor_and_kinds()
    {
        await using var d = await Connect();
        var c = d.Describe();
        Assert.DoesNotContain(c.Parameters, p =>
            p.Kind == ParameterKind.Number && p.Writable && (p.Min is null || p.Step is null)
        );
        var cc = c.Find("CURVE_CC")!;
        Assert.Equal((1.54, 7.7), (cc.Min!.Value, cc.Max!.Value));
        Assert.Equal(3, c.Rules.Count);
        Assert.Equal(10, c.Monitor.Count);
        Assert.Equal(ParameterKind.Enum, c.Find("OPERATION")!.Kind);
    }

    [Fact]
    public async Task Catalog_roles_sections_groups_and_composites()
    {
        await using var d = await Connect();
        var c = d.Describe();
        ParameterRole? Role(string n) => c.Parameters.FirstOrDefault(p => p.Name == n)?.Role;
        Assert.Equal(ParameterRole.Setting, Role("CURVE_CV"));
        Assert.Equal(ParameterRole.Telemetry, Role("READ_VBAT"));
        Assert.Equal(ParameterRole.Telemetry, Role("CHG_STATUS.FVM"));
        Assert.Equal(ParameterRole.Info, Role("MFR_MODEL"));
        Assert.Null(Role("MFR_MODEL_B0B5"));
        Assert.Equal(ParameterRole.Info, Role("CURVE_CONFIG.CUVE"));
        Assert.Equal(ParameterRole.Info, Role("CURVE_CONFIG.STGS"));
        Assert.Equal("charge", c.Find("CURVE_CONFIG.TCS")!.Section);
        Assert.Equal("Charging state", c.Groups.Single(g => g.Name == "CHG_STATUS").Label);
        Assert.Equal("charge", c.Sections[0].Id);
        Assert.Contains("CHG_STATUS", c.Monitor);
        Assert.Equal("CHG_STATUS.FVM", c.Curve!.Stages[ChargeStage.Float]);
    }

    [Fact]
    public async Task Read_resolves_aliases_expands_bit_registers_and_signs()
    {
        await using var d = await Connect();
        Assert.Equal("CURVE_CV", (await d.ReadAsync(["CURVE_VBST"], Ct))[0].Name);
        Assert.Equal(7, (await d.ReadAsync(["CURVE_CONFIG"], Ct)).Count);
        d.Emulator!.Image[0x00D4] = 0x10000 - 150;
        Assert.Equal(-1.5, await ReadOne(d, "READ_IBAT"));
        Assert.Equal(
            "CURVE_TIMEOUT=1 FAN_SPEED= IIN= IOUT=0.01 TEMPERATURE_1=0.1 VIN=0.1 VOUT=0.01",
            await ReadOne(d, "SCALING_FACTOR")
        );
    }

    [Fact]
    public async Task Composite_is_assembled_from_parts_and_parts_stay_readable()
    {
        await using var d = await Connect();
        Assert.Equal("DRS-480-48", await ReadOne(d, "MFR_MODEL"));
        Assert.Equal("DRS-48", await ReadOne(d, "MFR_MODEL_B0B5"));
    }

    [Fact]
    public async Task Writes_keep_neighbouring_bits_and_merge_fields_of_one_register()
    {
        await using var d = await Connect();
        var log = d.Emulator!.Writes;
        await d.WriteRegisterAsync(new Dictionary<string, ParameterValue> { ["CURVE_CONFIG.TCS"] = "off" }, Ct);
        Assert.Equal("off", await ReadOne(d, "CURVE_CONFIG.TCS"));
        Assert.Equal("curve", await ReadOne(d, "CURVE_CONFIG.CUVE"));
        await d.WriteRegisterAsync(new Dictionary<string, ParameterValue> { ["CURVE_CV"] = 58.0 }, Ct);
        Assert.Equal(58.0, await ReadOne(d, "CURVE_CV"));
        var before = log.Count;
        await d.WriteRegisterAsync(
            new Dictionary<string, ParameterValue> { ["CURVE_CONFIG.TCS"] = "-4mV", ["CURVE_CONFIG.CUVS"] = "custom" },
            Ct
        );
        Assert.Equal(1, log.Count - before);
        Assert.Equal("-4mV", await ReadOne(d, "CURVE_CONFIG.TCS"));
    }

    [Fact]
    public async Task Writes_that_cannot_be_done_are_refused()
    {
        await using var d = await Connect();
        var two = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            d.WriteRegisterAsync(
                new Dictionary<string, ParameterValue> { ["CURVE_CV"] = 57.0, ["CURVE_FV"] = 55.0 },
                Ct
            )
        );
        Assert.Contains("One write covers one register", two.Message);
        // The device's refusal crosses the contract as a DeviceException with the transport's error inside
        var range = await Assert.ThrowsAsync<DeviceException>(() =>
            d.WriteRegisterAsync(new Dictionary<string, ParameterValue> { ["CURVE_CV"] = 70.0 }, Ct)
        );
        Assert.Contains("illegal data value", range.Message);
        Assert.IsType<ModbusDeviceException>(range.InnerException);
        foreach (var name in new[] { "MFR_DATE_B0B5", "MFR_MODEL" })
        {
            var e = await Assert.ThrowsAsync<ChargerUpsException>(() =>
                d.WriteRegisterAsync(new Dictionary<string, ParameterValue> { [name] = 1 }, Ct)
            );
            Assert.Contains("not writable", e.Message);
        }
        var big = await Assert.ThrowsAsync<ChargerUpsException>(() =>
            d.WriteRegisterAsync(new Dictionary<string, ParameterValue> { ["CURVE_CV"] = 700.0 }, Ct)
        );
        Assert.Contains("does not fit an unsigned register", big.Message);
    }

    [Fact]
    public async Task A_silent_line_is_a_device_error_that_says_where()
    {
        await using var d = await Connect();
        d.Emulator!.Silent = true;
        var e = await Assert.ThrowsAsync<DeviceException>(() => d.ReadAsync(["CURVE_CV"], Ct));
        Assert.Equal("No answer from 0x83 on the simulated line", e.Message);
        Assert.IsType<TimeoutException>(e.InnerException);
    }

    [Fact]
    public async Task Apply_lowers_float_before_charge_and_writes_fields_of_one_register_once()
    {
        await using var d = await Connect();
        var steps = new List<string>();
        var progress = new SyncProgress(p =>
        {
            if (p.Status == ApplyStatus.Writing)
            {
                steps.Add(string.Join('+', p.Names));
            }
        });
        var before = d.Emulator!.Writes.Count;
        var changes = new Dictionary<string, ParameterValue>
        {
            ["CURVE_CV"] = 54.0,
            ["CURVE_FV"] = 52.4,
            ["CURVE_CONFIG.TCS"] = "off",
            ["CURVE_CONFIG.CUVS"] = "custom",
        };
        var results = await d.ApplyAsync(changes, force: false, progress, Ct);
        Assert.Equal("CURVE_FV,CURVE_CV,CURVE_CONFIG.TCS+CURVE_CONFIG.CUVS", string.Join(',', steps));
        Assert.Equal(3, d.Emulator.Writes.Count - before);
        Assert.All(results, r => Assert.Equal(ApplyOutcome.Written, r.Outcome));
        Assert.Equal(54.0, await ReadOne(d, "CURVE_CV"));
    }

    [Fact]
    public async Task Labels_come_from_the_language_file_with_English_from_the_map()
    {
        await using var en = await Connect();
        Assert.Equal("Mains 230 V: return threshold", en.Describe().Find("AC_OK_HL_SET")!.Label);
        await using var ru = await Connect(language: "ru");
        Assert.Equal("ru", ru.Language);
        Assert.Equal("Термокомпенсация", ru.Describe().Find("CURVE_CONFIG.TCS")!.Label);
        Assert.DoesNotContain(ru.Describe().Parameters, p => string.IsNullOrEmpty(p.Label));
    }

    [Fact]
    public async Task Language_switch_relabels_a_live_device_without_touching_the_bus()
    {
        await using var d = await Connect();
        await d.WriteRegisterAsync(new Dictionary<string, ParameterValue> { ["CURVE_CV"] = 56.0 }, Ct);
        var before = d.Describe().Find("CURVE_CONFIG.TCS")!;
        var requests = d.Emulator!.Requests;
        d.SetLanguage("ru");
        var after = d.Describe();
        Assert.Equal("Temperature compensation", before.Label);
        Assert.Equal("Термокомпенсация", after.Find("CURVE_CONFIG.TCS")!.Label);
        Assert.StartsWith("Термокомпенсация, мВ/°C", after.Find("CURVE_CONFIG.TCS")!.Description);
        // A field with no description of its own takes its register's, translated
        Assert.Equal("Состояние системы", after.Find("SYSTEM_STATUS.CHG_UPS")!.Description);
        Assert.Matches("[а-я]", after.Sections.Single(s => s.Id == before.Section).Label);
        Assert.Equal(requests, d.Emulator.Requests);
        Assert.Equal(56.0, await ReadOne(d, "CURVE_CV"));
    }

    [Fact]
    public async Task Missing_language_warns_and_falls_back_to_English()
    {
        var log = new ListLogger();
        await using var d = await Connect(language: "de", logger: log);
        Assert.Equal("en", d.Language);
        Assert.Single(log.Messages);
    }

    [Theory]
    [InlineData("drs")]
    [InlineData("npb")]
    public void Every_id_in_the_language_file_exists_in_the_map(string mapName)
    {
        var map = DeviceMap.Load(mapName);
        var ru = JsonSerializer.Deserialize<Dictionary<string, string>>(
            File.ReadAllText(DataPaths.Get($"maps/{mapName}.labels.ru.json"))
        )!;
        var ids = new HashSet<string>();
        foreach (var (name, def) in map.Data.Registers)
        {
            ids.Add(name);
            if (def.Type == RegisterType.Bits)
            {
                foreach (var f in def.Fields!.Keys)
                {
                    ids.Add($"{name}.{f}");
                }
            }
        }
        ids.UnionWith(ids.Select(i => $"desc:{i}").ToList());
        ids.UnionWith(map.Data.Composites.Keys);
        ids.UnionWith(map.Data.Sections.Select(s => $"section:{s.Id}"));
        ids.UnionWith(
            map.Buses.SelectMany(b => map.Addresses("en", b)).Select(a => $"address:{a.Address}").Append("address:set")
        );
        ids.UnionWith(map.Data.Battery!.Notes.Select(n => $"note:{n.Id}"));
        Assert.DoesNotContain(ru.Keys, k => !ids.Contains(k));
    }

    [Fact]
    public async Task Curve_and_battery_roles_point_at_writable_parameters()
    {
        await using var d = await Connect();
        var c = d.Describe();
        var writable = c.Parameters.Where(p => p.Writable).Select(p => p.Name).ToHashSet();
        Assert.Equal(7, c.Curve!.Roles.Count);
        Assert.All(c.Curve.Roles.Values, n => Assert.Contains(n, writable));
        Assert.Contains(c.Curve.Preset!, c.Parameters.Select(p => p.Name));
        Assert.Equal("custom", c.Curve.Programmable);
        var names = c.Battery!.Roles.Values.SelectMany(v => v)
            .Concat(c.Battery.Fixed.Values.SelectMany(f => f.Keys))
            .ToList();
        Assert.True(names.Count >= 5);
        Assert.All(names, n => Assert.Contains(n, writable));
        Assert.Equal(2, c.Battery.Roles[ChargerRole.CutoffVoltage].Count);
        Assert.Equal(ChemistryClass.LeadAcid, c.Battery.Notes.Single(n => n.Id == "tcs-ntc").Class);
        Assert.DoesNotContain(c.Battery.Notes, n => string.IsNullOrEmpty(n.Text));
    }

    [Fact]
    public async Task Profile_targets_are_the_model_and_its_voltage_class()
    {
        await using var d = await Connect();
        await using var one = await Connect("DRS-240-12");
        var t = d.Describe().Targets;
        Assert.Equal(2, t.Count);
        Assert.Equal(new[] { "DRS-480-48" }, t[0].Models);
        Assert.Equal(new[] { "DRS-240-48", "DRS-480-48" }, t[1].Models);
        Assert.Single(one.Describe().Targets);
    }

    [Fact]
    public void Addresses_put_the_factory_default_first_with_hints_per_language()
    {
        Assert.Equal(new[] { 131, 128, 129, 130 }, Map.SlaveIds());
        var en = Map.Addresses("en").ToList();
        var ru = Map.Addresses("ru").ToList();
        Assert.Equal(4, en.Count);
        Assert.True(en[0].IsDefault);
        Assert.Equal(("0x83", "no jumpers, factory default"), (en[0].Address, en[0].Hint));
        Assert.Equal("без перемычек, заводской", ru[0].Hint);
        Assert.Equal("A0 и A1 замкнуты на GND", ru.Single(a => a.Address == "0x80").Hint);
        Assert.Equal(
            ("Set by jumpers A0/A1 to GND on connector CN12:", "Задаётся перемычками A0/A1 на GND на разъёме CN12:"),
            (Map.AddressSetting("en"), Map.AddressSetting("ru"))
        );
    }

    [Fact]
    public void A_bus_has_addresses_of_its_own_and_the_words_for_them_are_translated()
    {
        Assert.Equal([MapBus.Modbus, MapBus.Can], Map.Buses);
        Assert.Equal(new[] { 3, 0, 1, 2 }, Map.SlaveIds(MapBus.Can));
        foreach (var (bus, first) in new[] { (MapBus.Modbus, "0x83"), (MapBus.Can, "0x03") })
        {
            var ru = Map.Addresses("ru", bus).ToList();
            Assert.Equal((first, "без перемычек, заводской"), (ru[0].Address, ru[0].Hint));
            Assert.All(ru, a => Assert.DoesNotContain("shorted", a.Hint, StringComparison.Ordinal));
        }
    }

    [Fact]
    public async Task Connect_without_an_address_finds_the_device_and_an_explicit_one_is_used_as_given()
    {
        await using var found = await Connect("DRS-240-24", slaveId: null);
        Assert.Equal(("0x83", "DRS-240-24"), (found.Address, found.Model));
        await using var given = await Connect(slaveId: 0x81);
        Assert.Equal("0x81", given.Address);
    }

    [Fact]
    public async Task Probing_a_bus_with_two_devices_and_a_stranger()
    {
        var e1 = new MapEmulator(Map, "DRS-480-48", 0x81);
        var e2 = new MapEmulator(Map, "DRS-240-24", 0x83);
        var e3 = new MapEmulator(Map, "DRS-480-48", 0x80);
        for (var a = 0x86; a <= 0x8B; a++)
        {
            e3.Image[a] = 0x5858;
        }

        await using var line = Modbus(ModbusLine.OpenSimulated(r => e1.Respond(r) ?? e2.Respond(r) ?? e3.Respond(r)));
        var found = await MapConnector.FindOnLineAsync(line, Map, Map.SlaveIds(), Ct);
        Assert.Equal("0x83,0x80,0x81", string.Join(',', found.Select(f => f.Address)));
        Assert.Equal(2, found.Count(f => f.Known));
        Assert.Equal("XXXXXXXXXXXX", found.Single(f => f.Address == "0x80").Model);
    }

    [Fact]
    public async Task A_silent_bus_finds_nothing()
    {
        await using var line = Modbus(ModbusLine.OpenSimulated(_ => null));
        Assert.Empty(await MapConnector.FindOnLineAsync(line, Map, Map.SlaveIds(), Ct));
    }

    // Swapped wires are an RS485 matter; on CAN it is the adapter's cable and the mains
    [Fact]
    public async Task A_silent_bus_says_what_to_check_on_that_bus()
    {
        await using var modbus = Modbus(ModbusLine.OpenSimulated(_ => null));
        var rs485 = await Assert.ThrowsAsync<DeviceException>(() =>
            MapConnector.ConnectOnLineAsync(modbus, Map, null, "en", null, NullLogger.Instance, Ct)
        );
        Assert.Contains("swap D+ and D−", rs485.Message, StringComparison.Ordinal);

        var npb = DeviceMap.Load("npb");
        await using var sbp = new CanRegisterLine(CanLine.OpenSimulated(_ => null), npb.Data.Transport.Can!, "CAN");
        var can = await Assert.ThrowsAsync<DeviceException>(() =>
            MapConnector.ConnectOnLineAsync(sbp, npb, null, "en", null, NullLogger.Instance, Ct)
        );
        Assert.Contains("the adapter's cable", can.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("D+", can.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Connect_refuses_an_address_outside_the_map_an_unknown_model_and_an_unknown_map()
    {
        var range = await Assert.ThrowsAsync<ChargerUpsException>(() => Connect(slaveId: 0x90));
        Assert.Contains("0x90 is outside the range of map drs: 0x80, 0x81, 0x82, 0x83", range.Message);
        var model = await Assert.ThrowsAsync<ChargerUpsException>(() => Connect("DRS-999-48"));
        Assert.Contains("not in the map", model.Message);
        var map = await Assert.ThrowsAsync<ChargerUpsException>(() =>
            MapDevice.ConnectAsync(new MapConnection("nosuch", LineAddress.Simulated("X")), null, Ct)
        );
        Assert.Contains("not found", map.Message);
    }

    [Fact]
    public void Map_list_shows_languages()
    {
        Assert.Equal(new[] { "en", "ru" }, DeviceMap.List().Single(m => m.Name == "drs").Languages);
    }
}

using ChargerUps.ModbusMap.Driver;
using ChargerUps.ModbusMap.Emulator;
using ChargerUps.ModbusMap.Map;
using ChargerUps.ModbusRtu;
using ChargerUps.Shared.Catalog;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
using static ChargerUps.ModbusMap.Tests.TestHelpers;

namespace ChargerUps.ModbusMap.Tests;

// Neighbouring registers in one request, and what happens when a device does not take it
public class BlockReadTests
{
    private static readonly DeviceMap Map = DeviceMap.Load("drs");

    [Fact]
    public async Task Neighbouring_registers_go_out_as_one_request()
    {
        await using var d = await Connect();
        var c = d.Describe();
        async Task<int> Requests(ParameterRole role)
        {
            var before = d.Emulator!.Requests;
            await d.ReadAsync([.. c.Parameters.Where(p => p.Role == role).Select(p => p.Name)], Ct);
            return d.Emulator.Requests - before;
        }
        // DRS runs: settings in 6 requests instead of 20, the passport in 3 instead of 11
        Assert.Equal(6, await Requests(ParameterRole.Setting));
        Assert.Equal(3, await Requests(ParameterRole.Info));
    }

    [Fact]
    public async Task Block_reads_and_one_register_reads_give_the_same_values()
    {
        await using var block = await Connect();
        var names = block.Describe().Parameters.Select(p => p.Name).ToList();
        var a = await block.ReadAsync(names, Ct);
        var refs = names.Select(Map.Resolve).SelectMany(r => r.Parts ?? new[] { r }).ToList();
        using var line = ModbusLine.OpenSimulated(block.Emulator!.Respond);
        var one = await new RegisterReader(line, 0x83, new ReadLimit(1), NullLogger.Instance).ReadAsync(refs, 2, Ct);
        var many = await new RegisterReader(line, 0x83, new ReadLimit(125), NullLogger.Instance).ReadAsync(refs, 2, Ct);
        Assert.Equal(one.Keys.Order(), many.Keys.Order());
        Assert.All(one, kv => Assert.Equal(kv.Value, many[kv.Key]));
        // One value per catalog name, whatever the runs were
        Assert.Equal(names.Count, a.Count);
    }

    [Fact]
    public async Task A_refused_block_is_read_register_by_register_with_one_warning_then_singles_stay()
    {
        var emulator = new MapEmulator(Map, "DRS-480-48", 0x83);
        // A device that answers single-register reads only
        using var line = ModbusLine.OpenSimulated(r =>
            r[1] is 3 or 4 && Count(r) > 1 ? ModbusCrc.Append([r[0], (byte)(r[1] | 0x80), 2]) : emulator.Respond(r)
        );
        var limit = new ReadLimit(125);
        var log = new ListLogger();
        var refs = new[] { "CURVE_CC", "CURVE_CV", "CURVE_FV" }.Select(Map.Resolve).ToList();
        var first = await new RegisterReader(line, 0x83, limit, log).ReadAsync(refs, 2, Ct);
        var firstRequests = emulator.Requests;
        var second = await new RegisterReader(line, 0x83, limit, log).ReadAsync(refs, 2, Ct);
        Assert.Single(log.Messages);
        Assert.Equal(1, limit.MaxWords);
        // The refusal is answered before the emulator, which sees only the single reads
        Assert.Equal(3, firstRequests);
        Assert.Equal(3, emulator.Requests - firstRequests);
        Assert.Equal(emulator.Image[0xB1], first["CURVE_CV"][0]);
        Assert.Equal(emulator.Image[0xB1], second["CURVE_CV"][0]);
    }

    [Fact]
    public async Task Silence_on_a_block_is_silence_not_a_refusal()
    {
        using var line = ModbusLine.OpenSimulated(_ => null);
        var limit = new ReadLimit(125);
        var refs = new[] { "CURVE_CC", "CURVE_CV" }.Select(Map.Resolve).ToList();
        await Assert.ThrowsAsync<TimeoutException>(() =>
            new RegisterReader(line, 0x83, limit, NullLogger.Instance).ReadAsync(refs, 2, Ct)
        );
        Assert.Equal(125, limit.MaxWords);
    }
}

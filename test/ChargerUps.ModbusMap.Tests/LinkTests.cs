using System.Collections.Concurrent;
using ChargerUps.Shared.Device;
using ChargerUps.Shared.Errors;
using Xunit;
using static ChargerUps.ModbusMap.Tests.TestHelpers;

namespace ChargerUps.ModbusMap.Tests;

public sealed class LinkTests
{
    [Fact]
    public async Task Every_exchange_reports_the_link_even_without_keep_alive()
    {
        await using var d = await Connect();
        var seen = new ConcurrentQueue<LinkState>();
        d.LinkChanged += (_, s) => seen.Enqueue(s);
        d.Emulator!.Silent = true;
        await Assert.ThrowsAsync<DeviceException>(() => d.ReadAsync(["CURVE_CV"], Ct));
        Assert.Equal(LinkState.Down, d.Link);
        d.Emulator.Silent = false;
        await d.ReadAsync(["CURVE_CV"], Ct);
        Assert.Equal(LinkState.Up, d.Link);
        Assert.Equal([LinkState.Down, LinkState.Up], seen.ToArray());
    }

    [Fact]
    public async Task A_refusal_is_an_answer_and_leaves_the_link_up()
    {
        await using var d = await Connect();
        var seen = new ConcurrentQueue<LinkState>();
        d.LinkChanged += (_, s) => seen.Enqueue(s);
        await Assert.ThrowsAsync<DeviceException>(() =>
            d.WriteRegisterAsync(new Dictionary<string, ParameterValue> { ["CURVE_CV"] = 70.0 }, Ct)
        );
        Assert.Equal(LinkState.Up, d.Link);
        Assert.Empty(seen);
    }

    [Fact]
    public async Task Keep_alive_notices_silence_and_the_return()
    {
        await using var d = await Connect();
        var seen = new ConcurrentQueue<LinkState>();
        d.LinkChanged += (_, s) => seen.Enqueue(s);
        d.KeepAliveInterval = TimeSpan.FromMilliseconds(50);
        d.KeepAlive = true;
        d.Emulator!.Silent = true;
        await Until(() => d.Link == LinkState.Down);
        d.Emulator.Silent = false;
        await Until(() => d.Link == LinkState.Up);
        Assert.Equal([LinkState.Down, LinkState.Up], seen.ToArray());
    }

    [Fact]
    public async Task A_failed_port_is_opened_again_until_the_device_answers()
    {
        await using var d = await Connect();
        d.KeepAliveInterval = TimeSpan.FromMilliseconds(50);
        d.KeepAlive = true;
        d.Emulator!.Unplugged = true;
        await Until(() => d.Link == LinkState.Down);
        d.Emulator.Unplugged = false;
        await Until(() => d.Link == LinkState.Up);
        Assert.Equal("CURVE_CV", (await d.ReadAsync(["CURVE_CV"], Ct))[0].Name);
    }

    [Fact]
    public async Task A_device_on_a_failed_port_is_let_go_of_without_an_error()
    {
        var d = await Connect();
        d.Emulator!.Unplugged = true;
        await d.DisposeAsync();
    }

    [Fact]
    public async Task Keep_alive_is_off_until_asked_for()
    {
        await using var d = await Connect();
        Assert.False(d.KeepAlive);
        var before = d.Emulator!.Requests;
        d.KeepAliveInterval = TimeSpan.FromMilliseconds(20);
        await Task.Delay(200, Ct);
        Assert.Equal(before, d.Emulator.Requests);
    }
}

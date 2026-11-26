using ChargerUps.Shared.Device;
using Xunit;
using static ChargerUps.ModbusMap.Tests.TestHelpers;

namespace ChargerUps.ModbusMap.Tests;

public sealed class LineHealthTests
{
    [Fact]
    public async Task A_probe_answers_with_its_time_and_a_lost_one_leaves_the_link_up()
    {
        await using var d = await Connect();
        Assert.Equal(100, d.LineQuality);
        Assert.NotNull(await d.ProbeLineAsync(Ct));

        d.Emulator!.Silent = true;
        Assert.Null(await d.ProbeLineAsync(Ct));
        Assert.Equal(LinkState.Up, d.Link);
        Assert.True(d.LineQuality < 100);
    }

    [Fact]
    public async Task A_test_as_long_as_the_window_shows_just_the_test()
    {
        await using var d = await Connect();
        d.Emulator!.DropEvery = 10;
        var answered = 0;
        for (var i = 0; i < d.LineWindow; i++)
        {
            answered += await d.ProbeLineAsync(Ct) is null ? 0 : 1;
        }
        Assert.Equal(90, answered);
        Assert.Equal(90, d.LineQuality);
    }

    [Fact]
    public async Task Noise_that_retries_get_through_still_shows_in_the_quality()
    {
        await using var d = await Connect();
        d.Emulator!.DropEvery = 4;
        for (var i = 0; i < d.LineWindow; i++)
        {
            await d.ReadAsync(["CURVE_CV"], Ct);
        }
        Assert.Equal(LinkState.Up, d.Link);
        Assert.InRange(d.LineQuality ?? 100, 70, 80);
    }
}

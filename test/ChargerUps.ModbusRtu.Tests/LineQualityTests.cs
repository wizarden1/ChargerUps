using Xunit;

namespace ChargerUps.ModbusRtu.Tests;

public class LineQualityTests
{
    private static readonly byte[] Answer = [.. "83 04 02 15 7C CE 5F".Split(' ').Select(h => Convert.ToByte(h, 16))];

    [Fact]
    public void An_answered_request_brings_its_misses_along()
    {
        var calls = 0;
        using var line = ModbusLine.OpenSimulated(_ => ++calls % 2 == 0 ? Answer : null);
        Assert.Null(line.Quality.Percent);
        line.ReadRegisters(0x83, 0x0060, 1, RegisterTable.Input);
        Assert.Equal(50, line.Quality.Percent);
    }

    [Fact]
    public void A_request_lost_for_good_is_not_counted_but_a_lost_ping_is()
    {
        using var line = ModbusLine.OpenSimulated(_ => null);
        Assert.Throws<TimeoutException>(() => line.ReadRegisters(0x83, 0x0060, 1, RegisterTable.Input));
        Assert.Null(line.Quality.Percent);
        Assert.Throws<TimeoutException>(() => line.Ping(0x83, 0x0060, RegisterTable.Input));
        Assert.Equal(0, line.Quality.Percent);
    }

    [Fact]
    public void Only_the_last_attempts_count_and_100_means_none_lost()
    {
        var silent = true;
        using var line = ModbusLine.OpenSimulated(_ => silent ? null : Answer);
        var seen = new List<int?>();
        line.Quality.Changed += (_, p) => seen.Add(p);
        Assert.Throws<TimeoutException>(() => line.Ping(0x83, 0x0060, RegisterTable.Input));
        silent = false;
        for (var i = 0; i < line.Quality.Size - 1; i++)
        {
            line.Ping(0x83, 0x0060, RegisterTable.Input);
        }
        Assert.Equal(99, line.Quality.Percent);
        line.Ping(0x83, 0x0060, RegisterTable.Input);
        Assert.Equal(100, line.Quality.Percent);
        Assert.Equal(0, seen[0]);
        Assert.Equal(100, seen[^1]);
        Assert.Equal(seen.Count, seen.Distinct().Count());
    }

    [Fact]
    public void A_ping_takes_a_refusal_as_an_answer()
    {
        using var line = ModbusLine.OpenSimulated(_ => ModbusCrc.Append([0x83, 0x84, 0x02]));
        var time = line.Ping(0x83, 0x0060, RegisterTable.Input);
        Assert.True(time >= TimeSpan.Zero);
        Assert.Equal(100, line.Quality.Percent);
    }
}

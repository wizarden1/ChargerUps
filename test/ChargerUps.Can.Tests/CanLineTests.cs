using ChargerUps.Can.Sbp;
using ChargerUps.Shared.Lines;
using Xunit;

namespace ChargerUps.Can.Tests;

// The line against an emulated SBP-001 with one charger behind it, at address 3 as the NPB-1700 was
public class CanLineTests
{
    private const uint ToCharger = 0x000C0103;
    private const uint FromCharger = 0x000C0003;

    private static CanFrame ReadCv => new(ToCharger, [0xB1, 0x00]);

    // CURVE_CV 58.40 V, the only thing it answers
    private static CanFrame? Charger(CanFrame frame) =>
        frame.Id == ToCharger && frame.Data.Span is [0xB1, 0x00]
            ? new CanFrame(FromCharger, [0xB1, 0x00, 0xD0, 0x16])
            : null;

    private static bool IsCv(CanFrame frame) => frame.Id == FromCharger && frame.Data.Span is [0xB1, 0x00, ..];

    [Fact]
    public void Opening_sets_the_programmer_to_CAN_and_closing_to_UART()
    {
        var sbp = new SbpEmulator(Charger);
        Assert.True(sbp.Bus is [0x00, 0x00]);
        var line = CanLine.OpenSimulated(sbp);
        Assert.True(sbp.Bus is [0x06, 0x82]);
        Assert.Equal("SBP-001 REV 01.3", line.Bridge);
        line.Dispose();
        Assert.True(sbp.Bus is [0x01, 0x00]);
    }

    [Fact]
    public async Task A_request_gets_the_answer_the_charger_gives()
    {
        await using var line = CanLine.OpenSimulated(Charger);
        var answer = await line.RequestAsync(ReadCv, IsCv, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(100, line.Quality.Percent);
        Assert.Equal("000C0003 [4] B1 00 D0 16", answer.ToString());
    }

    [Fact]
    public void Silence_is_asked_again_then_is_a_timeout()
    {
        var sbp = new SbpEmulator(_ => null);
        using var line = CanLine.OpenSimulated(sbp);
        Assert.Throws<TimeoutException>(() => line.Request(ReadCv, IsCv));
        // A device switched off is not a bad line
        Assert.Null(line.Quality.Percent);
        Assert.Equal(3, sbp.Passed.Count);
    }

    [Fact]
    public void A_lost_ping_is_counted_unlike_a_request_lost_for_good()
    {
        using var line = CanLine.OpenSimulated(_ => null);
        Assert.Throws<TimeoutException>(() => line.Request(ReadCv, IsCv));
        Assert.Null(line.Quality.Percent);
        Assert.Throws<TimeoutException>(() => line.Ping(ReadCv, IsCv));
        Assert.Equal(0, line.Quality.Percent);
    }

    [Fact]
    public void An_answer_to_something_else_is_not_taken()
    {
        using var line = CanLine.OpenSimulated(_ => new CanFrame(FromCharger, [0xB2, 0x00, 0x40, 0x15]));
        Assert.Throws<TimeoutException>(() => line.Request(ReadCv, IsCv, retries: 0));
    }

    [Fact]
    public void A_write_goes_out_without_waiting_for_an_answer()
    {
        var sbp = new SbpEmulator(Charger);
        using var line = CanLine.OpenSimulated(sbp);
        line.Send(new CanFrame(ToCharger, [0xB1, 0x00, 0xD0, 0x16]));
        Assert.Equal("000C0103 [4] B1 00 D0 16", sbp.Passed.Single().ToString());
    }

    [Fact]
    public void A_hung_programmer_is_said_so_and_the_port_let_go_of()
    {
        var sbp = new SbpEmulator(Charger) { Hung = true };
        var e = Assert.Throws<CanLineException>(() => CanLine.OpenSimulated(sbp));
        Assert.Equal(LineFault.NoBridge, e.Fault);
        Assert.Contains("plugging in again", e.Detail, StringComparison.Ordinal);
    }

    [Fact]
    public void A_programmer_that_hangs_later_does_not_fail_the_closing()
    {
        var sbp = new SbpEmulator(Charger);
        var line = CanLine.OpenSimulated(sbp);
        sbp.Hung = true;
        line.Dispose();
    }

    [Fact]
    public void A_frame_is_29_bits_of_identifier_and_at_most_8_bytes()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new CanFrame(0x2000_0000, []));
        Assert.Throws<ArgumentOutOfRangeException>(() => new CanFrame(0, new byte[9]));
    }
}

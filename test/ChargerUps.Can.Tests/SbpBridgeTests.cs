using System.Globalization;
using ChargerUps.Can.Sbp;
using ChargerUps.Can.Serial;
using Xunit;

namespace ChargerUps.Can.Tests;

// The bytes the SBP-001 and an NPB-1700 behind it exchanged on 22.11.2026 (tools/probe-sbp.cs), as the bridge's frames
public class SbpBridgeTests
{
    private static byte[] Bytes(string hex) => [.. hex.Split(' ').Select(h => Convert.ToByte(h, 16))];

    private static string Hex(IEnumerable<byte> bytes) =>
        string.Join(' ', bytes.Select(b => b.ToString("X2", CultureInfo.InvariantCulture)));

    // The far end answers the same bytes to anything; what was written is kept
    private static (SbpBridge Bridge, List<byte[]> Written) Over(string answer)
    {
        var written = new List<byte[]>();
        var port = new SimulatedBytePort(bytes =>
        {
            written.Add(bytes);
            return answer.Length == 0 ? [] : Bytes(answer);
        });
        return (new SbpBridge(port, TimeSpan.Zero), written);
    }

    [Theory]
    [InlineData("F0 00 01", "6B")]
    [InlineData("F1", "D9")]
    [InlineData("F7", "CB")]
    [InlineData("F2 06 82", "43")]
    [InlineData("F3", "D7")]
    [InlineData("F0 00 00", "6C")]
    [InlineData("F2 01 00", "AF")]
    [InlineData("F1 00 01", "00")]
    [InlineData("F7 01 3E", "D5")]
    [InlineData("F3 06 82", "28")]
    public void Crc_is_what_the_programmer_took_and_gave(string bytes, string crc) =>
        Assert.Equal(crc, Hex([SbpCrc.Compute(Bytes(bytes))]));

    [Fact]
    public void A_frame_goes_out_as_length_identifier_dlc_data_and_crc()
    {
        var (bridge, written) = Over("");
        bridge.Send(new CanFrame(0x000C0103, [0x82, 0x00]));
        bridge.Send(new CanFrame(0x000C0103, [0xB1, 0x00, 0xD0, 0x16]));
        Assert.Equal("08 00 0C 01 03 02 82 00 61", Hex(written[0]));
        Assert.Equal("0A 00 0C 01 03 04 B1 00 D0 16 30", Hex(written[1]));
    }

    [Theory]
    [InlineData("00 0C 00 03 04 B1 00 D0 16", "000C0003 [4] B1 00 D0 16")]
    [InlineData("00 0C 00 03 03 00 00 01", "000C0003 [3] 00 00 01")]
    [InlineData("00 0C 00 03 08 82 00 4E 50 42 2D 31 37", "000C0003 [8] 82 00 4E 50 42 2D 31 37")]
    public void An_answer_of_the_charger_reads_as_its_frame(string answer, string frame)
    {
        var (bridge, _) = Over(answer);
        bridge.Send(new CanFrame(0x000C0103, [0x00, 0x00]));
        Assert.Equal(frame, bridge.Receive().ToString());
    }

    [Theory]
    [InlineData("00 0C 00 03 0F B1 00")]
    [InlineData("00 0C 00 03 04 B1 00")]
    [InlineData("00 0C")]
    public void A_frame_too_long_or_cut_short_is_not_a_frame(string answer)
    {
        var (bridge, _) = Over(answer);
        bridge.Send(new CanFrame(0x000C0103, [0xB1, 0x00]));
        Assert.Throws<InvalidDataException>(() => bridge.Receive());
    }

    [Fact]
    public void Nothing_at_all_is_a_timeout()
    {
        var (bridge, _) = Over("");
        bridge.Send(new CanFrame(0x000C0103, [0xB1, 0x00]));
        Assert.Throws<TimeoutException>(() => bridge.Receive());
    }
}

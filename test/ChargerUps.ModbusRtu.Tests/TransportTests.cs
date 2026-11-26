using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;
using ChargerUps.Shared.Data;
using ChargerUps.Shared.Lines;
using Xunit;

namespace ChargerUps.ModbusRtu.Tests;

// Offline: the far end of the line is a lambda that answers with fixed frames
public class TransportTests
{
    [Fact]
    public void A_port_that_fails_to_close_is_let_go_of_quietly()
    {
        var line = ModbusLine.OpenSimulated(_ => null, gone: () => true);
        line.Dispose();
    }

    private static byte[] Hex(string hex) => [.. hex.Split(' ').Select(h => Convert.ToByte(h, 16))];

    private static string Hex(byte[] bytes) =>
        string.Join(' ', bytes.Select(b => b.ToString("X2", CultureInfo.InvariantCulture)));

    public static TheoryData<string, string> CrcVectors()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(DataPaths.Get("maps/drs.map.json")));
        var data = new TheoryData<string, string>();
        foreach (
            var v in doc
                .RootElement.GetProperty("transport")
                .GetProperty("modbus")
                .GetProperty("crcTestVectors")
                .EnumerateArray()
        )
        {
            data.Add(v.GetProperty("frame").GetString()!, v.GetProperty("crc").GetString()!);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(CrcVectors))]
    public void Crc_matches_the_map_vectors(string frame, string crc)
    {
        var withCrc = ModbusCrc.Append(Hex(frame));
        Assert.Equal(crc, Hex(withCrc[^2..]));
        Assert.True(ModbusCrc.IsValid(withCrc));
    }

    [Fact]
    public void Read_sends_a_big_endian_frame_and_decodes_the_reply()
    {
        byte[]? sent = null;
        using var line = ModbusLine.OpenSimulated(request =>
        {
            sent = request;
            return Hex("83 04 02 15 7C CE 5F");
        });
        var words = line.ReadRegisters(0x83, 0x0060, 1, RegisterTable.Input);
        Assert.Equal("83 04 00 60 00 01 2F F6", Hex(sent!));
        Assert.Equal(new ushort[] { 5500 }, words);
    }

    [Fact]
    public void Several_registers_come_back_in_wire_order()
    {
        using var line = ModbusLine.OpenSimulated(_ => Hex("83 03 0C 4D 45 41 4E 57 45 4C 4C 20 20 20 20 4A 8C"));
        var words = line.ReadRegisters(0x83, 0x0080, 6);
        var bytes = words.SelectMany(w => new[] { (byte)(w >> 8), (byte)w }).ToArray();
        Assert.Equal("MEANWELL", Encoding.ASCII.GetString(bytes).TrimEnd());
    }

    [Fact]
    public void Write_sends_one_register_and_takes_the_echo()
    {
        byte[]? sent = null;
        using var line = ModbusLine.OpenSimulated(request => sent = request);
        line.WriteRegister(0x83, 0x0020, 5600);
        Assert.Equal("83 06 00 20 15 E0 99 3A", Hex(sent!));
    }

    [Fact]
    public void An_exception_reply_is_a_refusal_and_is_not_retried()
    {
        var calls = 0;
        using var line = ModbusLine.OpenSimulated(_ =>
        {
            calls++;
            return ModbusCrc.Append([0x83, 0x84, 0x02]);
        });
        var e = Assert.Throws<ModbusDeviceException>(() => line.ReadRegisters(0x83, 0x0060, 1, RegisterTable.Input));
        Assert.Equal((LineFault.Refused, 2, 0x04, 0x0060), (e.Fault, e.Code, e.Function, e.Address));
        Assert.Equal(1, calls);
    }

    [Theory]
    [InlineData(0x0A)]
    [InlineData(0x0B)]
    public void A_gateway_whose_device_did_not_answer_is_silence_and_is_retried(byte code)
    {
        var calls = 0;
        using var line = ModbusLine.OpenSimulated(_ =>
        {
            calls++;
            return ModbusCrc.Append([0x83, 0x84, code]);
        });
        Assert.Throws<TimeoutException>(() => line.ReadRegisters(0x83, 0x0060, 1, RegisterTable.Input, retries: 2));
        Assert.Equal(3, calls);
    }

    [Fact]
    public void Silence_is_retried_then_becomes_a_timeout()
    {
        var calls = 0;
        using var line = ModbusLine.OpenSimulated(_ =>
        {
            calls++;
            return null;
        });
        Assert.Throws<TimeoutException>(() => line.ReadRegisters(0x83, 0x0060, 1, retries: 2));
        Assert.Equal(3, calls);
    }

    [Fact]
    public void A_garbled_reply_is_not_taken()
    {
        var calls = 0;
        var reply = Hex("83 04 02 15 7C CE 5F");
        reply[^1] ^= 0xFF;
        using var line = ModbusLine.OpenSimulated(_ =>
        {
            calls++;
            return reply;
        });
        // FluentModbus keeps reading for a frame with a good CRC, so a garbled reply ends as silence
        Assert.Throws<TimeoutException>(() => line.ReadRegisters(0x83, 0x0060, 1, RegisterTable.Input, retries: 1));
        Assert.Equal(2, calls);
    }

    [Fact]
    public async Task A_port_that_cannot_be_opened_is_a_line_error_that_names_the_port()
    {
        var e = Assert.Throws<ModbusLineException>(() =>
            ModbusLine.OpenSerial("COM254", new SerialSettings(115200), TimeSpan.Zero)
        );
        Assert.Equal((LineFault.CannotOpen, "COM254"), (e.Fault, e.Port));
        await Assert.ThrowsAsync<ModbusLineException>(() =>
            ModbusLine.OpenSerialAsync(
                "COM254",
                new SerialSettings(115200),
                TimeSpan.Zero,
                cancellationToken: TestContext.Current.CancellationToken
            )
        );
    }

    [Fact]
    public void A_line_has_one_or_two_stop_bits() =>
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            ModbusLine.OpenSerial("COM254", new SerialSettings(115200, StopBits: 3), TimeSpan.Zero)
        );

    [Fact]
    public void Requests_keep_the_minimum_interval()
    {
        using var line = ModbusLine.OpenSimulated(_ => Hex("83 04 02 15 7C CE 5F"), TimeSpan.FromMilliseconds(50));
        var sw = Stopwatch.StartNew();
        for (var i = 0; i < 3; i++)
        {
            line.ReadRegisters(0x83, 0x0060, 1, RegisterTable.Input);
        }

        Assert.True(sw.ElapsedMilliseconds >= 95, $"three requests took {sw.ElapsedMilliseconds} ms");
    }
}

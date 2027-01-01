using System.Buffers.Binary;
using ChargerUps.Can.Serial;
using ChargerUps.Shared.Lines;

namespace ChargerUps.Can.Sbp;

/// <summary>
/// MEAN WELL's SBP-001 programmer as a bridge from a serial port to CAN. Its own commands set it to the CAN bus; then
/// a frame goes out as length, identifier, DLC, data and CRC-8, and comes back as identifier, DLC and data.
/// </summary>
/// <param name="settle">How long a command it does not answer is given before the next one; none on a simulated port.</param>
internal sealed class SbpBridge(IBytePort port, TimeSpan settle) : ICanBridge
{
    private const int BaudRate = 9600;

    private const byte Mode = 0xF0;
    private const byte Hello = 0xF1;
    private const byte Bus = 0xF2;
    private const byte BusCheck = 0xF3;
    private const byte Identity = 0xF7;

    // The low nibble of the identity's second byte: 14 is the SBP-001
    private const int SbpId = 14;

    // A command it answers is repeated this many times before it counts as gone; its own program does the same
    private const int AskAttempts = 3;

    // The buses as it names them in two bytes; it forgets the choice when unplugged
    private const byte CanHigh = 0x06;
    private const byte CanLow = 0x82;
    private const byte UartHigh = 0x01;
    private const byte UartLow = 0x00;

    // Its own program gives each command it does not answer 250 ms
    private static readonly TimeSpan Settle = TimeSpan.FromMilliseconds(250);

    /// <summary>Its firmware as its own program shows it, "REV 01.3"; empty until started.</summary>
    public string Firmware { get; private set; } = "";

    public string Name => $"SBP-001 {Firmware}";

    /// <summary>On a COM port; what the port throws when it is busy or missing comes through as it is.</summary>
    public static SbpBridge Open(string portName, TimeSpan timeout) =>
        new(new SerialBytePort(portName, BaudRate, timeout), Settle);

    /// <summary>Config mode, a check that an SBP-001 answers, the CAN bus, and back to passing frames on.</summary>
    public void Start()
    {
        Command(Mode, 0x00, 0x01);
        if (Ask(Hello) is not [_, 0x00, 0x01])
        {
            throw NoBridge("it did not take config mode");
        }
        var id = Ask(Identity);
        if ((id[2] & 0x0F) != SbpId)
        {
            throw NoBridge($"identity {Hex.Of(id)} is not an SBP-001's");
        }
        Firmware = $"REV {id[1] >> 4}{id[1] & 0x0F}.{id[2] >> 4}";
        Command(Bus, CanHigh, CanLow);
        if (Ask(BusCheck) is not [_, CanHigh, CanLow])
        {
            throw NoBridge("it did not take the CAN bus");
        }
        Command(Mode, 0x00, 0x00);
    }

    /// <summary>
    /// Back to UART, as MEAN WELL's own program leaves it: the interface drops to 3.3 V and the LED turns green, the
    /// sign that no program holds the programmer.
    /// </summary>
    public void Stop()
    {
        Command(Mode, 0x00, 0x01);
        Ask(Hello);
        Command(Bus, UartHigh, UartLow);
        Command(Mode, 0x00, 0x00);
    }

    public void Send(CanFrame frame)
    {
        var bytes = new byte[7 + frame.Data.Length];
        bytes[0] = (byte)(bytes.Length - 1);
        BinaryPrimitives.WriteUInt32BigEndian(bytes.AsSpan(1), frame.Id);
        bytes[5] = (byte)frame.Data.Length;
        frame.Data.Span.CopyTo(bytes.AsSpan(6));
        bytes[^1] = SbpCrc.Compute(bytes.AsSpan(0, bytes.Length - 1));
        port.Write(bytes);
    }

    /// <summary>The next frame from the bus; a TimeoutException when none comes, InvalidDataException when it is not one.</summary>
    public CanFrame Receive()
    {
        var head = ReadExactly(5, started: false);
        var id = BinaryPrimitives.ReadUInt32BigEndian(head);
        if (head[4] > CanFrame.MaxData || id > CanFrame.MaxId)
        {
            throw new InvalidDataException($"SBP-001: not the start of a frame: {Hex.Of(head)}");
        }
        return new CanFrame(id, ReadExactly(head[4], started: true));
    }

    public void Discard() => port.Discard();

    public void Dispose() => port.Dispose();

    // A command it takes without a word: it gets time to act before the next one
    private void Command(params byte[] bytes)
    {
        port.Write(SbpCrc.Append(bytes));
        Thread.Sleep(settle);
    }

    // A command it answers with its echo, two bytes and the CRC of those three; the three come back
    private byte[] Ask(byte command)
    {
        for (var attempt = 0; attempt < AskAttempts; attempt++)
        {
            port.Discard();
            port.Write(SbpCrc.Append([command]));
            try
            {
                var reply = ReadExactly(4, started: false);
                if (reply[0] == command && SbpCrc.Compute(reply.AsSpan(0, 3)) == reply[3])
                {
                    return reply[..3];
                }
            }
            catch (Exception e) when (e is TimeoutException or InvalidDataException) { }
        }
        throw NoBridge($"no answer to {command:X2}; a hung SBP-001 needs unplugging from USB and plugging in again");
    }

    // Silence before the first byte is a timeout; after it, or inside a frame, the answer was cut short
    private byte[] ReadExactly(int count, bool started)
    {
        var bytes = new byte[count];
        var have = 0;
        while (have < count)
        {
            try
            {
                have += port.Read(bytes, have, count - have);
            }
            catch (TimeoutException e) when (started || have > 0)
            {
                throw new InvalidDataException($"SBP-001: answer cut short after {Hex.Of(bytes.Take(have))}", e);
            }
        }
        return bytes;
    }

    private CanLineException NoBridge(string detail) => new(LineFault.NoBridge, port.Name, detail);
}

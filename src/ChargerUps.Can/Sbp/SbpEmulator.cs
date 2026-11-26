using System.Buffers.Binary;

namespace ChargerUps.Can.Sbp;

/// <summary>
/// An SBP-001 at the far end of a simulated port, answering as the real one did beside an NPB-1700: its own commands
/// in config mode; in normal mode on the CAN bus, each frame goes to a node and the node's answer comes back.
/// </summary>
internal sealed class SbpEmulator(Func<CanFrame, CanFrame?> node)
{
    private bool _config;

    /// <summary>The bus it passes frames to: 00 00, none, after power-up; 06 82 is CAN, 01 00 UART.</summary>
    public byte[] Bus { get; private set; } = [0x00, 0x00];

    /// <summary>True: it says nothing at all, as when it hangs until plugged in again.</summary>
    public bool Hung { get; set; }

    /// <summary>The frames it passed to the node, in order.</summary>
    public List<CanFrame> Passed { get; } = [];

    /// <summary>The bytes it answers to the bytes written; nothing to a frame whose CRC is wrong.</summary>
    public byte[] Answer(byte[] bytes)
    {
        if (Hung || bytes.Length < 2 || SbpCrc.Compute(bytes.AsSpan(0, bytes.Length - 1)) != bytes[^1])
        {
            return [];
        }
        return bytes[0] >= 0xF0 ? Command(bytes[0], bytes[1..^1]) : Frame(bytes);
    }

    // With two bytes it sets something and says nothing; alone it answers its echo, two bytes and their CRC
    private byte[] Command(byte command, byte[] args)
    {
        if (command == 0xF0 && args.Length == 2)
        {
            _config = args[1] == 0x01;
            return [];
        }
        if (!_config)
        {
            return [];
        }
        switch (command, args.Length)
        {
            case (0xF2, 2):
                Bus = args;
                return [];
            case (0xF1, 0):
                return SbpCrc.Append([0xF1, 0x00, 0x01]);
            // Firmware REV 01.3, identity 14: the unit the protocol was checked on
            case (0xF7, 0):
                return SbpCrc.Append([0xF7, 0x01, 0x3E]);
            case (0xF3, 0):
                return SbpCrc.Append([0xF3, Bus[0], Bus[1]]);
            default:
                return [];
        }
    }

    // Length, identifier, DLC, data; passed on only in normal mode with the CAN bus selected
    private byte[] Frame(byte[] bytes)
    {
        if (
            _config
            || Bus is not [0x06, 0x82]
            || bytes.Length < 7
            || bytes[0] != bytes.Length - 1
            || bytes[5] != bytes.Length - 7
        )
        {
            return [];
        }
        var frame = new CanFrame(BinaryPrimitives.ReadUInt32BigEndian(bytes.AsSpan(1)), bytes.AsSpan(6, bytes[5]));
        Passed.Add(frame);
        if (node(frame) is not { } answer)
        {
            return [];
        }
        var reply = new byte[5 + answer.Data.Length];
        BinaryPrimitives.WriteUInt32BigEndian(reply, answer.Id);
        reply[4] = (byte)answer.Data.Length;
        answer.Data.Span.CopyTo(reply.AsSpan(5));
        return reply;
    }
}

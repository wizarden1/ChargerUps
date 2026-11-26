namespace ChargerUps.ModbusRtu;

/// <summary>Modbus CRC-16 (polynomial 0xA001), sent low byte first. The client side is FluentModbus's; emulators need it to answer.</summary>
public static class ModbusCrc
{
    public static ushort Compute(ReadOnlySpan<byte> data)
    {
        ushort crc = 0xFFFF;
        foreach (var b in data)
        {
            crc ^= b;
            for (var i = 0; i < 8; i++)
            {
                crc = (crc & 1) != 0 ? (ushort)((crc >> 1) ^ 0xA001) : (ushort)(crc >> 1);
            }
        }
        return crc;
    }

    /// <summary>The frame with its CRC appended.</summary>
    public static byte[] Append(ReadOnlySpan<byte> pdu)
    {
        var crc = Compute(pdu);
        return [.. pdu, (byte)(crc & 0xFF), (byte)(crc >> 8)];
    }

    public static bool IsValid(ReadOnlySpan<byte> frame) =>
        frame.Length >= 4 && Compute(frame[..^2]) == (ushort)(frame[^2] | (frame[^1] << 8));
}

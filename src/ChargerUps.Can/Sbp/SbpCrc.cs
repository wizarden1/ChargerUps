namespace ChargerUps.Can.Sbp;

/// <summary>The SBP-001's checksum: CRC-8, polynomial 0x07, starting from zero, bits not reflected.</summary>
internal static class SbpCrc
{
    public static byte Compute(ReadOnlySpan<byte> bytes)
    {
        byte crc = 0;
        foreach (var b in bytes)
        {
            crc ^= b;
            for (var bit = 0; bit < 8; bit++)
            {
                crc = (crc & 0x80) != 0 ? (byte)((crc << 1) ^ 0x07) : (byte)(crc << 1);
            }
        }
        return crc;
    }

    public static byte[] Append(ReadOnlySpan<byte> bytes)
    {
        var frame = new byte[bytes.Length + 1];
        bytes.CopyTo(frame);
        frame[^1] = Compute(bytes);
        return frame;
    }
}

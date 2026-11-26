using System.Globalization;
using ChargerUps.ModbusMap.Schema;

namespace ChargerUps.ModbusMap.Map;

/// <summary>
/// A register on the CAN side as the map logic sees it. A number or a bit register is one word, in the map's byte
/// order; text and bytes go in their own order, two to a word, as on the Modbus side.
/// </summary>
internal static class CanCodec
{
    // 29 identifier bits, the low 8 of them the device's address
    private const uint MaxPrefix = 0x1F_FFFF;

    public static bool IsLittleEndian(MapCanLine can) =>
        !string.Equals(can.ByteOrder, "big-endian", StringComparison.OrdinalIgnoreCase);

    /// <summary>The identifier of one device's frames: the template's XX replaced by its address.</summary>
    public static uint Id(string template, int address) =>
        (uint.Parse(template.AsSpan(2, 6), NumberStyles.HexNumber, CultureInfo.InvariantCulture) << 8)
        | (uint)(address & 0xFF);

    /// <summary>Hex digits after 0x, then XX for the address: "0x000C01XX".</summary>
    public static bool IsTemplate(string template) =>
        template.Length == 10
        && template.StartsWith("0x", StringComparison.OrdinalIgnoreCase)
        && template.EndsWith("XX", StringComparison.Ordinal)
        && uint.TryParse(template.AsSpan(2, 6), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var prefix)
        && prefix <= MaxPrefix;

    public static byte[] CodeBytes(ushort code, bool littleEndian) => WordBytes(code, 2, littleEndian);

    public static int Code(ReadOnlySpan<byte> data, bool littleEndian) => Word(data[..2], littleEndian);

    public static ushort[] ToWords(MapRegister def, ReadOnlySpan<byte> value, bool littleEndian) =>
        IsWord(def) ? [Word(value, littleEndian)] : MapCodec.ToWords(value.ToArray());

    public static byte[] ToBytes(MapRegister def, IReadOnlyList<ushort> words, int count, bool littleEndian) =>
        IsWord(def) ? WordBytes(words[0], count, littleEndian) : MapCodec.ToBytes(words)[..count];

    private static bool IsWord(MapRegister def) => def.IsNumber || def.Type == RegisterType.Bits;

    private static ushort Word(ReadOnlySpan<byte> value, bool littleEndian) =>
        value switch
        {
            [var only] => only,
            [var first, var second] => (ushort)(littleEndian ? first | (second << 8) : (first << 8) | second),
            _ => throw new InvalidDataException($"A number of {value.Length} bytes"),
        };

    private static byte[] WordBytes(ushort word, int count, bool littleEndian) =>
        count == 1 ? [(byte)word]
        : littleEndian ? [(byte)word, (byte)(word >> 8)]
        : [(byte)(word >> 8), (byte)word];
}

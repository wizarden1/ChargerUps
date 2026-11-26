using System.Globalization;
using System.Text;
using ChargerUps.ModbusMap.Schema;
using ChargerUps.Shared.Device;
using ChargerUps.Shared.Errors;
using ChargerUps.Shared.Text;

namespace ChargerUps.ModbusMap.Map;

/// <summary>Words on the wire to values and back, as the map describes them.</summary>
internal static class MapCodec
{
    public static byte[] ToBytes(IEnumerable<ushort> words) =>
        [.. words.SelectMany(w => new[] { (byte)(w >> 8), (byte)(w & 0xFF) })];

    public static ushort[] ToWords(IReadOnlyList<byte> bytes)
    {
        var words = new ushort[(bytes.Count + 1) / 2];
        for (var i = 0; i < bytes.Count; i++)
        {
            words[i / 2] |= (ushort)(i % 2 == 0 ? bytes[i] << 8 : bytes[i]);
        }

        return words;
    }

    public static string Hex(IEnumerable<byte> bytes) =>
        string.Join(' ', bytes.Select(b => b.ToString("X2", CultureInfo.InvariantCulture)));

    /// <summary>ASCII registers hold text padded with zeros or spaces.</summary>
    public static string Text(IEnumerable<ushort> words) => Encoding.ASCII.GetString(ToBytes(words)).Trim('\0', ' ');

    public static double FromRaw(int raw, MapRegister def, double factor)
    {
        if (def.Type == RegisterType.S16 && raw > 0x7FFF)
        {
            raw -= 0x10000;
        }

        var decimals = Math.Max(0, (int)Math.Round(-Math.Log10(factor)));
        return Math.Round(raw * factor, decimals);
    }

    public static ushort ToRaw(double value, MapRegister def, double factor, string name)
    {
        var raw = (long)Math.Round(value / factor);
        var shown = value.ToString(CultureInfo.InvariantCulture);
        if (def.Type == RegisterType.S16)
        {
            if (raw is < -32768 or > 32767)
            {
                throw new ChargerUpsException(new Phrase("write.no-fit-signed", ("name", name), ("value", shown)));
            }

            if (raw < 0)
            {
                raw += 0x10000;
            }
        }
        else if (raw is < 0 or > 0xFFFF)
        {
            throw new ChargerUpsException(new Phrase("write.no-fit-unsigned", ("name", name), ("value", shown)));
        }

        return (ushort)raw;
    }

    /// <summary>Named values read as the name, or as the code in text when the map has no name for it; unnamed ones as the number.</summary>
    public static ParameterValue ValueName(OrderedDictionary<string, int>? values, int raw)
    {
        if (values is null)
        {
            return raw;
        }

        foreach (var (name, code) in values)
        {
            if (code == raw)
            {
                return name;
            }
        }

        return raw.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Factor codes per value group, each a nibble of the scaling register. A code the map gives no factor (null) says
    /// the device has none of the group's values; a code the map lacks leaves the group to the map's nominal factors.
    /// </summary>
    public static Dictionary<string, double?> ScalingFactors(MapFile map, MapRegister def, IReadOnlyList<ushort> words)
    {
        var bytes = ToBytes(words);
        var factors = new Dictionary<string, double?>(StringComparer.OrdinalIgnoreCase);
        foreach (var (name, field) in def.Fields ?? new())
        {
            var b = bytes[field.Byte];
            var code = field.Nibble == Nibble.High ? b >> 4 : b & 0x0F;
            if (map.FactorCodes.TryGetValue($"0x{code:X}", out var factor))
            {
                factors[name] = factor;
            }
        }
        return factors;
    }
}

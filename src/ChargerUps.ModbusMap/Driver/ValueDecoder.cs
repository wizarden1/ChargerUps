using System.Diagnostics;
using System.Globalization;
using ChargerUps.ModbusMap.Map;
using ChargerUps.ModbusMap.Schema;
using ChargerUps.Shared.Device;

namespace ChargerUps.ModbusMap.Driver;

/// <summary>Words of a register to the values it holds, as the map describes them.</summary>
internal sealed class ValueDecoder(MapFile map, FactorTable factors)
{
    /// <summary>One value for most registers; a bit register gives one per field, or the one field asked for.</summary>
    public IEnumerable<DeviceValue> Decode(MapRef r, ushort[] words) =>
        r.Reg.Type switch
        {
            RegisterType.Ascii => [new DeviceValue(r.Register, MapCodec.Text(words), null, Hex(words), "ascii")],
            RegisterType.Bytes => [new DeviceValue(r.Register, Revisions(words), null, Hex(words), "bytes")],
            RegisterType.Scaling =>
            [
                new DeviceValue(r.Register, FactorList(r.Reg, words), null, Hex(words), "scaling"),
            ],
            RegisterType.Bits => Fields(r, words[0]),
            RegisterType.U16 or RegisterType.S16 => [Number(r, words[0])],
            _ => throw new UnreachableException(),
        };

    /// <summary>A text assembled from the registers that carry its parts.</summary>
    public static DeviceValue Composite(MapRef r, IReadOnlyDictionary<string, ushort[]> words)
    {
        var joined = (r.Parts ?? []).SelectMany(p => words[p.Register]).ToArray();
        return new DeviceValue(r.Register, MapCodec.Text(joined), null, Hex(joined), "ascii");
    }

    private static IEnumerable<DeviceValue> Fields(MapRef r, ushort word)
    {
        foreach (var (name, field) in r.Reg.Fields ?? new())
        {
            var asked = r.Field is null || string.Equals(r.Field, name, StringComparison.OrdinalIgnoreCase);
            if (!field.IsSupported || !asked)
            {
                continue;
            }
            var raw = (word & field.Mask) >> field.Pos;
            yield return new DeviceValue(
                $"{r.Register}.{name}",
                MapCodec.ValueName(field.Values, raw),
                null,
                $"0x{word:X4}",
                "bits"
            );
        }
    }

    private DeviceValue Number(MapRef r, ushort word)
    {
        var def = r.Reg;
        var raw = word.ToString(CultureInfo.InvariantCulture);
        if (def.Values is not null)
        {
            return new DeviceValue(r.Register, MapCodec.ValueName(def.Values, word), null, raw, "enum");
        }
        var (factor, source) = factors.Of(def);
        return new DeviceValue(r.Register, MapCodec.FromRaw(word, def, factor), def.Unit, raw, source);
    }

    // Revision bytes: 0x0D reads as R01.3, 0xFF is an empty slot
    private static string Revisions(ushort[] words) =>
        string.Join(' ', MapCodec.ToBytes(words).Where(b => b != 0xFF).Select(b => $"R{b / 10:00}.{b % 10}"));

    private string FactorList(MapRegister def, ushort[] words)
    {
        var byGroup = MapCodec.ScalingFactors(map, def, words).OrderBy(f => f.Key, StringComparer.Ordinal);
        return string.Join(' ', byGroup.Select(f => $"{f.Key}={f.Value?.ToString(CultureInfo.InvariantCulture)}"));
    }

    private static string Hex(ushort[] words) => MapCodec.Hex(MapCodec.ToBytes(words));
}

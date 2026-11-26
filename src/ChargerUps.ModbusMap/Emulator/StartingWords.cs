using System.Diagnostics;
using System.Text;
using ChargerUps.ModbusMap.Map;
using ChargerUps.ModbusMap.Schema;

namespace ChargerUps.ModbusMap.Emulator;

/// <summary>The words a register holds when the emulator starts: the model's identity, its defaults, the map's simulation block.</summary>
internal sealed class StartingWords(MapFile map, MapModel model, string modelName)
{
    private readonly MapSimulation _sim = map.Simulation ?? new MapSimulation();
    private readonly Dictionary<string, string> _identity = IdentityText(map, modelName);

    public ushort[] For(string name, MapRegister def) =>
        def.Type switch
        {
            RegisterType.Ascii => Ascii(name, def.Words),
            RegisterType.Bytes => Bytes(name, def.Words),
            RegisterType.Scaling => Scaling(def),
            RegisterType.Bits => [Bits(name, def)],
            RegisterType.U16 or RegisterType.S16 => [Number(name, def)],
            _ => throw new UnreachableException(),
        };

    private ushort[] Ascii(string name, int words)
    {
        var text = _identity.GetValueOrDefault(name) ?? _sim.Ascii?.GetValueOrDefault(name) ?? "";
        return MapCodec.ToWords(Encoding.ASCII.GetBytes(text.PadRight(words * 2)[..(words * 2)]));
    }

    private ushort[] Bytes(string name, int words) =>
        _sim.Bytes?.GetValueOrDefault(name) is { } hex
            ? MapCodec.ToWords([.. hex.Split(' ').Select(h => Convert.ToByte(h, 16))])
            : new ushort[words];

    // Each factor group's code sits in one nibble of one byte
    private ushort[] Scaling(MapRegister def)
    {
        var bytes = new byte[def.Words * 2];
        foreach (var (name, field) in def.Fields ?? new())
        {
            var code = _sim.FactorCodes?.GetValueOrDefault(name) ?? 0;
            bytes[field.Byte] |= (byte)(field.Nibble == Nibble.High ? code << 4 : code);
        }
        return MapCodec.ToWords(bytes);
    }

    // A flag the simulation raises is 1, any other field holds its default
    private ushort Bits(string name, MapRegister def)
    {
        var raised = _sim.Flags?.GetValueOrDefault(name) ?? [];
        var word = 0;
        foreach (var (field, bits) in def.Fields ?? new())
        {
            var value = raised.Contains(field) ? 1 : bits.Default ?? 0;
            word |= value << bits.Pos;
        }
        return (ushort)word;
    }

    // A mirrored register starts from the value of the one it mirrors
    private ushort Number(string name, MapRegister def)
    {
        var source = _sim.Mirror?.GetValueOrDefault(name) ?? name;
        var value = Lookup(model.Defaults, source)
            ?? map.Registers.GetValueOrDefault(source)?.Default
            ?? Lookup(_sim.Readings, name);
        if (value is not { } known)
        {
            return 0;
        }
        var raw = (int)Math.Round(known / def.NominalFactor);
        return (ushort)(raw < 0 ? raw + 0x10000 : raw);
    }

    private static double? Lookup(Dictionary<string, double>? values, string name) =>
        values is not null && values.TryGetValue(name, out var value) ? value : null;

    // The identity registers together carry the model name
    private static Dictionary<string, string> IdentityText(MapFile map, string model)
    {
        var parts = map.Identify.Model;
        var text = model.PadRight(parts.Sum(n => map.Registers[n].Words * 2));
        var result = new Dictionary<string, string>();
        var offset = 0;
        foreach (var name in parts)
        {
            var length = map.Registers[name].Words * 2;
            result[name] = text.Substring(offset, length);
            offset += length;
        }
        return result;
    }
}

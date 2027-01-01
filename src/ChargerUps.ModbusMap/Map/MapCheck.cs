using System.Globalization;
using ChargerUps.ModbusMap.Import;
using ChargerUps.ModbusMap.Schema;
using ChargerUps.ModbusRtu;
using ChargerUps.Shared.Data;
using ChargerUps.Shared.Rules;

namespace ChargerUps.ModbusMap.Map;

/// <summary>
/// What the types cannot say about a map: names that must point at something, sizes that must fit.
/// Every problem is listed at once, so a hand edit is fixed in one go. The PowerShell driver checks the same.
/// </summary>
internal static class MapCheck
{
    private const int WordBits = 16;
    private const int MaxWordsPerRead = 125;

    // A CAN frame holds 8 data bytes, and the command code takes 2
    private const int MaxCanValueBytes = 6;

    public static List<string> Problems(MapFile map)
    {
        var index = new MapIndex(map);
        return
        [
            .. index.AliasProblems,
            .. Transport(map),
            .. CanSide(map),
            .. Registers(map, index),
            .. Overlaps(map),
            .. Identity(map, index),
            .. Rules(map, index),
            .. Monitor(map, index),
            .. Composites(map, index),
            .. Curve(map, index),
            .. Battery(map, index),
            .. Imports(map, index),
            .. Models(map, index),
        ];
    }

    private static IEnumerable<string> Transport(MapFile map)
    {
        var (modbus, can) = (map.Transport.Modbus, map.Transport.Can);
        if (modbus is null && can is null)
        {
            return ["transport needs modbus or can"];
        }
        return
        [
            .. modbus is null ? [] : Addresses(modbus.SlaveId, "transport.modbus.slaveId").Concat(Line(modbus)),
            .. can is null ? [] : Addresses(can.Address, "transport.can.address"),
        ];
    }

    private static IEnumerable<string> Addresses(MapSlaveIds ids, string at)
    {
        if (
            ids.Range.Count != 2
            || !TryHex(ids.Range[0], out var first)
            || !TryHex(ids.Range[1], out var last)
            || first > last
        )
        {
            yield return $"{at}.range must be two addresses, lowest first, such as [\"0x80\", \"0x83\"]";
        }
        else if (ids.Default is not null && (!TryHex(ids.Default, out var preset) || preset < first || preset > last))
        {
            yield return $"{at}.default '{ids.Default}' is not an address inside the range";
        }
    }

    private static IEnumerable<string> Line(MapLine line)
    {
        const string At = "transport.modbus";
        if (line.Baud < 1)
        {
            yield return $"{At}.baud must be above zero";
        }
        if (line.DataBits != 8)
        {
            yield return $"{At}.dataBits must be 8: Modbus RTU has no other";
        }
        if (line.StopBits is not (1 or 2))
        {
            yield return $"{At}.stopBits must be 1 or 2";
        }
        if (line.Parity is null)
        {
            yield return $"{At}.parity is missing (none, even or odd)";
        }
        if (line.MaxReadWords is < 1 or > MaxWordsPerRead)
        {
            yield return $"{At}.maxReadWords must be 1..{MaxWordsPerRead}";
        }
    }

    // A map that speaks CAN gives its frames identifiers and every register a code of its own
    private static IEnumerable<string> CanSide(MapFile map)
    {
        if (map.Transport.Can is not { } can)
        {
            yield break;
        }
        const string At = "transport.can";
        foreach (
            var (key, template) in new[]
            {
                ("fromMaster", can.MessageId.FromMaster),
                ("fromDevice", can.MessageId.FromDevice),
            }
        )
        {
            if (!CanCodec.IsTemplate(template))
            {
                yield return $"{At}.messageId.{key} '{template}' is not an identifier template such as \"0x000C01XX\"";
            }
        }
        if (can.ByteOrder is not (null or "little-endian" or "big-endian"))
        {
            yield return $"{At}.byteOrder must be little-endian or big-endian";
        }
        var byCode = new Dictionary<ushort, string>();
        foreach (var (name, def) in map.Registers)
        {
            var most = def.IsNumber || def.Type == RegisterType.Bits ? 2 : MaxCanValueBytes;
            if (def.Can is not { } command)
            {
                yield return $"{name}: no can code, though the map speaks CAN";
            }
            else if (command.Bytes < 1 || command.Bytes > most)
            {
                yield return $"{name}: can.bytes must be 1..{most}";
            }
            else if (!byCode.TryAdd(command.Code, name))
            {
                yield return $"{name}: can.code 0x{command.Code:X4} is {byCode[command.Code]}'s too";
            }
        }
    }

    private static IEnumerable<string> Registers(MapFile map, MapIndex index)
    {
        var scaling =
            map.Scaling is { } block && index.Register(block.Register) is { Type: RegisterType.Scaling } found
                ? found
                : null;
        if (map.Scaling is not null && scaling is null)
        {
            yield return $"scaling.register '{map.Scaling.Register}' is not a scaling register";
        }
        if (map.Registers.Count == 0)
        {
            yield return "registers is empty";
        }
        var sections = map.Sections.Select(s => s.Id).ToHashSet();
        foreach (var (name, def) in map.Registers)
        {
            foreach (var problem in Size(def).Concat(Fields(def)).Concat(Factor(def, scaling, map.Scaling?.Register)))
            {
                yield return $"{name}{problem}";
            }
            if (map.Transport.Modbus is not null && def.Modbus is null)
            {
                yield return $"{name}: no modbus address, though the map speaks Modbus";
            }
            if (def.Range is not null && !IsRange(def.Range))
            {
                yield return $"{name}: range must be [min, max]";
            }
            if (def.Section is { } section && !sections.Contains(section))
            {
                yield return $"{name}: unknown section '{section}'";
            }
        }
    }

    // The checks of one register say what is wrong; the caller puts the register's name in front
    private static IEnumerable<string> Size(MapRegister def)
    {
        var type = DataSpelling.Of(def.Type);
        var oneWord = def.IsNumber || def.Type == RegisterType.Bits;
        if (def.Modbus is { Words: < 1 })
        {
            yield return ": words must be at least 1";
        }
        else if (oneWord && def.Modbus is { Words: not 1 } modbus)
        {
            yield return $": a {type} register is one word, not {modbus.Words}";
        }
        if (def.Type is RegisterType.Bits or RegisterType.Scaling && def.Fields is not { Count: > 0 })
        {
            yield return $": a {type} register needs fields";
        }
    }

    private static IEnumerable<string> Fields(MapRegister def)
    {
        var bytes = Math.Max(1, def.Words) * 2;
        foreach (var (name, field) in def.Fields ?? new())
        {
            var outsideWord = field.Len < 1 || field.Pos < 0 || field.Pos + field.Len > WordBits;
            if (def.Type == RegisterType.Bits && outsideWord)
            {
                yield return $".{name}: bits from {field.Pos}, {field.Len} long, do not fit a 16-bit register";
            }
            if (def.Type == RegisterType.Scaling && field.Nibble is null)
            {
                yield return $".{name}: nibble is missing (low or high)";
            }
            if (def.Type == RegisterType.Scaling && (field.Byte < 0 || field.Byte >= bytes))
            {
                yield return $".{name}: byte {field.Byte} is outside the register";
            }
        }
    }

    private static IEnumerable<string> Factor(MapRegister def, MapRegister? scaling, string? scalingName)
    {
        if (def.Factor is not { } factor)
        {
            yield break;
        }
        if (factor.Nominal <= 0)
        {
            yield return ": factor nominal must be above zero";
        }
        if (factor.Group is { } group && scaling is not null && !Among(group, [.. (scaling.Fields ?? new()).Keys]))
        {
            yield return $": factor group '{group}' is not a field of {scalingName}";
        }
    }

    private static IEnumerable<string> Overlaps(MapFile map)
    {
        foreach (var table in Enum.GetValues<RegisterTable>())
        {
            var spans = map
                .Registers.Where(r => r.Value.Modbus?.Table == table)
                .OrderBy(r => r.Value.Modbus!.Address)
                .ToList();
            for (var i = 1; i < spans.Count; i++)
            {
                var (previous, current) = (spans[i - 1].Value.Modbus!, spans[i].Value.Modbus!);
                if (current.Address < previous.Address + Math.Max(1, previous.Words))
                {
                    yield return $"{spans[i - 1].Key} and {spans[i].Key} overlap at 0x{current.Address:X4}";
                }
            }
        }
    }

    private static IEnumerable<string> Identity(MapFile map, MapIndex index)
    {
        if (map.Identify.Model.Count == 0)
        {
            yield return "identify.model is empty";
        }
        foreach (var name in map.Identify.Model.Where(n => index.Register(n) is not { Type: RegisterType.Ascii }))
        {
            yield return $"identify.model: '{name}' is not an ASCII register";
        }
    }

    private static IEnumerable<string> Rules(MapFile map, MapIndex index) =>
        from rule in map.Rules
        from name in new[] { rule.Left, rule.Right }
        where !index.IsNumber(name)
        select $"rule {rule.Left} {Rule.OpToText(rule.Op)} {rule.Right}: '{name}' is not a numeric register";

    private static IEnumerable<string> Monitor(MapFile map, MapIndex index) =>
        map.Monitor.Where(n => !index.Known(n)).Select(n => $"monitor: unknown name '{n}'");

    private static IEnumerable<string> Composites(MapFile map, MapIndex index)
    {
        var sections = map.Sections.Select(s => s.Id).ToHashSet();
        foreach (var (name, composite) in map.Composites)
        {
            foreach (var part in composite.Parts.Where(p => index.Register(p) is null))
            {
                yield return $"composite {name}: unknown register '{part}'";
            }
            if (composite.Section is { } section && !sections.Contains(section))
            {
                yield return $"composite {name}: unknown section '{section}'";
            }
        }
    }

    private static IEnumerable<string> Curve(MapFile map, MapIndex index)
    {
        foreach (var (role, name) in map.Curve?.Roles ?? new())
        {
            if (!index.IsNumber(name))
            {
                yield return $"curve.roles.{DataSpelling.Of(role)}: '{name}' is not a numeric register";
            }
        }
        if (map.Curve?.Preset is { } preset && !index.Known(preset.Name))
        {
            yield return $"curve.preset.name: unknown name '{preset.Name}'";
        }
        foreach (var (stage, name) in map.Curve?.Stages ?? new())
        {
            if (!index.Known(name))
            {
                yield return $"curve.stages.{DataSpelling.Of(stage)}: unknown name '{name}'";
            }
        }
        if (map.Mains?.Lost is { } lost && !index.Known(lost))
        {
            yield return $"mains.lost: unknown name '{lost}'";
        }
    }

    private static IEnumerable<string> Imports(MapFile map, MapIndex index)
    {
        foreach (var (format, import) in map.Imports)
        {
            var at = $"imports.{format}";
            if (format != SbpFile.Format)
            {
                yield return $"{at}: unknown format, known: {SbpFile.Format}";
                continue;
            }
            foreach (var (code, series) in import.Series)
            {
                if (!map.Models.Keys.Any(m => m.StartsWith(series + "-", StringComparison.OrdinalIgnoreCase)))
                {
                    yield return $"{at}.series.{code}: no model starts with '{series}'";
                }
            }
            foreach (var problem in ImportKeys(at, import, index))
            {
                yield return problem;
            }
        }
    }

    private static IEnumerable<string> ImportKeys(string at, MapImport import, MapIndex index)
    {
        foreach (var (key, target) in import.Keys)
        {
            if (!index.Known(target.Name))
            {
                yield return $"{at}.keys.{key}: unknown name '{target.Name}'";
                continue;
            }
            var values = index.Field(target.Name)?.Values ?? index.Register(target.Name)?.Values;
            foreach (
                var name in (target.Values?.Values ?? Enumerable.Empty<string>()).Where(v =>
                    values?.ContainsKey(v) == false
                )
            )
            {
                yield return $"{at}.keys.{key}: '{name}' is not a value of {target.Name}";
            }
        }
    }

    private static IEnumerable<string> Battery(MapFile map, MapIndex index)
    {
        foreach (var (role, names) in map.Battery?.Roles ?? new())
        {
            foreach (var name in names.Where(n => !index.IsNumber(n)))
            {
                yield return $"battery.roles.{DataSpelling.Of(role)}: '{name}' is not a numeric register";
            }
        }
        foreach (var (chemistry, settings) in map.Battery?.Fixed ?? new())
        {
            foreach (var problem in settings.SelectMany(s => FixedSetting(s.Key, s.Value, index)))
            {
                yield return $"battery.fixed.{DataSpelling.Of(chemistry)}{problem}";
            }
        }
    }

    // A fixed setting names a parameter and one of the values that parameter has
    private static IEnumerable<string> FixedSetting(string name, string value, MapIndex index)
    {
        if (!index.Known(name))
        {
            yield return $": unknown name '{name}'";
            yield break;
        }
        var values = index.Field(name)?.Values ?? index.Register(name)?.Values;
        if (!Among(value, [.. (values ?? new()).Keys]))
        {
            yield return $".{name}: '{value}' is not one of its values";
        }
    }

    private static IEnumerable<string> Models(MapFile map, MapIndex index)
    {
        if (map.Models.Count == 0)
        {
            yield return "models is empty";
        }
        foreach (var (model, def) in map.Models)
        {
            foreach (var (name, range) in def.Ranges ?? new())
            {
                if (!index.IsNumber(name))
                {
                    yield return $"model {model}: ranges has '{name}', which is not a numeric register";
                }
                if (!IsRange(range))
                {
                    yield return $"model {model}: range of {name} must be [min, max]";
                }
            }
            foreach (var name in (def.Defaults ?? new()).Keys.Where(n => !index.IsNumber(n)))
            {
                yield return $"model {model}: defaults has '{name}', which is not a numeric register";
            }
        }
    }

    private static bool IsRange(double[] range) => range.Length == 2 && range[0] <= range[1];

    // Letter case is not told apart, as PowerShell's -eq does not
    private static bool Among(string word, params string[] list) =>
        list.Contains(word, StringComparer.OrdinalIgnoreCase);

    internal static bool TryHex(string text, out int value)
    {
        value = 0;
        return text.StartsWith("0x", StringComparison.OrdinalIgnoreCase)
            && int.TryParse(text.AsSpan(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out value);
    }
}

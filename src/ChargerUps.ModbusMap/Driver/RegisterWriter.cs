using System.Globalization;
using ChargerUps.ModbusMap.Map;
using ChargerUps.ModbusMap.Schema;
using ChargerUps.Shared.Data;
using ChargerUps.Shared.Device;
using ChargerUps.Shared.Errors;
using ChargerUps.Shared.Rules;
using ChargerUps.Shared.Text;

namespace ChargerUps.ModbusMap.Driver;

/// <summary>
/// One register per write: a plain value, or several fields of one bit register merged into one word.
/// Checking what the device kept is the caller's job.
/// </summary>
internal sealed class RegisterWriter(DeviceMap map, IRegisterLine line, int address, FactorTable factors)
{
    public async Task WriteAsync(
        IReadOnlyDictionary<string, ParameterValue> values,
        CancellationToken cancellationToken
    )
    {
        var items = values.Select(kv => new WriteItem(map.Resolve(kv.Key), kv.Value)).ToList();
        CheckWritable(items);
        CheckOneRegister(items);
        var target = items[0].Ref;
        var word = target.Field is null
            ? PlainWord(items[0])
            : await FieldsWordAsync(items, cancellationToken).ConfigureAwait(false);
        await line.WriteAsync(address, target, word, cancellationToken).ConfigureAwait(false);
    }

    private static void CheckWritable(List<WriteItem> items)
    {
        foreach (var r in items.Select(i => i.Ref))
        {
            var refused =
                r.Parts is not null
                || !r.Reg.IsWritable
                || r.Reg.Protect
                || r.FieldDef is { IsSupported: false } or { Writable: false };
            if (refused)
            {
                throw new ChargerUpsException(new Phrase("write.not-writable", ("name", r.FullName)));
            }
        }
    }

    // These are a caller's mistake, not a user's: the sequential apply never builds such a step
    private static void CheckOneRegister(List<WriteItem> items)
    {
        var names = string.Join(", ", items.Select(i => i.Ref.FullName));
        if (items.Select(i => i.Ref.Register).Distinct(StringComparer.OrdinalIgnoreCase).Count() != 1)
        {
            throw new InvalidOperationException($"One write covers one register: {names}");
        }
        var fields = items.Count(i => i.Ref.Field is not null);
        if (fields > 0 && fields < items.Count)
        {
            throw new InvalidOperationException($"{items[0].Ref.Register} mixes a whole register with its fields");
        }
        if (fields == 0 && items.Count > 1)
        {
            throw new InvalidOperationException($"{items[0].Ref.FullName} is written once, not {items.Count} times");
        }
    }

    // A register of named values takes the name; a number is scaled by its factor
    private ushort PlainWord(WriteItem item)
    {
        var (name, def) = (item.Ref.FullName, item.Ref.Reg);
        if (!def.IsNumber)
        {
            throw new ChargerUpsException(
                new Phrase("write.kind", ("name", name), ("type", DataSpelling.Of(def.Type)))
            );
        }
        if (def.Values is not null)
        {
            var text = item.Value.ToString();
            return def.Values.TryGetValue(text, out var code)
                ? (ushort)code
                : throw new ChargerUpsException(new Phrase("write.not-value", ("name", name), ("value", text)));
        }
        if (!ValueCompare.TryNumber(item.Value, out var number))
        {
            throw new ChargerUpsException(new Phrase("plan.not-number", ("name", name), ("value", item.Value)));
        }
        return MapCodec.ToRaw(number, def, factors.Of(def).Value, name);
    }

    // Fields share their register: read it once, change the bits, write once
    private async Task<ushort> FieldsWordAsync(List<WriteItem> items, CancellationToken cancellationToken)
    {
        var target = items[0].Ref;
        var current = await line.ReadAsync(address, [target], retries: 2, cancellationToken).ConfigureAwait(false);
        int word = current[target.Register][0];
        foreach (var item in items)
        {
            var field = item.Ref.FieldDef ?? throw new InvalidOperationException($"{item.Ref.FullName} is not a field");
            word = (word & ~field.Mask & ushort.MaxValue) | (FieldCode(item, field) << field.Pos);
        }
        return (ushort)word;
    }

    // The name of a value when the field names its values, else the number itself
    private static int FieldCode(WriteItem item, MapField field)
    {
        var text = item.Value.ToString();
        int? code =
            field.Values is not null && field.Values.TryGetValue(text, out var named) ? named
            : int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var number) ? number
            : null;
        if (code is null || code > (1 << field.Len) - 1)
        {
            throw new ChargerUpsException(new Phrase("write.not-value", ("name", item.Ref.FullName), ("value", text)));
        }
        return code.Value;
    }
}

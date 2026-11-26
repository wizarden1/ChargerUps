using ChargerUps.ModbusMap.Map;
using ChargerUps.ModbusMap.Schema;
using ChargerUps.Shared.Catalog;
using ChargerUps.Shared.Device;
using ChargerUps.Shared.Rules;

namespace ChargerUps.ModbusMap.Driver;

/// <summary>The catalog of one model in one language, built from the map: what the driver tells the core about its device.</summary>
internal sealed class CatalogBuilder(
    DeviceMap map,
    string model,
    MapModel modelDef,
    FactorTable factors,
    IReadOnlyDictionary<string, string> labels
)
{
    private MapFile Data => map.Data;

    public DeviceCatalog Build(string driver) =>
        new()
        {
            Driver = driver,
            Family = Data.Family,
            Model = model,
            // Assembled values lead the list: they are what a person looks for first
            Parameters = [.. Composites(), .. Registers().SelectMany(r => Parameters(r.Key, r.Value))],
            Targets = Targets(),
            Sections =
            [
                .. Data.Sections.Select(s => new CatalogSection(
                    s.Id,
                    labels.GetValueOrDefault($"section:{s.Id}") ?? s.Label
                )),
            ],
            Groups = [.. Registers().Where(r => r.Value.Type == RegisterType.Bits).Select(r => Group(r.Key, r.Value))],
            Rules =
            [
                .. Data
                    .Rules.Where(r => Shown(r.Left) && Shown(r.Right))
                    .Select(r => new Rule(r.Left, r.Op, r.Right, r.Source)),
            ],
            Monitor = [.. Data.Monitor.Where(Shown)],
            Curve = Data.Curve is { } curve
                ? new CurveInfo(curve.Roles, curve.Preset?.Name, curve.Preset?.Programmable) { Stages = curve.Stages }
                : null,
            MainsLost = Data.Mains?.Lost,
            Battery = Data.Battery is { } battery ? Battery(battery) : null,
        };

    private IEnumerable<Parameter> Composites() =>
        Data.Composites.Select(c => new Parameter
        {
            Name = c.Key,
            Label = Label(c.Key, c.Value.Label),
            Group = c.Key,
            Kind = ParameterKind.Text,
            Protected = true,
            Section = c.Value.Section,
            Role = ParameterRole.Info,
        });

    // By address, without the registers that only carry parts of a composite or that the device has none of
    private IEnumerable<KeyValuePair<string, MapRegister>> Registers()
    {
        var parts = Data.Composites.Values.SelectMany(c => c.Parts).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return Data
            .Registers.Where(r => !parts.Contains(r.Key) && factors.Supports(r.Value))
            .OrderBy(r => r.Value.SortKey);
    }

    // A register or one of its fields, as the monitor and the rules name them
    private bool Shown(string name) =>
        !Data.Registers.TryGetValue(name.Split('.')[0], out var def) || factors.Supports(def);

    private IEnumerable<Parameter> Parameters(string name, MapRegister def)
    {
        var shared = Shared(name, def);
        if (def.Type == RegisterType.Bits)
        {
            return (def.Fields ?? new())
                .Where(f => f.Value.IsSupported)
                .Select(f => FieldParameter(shared, def, f.Key, f.Value));
        }
        if (!def.IsNumber)
        {
            // ascii, bytes, scaling: shown as text, never written
            return [shared with { Protected = true }];
        }
        return [def.Values is null ? NumberParameter(shared, def) : EnumParameter(shared, def)];
    }

    // What every parameter of a register shares; each kind adds its own
    private Parameter Shared(string name, MapRegister def)
    {
        var shared = new Parameter
        {
            Name = name,
            Kind = ParameterKind.Text,
            Label = Label(name, def.Label),
            Group = name,
            Section = def.Section,
            Protected = def.Protect,
            Description = Desc(name, def.Desc),
        };
        return def.Role is { } role ? shared with { Role = role } : shared;
    }

    private Parameter FieldParameter(Parameter shared, MapRegister def, string fieldName, MapField field)
    {
        var id = $"{shared.Name}.{fieldName}";
        var parameter = shared with
        {
            Name = id,
            Label = Label(id, field.Label),
            Kind = field.Values is null ? ParameterKind.Flag : ParameterKind.Enum,
            Values = field.Values is null ? [] : [.. field.Values.Keys],
            Writable = def.IsWritable && field.Writable != false,
            Default = field.Default is { } code ? MapCodec.ValueName(field.Values, code) : null,
            Description = Desc(id, field.Desc) ?? shared.Description,
        };
        return field.Role is { } role ? parameter with { Role = role } : parameter;
    }

    private static Parameter EnumParameter(Parameter shared, MapRegister def) =>
        shared with
        {
            Kind = ParameterKind.Enum,
            Writable = def.IsWritable,
            Values = [.. def.Values!.Keys],
            Default = def.Default is { } code ? MapCodec.ValueName(def.Values, (int)code) : null,
        };

    // Range and factory value are the model's when it has its own, else the register's
    private Parameter NumberParameter(Parameter shared, MapRegister def)
    {
        var range = modelDef.Ranges?.GetValueOrDefault(shared.Name) ?? def.Range;
        var factory = modelDef.Defaults?.TryGetValue(shared.Name, out var own) == true ? own : def.Default;
        return shared with
        {
            Kind = ParameterKind.Number,
            Unit = def.Unit,
            Aliases = def.Aliases ?? [],
            Writable = def.IsWritable && !def.Protect,
            Min = range?[0],
            Max = range?[1],
            Step = factors.Of(def).Value,
            Default = factory is { } number ? (ParameterValue)number : null,
        };
    }

    private CatalogGroup Group(string name, MapRegister def) =>
        new(name, labels.GetValueOrDefault(name) ?? def.Label, def.Section);

    // The model itself, and all models of its voltage class when there are several
    private List<ProfileTarget> Targets()
    {
        var targets = new List<ProfileTarget> { new([model]) };
        if (modelDef.VoltageClass is { } voltageClass)
        {
            var sameClass = Data
                .Models.Where(m => m.Value.VoltageClass == voltageClass)
                .Select(m => m.Key)
                .Order(StringComparer.Ordinal)
                .ToList();
            if (sameClass.Count > 1)
            {
                targets.Add(new ProfileTarget(sameClass));
            }
        }
        return targets;
    }

    private BatteryInfo Battery(MapBattery battery) =>
        new(
            battery.Roles.ToDictionary(r => r.Key, r => (IReadOnlyList<string>)r.Value),
            battery.Fixed.ToDictionary(f => f.Key, f => (IReadOnlyDictionary<string, string>)f.Value),
            [
                .. battery.Notes.Select(n => new BatteryNote(
                    n.Id,
                    n.Class,
                    labels.GetValueOrDefault($"note:{n.Id}") ?? n.Text
                )),
            ]
        );

    // The language file wins, then the English label of the map; with neither, Parameter falls back to the id
    private string Label(string id, string? mapLabel) => labels.GetValueOrDefault(id) ?? mapLabel ?? "";

    // Descriptions translate like labels, under desc:<id>
    private string? Desc(string id, string? mapDesc) => labels.GetValueOrDefault($"desc:{id}") ?? mapDesc;
}

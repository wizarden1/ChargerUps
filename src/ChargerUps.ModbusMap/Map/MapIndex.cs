using ChargerUps.ModbusMap.Schema;

namespace ChargerUps.ModbusMap.Map;

/// <summary>Names of a map looked up without throwing, for checking a map that may be wrong: a register by name or alias, a field, a composite.</summary>
internal sealed class MapIndex
{
    private readonly MapFile _map;
    private readonly Dictionary<string, (string Name, MapRegister Def)> _registers = new(
        StringComparer.OrdinalIgnoreCase
    );
    private readonly List<string> _aliasProblems = [];

    public MapIndex(MapFile map)
    {
        _map = map;
        foreach (var (name, def) in map.Registers)
        {
            _registers[name] = (name, def);
        }
        foreach (var (name, def) in map.Registers)
        {
            foreach (var alias in def.Aliases ?? [])
            {
                if (!_registers.TryAdd(alias, (name, def)))
                {
                    _aliasProblems.Add($"{name}: alias '{alias}' is already taken by {_registers[alias].Name}");
                }
            }
        }
    }

    public IReadOnlyList<string> AliasProblems => _aliasProblems;

    public MapRegister? Register(string name) => _registers.TryGetValue(name, out var found) ? found.Def : null;

    public bool IsNumber(string name) => Register(name) is { IsNumber: true };

    /// <summary>The field behind REGISTER.FIELD, or null.</summary>
    public MapField? Field(string name)
    {
        var dot = name.IndexOf('.');
        if (dot <= 0 || Register(name[..dot])?.Fields is not { } fields)
        {
            return null;
        }
        return fields
            .FirstOrDefault(f => string.Equals(f.Key, name[(dot + 1)..], StringComparison.OrdinalIgnoreCase))
            .Value;
    }

    /// <summary>A register, one field of a register, or a composite.</summary>
    public bool Known(string name) =>
        _map.Composites.ContainsKey(name) || Register(name) is not null || Field(name) is not null;
}

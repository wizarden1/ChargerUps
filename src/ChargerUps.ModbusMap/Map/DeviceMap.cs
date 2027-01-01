using System.Globalization;
using System.Text.Json;
using ChargerUps.ModbusMap.Schema;
using ChargerUps.Shared.Data;
using ChargerUps.Shared.Errors;
using ChargerUps.Shared.Text;

namespace ChargerUps.ModbusMap.Map;

/// <summary>A loaded map: name resolution, labels and languages, bus addresses. The one place a map file is read.</summary>
public sealed class DeviceMap
{
    private readonly Dictionary<string, string> _registerByName = new(StringComparer.OrdinalIgnoreCase);

    private DeviceMap(string path, MapFile data)
    {
        Path = path;
        Data = data;
        foreach (var (name, def) in data.Registers)
        {
            _registerByName[name] = name;
            foreach (var alias in def.Aliases ?? [])
            {
                _registerByName.TryAdd(alias, name);
            }
        }
    }

    public string Path { get; }
    public MapFile Data { get; }
    public string Name => System.IO.Path.GetFileName(Path).Replace(".map.json", "", StringComparison.OrdinalIgnoreCase);

    /// <summary>The buses it describes, never none; the first is taken when nobody says which.</summary>
    public IReadOnlyList<MapBus> Buses => Data.Transport.Buses;

    public static string MapsDir => DataPaths.Get("maps");

    /// <summary>A map name in maps\ (e.g. drs) or a path to *.map.json.</summary>
    public static string ResolvePath(string map)
    {
        if (File.Exists(map))
        {
            return System.IO.Path.GetFullPath(map);
        }

        var path = System.IO.Path.Combine(MapsDir, map + ".map.json");
        if (File.Exists(path))
        {
            return path;
        }

        throw new ChargerUpsException(new Phrase("map.not-found", ("map", map), ("dir", MapsDir)));
    }

    /// <summary>A map that loads is a map the driver can work by: a wrong word or a name that points nowhere stops it here.</summary>
    public static DeviceMap Load(string map)
    {
        var path = ResolvePath(map);
        var data = DataFile.Load(path, "file.map", text =>
            JsonSerializer.Deserialize<MapFile>(text, MapFile.JsonOptions)
        ) ?? throw new ChargerUpsException(new Phrase("map.empty", ("path", path)));
        var problems = MapCheck.Problems(data);
        if (problems.Count > 0)
        {
            // Each problem is a map author's note on a JSON path, in the map's own English
            throw new ChargerUpsException(
                new Phrase("map.problems", ("path", path), ("problems", string.Join(Environment.NewLine, problems)))
            );
        }

        return new DeviceMap(path, data);
    }

    public static IEnumerable<MapInfo> List() =>
        Directory
            .EnumerateFiles(MapsDir, "*.map.json")
            .Order()
            .Select(p =>
            {
                var m = Load(p);
                return new MapInfo(m.Name, m.Data.Family, m.Buses, [.. m.Data.Models.Keys], m.Languages(), p);
            });

    public MapRef Resolve(string name)
    {
        if (Data.Composites.TryGetValue(name, out var composite))
        {
            return new MapRef(name, null, null, null, [.. composite.Parts.Select(Resolve)]);
        }

        var dot = name.IndexOf('.');
        var regName = dot < 0 ? name : name[..dot];
        if (!_registerByName.TryGetValue(regName, out var canonical))
        {
            throw new ChargerUpsException(new Phrase("map.unknown-register", ("name", regName)));
        }

        var def = Data.Registers[canonical];
        if (dot < 0)
        {
            return new MapRef(canonical, null, def, null, null);
        }

        var fieldName = name[(dot + 1)..];
        var field = def.Fields?.FirstOrDefault(f =>
            string.Equals(f.Key, fieldName, StringComparison.OrdinalIgnoreCase)
        );
        if (field?.Value is null)
        {
            throw new ChargerUpsException(
                new Phrase("map.unknown-field", ("register", canonical), ("field", fieldName))
            );
        }

        return new MapRef(canonical, field.Value.Key, def, field.Value.Value, null);
    }

    /// <summary>Addresses the map allows, the factory default first: an unconfigured device answers there.</summary>
    public IReadOnlyList<int> SlaveIds(MapBus? bus = null)
    {
        var sid = AddressesOn(bus);
        var first = Convert.ToInt32(sid.Range[0], 16);
        var last = Convert.ToInt32(sid.Range[1], 16);
        var dflt = sid.Default is null ? first : Convert.ToInt32(sid.Default, 16);
        return [dflt, .. Enumerable.Range(first, last - first + 1).Where(id => id != dflt)];
    }

    public IEnumerable<MapAddressInfo> Addresses(string? language = null, MapBus? bus = null)
    {
        var labels = LoadLabels(ResolveLanguage(language, out _));
        var hints = AddressesOn(bus).Hints;
        var ids = SlaveIds(bus);
        foreach (var id in ids)
        {
            var address = FormatAddress(id);
            var hint = labels.GetValueOrDefault($"address:{address}") ?? hints?.GetValueOrDefault(address);
            yield return new MapAddressInfo(id, address, hint, id == ids[0]);
        }
    }

    /// <summary>How the device is given its address, in the language asked when the map has it.</summary>
    public string? AddressSetting(string? language = null, MapBus? bus = null) =>
        LoadLabels(ResolveLanguage(language, out _)).GetValueOrDefault("address:set") ?? AddressesOn(bus).Set;

    private MapSlaveIds AddressesOn(MapBus? bus) => Data.Transport.AddressesOn(bus ?? Buses[0]);

    public static string FormatAddress(int slaveId) => $"0x{slaveId:X2}";

    // drs.map.json -> drs.labels.<lang>.json next to it; English lives in the map itself
    private string LabelPath(string language) =>
        System.IO.Path.Combine(System.IO.Path.GetDirectoryName(Path)!, $"{Name}.labels.{language}.json");

    public IReadOnlyList<string> Languages()
    {
        var prefix = $"{Name}.labels.";
        var found = Directory
            .EnumerateFiles(System.IO.Path.GetDirectoryName(Path)!, $"{prefix}*.json")
            .Select(f => System.IO.Path.GetFileName(f)[prefix.Length..^".json".Length])
            .Order();
        return ["en", .. found];
    }

    /// <summary>The asked language when the map has it; otherwise English, with fellBack set. Empty: regional settings, then English.</summary>
    public string ResolveLanguage(string? language, out bool fellBack)
    {
        fellBack = false;
        var available = Languages();
        if (!string.IsNullOrEmpty(language))
        {
            if (available.Contains(language))
            {
                return language;
            }

            fellBack = true;
            return "en";
        }
        foreach (
            var candidate in new[]
            {
                CultureInfo.CurrentCulture.TwoLetterISOLanguageName,
                CultureInfo.CurrentUICulture.TwoLetterISOLanguageName,
            }
        )
        {
            if (available.Contains(candidate))
            {
                return candidate;
            }
        }

        return "en";
    }

    public IReadOnlyDictionary<string, string> LoadLabels(string language)
    {
        if (language == "en")
        {
            return new Dictionary<string, string>();
        }

        var path = LabelPath(language);
        return DataFile.Load(path, "file.labels", text => JsonSerializer.Deserialize<Dictionary<string, string>>(text))
            ?? new Dictionary<string, string>();
    }
}

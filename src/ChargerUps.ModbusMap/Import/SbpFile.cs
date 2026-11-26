using System.Globalization;
using ChargerUps.ModbusMap.Map;
using ChargerUps.ModbusMap.Schema;
using ChargerUps.Shared.Device;
using ChargerUps.Shared.Errors;
using ChargerUps.Shared.Text;

namespace ChargerUps.ModbusMap.Import;

/// <summary>
/// Settings files of MEAN WELL's SBP-001 programmer software: lines of "Key=,value,". The file's syntax and its
/// series and model lines are known here; which key is which parameter comes from the map's imports block.
/// </summary>
internal static class SbpFile
{
    public const string Format = "sbp001";
    private const string Pattern = "*.csv";

    public static IReadOnlyList<ImportKind> Kinds(MapFile map) =>
        map.Imports.TryGetValue(Format, out var import) ? [new ImportKind(import.Desc ?? Format, Pattern)] : [];

    public static ImportedProfile Read(DeviceMap map, string path)
    {
        var file = Path.GetFileName(path);
        if (!map.Data.Imports.TryGetValue(Format, out var import))
        {
            throw new ChargerUpsException(new Phrase("import.not-supported", ("file", file)));
        }
        var lines = Lines(path, file);
        if (lines.GetValueOrDefault("Software Name") != "SBP-001")
        {
            throw new ChargerUpsException(new Phrase("import.not-sbp", ("file", file)));
        }
        var model = Model(map.Data, import, lines, file);
        var index = new MapIndex(map.Data);
        var changes = new List<KeyValuePair<string, ParameterValue>>();
        var notes = new List<Phrase>();
        foreach (var (key, target) in import.Keys)
        {
            if (!lines.TryGetValue(key, out var text))
            {
                continue;
            }
            if (Value(target, text) is not { } value)
            {
                notes.Add(new Phrase("import.unknown-value", ("key", key), ("value", text)));
            }
            else if (!Writable(index, target.Name))
            {
                notes.Add(new Phrase("import.not-writable", ("name", target.Name), ("value", value)));
            }
            else
            {
                changes.Add(new(target.Name, value));
            }
        }
        return new ImportedProfile(Path.GetFileNameWithoutExtension(path), [model], changes, notes);
    }

    private static Dictionary<string, string> Lines(string path, string file)
    {
        string[] text;
        try
        {
            text = File.ReadAllLines(path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new ChargerUpsException(new Phrase("import.cannot-read", ("file", file), ("detail", e.Message)), e);
        }
        var lines = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var line in text)
        {
            var parts = line.Split(',');
            if (parts.Length >= 2 && parts[0].EndsWith('='))
            {
                lines[parts[0][..^1].Trim()] = parts[1].Trim();
            }
        }
        return lines;
    }

    // The file names a model by two codes: the series and the output voltage
    private static string Model(MapFile map, MapImport import, Dictionary<string, string> lines, string file)
    {
        var series = lines.GetValueOrDefault("Series") ?? "";
        var volts = lines.GetValueOrDefault("Model") ?? "";
        if (
            import.Series.TryGetValue(series, out var name)
            && import.Voltages.TryGetValue(volts, out var voltage)
            && map.Models.ContainsKey($"{name}-{voltage}")
        )
        {
            return $"{name}-{voltage}";
        }
        throw new ChargerUpsException(
            new Phrase("import.unknown-model", ("file", file), ("series", series), ("model", volts))
        );
    }

    // A key with a value table gives the map's value name; any other is a number written with a dot
    private static ParameterValue? Value(MapImportKey key, string text)
    {
        if (key.Values is { } table)
        {
            var hit = table.FirstOrDefault(p => string.Equals(p.Key, text, StringComparison.OrdinalIgnoreCase));
            return hit.Value is { } name ? new ParameterValue.Text(name) : null;
        }
        return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var number)
            ? new ParameterValue.Number(number)
            : null;
    }

    // A DIP switch or another read-only field is set on the unit itself, not over the line
    private static bool Writable(MapIndex index, string name)
    {
        var dot = name.IndexOf('.');
        var register = index.Register(dot > 0 ? name[..dot] : name);
        return register is { IsWritable: true } && (dot <= 0 || index.Field(name) is { Writable: not false });
    }
}

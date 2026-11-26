using ChargerUps.Gui.ViewModels.Shell;
using ChargerUps.Shared.Catalog;
using ChargerUps.Shared.Text;

namespace ChargerUps.Gui.ViewModels.Curve;

/// <summary>
/// What the device has and what the profile would make it, per curve role (the map says which parameter is
/// which point), so the window draws any CC → CV → float charger without knowing the model. New is null when the profile has no numbers.
/// </summary>
public sealed record CurveSnapshot(
    IReadOnlyDictionary<ChargerRole, double?> Device,
    IReadOnlyDictionary<ChargerRole, double?>? New,
    string? Preset,
    string? Programmable
)
{
    public static IReadOnlyList<string> Stages => [Lang.T("stage.cc"), Lang.T("stage.cv"), Lang.T("stage.float")];
    public static readonly IReadOnlyList<ChargerRole> StageTimeouts =
    [
        ChargerRole.CcTimeout,
        ChargerRole.CvTimeout,
        ChargerRole.FloatTimeout,
    ];

    // A schematic, not a measurement: x runs over the three stages, one unit each
    private const int CurvePoints = 12;
    private const double StartShare = 0.92;
    private const double Decay = 3.0;
    private const double FloatStart = 2.1;

    public static CurveSnapshot From(CurveInfo curve, IEnumerable<CurveInput> rows)
    {
        var byName = rows.ToDictionary(r => r.Name, StringComparer.OrdinalIgnoreCase);
        var device = new Dictionary<ChargerRole, double?>();
        var edited = new Dictionary<ChargerRole, double?>();
        var changed = false;
        foreach (var (role, name) in curve.Roles)
        {
            if (!byName.TryGetValue(name, out var row))
            {
                continue;
            }

            var d = UiText.ParseNumber(row.Value);
            device[role] = d;
            edited[role] = d;
            if (row.Picked && UiText.ParseNumber(row.Proposed) is { } v && v != d)
            {
                edited[role] = v;
                changed = true;
            }
        }
        string? preset = null;
        if (curve.Preset is { } presetName && byName.TryGetValue(presetName, out var p))
        {
            preset = p.Picked && !string.IsNullOrEmpty(p.Proposed) ? p.Proposed : p.Value;
        }

        return new CurveSnapshot(device, changed ? edited : null, preset, curve.Programmable);
    }

    public bool Has(ChargerRole role) => Device.ContainsKey(role);

    /// <summary>A built-in curve is selected: the device charges by it, whatever the numbers say.</summary>
    public bool PresetOverrides => Preset is not null && Programmable is not null && Preset != Programmable;

    public IEnumerable<CurveShape> Shapes()
    {
        yield return Shape(Device);
        if (New is not null)
        {
            yield return Shape(New);
        }
    }

    public static CurveShape Shape(IReadOnlyDictionary<ChargerRole, double?> values)
    {
        List<CurvePoint> volts =
            values.GetValueOrDefault(ChargerRole.BoostVoltage) is { } cv
            && values.GetValueOrDefault(ChargerRole.FloatVoltage) is { } fv
                ? VoltageLine(cv, fv)
                : [];
        List<CurvePoint> amps =
            values.GetValueOrDefault(ChargerRole.ChargeCurrent) is { } charge
            && values.GetValueOrDefault(ChargerRole.TaperCurrent) is { } taper
                ? CurrentLine(charge, taper)
                : [];
        return new CurveShape(volts, amps);
    }

    // CC: the voltage rises from a little below both levels and flattens into CV; float follows just after CV ends
    private static List<CurvePoint> VoltageLine(double cv, double fv)
    {
        var start = Math.Min(cv, fv) * StartShare;
        var line = new List<CurvePoint>();
        for (var i = 0; i <= CurvePoints; i++)
        {
            var x = (double)i / CurvePoints;
            line.Add(new CurvePoint(x, start + (cv - start) * (1 - (1 - x) * (1 - x))));
        }
        line.Add(new CurvePoint(2.0, cv));
        line.Add(new CurvePoint(FloatStart, fv));
        line.Add(new CurvePoint(3.0, fv));
        return line;
    }

    // Full current through CC; in CV it decays until it reaches the end-of-charge current, then float takes none
    private static List<CurvePoint> CurrentLine(double charge, double taper)
    {
        var line = new List<CurvePoint> { new(0, charge), new(1, charge) };
        for (var i = 1; i <= CurvePoints; i++)
        {
            var t = (double)i / CurvePoints;
            var share = (Math.Exp(-Decay * t) - Math.Exp(-Decay)) / (1 - Math.Exp(-Decay));
            line.Add(new CurvePoint(1 + t, taper + (charge - taper) * share));
        }
        line.Add(new CurvePoint(FloatStart, 0));
        line.Add(new CurvePoint(3.0, 0));
        return line;
    }

    /// <summary>Device and edited value of one role, for placing a label clear of both lines.</summary>
    public (double Min, double Max)? Span(ChargerRole role)
    {
        var all = new[] { Device, New }
            .Where(s => s is not null)
            .Select(s => s!.GetValueOrDefault(role))
            .OfType<double>()
            .ToList();
        return all.Count == 0 ? null : (all.Min(), all.Max());
    }

    public static string Number(double? value) => value is { } v ? UiText.Number(v, "0.##") : "?";

    /// <summary>"57.6 V", or "57.6 → 54 V" when an edit changes it.</summary>
    public string Pair(ChargerRole role, string unit)
    {
        var d = Device.GetValueOrDefault(role);
        var text = Number(d);
        if (New?.GetValueOrDefault(role) is { } n && n != d)
        {
            text += " → " + Number(n);
        }

        return $"{text} {unit}";
    }
}

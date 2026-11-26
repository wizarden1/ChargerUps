using System.Diagnostics;
using ChargerUps.Battery.Plan;
using ChargerUps.Shared.Catalog;
using ChargerUps.Shared.Data;
using ChargerUps.Shared.Device;
using ChargerUps.Shared.Errors;
using ChargerUps.Shared.Rules;
using ChargerUps.Shared.Text;

namespace ChargerUps.Battery.Setting;

/// <summary>
/// Battery plan -> parameters of one charger, using only its catalog: roles say which parameter is which target,
/// ranges and rules come from the model. Nothing is read from or written to a device.
/// </summary>
public static class BatteryMapper
{
    public static BatterySetting ToDeviceSetting(DeviceCatalog catalog, BatteryPlan plan)
    {
        var roles = RoleMap(catalog);
        var rows = plan.Items.SelectMany(item => RowsFor(catalog, roles, item)).ToList();
        rows = RejectRuleBreakers(catalog, rows);
        rows.AddRange(FixedRows(catalog, plan.Class));
        IReadOnlyList<BatteryNote> notes = catalog.Battery is { } battery
            ? [.. battery.Notes.Where(n => n.Class is null || n.Class == plan.Class)]
            : [];
        var blocking = rows.Any(r => r.Status is SettingStatus.Rejected or SettingStatus.Missing);
        var values = rows.Where(r =>
                (r.Status is SettingStatus.Ok or SettingStatus.Clamped or SettingStatus.Fixed) && r.Name is not null
            )
            .Select(r => new KeyValuePair<string, ParameterValue>(r.Name!, r.Value!))
            .ToList();
        return new BatterySetting(plan, rows, !blocking && plan.Errors.Count == 0, values, notes);
    }

    /// <summary>Only the name -> value set, ready for an export; throws when something blocks it.</summary>
    public static IReadOnlyList<KeyValuePair<string, ParameterValue>> ToValues(DeviceCatalog catalog, BatteryPlan plan)
    {
        var s = ToDeviceSetting(catalog, plan);
        if (s.CanApply)
        {
            return s.Values;
        }
        // The rows' statuses are the data files' words, as the plan's own lists show them
        var why = plan
            .Errors.Select(e => e.Message.ToString())
            .Concat(
                s.Rows.Where(r => r.Status is SettingStatus.Rejected or SettingStatus.Missing)
                    .Select(r =>
                        $"{r.Name}: {DataSpelling.Of(r.Status)}"
                        + (r.Reason is { } reason ? $" ({Text(reason)} {r.Limit})" : "")
                    )
            );
        throw new ChargerUpsException(new Phrase("battery.cannot-apply", ("why", string.Join("\n", why))));
    }

    /// <summary>Rounds to the device step in the direction that keeps the battery safe.</summary>
    public static double RoundToStep(double value, double? step, SafeDirection safe)
    {
        if (step is not double s || s == 0)
        {
            return value;
        }
        var q = value / s;
        var n = safe switch
        {
            SafeDirection.Down => Math.Floor(q + 1e-9),
            SafeDirection.Up => Math.Ceiling(q - 1e-9),
            _ => Math.Round(q),
        };
        return Math.Round(n * s, 6);
    }

    // One row per parameter the role points at; a role this charger lacks gives one Unsupported row
    private static IEnumerable<SettingRow> RowsFor(
        DeviceCatalog catalog,
        Dictionary<ChargerRole, List<string>> roles,
        PlanItem item
    )
    {
        if (!roles.TryGetValue(item.Role, out var names))
        {
            return
            [
                new SettingRow(
                    item.Role,
                    null,
                    null,
                    item.Value is { } unsupported ? unsupported : null,
                    null,
                    item.Unit,
                    SettingStatus.Unsupported,
                    null,
                    null
                ),
            ];
        }
        return names.Select(name => Row(catalog, item, name));
    }

    private static SettingRow Row(DeviceCatalog catalog, PlanItem item, string name)
    {
        var p = catalog.Find(name)
            ?? throw new InvalidDataException(
                $"Catalog role {DataSpelling.Of(item.Role)} points at unknown parameter '{name}'"
            );
        if (item.Value is not { } wanted)
        {
            return new SettingRow(item.Role, name, p.Label, null, null, item.Unit, SettingStatus.Missing, null, null);
        }
        var fit = Fit(p, wanted, item.Safe);
        var written = fit.Status == SettingStatus.Rejected ? null : (ParameterValue?)fit.Value;
        return new SettingRow(item.Role, name, p.Label, wanted, written, item.Unit, fit.Status, fit.Reason, fit.Limit);
    }

    // A value past the range moves to the range end when that side is safe for the battery, else it is refused
    private static (double Value, SettingStatus Status, SettingReason? Reason, ParameterValue? Limit) Fit(
        Parameter p,
        double wanted,
        SafeDirection safe
    )
    {
        var value = RoundToStep(wanted, p.Step, safe);
        if (p.Max is { } max && value > max)
        {
            var clamp = safe is SafeDirection.Down or SafeDirection.Either;
            return (
                clamp ? max : value,
                clamp ? SettingStatus.Clamped : SettingStatus.Rejected,
                SettingReason.RangeMax,
                max
            );
        }
        if (p.Min is { } min && value < min)
        {
            var clamp = safe is SafeDirection.Up or SafeDirection.Either;
            return (
                clamp ? min : value,
                clamp ? SettingStatus.Clamped : SettingStatus.Rejected,
                SettingReason.RangeMin,
                min
            );
        }
        // Doubles of short decimals on both sides: a gap below the sixth digit RoundToStep keeps is not a step
        var moved = Math.Abs(value - wanted) > 1e-6;
        return (value, SettingStatus.Ok, moved ? SettingReason.Step : null, null);
    }

    // Cross-parameter rules of the model, checked on what would actually be written
    private static List<SettingRow> RejectRuleBreakers(DeviceCatalog catalog, List<SettingRow> rows)
    {
        var final = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        foreach (var row in rows)
        {
            if (row.Name is not null && row.Value is ParameterValue.Number number)
            {
                final[row.Name] = number.Value;
            }
        }
        var broken = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var violation in RuleSet.Check(catalog.Rules, final))
        {
            broken[violation.Rule.Left] = violation.Rule.ToString();
        }
        return
        [
            .. rows.Select(r =>
                r.Name is not null && broken.TryGetValue(r.Name, out var rule)
                    ? r with
                    {
                        Status = SettingStatus.Rejected,
                        Reason = SettingReason.Rule,
                        Limit = rule,
                        Value = null,
                    }
                    : r
            ),
        ];
    }

    // Settings a chemistry class needs regardless of the numbers, as the map defines them
    private static IEnumerable<SettingRow> FixedRows(DeviceCatalog catalog, ChemistryClass chemistry)
    {
        var settings = catalog.Battery?.Fixed.GetValueOrDefault(chemistry) ?? new Dictionary<string, string>();
        foreach (var (name, value) in settings)
        {
            var p = catalog.Find(name)
                ?? throw new InvalidDataException(
                    $"Catalog fixed setting for {DataSpelling.Of(chemistry)} points at unknown parameter '{name}'"
                );
            yield return new SettingRow(null, name, p.Label, value, value, null, SettingStatus.Fixed, null, null);
        }
    }

    private static string Text(SettingReason reason) =>
        reason switch
        {
            SettingReason.RangeMax => "range-max",
            SettingReason.RangeMin => "range-min",
            SettingReason.Step => "step",
            SettingReason.Rule => "rule",
            _ => throw new UnreachableException(),
        };

    // Which parameters take which target: the curve block and the battery block of the catalog together
    private static Dictionary<ChargerRole, List<string>> RoleMap(DeviceCatalog catalog)
    {
        var curve = (catalog.Curve?.Roles ?? new Dictionary<ChargerRole, string>()).Select(r => (r.Key, Name: r.Value));
        var battery = (catalog.Battery?.Roles ?? new Dictionary<ChargerRole, IReadOnlyList<string>>()).SelectMany(r =>
            r.Value.Select(n => (r.Key, Name: n))
        );
        var map = new Dictionary<ChargerRole, List<string>>();
        foreach (var (role, name) in curve.Concat(battery))
        {
            if (!map.TryGetValue(role, out var names))
            {
                names = [];
                map[role] = names;
            }
            if (!names.Contains(name))
            {
                names.Add(name);
            }
        }
        return map;
    }
}

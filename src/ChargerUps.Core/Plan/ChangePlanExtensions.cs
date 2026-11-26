using ChargerUps.Shared.Catalog;
using ChargerUps.Shared.Data;
using ChargerUps.Shared.Device;
using ChargerUps.Shared.Rules;
using ChargerUps.Shared.Text;

namespace ChargerUps.Core.Plan;

public static class ChangePlanExtensions
{
    /// <summary>
    /// Hard errors (unknown name, read-only, not a number) always stop. Map ranges and rules are the tool's own
    /// knowledge and may be wrong: with force they become Problems instead of stopping.
    /// </summary>
    public static async Task<ChangePlan> PlanAsync(
        this IDevice device,
        IEnumerable<KeyValuePair<string, ParameterValue>> changes,
        bool force = false,
        CancellationToken cancellationToken = default
    )
    {
        var catalog = device.Describe();
        var picked = Pick(device.Model, catalog, changes);
        var current = await CurrentAsync(device, catalog, picked, cancellationToken).ConfigureAwait(false);
        var rows = picked.Select(p => Row(p, current)).ToList();
        List<Problem> problems =
        [
            .. picked.Where(p => p.Problem is not null).Select(p => new Problem([p.Param.Name], p.Problem!)),
            .. RuleProblems(catalog, rows, current),
            .. PresetProblems(catalog, rows, current),
        ];
        if (problems.Count > 0 && !force)
        {
            throw new PlanException([.. problems.Select(p => p.Message)]);
        }
        return new ChangePlan(device.Model, rows, problems);
    }

    /// <summary>
    /// Hands every change to the driver in one call: order, packing and timing are its business. The result comes
    /// from reading the device afterwards, not from what the driver says about its steps.
    /// </summary>
    public static async Task<WriteReport> ApplyAsync(
        this IDevice device,
        ChangePlan plan,
        bool force = false,
        IProgress<ApplyProgress>? progress = null,
        CancellationToken cancellationToken = default
    )
    {
        var changes = plan.Changes.ToDictionary(r => r.Name, r => r.Desired, StringComparer.OrdinalIgnoreCase);
        var said = new Dictionary<string, ApplyResult>(StringComparer.OrdinalIgnoreCase);
        var back = new Dictionary<string, ParameterValue>(StringComparer.OrdinalIgnoreCase);
        if (changes.Count > 0)
        {
            progress?.Report(new ApplyProgress([.. changes.Keys], ApplyStatus.Waiting));
            foreach (
                var r in await device.ApplyAsync(changes, force, progress, cancellationToken).ConfigureAwait(false)
            )
            {
                said[r.Name] = r;
            }
            foreach (var v in await device.ReadAsync([.. changes.Keys], cancellationToken).ConfigureAwait(false))
            {
                back[v.Name] = v.Value;
            }
        }
        var rows = new List<WriteRow>();
        foreach (var row in plan.Rows)
        {
            var (status, message) = row.Changed
                ? Outcome(row, said.GetValueOrDefault(row.Name), back.GetValueOrDefault(row.Name), progress)
                : (WriteStatus.Unchanged, null);
            rows.Add(new WriteRow(row.Name, row.Label, row.Current, row.Desired, row.Unit, status, message));
        }
        return new WriteReport(rows, Warnings(plan, rows, changes.Count > 0));
    }

    public static async Task<WriteReport> SetValueAsync(
        this IDevice device,
        string name,
        ParameterValue value,
        bool force = false,
        CancellationToken cancellationToken = default
    )
    {
        var plan = await device
            .PlanAsync([new KeyValuePair<string, ParameterValue>(name, value)], force, cancellationToken)
            .ConfigureAwait(false);
        return await device.ApplyAsync(plan, force, null, cancellationToken).ConfigureAwait(false);
    }

    // Hard errors are collected and thrown together; a range miss keeps its value and carries a problem
    private static List<PickedValue> Pick(
        string model,
        DeviceCatalog catalog,
        IEnumerable<KeyValuePair<string, ParameterValue>> changes
    )
    {
        var picked = new List<PickedValue>();
        var errors = new List<Phrase>();
        foreach (var (name, value) in changes)
        {
            if (catalog.Find(name) is not { } param)
            {
                errors.Add(new Phrase("plan.unknown", ("name", name)));
                continue;
            }
            var resolved = Resolve(model, param, value);
            if (resolved.Error is not null && !resolved.Soft)
            {
                errors.Add(resolved.Error);
                continue;
            }
            picked.Add(new PickedValue(param, resolved.Value!, resolved.Soft ? resolved.Error : null));
        }
        if (errors.Count > 0)
        {
            throw new PlanException(errors);
        }
        return picked;
    }

    // The picked parameters and every name in a rule, so the rules are checked against the whole device
    private static async Task<Dictionary<string, ParameterValue>> CurrentAsync(
        IDevice device,
        DeviceCatalog catalog,
        List<PickedValue> picked,
        CancellationToken cancellationToken
    )
    {
        var ruled = catalog.Rules.SelectMany(r => new[] { r.Left, r.Right });
        string[] preset = catalog.Curve?.Preset is { } name ? [name] : [];
        var names = picked
            .Select(p => p.Param.Name)
            .Concat(ruled)
            .Concat(preset)
            .Where(n => catalog.Find(n) is not null)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        var values = await device.ReadAsync(names, cancellationToken).ConfigureAwait(false);
        return values.ToDictionary(v => v.Name, v => v.Value, StringComparer.OrdinalIgnoreCase);
    }

    private static PlanRow Row(PickedValue picked, Dictionary<string, ParameterValue> current)
    {
        var p = picked.Param;
        var now = current.GetValueOrDefault(p.Name);
        return new PlanRow(
            p.Name,
            p.Label,
            p.Kind,
            now,
            picked.Desired,
            p.Unit,
            p.Step,
            !ValueCompare.Same(now, picked.Desired, p.Step)
        );
    }

    // The state the device would end in: what it holds now, with every picked number replaced
    private static IEnumerable<Problem> RuleProblems(
        DeviceCatalog catalog,
        List<PlanRow> rows,
        Dictionary<string, ParameterValue> current
    )
    {
        var numeric = rows.Where(r => r.Kind == ParameterKind.Number).ToList();
        if (numeric.Count == 0)
        {
            return [];
        }
        var final = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        foreach (var (name, value) in current)
        {
            if (ValueCompare.TryNumber(value, out var number))
            {
                final[name] = number;
            }
        }
        foreach (var row in numeric)
        {
            if (row.Desired is ParameterValue.Number picked)
            {
                final[row.Name] = picked.Value;
            }
        }
        return RuleSet
            .Check(catalog.Rules, final, [.. numeric.Select(r => r.Name)])
            .Select(v => new Problem(v.Names, v.Message));
    }

    // A built-in curve, kept on the device or picked now, overrides the programmed one: its numbers would be written and not used
    private static IEnumerable<Problem> PresetProblems(
        DeviceCatalog catalog,
        List<PlanRow> rows,
        Dictionary<string, ParameterValue> current
    )
    {
        if (
            catalog.Curve is not { Preset: { } preset, Programmable: { } programmable } curve
            || (rows.FirstOrDefault(r => Is(r.Name, preset))?.Desired ?? current.GetValueOrDefault(preset))
                is not { } final
            || Is(final, programmable)
        )
        {
            return [];
        }
        var names = rows.Where(r => r.Changed && curve.Roles.Values.Any(n => Is(n, r.Name)))
            .Select(r => r.Name)
            .ToList();
        return names.Count == 0
            ? []
            :
            [
                new Problem(
                    names,
                    new Phrase("plan.preset", ("preset", preset), ("value", final), ("names", string.Join(", ", names)))
                ),
            ];
    }

    private static bool Is(object? value, string text) =>
        string.Equals(value?.ToString(), text, StringComparison.OrdinalIgnoreCase);

    // What the device holds decides; the driver's word only explains a value that did not arrive
    private static (WriteStatus Status, Phrase? Message) Outcome(
        PlanRow row,
        ApplyResult? driver,
        ParameterValue? held,
        IProgress<ApplyProgress>? progress
    )
    {
        if (ValueCompare.Same(held, row.Desired, row.Step))
        {
            return (WriteStatus.Written, null);
        }
        if (driver is { Outcome: ApplyOutcome.Error })
        {
            return (WriteStatus.Error, driver.Message);
        }
        if (driver is { Outcome: ApplyOutcome.Written })
        {
            var message = new Phrase("plan.not-held", ("held", held));
            progress?.Report(new ApplyProgress([row.Name], ApplyStatus.Error, message));
            return (WriteStatus.Error, message);
        }
        return (WriteStatus.Skipped, null);
    }

    // Rows of one failure are reported together; a skipped row means the failure stopped the rest
    private static List<Phrase> Warnings(ChangePlan plan, List<WriteRow> rows, bool wrote)
    {
        var warnings = plan.Problems.Select(p => new Phrase("plan.forced", ("problem", p.Message))).ToList();
        var skipped = rows.Any(r => r.Status == WriteStatus.Skipped) && wrote;
        foreach (var failure in rows.Where(r => r.Status == WriteStatus.Error).GroupBy(r => r.Message?.ToString()))
        {
            warnings.Add(
                new Phrase(
                    skipped ? "plan.write-failed-rest" : "plan.write-failed",
                    ("names", string.Join(", ", failure.Select(r => r.Name))),
                    ("error", failure.First().Message)
                )
            );
        }
        return warnings;
    }

    /// <summary>One parameter, one value: normalised (step, enum spelling) or why it cannot be set. A range miss is soft.</summary>
    internal static ResolvedValue Resolve(string model, Parameter p, ParameterValue value)
    {
        if (p.Protected)
        {
            return new(null, new Phrase("plan.protected", ("name", p.Name)), false);
        }
        if (!p.Writable)
        {
            return new(null, new Phrase("plan.read-only", ("name", p.Name)), false);
        }
        return p.Kind switch
        {
            ParameterKind.Number => ResolveNumber(model, p, value),
            ParameterKind.Enum => ResolveEnum(p, value),
            _ => new(null, new Phrase("plan.kind", ("name", p.Name), ("kind", DataSpelling.Of(p.Kind))), false),
        };
    }

    // Rounded to the device step; a value outside the model's range is kept, so forcing can still write it
    private static ResolvedValue ResolveNumber(string model, Parameter p, ParameterValue value)
    {
        if (!ValueCompare.TryNumber(value, out var v))
        {
            return new(null, new Phrase("plan.not-number", ("name", p.Name), ("value", value)), false);
        }
        if (p.Step is double step and > 0)
        {
            v = Math.Round(v / step) * step;
        }
        v = Math.Round(v, 6);
        if (p.Min is { } min && p.Max is { } max && (v < min || v > max))
        {
            return new(
                v,
                new Phrase(
                    "plan.out-of-range",
                    ("name", p.Name),
                    ("value", v),
                    ("min", min),
                    ("max", max),
                    ("model", model)
                ),
                true
            );
        }
        return new(v, null, false);
    }

    // Spelled as the catalog spells it, whatever letter case was typed
    private static ResolvedValue ResolveEnum(Parameter p, ParameterValue value)
    {
        var text = value.ToString();
        var match = p.Values.FirstOrDefault(x => string.Equals(x, text, StringComparison.OrdinalIgnoreCase));
        return match is null
            ? new(
                null,
                new Phrase(
                    "plan.not-value",
                    ("name", p.Name),
                    ("value", text),
                    ("allowed", string.Join(", ", p.Values))
                ),
                false
            )
            : new(match, null, false);
    }
}

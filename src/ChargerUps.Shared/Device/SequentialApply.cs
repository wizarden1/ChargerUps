using ChargerUps.Shared.Catalog;
using ChargerUps.Shared.Rules;

namespace ChargerUps.Shared.Device;

/// <summary>
/// A ready Apply for drivers whose device takes one write at a time and checks its rules on each (DRS does).
/// Orders the changes so every intermediate state keeps the rules, writes step by step, reads each step back,
/// stops at the first failure unless forced. A driver may use it or write its own.
/// </summary>
public static class SequentialApply
{
    /// <param name="writeStep">Writes one step: names that may go out together, with their values.</param>
    /// <param name="stepKey">Names with one key may share a step (fields of one register); null: every name alone.</param>
    public static async Task<IReadOnlyList<ApplyResult>> RunAsync(
        IDevice device,
        IReadOnlyDictionary<string, ParameterValue> changes,
        Func<IReadOnlyDictionary<string, ParameterValue>, CancellationToken, Task> writeStep,
        Func<string, string>? stepKey,
        bool force,
        IProgress<ApplyProgress>? progress,
        CancellationToken cancellationToken
    )
    {
        var catalog = device.Describe();
        var ruled = new HashSet<string>(
            catalog.Rules.SelectMany(r => new[] { r.Left, r.Right }),
            StringComparer.OrdinalIgnoreCase
        );
        var order = await SafeOrderAsync(device, catalog, changes, ruled, cancellationToken).ConfigureAwait(false);
        var run = new ApplyRun(device, catalog, changes, writeStep, progress);
        return await run.RunAsync(Steps(order, ruled, stepKey), force, cancellationToken).ConfigureAwait(false);
    }

    // A name in a rule always goes alone: sharing a step could move it out of its safe place
    private static List<List<string>> Steps(List<string> order, HashSet<string> ruled, Func<string, string>? stepKey)
    {
        var steps = new List<List<string>>();
        var byKey = new Dictionary<string, List<string>>();
        foreach (var name in order)
        {
            var key = stepKey is null || ruled.Contains(name) ? "name:" + name : "step:" + stepKey(name);
            if (!byKey.TryGetValue(key, out var step))
            {
                step = [];
                byKey[key] = step;
                steps.Add(step);
            }
            step.Add(name);
        }
        return steps;
    }

    // Greedy: take the first change that keeps every rule with the device's current values; none left means
    // the device already breaks a rule, so go on in the given order and let the device have the last word
    private static async Task<List<string>> SafeOrderAsync(
        IDevice device,
        DeviceCatalog catalog,
        IReadOnlyDictionary<string, ParameterValue> changes,
        HashSet<string> ruled,
        CancellationToken cancellationToken
    )
    {
        var state = changes.Keys.Any(ruled.Contains)
            ? await RuledValuesAsync(device, catalog, ruled, cancellationToken).ConfigureAwait(false)
            : new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        var pending = changes.Keys.ToList();
        var order = new List<string>();
        while (pending.Count > 0)
        {
            var pick = pending.FirstOrDefault(n =>
                !RuleSet.Check(catalog.Rules, With(state, catalog, n, changes[n])).Any()
            ) ?? pending[0];
            state = With(state, catalog, pick, changes[pick]);
            order.Add(pick);
            pending.Remove(pick);
        }
        return order;
    }

    private static async Task<Dictionary<string, double>> RuledValuesAsync(
        IDevice device,
        DeviceCatalog catalog,
        HashSet<string> ruled,
        CancellationToken cancellationToken
    )
    {
        var state = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        var known = ruled.Where(n => catalog.Find(n) is not null).ToList();
        foreach (var value in await device.ReadAsync(known, cancellationToken).ConfigureAwait(false))
        {
            if (ValueCompare.TryNumber(value.Value, out var number))
            {
                state[value.Name] = number;
            }
        }
        return state;
    }

    private static Dictionary<string, double> With(
        Dictionary<string, double> state,
        DeviceCatalog catalog,
        string name,
        ParameterValue value
    )
    {
        var next = new Dictionary<string, double>(state, StringComparer.OrdinalIgnoreCase);
        if (catalog.Find(name)?.Kind == ParameterKind.Number && ValueCompare.TryNumber(value, out var number))
        {
            next[name] = number;
        }
        return next;
    }
}

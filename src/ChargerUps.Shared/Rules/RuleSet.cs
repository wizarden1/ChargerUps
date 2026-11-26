namespace ChargerUps.Shared.Rules;

public static class RuleSet
{
    /// <summary>
    /// Broken rules for a state (name -> value, case-insensitive). A rule with a side missing in the state is skipped;
    /// with <paramref name="only"/>, just the rules that touch those names are checked.
    /// </summary>
    public static IEnumerable<RuleViolation> Check(
        IEnumerable<Rule> rules,
        IReadOnlyDictionary<string, double> state,
        IReadOnlyCollection<string>? only = null
    )
    {
        foreach (var rule in rules)
        {
            if (
                only is { Count: > 0 }
                && !only.Contains(rule.Left, StringComparer.OrdinalIgnoreCase)
                && !only.Contains(rule.Right, StringComparer.OrdinalIgnoreCase)
            )
            {
                continue;
            }

            if (!state.TryGetValue(rule.Left, out var left) || !state.TryGetValue(rule.Right, out var right))
            {
                continue;
            }

            if (!rule.Holds(left, right))
            {
                yield return new RuleViolation(rule, left, right);
            }
        }
    }
}

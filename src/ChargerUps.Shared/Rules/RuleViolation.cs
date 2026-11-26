using ChargerUps.Shared.Text;

namespace ChargerUps.Shared.Rules;

public sealed record RuleViolation(Rule Rule, double LeftValue, double RightValue)
{
    public IReadOnlyList<string> Names => [Rule.Left, Rule.Right];

    public Phrase Message =>
        new(
            "rule.violated",
            ("left", Rule.Left),
            ("leftValue", LeftValue),
            ("op", Rule.OpText),
            ("right", Rule.Right),
            ("rightValue", RightValue)
        );
}

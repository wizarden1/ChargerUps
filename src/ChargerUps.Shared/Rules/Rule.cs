namespace ChargerUps.Shared.Rules;

/// <summary>A rule between two parameters, e.g. CURVE_FV &lt;= CURVE_CV. An unknown operator fails when the rule is made, not when it is checked.</summary>
public sealed record Rule(string Left, RuleOp Op, string Right, string? Source = null)
{
    public static RuleOp ParseOp(string op) =>
        op switch
        {
            "<" => RuleOp.Less,
            "<=" => RuleOp.LessOrEqual,
            ">" => RuleOp.Greater,
            ">=" => RuleOp.GreaterOrEqual,
            _ => throw new FormatException($"Unknown rule operator '{op}'"),
        };

    public static string OpToText(RuleOp op) =>
        op switch
        {
            RuleOp.Less => "<",
            RuleOp.LessOrEqual => "<=",
            RuleOp.Greater => ">",
            _ => ">=",
        };

    public string OpText => OpToText(Op);

    public bool Holds(double left, double right) =>
        Op switch
        {
            RuleOp.Less => left < right,
            RuleOp.LessOrEqual => left <= right,
            RuleOp.Greater => left > right,
            _ => left >= right,
        };

    public override string ToString() => $"{Left} {OpText} {Right}";
}

namespace ChargerUps.Core.Plan;

public sealed record ChangePlan(string Model, IReadOnlyList<PlanRow> Rows, IReadOnlyList<Problem> Problems)
{
    public IEnumerable<PlanRow> Changes => Rows.Where(r => r.Changed);
}

using ChargerUps.Shared.Errors;
using ChargerUps.Shared.Text;

namespace ChargerUps.Core.Plan;

/// <summary>What stops a plan: unknown names, read-only parameters, values that are not values; or, unforced, ranges and rules.</summary>
public sealed class PlanException(IReadOnlyList<Phrase> messages) : ChargerUpsException(messages[0])
{
    public IReadOnlyList<Phrase> Messages { get; } = messages;

    public override string Message => string.Join(Environment.NewLine, Messages);
}

using ChargerUps.Shared.Catalog;
using ChargerUps.Shared.Text;

namespace ChargerUps.Battery.Plan;

/// <summary>Role and Other are the targets a message is about, Limit the number it quotes, Note free text from the library.</summary>
public sealed record PlanMessage(
    PlanCode Code,
    Phrase Message,
    ChargerRole? Role = null,
    ChargerRole? Other = null,
    double? Limit = null,
    string? Note = null
);

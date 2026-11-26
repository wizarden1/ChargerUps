using ChargerUps.Shared.Text;

namespace ChargerUps.Core.Plan;

/// <summary>Something the map's ranges or rules object to; with force it is written anyway.</summary>
public sealed record Problem(IReadOnlyList<string> Names, Phrase Message);

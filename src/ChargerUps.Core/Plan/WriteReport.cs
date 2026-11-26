using ChargerUps.Shared.Text;

namespace ChargerUps.Core.Plan;

/// <summary>Rows per parameter, plus what the user should be told: forced problems, failed writes.</summary>
public sealed record WriteReport(IReadOnlyList<WriteRow> Rows, IReadOnlyList<Phrase> Warnings);

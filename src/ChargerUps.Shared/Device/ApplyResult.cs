using ChargerUps.Shared.Text;

namespace ChargerUps.Shared.Device;

public sealed record ApplyResult(string Name, ApplyOutcome Outcome, Phrase? Message = null);

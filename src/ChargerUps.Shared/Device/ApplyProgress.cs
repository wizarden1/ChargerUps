using ChargerUps.Shared.Text;

namespace ChargerUps.Shared.Device;

public sealed record ApplyProgress(IReadOnlyList<string> Names, ApplyStatus Status, Phrase? Message = null);

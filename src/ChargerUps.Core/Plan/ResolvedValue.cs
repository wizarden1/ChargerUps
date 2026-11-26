using ChargerUps.Shared.Device;
using ChargerUps.Shared.Text;

namespace ChargerUps.Core.Plan;

/// <summary>A value ready to write, or why it cannot be; a soft error is a range miss that forcing may overrule.</summary>
internal readonly record struct ResolvedValue(ParameterValue? Value, Phrase? Error, bool Soft);

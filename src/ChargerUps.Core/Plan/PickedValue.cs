using ChargerUps.Shared.Catalog;
using ChargerUps.Shared.Device;
using ChargerUps.Shared.Text;

namespace ChargerUps.Core.Plan;

/// <summary>A change after checking: the parameter, the value to write, and the range miss it carries, if any.</summary>
internal sealed record PickedValue(Parameter Param, ParameterValue Desired, Phrase? Problem);

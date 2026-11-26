using ChargerUps.Shared.Device;

namespace ChargerUps.Core.Monitor;

/// <summary>One sample: per watched name, a number, a value name, or the raised flags joined by commas.</summary>
public sealed record MonitorSample(DateTime Time, IReadOnlyList<KeyValuePair<string, ParameterValue>> Values);

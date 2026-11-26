using ChargerUps.ModbusMap.Map;
using ChargerUps.Shared.Device;

namespace ChargerUps.ModbusMap.Driver;

/// <summary>One name of a write with its place in the map and its value.</summary>
internal sealed record WriteItem(MapRef Ref, ParameterValue Value);

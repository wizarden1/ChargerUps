namespace ChargerUps.Shared.Device;

public sealed record DeviceValue(string Name, ParameterValue Value, string? Unit, string Raw, string Source);

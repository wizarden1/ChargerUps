namespace ChargerUps.Shared.Catalog;

/// <summary>
/// Setting: we write it and a profile keeps it. Info: never changes. Telemetry: changes by itself.
/// Command: we write it to act (output on/off), it is state, not configuration, so no profile keeps it.
/// </summary>
public enum ParameterRole
{
    Setting,
    Info,
    Telemetry,
    Command,
}

namespace ChargerUps.Core.Monitor;

/// <summary>Something to watch: a changing value, or a flag register shown as the list of raised flags.</summary>
public sealed record MonitorItem(string Name, string Label, string? Section, MonitorKind Kind, bool Default);

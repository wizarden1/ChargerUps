namespace ChargerUps.PowerShell.Values;

/// <summary>One parameter's value: a number, or text for a value name or an ASCII register. Label and unit stay in the map.</summary>
public sealed record CucValue(string Name, object Value);

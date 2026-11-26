namespace ChargerUps.Gui.ViewModels.Monitor;

/// <summary>One sample in the grid, by value name: a row keeps what it was taken with when the set of columns changes.</summary>
public sealed record MonitorRow(IReadOnlyDictionary<string, string> Cells)
{
    /// <summary>Empty for a value ticked after this row was taken.</summary>
    public string this[string name] => Cells.GetValueOrDefault(name) ?? "";
}

namespace ChargerUps.Gui.ViewModels.Shell;

/// <summary>An entry of the port list: a COM port and the device on it, or the one that says there are none.</summary>
public sealed record PortItem(string? Name, string Device)
{
    /// <summary>In place of a port when the computer has none, so the list opened is not empty.</summary>
    public static PortItem None { get; } = new(null, "none");
}

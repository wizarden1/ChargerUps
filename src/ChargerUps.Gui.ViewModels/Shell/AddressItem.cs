namespace ChargerUps.Gui.ViewModels.Shell;

/// <summary>An entry of the bus address list: auto or a block that answered the search.</summary>
public sealed record AddressItem(string Text, int? SlaveId);

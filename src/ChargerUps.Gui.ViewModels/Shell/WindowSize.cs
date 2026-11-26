namespace ChargerUps.Gui.ViewModels.Shell;

/// <summary>The window's size as it was left; a maximized window keeps the size it returns to.</summary>
public sealed record WindowSize(double Width, double Height, bool Maximized);

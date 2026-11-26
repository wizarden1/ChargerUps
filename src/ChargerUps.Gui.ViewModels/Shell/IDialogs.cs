using ChargerUps.Gui.ViewModels.Battery;
using ChargerUps.Shared.Device;

namespace ChargerUps.Gui.ViewModels.Shell;

/// <summary>Everything that needs a real window: questions, messages, file pickers, the battery dialog.</summary>
public interface IDialogs
{
    bool Confirm(string text, string title);
    void ShowError(string title, string text);
    void ShowInfo(string title, string text);

    /// <param name="imports">Other programs' files the connected device also reads, offered beside profiles.</param>
    string? OpenProfile(string directory, string title, IReadOnlyList<ImportKind>? imports = null);
    string? SaveProfile(string directory, string fileName, string title);

    /// <summary>True when the user accepted the pick.</summary>
    bool PickBattery(BatteryViewModel dialog);
}

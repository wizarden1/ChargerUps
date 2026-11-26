using System.Windows;
using ChargerUps.Gui.ViewModels.Battery;
using ChargerUps.Gui.ViewModels.Shell;
using ChargerUps.Shared.Device;
using ChargerUps.Shared.Text;
using Microsoft.Win32;

namespace ChargerUps.Gui;

/// <summary>Real dialogs, owned by the main window. Unattended (picture runs) every question is answered yes and errors stay in the log.</summary>
internal sealed class WpfDialogs(Window owner, bool unattended = false) : IDialogs
{
    private static string Filter => Lang.T("dialog.profile-filter");

    public bool Confirm(string text, string title) =>
        unattended
        || MessageBox.Show(owner, text, title, MessageBoxButton.YesNo, MessageBoxImage.Question)
            == MessageBoxResult.Yes;

    public void ShowError(string title, string text)
    {
        if (!unattended)
        {
            MessageBox.Show(owner, text, title, MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    public void ShowInfo(string title, string text)
    {
        if (!unattended)
        {
            MessageBox.Show(owner, text, title, MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }

    public string? OpenProfile(string directory, string title, IReadOnlyList<ImportKind>? imports = null)
    {
        var d = new OpenFileDialog
        {
            InitialDirectory = directory,
            Filter = Filter + string.Concat((imports ?? []).Select(k => $"|{k.Name} ({k.Pattern})|{k.Pattern}")),
            Title = title,
        };
        return d.ShowDialog(owner) == true ? d.FileName : null;
    }

    public string? SaveProfile(string directory, string fileName, string title)
    {
        var d = new SaveFileDialog
        {
            Title = title,
            InitialDirectory = directory,
            FileName = fileName,
            Filter = Filter,
            DefaultExt = ".json",
        };
        return d.ShowDialog(owner) == true ? d.FileName : null;
    }

    public bool PickBattery(BatteryViewModel dialog) =>
        new BatteryWindow { Owner = owner, DataContext = dialog }.ShowDialog() == true;
}

using ChargerUps.Gui.ViewModels.Settings;

namespace ChargerUps.Gui.ViewModels.Profile;

/// <summary>What the user chose to write, taken once: the check, the confirmation and the write see the same ticks and flags.</summary>
internal sealed record ApplyPick(string Path, IReadOnlyList<SettingRowViewModel> Rows, bool Force, bool NoBackup)
{
    public List<string> Names { get; } = [.. Rows.Select(r => r.Name)];
}

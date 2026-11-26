using ChargerUps.Gui.ViewModels.Battery;
using ChargerUps.Gui.ViewModels.Shell;
using ChargerUps.Shared.Device;

namespace ChargerUps.Gui.Tests;

/// <summary>Answers every dialog the way a test sets it up, and keeps what was asked.</summary>
internal sealed class FakeDialogs : IDialogs
{
    public List<string> Errors { get; } = [];
    public List<string> Infos { get; } = [];
    public List<string> Confirms { get; } = [];
    public bool ConfirmAnswer { get; set; } = true;

    /// <summary>Answers for the next questions in turn; ConfirmAnswer once they run out.</summary>
    public Queue<bool> Answers { get; } = new();

    /// <summary>Where each save dialog started: folder and proposed file name.</summary>
    public List<string> SaveAsked { get; } = [];
    public Queue<string> Opens { get; } = new();
    public string? SavePath { get; set; }
    public Func<BatteryViewModel, bool>? Battery { get; set; }

    /// <summary>The save dialog fails as a bug in the program would.</summary>
    public bool Buggy { get; set; }

    public bool Confirm(string text, string title)
    {
        Confirms.Add($"{title}: {text}");
        return Answers.Count > 0 ? Answers.Dequeue() : ConfirmAnswer;
    }

    public void ShowError(string title, string text) => Errors.Add($"{title}: {text}");

    public void ShowInfo(string title, string text) => Infos.Add($"{title}: {text}");

    public string? OpenProfile(string directory, string title, IReadOnlyList<ImportKind>? imports = null) =>
        Opens.Count > 0 ? Opens.Dequeue() : null;

    public string? SaveProfile(string directory, string fileName, string title)
    {
        SaveAsked.Add(Path.Combine(directory, fileName));
        return Buggy ? throw new InvalidOperationException("a bug in the dialog") : SavePath;
    }

    public bool PickBattery(BatteryViewModel dialog) => Battery?.Invoke(dialog) ?? false;
}

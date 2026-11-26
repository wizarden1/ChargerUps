using System.Collections.ObjectModel;
using System.Globalization;
using ChargerUps.Core.Profiles;
using ChargerUps.Gui.ViewModels.Shell;
using ChargerUps.Shared.Device;
using ChargerUps.Shared.Errors;
using ChargerUps.Shared.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using static ChargerUps.Shared.Text.Lang;

namespace ChargerUps.Gui.ViewModels.Profile;

/// <summary>
/// The profile file as a document: open it into «In profile», edit, save to the same file or another.
/// Its name, target and source-unit facts go back into the file as they came.
/// </summary>
public sealed partial class ProfileViewModel : ObservableObject
{
    private readonly MainViewModel _shell;
    private DeviceProfile? _opened;
    private bool _quiet;

    // The profile as last opened or saved: edits that come back to it leave nothing unsaved
    private string _saved = "";

    public ProfileViewModel(MainViewModel shell) => _shell = shell;

    public ObservableCollection<TargetItem> Targets { get; } = [];

    [ObservableProperty]
    private TargetItem? _selectedTarget;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Title))]
    private string? _path;

    /// <summary>The profile differs from what was last opened or saved.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Title))]
    private bool _isDirty;

    public string Title => (Path ?? T("profile.new")) + (IsDirty ? " *" : "");

    /// <summary>The opened file's own name and description; null when it has neither.</summary>
    public string? About
    {
        get
        {
            string?[] parts = [_opened?.Name, _opened?.Description];
            var text = string.Join("\n", parts.Where(s => !string.IsNullOrWhiteSpace(s)));
            return text.Length > 0 ? text : null;
        }
    }

    public bool HasAbout => About is not null;

    partial void OnSelectedTargetChanged(TargetItem? value) => Edited();

    [RelayCommand]
    private Task Open() => _shell.RunAsync(T("op.profile"), async () =>
        {
            if (!ConfirmDiscard(T("profile.discard-open")))
            {
                return;
            }
            Directory.CreateDirectory(_shell.Paths.ProfilesDir);
            var imports = (_shell.Session?.Device as IProfileImport)?.ImportKinds;
            if (_shell.Dialogs.OpenProfile(_shell.Paths.ProfilesDir, T("dialog.profile"), imports) is { } path)
            {
                await OpenAsync(path);
            }
        });

    [RelayCommand]
    private Task Save() => _shell.RunAsync(T("op.save-profile"), () => SaveAsync(Path));

    [RelayCommand]
    private Task SaveAs() => _shell.RunAsync(T("op.save-profile"), () => SaveAsync(null));

    [RelayCommand]
    private Task Close() => _shell.RunAsync(T("op.profile"), () =>
        {
            if (ConfirmDiscard(T("profile.discard-close")))
            {
                CloseFile();
            }
            return Task.CompletedTask;
        });

    /// <summary>«In profile» empties, the next save asks for a new file.</summary>
    internal void CloseFile()
    {
        var was = Path;
        _shell.Settings.ShowProfile([]);
        _opened = null;
        ShowAbout();
        ShowTargets(null);
        Path = null;
        MarkSaved();
        _shell.Log(
            was is null ? T("log.profile-cleared") : T("log.profile-closed", ("file", System.IO.Path.GetFileName(was)))
        );
    }

    /// <summary>A new session: the targets its catalog offers, the open profile's own one kept.</summary>
    internal void Load()
    {
        ShowTargets(_opened?.Target);
        if (!IsDirty)
        {
            MarkSaved();
        }
    }

    internal void Edited()
    {
        if (!_quiet)
        {
            IsDirty = State() != _saved;
        }
    }

    private void ShowAbout()
    {
        OnPropertyChanged(nameof(About));
        OnPropertyChanged(nameof(HasAbout));
    }

    private void MarkSaved()
    {
        _saved = State();
        IsDirty = false;
    }

    // Values the way they go into the file, so 57,6 and 57.6 are the same profile
    private string State() =>
        string.Join("\n", _shell.Settings.ProfileValues().Select(v => $"{v.Key}={v.Value}"))
        + "\n@"
        + string.Join(",", SelectedTarget?.Models ?? []);

    /// <summary>True when there is nothing unsaved, or the user agrees to drop it.</summary>
    internal bool ConfirmDiscard(string question) =>
        !IsDirty
        || _shell.Confirm(T("profile.unsaved", ("title", Title), ("question", question)), T("profile.unsaved.title"));

    /// <summary>
    /// Needs no link: the file goes into the table; the rules are checked against the device when it answers.
    /// Another program's file the device reads becomes a new profile, unsaved until saved as one.
    /// </summary>
    public async Task OpenAsync(string path)
    {
        var session = _shell.Session ?? throw MainViewModel.NotConnected();
        var imported = Importer(session.Device, path)?.Import(path);
        var profile = imported is null
            ? DeviceProfile.Read(path)
            : new DeviceProfile(path, imported.Name, imported.Target, imported.Changes);
        CheckFits(profile, path, session.Device.Model);
        var values = ProfileValues.Of(session.Catalog, profile.Changes);
        _shell.Settings.ShowProfile(values.Settings);
        _opened = profile;
        ShowAbout();
        ShowTargets(profile.Target);
        Path = imported is null ? path : null;
        MarkSaved();
        if (imported is not null)
        {
            // Nothing of it is saved yet: closing asks, saving asks where
            _saved = "";
            IsDirty = true;
        }
        LogOpened(path, values, imported);
        if (_shell.LinkLost)
        {
            _shell.StatusNote = T("status.profile-open-offline");
            return;
        }
        await _shell.Settings.CheckRulesAsync();
        var flagged = _shell.Settings.Rows.Count(r => r.Problem.Length > 0);
        if (flagged > 0)
        {
            _shell.Log(T("log.profile-problems", ("count", flagged)));
        }
    }

    // The device reads the file itself when it is one of its foreign kinds
    private static IProfileImport? Importer(IDevice device, string path) =>
        device is IProfileImport importer
        && importer.ImportKinds.Any(k => path.EndsWith(k.Pattern.TrimStart('*'), StringComparison.OrdinalIgnoreCase))
            ? importer
            : null;

    private static void CheckFits(DeviceProfile profile, string path, string model)
    {
        if (!profile.Fits(model))
        {
            throw new ChargerUpsException(
                new Phrase(
                    "error.profile-other-model",
                    ("file", System.IO.Path.GetFileName(path)),
                    ("target", string.Join(", ", profile.Target)),
                    ("model", model)
                )
            );
        }
    }

    private void LogOpened(string path, ProfileValues values, ImportedProfile? imported)
    {
        var file = System.IO.Path.GetFileName(path);
        var differ = _shell.Settings.Rows.Count(r => r.Change);
        _shell.Log(
            imported is null
                ? T("log.profile-opened", ("file", file), ("count", values.Settings.Count), ("differ", differ))
                : T("log.profile-imported", ("file", file), ("count", values.Settings.Count), ("differ", differ))
        );
        foreach (var note in imported?.Notes ?? [])
        {
            _shell.Log(note.ToString());
        }
        if (values.Commands.Count > 0)
        {
            _shell.Log(T("log.profile-commands", ("names", string.Join(", ", values.Commands.Select(c => c.Label)))));
        }
    }

    /// <summary>Writes «In profile» to the file; without a path asks where. False when the user cancelled.</summary>
    public async Task<bool> SaveAsync(string? path)
    {
        var session = _shell.Session ?? throw MainViewModel.NotConnected();
        var rows = _shell.Settings.Rows;
        var bad = rows.Where(r => r.ProfileError is not null).ToList();
        if (bad.Count > 0)
        {
            throw new ChargerUpsException(
                new Phrase(
                    "error.profile-bad",
                    ("rows", string.Join("\n", bad.Select(r => $"{r.Label}: {r.ProfileError}")))
                )
            );
        }
        var values = _shell.Settings.ProfileValues();
        if (values.Count == 0)
        {
            throw new ChargerUpsException(new Phrase("error.profile-empty"));
        }
        path ??= AskPath(session.Device.Model);
        if (path is null)
        {
            return false;
        }
        var target = SelectedTarget?.Models ?? [session.Device.Model];
        var saved = await session.RunAsync(
            (d, ct) =>
                d.ExportAsync(
                    path,
                    values: values,
                    target: target,
                    profileName: _opened?.Name,
                    description: _opened?.Description,
                    facts: _opened?.Facts,
                    cancellationToken: ct
                )
        );
        Path = saved;
        MarkSaved();
        _shell.Log(T("log.profile-saved", ("path", saved), ("count", values.Count)));
        _shell.StatusNote = T("status.profile-saved", ("file", System.IO.Path.GetFileName(saved)));
        return true;
    }

    /// <summary>Only a file on disk is written to the device: unsaved edits are saved first, if the user agrees.</summary>
    internal async Task<bool> EnsureSavedAsync()
    {
        if (Path is not null && !IsDirty)
        {
            return true;
        }
        var question = Path is null
            ? T("profile.save-first-new")
            : T("profile.save-first", ("file", System.IO.Path.GetFileName(Path)));
        if (!_shell.Confirm(question, T("profile.save-first.title")))
        {
            _shell.Log(T("log.apply-cancelled"));
            return false;
        }
        return await SaveAsync(Path);
    }

    private string? AskPath(string model)
    {
        var dir = System.IO.Path.GetDirectoryName(Path) is { Length: > 0 } d ? d : _shell.Paths.ProfilesDir;
        Directory.CreateDirectory(dir);
        var name = System.IO.Path.GetFileName(Path)
            ?? string.Create(CultureInfo.InvariantCulture, $"{model}-{DateTime.Now:yyyyMMdd}.json");
        return _shell.Dialogs.SaveProfile(dir, name, T("dialog.profile"));
    }

    // The catalog's targets; a profile's own target that none of them matches comes first, as it is in the file
    private void ShowTargets(IReadOnlyList<string>? own)
    {
        var catalog = (_shell.Session ?? throw MainViewModel.NotConnected()).Catalog;
        _quiet = true;
        Targets.Clear();
        foreach (var t in catalog.Targets)
        {
            var text =
                t.Models.Count == 1
                    ? T("profile.target-one", ("model", t.Models[0]))
                    : T("profile.target-any", ("models", string.Join(", ", t.Models)));
            Targets.Add(new TargetItem(text, t.Models));
        }
        var match = own is null ? null : Targets.FirstOrDefault(t => Same(t.Models, own));
        if (own is not null && match is null)
        {
            match = new TargetItem(T("profile.target-own", ("models", string.Join(", ", own))), own);
            Targets.Insert(0, match);
        }
        SelectedTarget = match ?? Targets.FirstOrDefault();
        _quiet = false;
    }

    // The target list says its choices in words: rebuilt, the same models stay chosen
    internal void Reword()
    {
        OnPropertyChanged(nameof(Title));
        if (_shell.Session is null)
        {
            return;
        }
        var picked = SelectedTarget?.Models;
        ShowTargets(_opened?.Target);
        _quiet = true;
        SelectedTarget = Targets.FirstOrDefault(t => picked is not null && Same(t.Models, picked)) ?? SelectedTarget;
        _quiet = false;
    }

    private static bool Same(IReadOnlyList<string> a, IReadOnlyList<string> b) =>
        a.Count == b.Count && a.All(m => b.Contains(m, StringComparer.OrdinalIgnoreCase));
}

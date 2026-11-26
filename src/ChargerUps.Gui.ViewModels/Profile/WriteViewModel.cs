using ChargerUps.Core.Plan;
using ChargerUps.Core.Profiles;
using ChargerUps.Gui.ViewModels.Settings;
using ChargerUps.Gui.ViewModels.Shell;
using ChargerUps.Shared.Device;
using ChargerUps.Shared.Errors;
using ChargerUps.Shared.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using static ChargerUps.Shared.Text.Lang;

namespace ChargerUps.Gui.ViewModels.Profile;

/// <summary>Writing the saved profile to the device: the ticked rows, with per-row status; backups and rollback.</summary>
public sealed partial class WriteViewModel : ObservableObject
{
    private readonly MainViewModel _shell;

    /// <summary>«without checks»: problems become a list in the confirmation instead of a refusal. For one write only.</summary>
    [ObservableProperty]
    private bool _force;

    /// <summary>«backup before writing»: save the device settings before writing. Unticking holds for one write only.</summary>
    [ObservableProperty]
    private bool _backup = true;

    public WriteViewModel(MainViewModel shell) => _shell = shell;

    private IReadOnlyList<SettingRowViewModel> Rows => _shell.Settings.Rows;

    [RelayCommand]
    private Task Apply() => _shell.RunAsync(T("op.apply"), ApplyAsync, writes: true);

    [RelayCommand]
    private Task Rollback() =>
        _shell.RunAsync(
            T("op.rollback"),
            async () =>
            {
                if (!_shell.Profile.ConfirmDiscard(T("profile.discard-backup")))
                {
                    return;
                }
                Directory.CreateDirectory(_shell.Paths.BackupDir);
                if (_shell.Dialogs.OpenProfile(_shell.Paths.BackupDir, T("dialog.backup")) is { } path)
                {
                    await _shell.Profile.OpenAsync(path);
                    await ApplyAsync();
                }
            },
            writes: true
        );

    [RelayCommand]
    private Task SaveBackup() => _shell.RunAsync(T("op.backup"), SaveBackupAsync);

    /// <summary>Every writable setting of the device, none picked by hand; where it goes is asked, backups\ by default.</summary>
    public async Task SaveBackupAsync()
    {
        var session = _shell.Session ?? throw MainViewModel.NotConnected();
        Directory.CreateDirectory(_shell.Paths.BackupDir);
        var name = ProfileBackups.FileName(session.Device.Model);
        if (_shell.Dialogs.SaveProfile(_shell.Paths.BackupDir, name, T("dialog.backup")) is not { } path)
        {
            return;
        }
        var saved = await session.RunAsync(
            (d, ct) =>
                d.ExportAsync(path, profileName: ProfileBackups.ManualName, describeDevice: true, cancellationToken: ct)
        );
        _shell.Log(T("log.backup", ("path", saved)));
        _shell.StatusNote = T("status.backup-saved", ("file", Path.GetFileName(saved)));
    }

    /// <summary>The ticked differences of the saved profile; unsaved edits are saved first.</summary>
    public async Task ApplyAsync()
    {
        var session = _shell.Session ?? throw MainViewModel.NotConnected();
        if (!Rows.Any(r => r.Change))
        {
            _shell.Log(T("log.nothing-to-change"));
            return;
        }
        var rows = Rows.Where(r => r.Select && r.Change).ToList();
        if (rows.Count == 0)
        {
            throw new ChargerUpsException(new Phrase("error.nothing-ticked"));
        }
        if (!await _shell.Profile.EnsureSavedAsync())
        {
            return;
        }
        var pick = new ApplyPick(_shell.Profile.Path!, rows, Force, !Backup);
        var problems = await session.RunAsync((d, ct) => d.CheckAsync(pick.Path, pick.Names, ct));
        if (problems.Count > 0 && !pick.Force)
        {
            throw new ChargerUpsException(new Phrase("error.write-refused", ("problems", string.Join("\n", problems))));
        }
        var foreign = await session.RunAsync((d, ct) => d.FindFactMismatchesAsync(pick.Path, ct));
        var (title, text) = Confirmation(session.Device.Model, pick, problems, foreign);
        if (!_shell.Confirm(text, title))
        {
            _shell.Log(T("log.apply-cancelled"));
            return;
        }
        var result = await WriteAsync(session, pick);
        await ReportAsync(pick, result);
    }

    // Only about the write; whether a backup comes first is the checkbox's business, not a question here
    private static (string Title, string Text) Confirmation(
        string model,
        ApplyPick pick,
        IReadOnlyList<Phrase> problems,
        IReadOnlyList<FactMismatch> foreign
    )
    {
        var list = string.Join(
            "\n",
            pick.Rows.Select(r => $"{r.Name}: {r.Value} → {r.InProfile?.Trim()} {r.Unit}".TrimEnd())
        );
        var title = T("write.confirm.title");
        var text = Foreign(foreign) + T("write.confirm", ("model", model), ("list", list));
        if (pick.Force)
        {
            title = T("write.confirm-forced.title");
            text += "\n\n" + T("write.confirm-forced");
            if (problems.Count > 0)
            {
                text += "\n" + T("write.confirm-problems", ("problems", string.Join("\n", problems)));
            }
        }
        // Last, right above Yes and No, so they answer this and nothing else
        return (title, $"{text}\n\n{T("write.confirm-question")}");
    }

    // Up front: whether a profile from another unit fits this one is decided before reading the list
    private static string Foreign(IReadOnlyList<FactMismatch> foreign) =>
        foreign.Count == 0
            ? ""
            : T(
                "write.foreign",
                (
                    "facts",
                    string.Join(
                        "\n",
                        foreign.Select(f =>
                            T("write.foreign-fact", ("label", f.Label), ("profile", f.Profile), ("device", f.Device))
                        )
                    )
                )
            ) + "\n\n";

    private async Task<ProfileApplyResult> WriteAsync(DeviceSession session, ApplyPick pick)
    {
        foreach (var r in pick.Rows)
        {
            r.Status = SettingRowViewModel.Waiting;
            r.Error = null;
        }
        try
        {
            var options = new ProfileApplyOptions
            {
                Names = pick.Names,
                Force = pick.Force,
                NoBackup = pick.NoBackup,
                BackupDir = _shell.Paths.BackupDir,
                Progress = new UiProgress<ApplyProgress>(OnProgress),
            };
            return await session.RunAsync((d, ct) => d.ApplyProfileAsync(pick.Path, options, ct));
        }
        finally
        {
            // Picked but never reached (a write before them failed): nothing was done to them
            foreach (var r in Rows.Where(r => r.Status == SettingRowViewModel.Waiting))
            {
                r.Status = SettingRowViewModel.Unknown;
            }
            // Forcing and skipping the backup are for one write only, so neither is left on by accident
            Force = false;
            Backup = true;
        }
    }

    // The settings are read again after any write, failed or not, so «Device» shows what the device holds
    private async Task ReportAsync(ApplyPick pick, ProfileApplyResult result)
    {
        if (result.Rollback)
        {
            _shell.Log(T("log.rollback", ("file", Path.GetFileName(pick.Path))));
        }
        else if (result.BackupFile is { } file)
        {
            _shell.Log(T("log.backup", ("path", file)));
        }
        foreach (var warning in result.Warnings)
        {
            _shell.Log(warning.ToString());
        }
        var written = result.Rows.Count(r => r.Status == WriteStatus.Written);
        _shell.Log(
            T("log.written", ("written", written), ("count", pick.Names.Count))
                + (pick.Force ? " " + T("log.written-forced") : "")
        );
        var failed = result.Rows.Where(r => r.Status == WriteStatus.Error).ToList();
        await _shell.Settings.ReadAsync();
        if (failed.Count > 0)
        {
            throw new ChargerUpsException(
                new Phrase(
                    "error.write-failed",
                    ("rows", string.Join("\n", failed.Select(f => $"{f.Name}: {f.Message}"))),
                    ("rest", T(pick.Force ? "error.write-failed-forced" : "error.write-failed-rest"))
                )
            );
        }
    }

    // One driver step: the named rows change status; a confirmed write also becomes the device's value
    private void OnProgress(ApplyProgress p)
    {
        var text = SettingRowViewModel.StatusOf(p.Status);
        foreach (var r in Rows.Where(r => p.Names.Contains(r.Name, StringComparer.OrdinalIgnoreCase)))
        {
            r.Status = text;
            if (p.Status == ApplyStatus.Ok)
            {
                r.Value = r.InProfile?.Trim();
            }
            if (p.Status == ApplyStatus.Error)
            {
                r.Error = p.Message?.ToString();
            }
        }
    }
}

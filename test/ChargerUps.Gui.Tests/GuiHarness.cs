using ChargerUps.Gui.ViewModels.Settings;
using ChargerUps.Gui.ViewModels.Shell;
using ChargerUps.ModbusMap.Driver;
using Xunit;

namespace ChargerUps.Gui.Tests;

/// <summary>A window model with its own folders, connected to the simulated DRS-480-48 by address search.</summary>
internal sealed class GuiHarness : IAsyncDisposable
{
    private GuiHarness(string dir)
    {
        Dir = dir;
        Vm = new MainViewModel(
            Dialogs,
            new AppPaths(Path.Combine(dir, "profiles"), Path.Combine(dir, "backups"), Path.Combine(dir, "logs")),
            () => []
        );
    }

    public string Dir { get; }
    public FakeDialogs Dialogs { get; } = new();
    public MainViewModel Vm { get; }
    public static CancellationToken Ct => TestContext.Current.CancellationToken;
    public string BackupDir => Vm.Paths.BackupDir;
    public int Backups => Directory.Exists(BackupDir) ? Directory.GetFiles(BackupDir).Length : 0;
    public string Log => string.Join("\n", Vm.LogLines);

    public static GuiHarness Disconnected()
    {
        var dir = Path.Combine(Path.GetTempPath(), "chargerups-gui-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var g = new GuiHarness(dir);
        g.Vm.Connection.SelectedKind = LineKind.Simulated;
        g.Vm.Connection.SelectedModel = "DRS-480-48";
        // The window and the names in one language, whatever the machine's: the tests read Russian texts
        g.Vm.Connection.SelectedLanguage = "ru";
        return g;
    }

    /// <summary>
    /// Runs a test off the test framework's synchronization context: the view models then report and log at once,
    /// as they do on the UI thread of the app, instead of posting and racing the asserts.
    /// </summary>
    public static Task Run(Func<GuiHarness, Task> body, bool connect = true) =>
        Task.Run(
            async () =>
            {
                await using var g = Disconnected();
                if (connect)
                {
                    await g.Vm.Connection.ToggleConnectionCommand.ExecuteAsync(null);
                    Assert.Empty(g.Dialogs.Errors);
                    Assert.True(g.Vm.IsConnected);
                }
                await body(g);
            },
            Ct
        );

    public SettingRowViewModel Setting(string name) => Vm.Settings.Rows.Single(r => r.Name == name);

    public string WriteProfile(string json)
    {
        var path = Path.Combine(Dir, $"p-{Guid.NewGuid():N}.json");
        File.WriteAllText(path, json);
        return path;
    }

    public async ValueTask DisposeAsync()
    {
        await Vm.ShutdownAsync();
        try
        {
            Directory.Delete(Dir, true);
        }
        catch (IOException) { }
    }
}

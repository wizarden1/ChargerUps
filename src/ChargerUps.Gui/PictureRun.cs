using System.Windows;
using ChargerUps.Gui.ViewModels.Shell;
using ChargerUps.ModbusMap.Driver;

namespace ChargerUps.Gui;

/// <summary>
/// --simulate MODEL connects to the simulator at start. With --shots DIR it also fills every tab like a user would
/// (a profile value, a pick from a list in the table, three samples for the chart), saves a picture of each tab and of the battery dialog,
/// writes the saved pick into the simulator, writes the log next to the pictures and exits: code 1 when any step failed.
/// </summary>
internal static class PictureRun
{
    private static readonly TimeSpan CloseTimeout = TimeSpan.FromSeconds(3);

    /// <summary>What the window of a picture run finds for COM ports: the steps take them away and bring them back.</summary>
    public static IReadOnlyList<ComPort> Ports { get; set; } =
    [
        new("COM1", "Communications Port"),
        new("COM3", "USB-SERIAL CH340"),
        new("COM5", "Prolific USB-to-Serial Comm Port"),
        new("COM10", "Standard Serial over Bluetooth link"),
    ];

    /// <summary>A picture run is going; the app's exit code then says whether it passed.</summary>
    public static bool Active { get; private set; }

    public static bool Passed { get; private set; }

    public static async Task RunAsync(MainWindow window, MainViewModel vm, string model, string? shots)
    {
        var steps = shots is null ? null : new PictureSteps(window, vm, shots);
        if (steps is not null)
        {
            await steps.ShootConnectionAsync();
        }
        vm.Connection.SelectedKind = ConnectionKind.Simulated;
        vm.Connection.SelectedModel = model;
        await vm.Connection.ToggleConnectionCommand.ExecuteAsync(null);
        if (steps is null)
        {
            return;
        }
        Active = true;
        Passed = await steps.RunAsync();
        // Closed the way a user closes it, still connected, so the release path runs too
        window.Close();
        await Task.Delay(CloseTimeout);
        steps.Trace("window did not close");
        Passed = false;
        Application.Current.Shutdown();
    }
}

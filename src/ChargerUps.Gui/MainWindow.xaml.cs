using System.Collections.Specialized;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using ChargerUps.Gui.ViewModels.Shell;
using ChargerUps.Shared.Text;

namespace ChargerUps.Gui;

public partial class MainWindow : Window
{
    private bool _released;

    public MainWindow()
    {
        InitializeComponent();
        DataContextChanged += (_, e) =>
        {
            if (e.NewValue is MainViewModel vm)
            {
                vm.LogLines.CollectionChanged += OnLog;
            }
        };
    }

    public TabControl TabPages => Tabs;

    /// <summary>The last run's size, no larger than this screen; maximized again if it was.</summary>
    public void Restore(WindowSize? size)
    {
        if (size is null)
        {
            return;
        }
        var area = SystemParameters.WorkArea;
        Width = Math.Clamp(size.Width, MinWidth, Math.Max(MinWidth, area.Width));
        Height = Math.Clamp(size.Height, MinHeight, Math.Max(MinHeight, area.Height));
        if (size.Maximized)
        {
            WindowState = WindowState.Maximized;
        }
    }

    private MainViewModel? Vm => DataContext as MainViewModel;

    // The log only grows: appending keeps the text selectable without rebuilding it
    private void OnLog(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.NewItems is null)
        {
            return;
        }

        foreach (string line in e.NewItems)
        {
            LogBox.AppendText(line + Environment.NewLine);
        }

        LogBox.ScrollToEnd();
    }

    // Cutting a write short can leave the curve half-applied; otherwise the port is released before the window goes
    protected override async void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        if (Vm is not { } vm || _released)
        {
            return;
        }

        if (vm.IsWriting)
        {
            e.Cancel = true;
            MessageBox.Show(
                this,
                Lang.T("app.writing"),
                "Charger & UPS Configurator",
                MessageBoxButton.OK,
                MessageBoxImage.Warning
            );
            return;
        }
        // A picture run is not the user's choice: the simulator would greet them next time
        if (!PictureRun.Active)
        {
            var bounds = WindowState == WindowState.Normal ? new Rect(Left, Top, Width, Height) : RestoreBounds;
            // Whole units: at 150% scaling the sizes come out as thirds
            var size = new WindowSize(
                Math.Round(bounds.Width),
                Math.Round(bounds.Height),
                WindowState == WindowState.Maximized
            );
            vm.SaveSettings(size);
        }
        if (!vm.IsConnected)
        {
            return;
        }

        e.Cancel = true;
        _released = true;
        await vm.ShutdownAsync();
        // A quick release finishes inside this Closing, and WPF refuses Close() until it returns: close on the next turn
        _ = Dispatcher.BeginInvoke(Close);
    }
}

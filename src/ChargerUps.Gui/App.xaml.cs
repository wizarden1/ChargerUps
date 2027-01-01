using System.Windows;
using System.Windows.Threading;
using ChargerUps.Gui.ViewModels.Shell;
using ChargerUps.Shared.Errors;
using ChargerUps.Shared.Text;

namespace ChargerUps.Gui;

public partial class App : Application
{
    private MainViewModel? _vm;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        DispatcherUnhandledException += OnUnhandled;
        var options = StartOptions.Parse(e.Args);
        var window = new MainWindow();
        try
        {
            // Pictures are the same on any computer: a picture run has ports of its own
            _vm = new MainViewModel(
                new WpfDialogs(window, unattended: options.Shots is not null),
                listPorts: options.Shots is null ? null : () => PictureRun.Ports
            )
            {
                Version = options.Shots is null ? AppVersion.Current : new AppVersion(AppVersion.Current.Number, ""),
            };
            // The last run's choices first, the command line wins over them; a picture run keeps to its own
            if (options.Shots is null)
            {
                window.Restore(_vm.LoadSettings().Window);
            }
            if (options.Map is { } map)
            {
                _vm.Connection.SelectedMap = _vm.Connection.Maps.FirstOrDefault(m => m.Name == map)
                    ?? _vm.Connection.SelectedMap;
            }

            if (options.Language is { } language)
            {
                _vm.Connection.SelectedLanguage = language;
            }

            window.DataContext = _vm;
            _vm.LogVersion();
            window.Show();
            if (options.Simulate is { } model)
            {
                await PictureRun.RunAsync(window, _vm, model, options.Shots);
            }
        }
        catch (Exception ex)
        {
            // Nothing to log into yet: a bug shows its stack here
            MessageBox.Show(
                ex is ChargerUpsException ? ex.Message : ex.ToString(),
                "Charger & UPS Configurator",
                MessageBoxButton.OK,
                MessageBoxImage.Error
            );
            Shutdown(1);
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        if (PictureRun.Active)
        {
            e.ApplicationExitCode = PictureRun.Passed && _vm?.Errors == 0 ? 0 : 1;
        }

        base.OnExit(e);
    }

    // A bug in a handler must not take the window down with the port open: log it, tell once, carry on
    private void OnUnhandled(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        e.Handled = true;
        if (_vm is not null)
        {
            _vm.ShowInternalError(Lang.T("app.handler"), e.Exception);
        }
        else
        {
            MessageBox.Show(
                e.Exception.ToString(),
                "Charger & UPS Configurator",
                MessageBoxButton.OK,
                MessageBoxImage.Error
            );
        }
    }
}

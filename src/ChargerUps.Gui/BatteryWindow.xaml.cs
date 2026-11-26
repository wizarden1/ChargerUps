using System.Windows;

namespace ChargerUps.Gui;

public partial class BatteryWindow : Window
{
    public BatteryWindow() => InitializeComponent();

    private void OnFill(object sender, RoutedEventArgs e) => DialogResult = true;
}

using System.ComponentModel;
using System.Windows.Controls;
using System.Windows.Data;
using ChargerUps.Gui.ViewModels.Monitor;
using ChargerUps.Gui.ViewModels.Shell;

namespace ChargerUps.Gui.Views;

public partial class MonitorView : UserControl
{
    private readonly Dictionary<string, DataGridTextColumn> _columns = new(StringComparer.OrdinalIgnoreCase);
    private MonitorViewModel? _monitor;

    public MonitorView()
    {
        InitializeComponent();
        DataContextChanged += (_, e) =>
        {
            if (_monitor is not null)
            {
                _monitor.PropertyChanged -= OnMonitorChanged;
            }

            _monitor = (e.NewValue as MainViewModel)?.Monitor;
            if (_monitor is not null)
            {
                _monitor.PropertyChanged += OnMonitorChanged;
            }

            BuildColumns();
            Chart.Attach(_monitor);
        };
    }

    private void OnMonitorChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MonitorViewModel.Columns))
        {
            BuildColumns();
        }
    }

    // A column stays the same object while its value stays ticked, so a width set by hand survives
    private void BuildColumns()
    {
        SampleGrid.Columns.Clear();
        foreach (var column in _monitor?.Columns ?? [])
        {
            if (!_columns.TryGetValue(column.Name, out var grid))
            {
                grid = new DataGridTextColumn
                {
                    Binding = new Binding($"[{column.Name}]") { Mode = BindingMode.OneWay },
                };
                _columns[column.Name] = grid;
            }
            grid.Header = new TextBlock { Text = column.Header, ToolTip = column.Name };
            SampleGrid.Columns.Add(grid);
        }
    }
}

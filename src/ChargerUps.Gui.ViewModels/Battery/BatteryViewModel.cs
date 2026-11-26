using ChargerUps.Battery.Library;
using ChargerUps.Battery.Plan;
using ChargerUps.Battery.Setting;
using ChargerUps.Gui.ViewModels.Shell;
using ChargerUps.Shared.Catalog;
using ChargerUps.Shared.Errors;
using ChargerUps.Shared.Text;
using CommunityToolkit.Mvvm.ComponentModel;

namespace ChargerUps.Gui.ViewModels.Battery;

/// <summary>
/// «Fit to a battery»: cell and layout → values for this charger. The dialog only fills «In profile»;
/// writing goes through the usual save, confirm, backup path.
/// </summary>
public sealed partial class BatteryViewModel : ObservableObject
{
    private readonly DeviceCatalog _catalog;
    private bool _updating;

    public BatteryViewModel(DeviceCatalog catalog, IReadOnlyList<CellSpec> cells)
    {
        if (cells.Count == 0)
        {
            throw new ArgumentException("No cells to pick from", nameof(cells));
        }

        _catalog = catalog;
        Cells = cells;
        Roles =
        [
            Role(ChargerRole.BoostVoltage, "battery.role.boost", TargetKind.Voltage),
            Role(ChargerRole.FloatVoltage, "battery.role.float", TargetKind.Voltage),
            Role(ChargerRole.CutoffVoltage, "battery.role.cutoff", TargetKind.Voltage),
            Role(ChargerRole.ChargeCurrent, "battery.role.charge", TargetKind.Current),
            Role(ChargerRole.TaperCurrent, "battery.role.taper", TargetKind.Current),
        ];
        SelectedCell = cells[0];
    }

    public string Title => Lang.T("battery.title", ("model", _catalog.Model));

    private BatteryRoleRow Role(ChargerRole role, string id, TargetKind kind) =>
        new(
            this,
            role,
            Lang.T(id),
            Lang.T(kind == TargetKind.Voltage ? "battery.v-per-cell" : "battery.a-per-battery"),
            kind
        );

    public IReadOnlyList<CellSpec> Cells { get; }
    public IReadOnlyList<BatteryRoleRow> Roles { get; }

    /// <summary>The last computed pick; null while the input cannot be planned.</summary>
    public BatterySetting? Result { get; private set; }

    [ObservableProperty]
    private CellSpec? _selectedCell;

    [ObservableProperty]
    private int _series = 1;

    [ObservableProperty]
    private int _parallel = 1;

    /// <summary>Ah of one cell or block; empty when unknown.</summary>
    [ObservableProperty]
    private string _capacity = "";

    [ObservableProperty]
    private string _info = "";

    /// <summary>The cell data are not verified against a datasheet.</summary>
    [ObservableProperty]
    private bool _infoWarning;

    [ObservableProperty]
    private string _messages = "";

    [ObservableProperty]
    private bool _canFill;

    // A new entry brings its own capacity; a base line has none and waits for input
    partial void OnSelectedCellChanged(CellSpec? value)
    {
        _updating = true;
        Capacity = value?.CapacityAh is { } c ? UiText.Number(c) : "";
        _updating = false;
        Update();
    }

    partial void OnSeriesChanged(int value) => Update();

    partial void OnParallelChanged(int value) => Update();

    partial void OnCapacityChanged(string value) => Update();

    internal void Update()
    {
        if (_updating || SelectedCell is not { } spec)
        {
            return;
        }
        _updating = true;
        try
        {
            var capacity = UiText.ParseNumber(Capacity) is { } c && c > 0 ? c : (double?)null;
            var plan = BatteryPlanner.Plan(spec, Math.Max(1, Series), Math.Max(1, Parallel), capacity, OwnChoices());
            Show(spec, BatteryMapper.ToDeviceSetting(_catalog, plan));
        }
        catch (Exception e)
        {
            Result = null;
            CanFill = false;
            // WPF swallows what a binding's setter throws, so a bug is shown here in full or it is never seen
            Messages =
                e is ChargerUpsException
                    ? Lang.T("battery.error", ("message", e.Message))
                    : Lang.T("battery.internal-error", ("error", e));
        }
        finally
        {
            _updating = false;
        }
    }

    // A blank field leaves the target to the library; anything but a positive number is marked on its row
    private PlanChoices OwnChoices()
    {
        var own = new Dictionary<ChargerRole, double>();
        foreach (var r in Roles)
        {
            r.OwnError = null;
            if (string.IsNullOrWhiteSpace(r.Own))
            {
                continue;
            }
            if (UiText.ParseNumber(r.Own) is { } v && v > 0)
            {
                own[r.Role] = v;
            }
            else
            {
                r.OwnError = Lang.T("battery.need-positive");
            }
        }
        double? Choice(ChargerRole role) => own.TryGetValue(role, out var v) ? v : null;
        return new PlanChoices(
            Choice(ChargerRole.BoostVoltage),
            Choice(ChargerRole.FloatVoltage),
            Choice(ChargerRole.CutoffVoltage),
            Choice(ChargerRole.ChargeCurrent),
            Choice(ChargerRole.TaperCurrent)
        );
    }

    private void Show(CellSpec spec, BatterySetting setting)
    {
        Result = setting;
        Info = BatteryTexts.Info(spec);
        InfoWarning = !spec.Verified;
        foreach (var r in Roles)
        {
            ShowRow(r, spec, setting);
        }
        Messages = string.Join(
            Environment.NewLine,
            BatteryTexts.Messages(setting, spec, Roles.ToDictionary(r => r.Role, r => r.Text))
        );
        CanFill = setting.CanApply;
    }

    // The row shows its worst device parameter
    private static void ShowRow(BatteryRoleRow r, CellSpec spec, BatterySetting setting)
    {
        var item = setting.Plan.Items.FirstOrDefault(i => i.Role == r.Role);
        var rows = setting.Rows.Where(x => x.Role == r.Role).ToList();
        r.Library = BatteryTexts.Library(item);
        // Lead-acid entries are 12 V blocks, not cells
        r.Unit =
            r.Kind == TargetKind.Voltage && spec.Unit == CellUnit.Block ? Lang.T("battery.v-per-block") : r.BaseUnit;
        r.Battery = item?.Value is { } v ? $"{UiText.Number(v)} {item.Unit}" : "";
        r.Device = string.Join(" · ", rows.Where(x => x.Value is not null).Select(x => UiText.Show(x.Value)));
        r.DeviceNames = string.Join("\n", rows.Select(x => $"{x.Name}: {x.Label}"));
        var worst = rows.OrderBy(x => Severity(x.Status)).FirstOrDefault();
        r.Status = worst is null ? "" : BatteryTexts.Status(worst);
        r.Blocks = rows.Any(x => x.Status is SettingStatus.Rejected or SettingStatus.Missing);
    }

    private static int Severity(SettingStatus s) =>
        s switch
        {
            SettingStatus.Rejected => 0,
            SettingStatus.Missing => 1,
            SettingStatus.Clamped => 2,
            SettingStatus.Unsupported => 3,
            SettingStatus.Ok => 4,
            _ => 5,
        };
}

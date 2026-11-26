using ChargerUps.Battery.Library;
using ChargerUps.Battery.Plan;
using ChargerUps.Battery.Setting;
using ChargerUps.Gui.ViewModels.Shell;
using ChargerUps.Shared.Catalog;
using ChargerUps.Shared.Data;
using static ChargerUps.Shared.Text.Lang;

namespace ChargerUps.Gui.ViewModels.Battery;

/// <summary>What the battery dialog says about a cell and a pick, in the user's words.</summary>
internal static class BatteryTexts
{
    public static string Info(CellSpec spec)
    {
        var per = T(spec.Unit == CellUnit.Block ? "battery.v-per-block" : "battery.v-per-cell");
        return (spec.Baseline ? T("battery.info-baseline") + " · " : "")
            + (spec.NominalV is { } n ? T("battery.info-nominal", ("volts", Number(n))) + " · " : "")
            + T("battery.info-limits", ("min", Number(spec.MinV)), ("max", Number(spec.MaxV)), ("per", per))
            + " · "
            + T(
                "battery.info-capacity",
                ("capacity", spec.CapacityAh is { } c ? $"{Number(c)} Ah" : T("battery.info-capacity-entered"))
            )
            + " · "
            + T("battery.info-source", ("source", T(spec.Verified ? "battery.verified" : "battery.unverified")))
            + (spec.Links.Count > 0 ? $" · {spec.Links[0]}" : "");
    }

    /// <summary>The library's figure for a target: amps, a C-rate, or both.</summary>
    public static string Library(PlanItem? item)
    {
        var library = item?.Library is { } amps ? Number(amps) : "—";
        if (item?.LibraryC is not { } rate)
        {
            return library;
        }
        return item.Library is not null ? $"{library} ({Number(rate)}C)" : $"{Number(rate)}C";
    }

    public static string Status(SettingRow row)
    {
        var limit = UiText.Show(row.Limit);
        return row.Status switch
        {
            SettingStatus.Ok => T(row.Reason == SettingReason.Step ? "battery.status.stepped" : "battery.status.ok"),
            SettingStatus.Clamped => T(
                row.Reason == SettingReason.RangeMax ? "battery.status.clamped-max" : "battery.status.clamped-min",
                ("limit", limit)
            ),
            SettingStatus.Rejected => row.Reason switch
            {
                SettingReason.RangeMin => T("battery.status.below", ("limit", limit)),
                SettingReason.RangeMax => T("battery.status.above", ("limit", limit)),
                SettingReason.Rule => T("battery.status.rule", ("limit", limit)),
                _ => T("battery.status.rejected"),
            },
            SettingStatus.Missing => T("battery.status.missing"),
            SettingStatus.Unsupported => T("battery.status.unsupported"),
            _ => T("battery.status.fixed"),
        };
    }

    /// <summary>Everything that decides whether to trust the result, worst first.</summary>
    /// <param name="targets">How the dialog names each target.</param>
    public static IEnumerable<string> Messages(
        BatterySetting setting,
        CellSpec spec,
        IReadOnlyDictionary<ChargerRole, string> targets
    )
    {
        var plan = setting.Plan;
        return
        [
            .. plan.Errors.Select(e => Error(e, targets)),
            .. plan.Warnings.Select(Warning),
            .. TempComp(plan.TempComp, spec),
            .. Fixed(setting),
            .. setting.Notes.Select(n => T("battery.note", ("text", n.Text))),
        ];
    }

    private static string Error(PlanMessage e, IReadOnlyDictionary<ChargerRole, string> targets)
    {
        string Target(ChargerRole? role) => role is { } r ? targets.GetValueOrDefault(r, DataSpelling.Of(r)) : "";
        return e.Code switch
        {
            PlanCode.AboveMax => T("battery.error.above", ("target", Target(e.Role)), ("limit", UiText.Show(e.Limit))),
            PlanCode.BelowMin => T("battery.error.below", ("target", Target(e.Role)), ("limit", UiText.Show(e.Limit))),
            PlanCode.Order => T("battery.error.order", ("target", Target(e.Role)), ("other", Target(e.Other))),
            _ => T("battery.error", ("message", e.Message)),
        };
    }

    private static string Warning(PlanMessage w) =>
        w.Code switch
        {
            PlanCode.Baseline => T("battery.warning.baseline", ("note", w.Note)),
            PlanCode.CapacityNeeded => T("battery.warning.capacity"),
            PlanCode.Unverified => T("battery.warning.unverified", ("note", w.Note)),
            PlanCode.ChargeTempUnknown => T("battery.warning.temp-unknown"),
            PlanCode.ChargeTempMin => T("battery.warning.temp-min", ("limit", UiText.Show(w.Limit))),
            _ => T("battery.warning", ("message", w.Message)),
        };

    private static IEnumerable<string> TempComp(TempComp? compensation, CellSpec spec)
    {
        if (compensation is not { } tc)
        {
            yield break;
        }
        var per = T(spec.Unit == CellUnit.Block ? "battery.per-block" : "battery.per-cell");
        var element = tc.PerElement2V is { } e2 ? " " + T("battery.tc-element", ("mv", Number(e2))) : "";
        yield return T("battery.tc", ("mv", Number(tc.PerUnit)), ("per", per), ("element", element));
    }

    private static IEnumerable<string> Fixed(BatterySetting setting)
    {
        var rows = setting.Rows.Where(r => r.Status == SettingStatus.Fixed).ToList();
        if (rows.Count == 0)
        {
            yield break;
        }
        yield return T(
            setting.Plan.Class == ChemistryClass.Lithium ? "battery.fixed-lithium" : "battery.fixed-lead",
            ("values", string.Join("; ", rows.Select(f => $"{f.Label} = {UiText.Show(f.Value)}")))
        );
    }

    private static string Number(double value) => UiText.Number(value);
}

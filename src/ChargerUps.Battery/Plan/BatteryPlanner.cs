using ChargerUps.Battery.Library;
using ChargerUps.Shared.Catalog;
using ChargerUps.Shared.Data;
using ChargerUps.Shared.Errors;
using ChargerUps.Shared.Text;

namespace ChargerUps.Battery.Plan;

/// <summary>Battery-level targets from a cell and its layout; knows nothing about any charger.</summary>
public static class BatteryPlanner
{
    private const int MaxSeries = 200;
    private const int MaxParallel = 100;

    private static readonly TargetDef[] Targets =
    [
        new(ChargerRole.BoostVoltage, TargetKind.Voltage, SafeDirection.Down, o => o.ChargeV, c => c.ChargeV),
        new(ChargerRole.FloatVoltage, TargetKind.Voltage, SafeDirection.Down, o => o.FloatV, c => c.FloatV),
        new(ChargerRole.CutoffVoltage, TargetKind.Voltage, SafeDirection.Up, o => o.CutoffV, c => c.CutoffV),
        new(
            ChargerRole.ChargeCurrent,
            TargetKind.Current,
            SafeDirection.Down,
            o => o.ChargeA,
            c => c.ChargeA,
            c => c.ChargeC
        ),
        // Ending a little earlier or later only changes how full the battery gets
        new(
            ChargerRole.TaperCurrent,
            TargetKind.Current,
            SafeDirection.Either,
            o => o.TaperA,
            c => c.TaperA,
            c => c.TaperC
        ),
    ];

    /// <param name="capacityAh">Capacity of one entry; required for a base line, overrides the library for a worn cell.</param>
    public static BatteryPlan Plan(
        CellSpec cell,
        int series,
        int parallel = 1,
        double? capacityAh = null,
        PlanChoices? own = null
    )
    {
        if (series is < 1 or > MaxSeries)
        {
            throw new ChargerUpsException(new Phrase("battery.plan.series", ("max", MaxSeries)));
        }
        if (parallel is < 1 or > MaxParallel)
        {
            throw new ChargerUpsException(new Phrase("battery.plan.parallel", ("max", MaxParallel)));
        }
        own ??= new PlanChoices();
        var capacity = capacityAh ?? cell.CapacityAh;
        var items = Targets
            .Select(t =>
                t.Kind == TargetKind.Voltage
                    ? VoltageItem(t, cell, own, series)
                    : CurrentItem(t, cell, own, parallel, capacity)
            )
            .ToList();
        List<PlanMessage> errors =
        [
            .. CellLimits(cell, items),
            .. VoltageOrder(items),
            .. CurrentLimit(cell, items, capacity, parallel),
        ];
        return new BatteryPlan(
            cell,
            series,
            parallel,
            cell.Class,
            capacity,
            TempCompOf(cell),
            items,
            errors,
            [.. Warnings(cell, capacity)]
        );
    }

    // A voltage is chosen per cell; the battery takes it times the cells in series
    private static PlanItem VoltageItem(TargetDef target, CellSpec cell, PlanChoices own, int series)
    {
        var mine = target.Own(own);
        var library = target.Given(cell);
        var perCell = mine ?? library;
        double? battery = perCell is { } v ? Math.Round(v * series, 4) : null;
        return new PlanItem(
            target.Role,
            target.Kind,
            perCell,
            battery,
            library,
            null,
            "V",
            SourceOf(battery, mine),
            target.Safe
        );
    }

    // A current is chosen for the battery; each parallel string takes its share
    private static PlanItem CurrentItem(
        TargetDef target,
        CellSpec cell,
        PlanChoices own,
        int parallel,
        double? capacity
    )
    {
        var mine = target.Own(own);
        var given = target.Given(cell);
        var asRate = target.Rate?.Invoke(cell);
        // C-rate as the library gives it, shown even before a capacity is known
        var rate = given is null ? asRate : null;
        double? library = Amps(given, asRate, capacity) is { } a ? Math.Round(a * parallel, 4) : null;
        var battery = mine ?? library;
        double? perCell = battery is { } b ? Math.Round(b / parallel, 4) : null;
        return new PlanItem(
            target.Role,
            target.Kind,
            perCell,
            battery,
            library,
            rate,
            "A",
            SourceOf(battery, mine),
            target.Safe
        );
    }

    private static PlanSource? SourceOf(double? value, double? mine) =>
        value is null ? null
        : mine is null ? PlanSource.Library
        : PlanSource.Manual;

    // Own values must stay inside the cell's absolute limits; the library was checked on load
    private static IEnumerable<PlanMessage> CellLimits(CellSpec cell, List<PlanItem> items)
    {
        foreach (var item in items.Where(i => i.Kind == TargetKind.Voltage && i.PerCell is not null))
        {
            var role = DataSpelling.Of(item.Role);
            if (item.PerCell > cell.MaxV)
            {
                yield return new(
                    PlanCode.AboveMax,
                    new Phrase("battery.plan.above-max", ("role", role), ("value", item.PerCell), ("limit", cell.MaxV)),
                    Role: item.Role,
                    Limit: cell.MaxV
                );
            }
            if (item.PerCell < cell.MinV)
            {
                yield return new(
                    PlanCode.BelowMin,
                    new Phrase("battery.plan.below-min", ("role", role), ("value", item.PerCell), ("limit", cell.MinV)),
                    Role: item.Role,
                    Limit: cell.MinV
                );
            }
        }
    }

    private static IEnumerable<PlanMessage> VoltageOrder(List<PlanItem> items)
    {
        var boost = Target(items, ChargerRole.BoostVoltage).PerCell;
        var floating = Target(items, ChargerRole.FloatVoltage).PerCell;
        var cutoff = Target(items, ChargerRole.CutoffVoltage).PerCell;
        if (floating > boost)
        {
            yield return new(
                PlanCode.Order,
                new Phrase("battery.plan.float-above-charge"),
                Role: ChargerRole.FloatVoltage,
                Other: ChargerRole.BoostVoltage
            );
        }
        if (cutoff >= floating)
        {
            yield return new(
                PlanCode.Order,
                new Phrase("battery.plan.cutoff-above-float"),
                Role: ChargerRole.CutoffVoltage,
                Other: ChargerRole.FloatVoltage
            );
        }
    }

    private static IEnumerable<PlanMessage> CurrentLimit(
        CellSpec cell,
        List<PlanItem> items,
        double? capacity,
        int parallel
    )
    {
        var charge = Target(items, ChargerRole.ChargeCurrent).Value;
        if (Amps(cell.MaxChargeA, cell.MaxChargeC, capacity) is { } maxA && charge > maxA * parallel)
        {
            var limit = maxA * parallel;
            yield return new(
                PlanCode.AboveMax,
                new Phrase("battery.plan.current", ("value", charge), ("limit", limit), ("parallel", parallel)),
                Role: ChargerRole.ChargeCurrent,
                Limit: limit
            );
        }
    }

    private static IEnumerable<PlanMessage> Warnings(CellSpec cell, double? capacity)
    {
        if (cell.Baseline)
        {
            yield return new(
                PlanCode.Baseline,
                new Phrase("battery.plan.baseline", ("model", cell.Model)),
                Note: cell.SourceNote
            );
        }
        else if (!cell.Verified)
        {
            yield return new(
                PlanCode.Unverified,
                new Phrase("battery.plan.unverified", ("model", cell.Model)),
                Note: cell.SourceNote
            );
        }
        var ratesOnly =
            (cell.ChargeA is null && cell.ChargeC is not null)
            || (cell.TaperA is null && cell.TaperC is not null)
            || (cell.MaxChargeA is null && cell.MaxChargeC is not null);
        if (ratesOnly && (capacity is null or 0d))
        {
            yield return new(PlanCode.CapacityNeeded, new Phrase("battery.plan.capacity"));
        }
        yield return cell.ChargeTempMinC is { } tmin
            ? new(PlanCode.ChargeTempMin, new Phrase("battery.plan.temp-min", ("limit", tmin)), Limit: tmin)
            : new(PlanCode.ChargeTempUnknown, new Phrase("battery.plan.temp-unknown"));
    }

    // A lead-acid block of nominal V volts holds V/2 elements of 2 V
    private static TempComp? TempCompOf(CellSpec cell)
    {
        if (cell.TempCompMvPerC is not { } perUnit)
        {
            return null;
        }
        double? perElement =
            cell.Class == ChemistryClass.LeadAcid && cell.NominalV is { } nominal and not 0d
                ? Math.Round(perUnit / (nominal / 2), 3)
                : null;
        return new TempComp(perUnit, perElement);
    }

    private static PlanItem Target(List<PlanItem> items, ChargerRole role) => items.Single(i => i.Role == role);

    // Amps per entry: given in A, or a C-rate times the capacity of the battery being charged
    private static double? Amps(double? given, double? rate, double? capacityAh) =>
        given ?? (rate is { } c && capacityAh is { } cap and not 0d ? Math.Round(c * cap, 4) : null);
}

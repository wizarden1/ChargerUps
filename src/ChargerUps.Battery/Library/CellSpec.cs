using System.Globalization;
using ChargerUps.Shared.Catalog;

namespace ChargerUps.Battery.Library;

/// <summary>
/// One library entry: the smallest unit you connect (a lithium cell, a 12 V lead-acid block). Volts per entry;
/// currents as given, in amps or as a C-rate; null where the datasheet says nothing.
/// </summary>
public sealed record CellSpec
{
    public required string Id { get; init; }
    public bool Baseline { get; init; }
    public required string Chemistry { get; init; }
    public required ChemistryClass Class { get; init; }
    public CellUnit Unit => Class == ChemistryClass.LeadAcid ? CellUnit.Block : CellUnit.Cell;
    public required string Manufacturer { get; init; }
    public required string Model { get; init; }
    public double? CapacityAh { get; init; }
    public double? NominalV { get; init; }
    public double MaxV { get; init; }
    public double MinV { get; init; }
    public double? ChargeV { get; init; }
    public double? FloatV { get; init; }
    public double? CutoffV { get; init; }
    public double? ChargeA { get; init; }
    public double? ChargeC { get; init; }
    public double? MaxChargeA { get; init; }
    public double? MaxChargeC { get; init; }
    public double? TaperA { get; init; }
    public double? TaperC { get; init; }
    public double? ChargeTempMinC { get; init; }
    public double? ChargeTempMaxC { get; init; }
    public double? TempCompMvPerC { get; init; }
    public bool Verified { get; init; }
    public string SourceNote { get; init; } = "";
    public IReadOnlyList<string> Links { get; init; } = [];
    public string File { get; init; } = "";

    public override string ToString() =>
        Baseline
            ? $"{Model} · Base line"
            : string.Create(CultureInfo.InvariantCulture, $"{Chemistry} · {Manufacturer} {Model} · {CapacityAh} Ah");
}

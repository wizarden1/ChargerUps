using System.Text.Json;

namespace ChargerUps.Battery.Library;

/// <summary>A library entry that passed CellCheck, as a cell.</summary>
internal static class CellSpecReader
{
    public static CellSpec Read(JsonElement raw, string file)
    {
        var chemistry = CellJson.Text(raw, "chemistry")!;
        var source = raw.GetProperty("source");
        double? Number(string name) => CellJson.Number(raw, name);
        return new CellSpec
        {
            Id = CellJson.Text(raw, "id")!,
            Baseline = raw.TryGetProperty("baseline", out var baseline) && baseline.ValueKind == JsonValueKind.True,
            Chemistry = chemistry,
            Class = CellLibrary.ClassOf[chemistry],
            Manufacturer = CellJson.Text(raw, "manufacturer")!,
            Model = CellJson.Text(raw, "model")!,
            CapacityAh = Number("capacityAh"),
            NominalV = Number("nominalV"),
            MaxV = Number("maxV")!.Value,
            MinV = Number("minV")!.Value,
            ChargeV = Number("chargeV"),
            FloatV = Number("floatV"),
            CutoffV = Number("cutoffV"),
            ChargeA = Number("chargeA"),
            ChargeC = Number("chargeC"),
            MaxChargeA = Number("maxChargeA"),
            MaxChargeC = Number("maxChargeC"),
            TaperA = Number("taperA"),
            TaperC = Number("taperC"),
            ChargeTempMinC = Number("chargeTempMinC"),
            ChargeTempMaxC = Number("chargeTempMaxC"),
            TempCompMvPerC = Number("tempCompMvPerC"),
            Verified = source.GetProperty("verified").GetBoolean(),
            SourceNote = CellJson.Text(source, "note") ?? "",
            Links = Links(source),
            File = file,
        };
    }

    private static List<string> Links(JsonElement source) =>
        source.TryGetProperty("links", out var links) && links.ValueKind == JsonValueKind.Array
            ? [.. links.EnumerateArray().Select(x => x.GetString() ?? "").Where(x => x != "")]
            : [];
}

using System.Text.Json;

namespace ChargerUps.Battery.Library;

/// <summary>What is wrong with one library entry as written; nothing means it is usable.</summary>
internal static class CellCheck
{
    // Units are part of the field name, so "230Ah" for a current cannot slip in
    private static readonly string[] Fields =
    [
        "id",
        "baseline",
        "chemistry",
        "manufacturer",
        "model",
        "capacityAh",
        "nominalV",
        "maxV",
        "minV",
        "chargeV",
        "floatV",
        "cutoffV",
        "chargeA",
        "chargeC",
        "maxChargeA",
        "maxChargeC",
        "taperA",
        "taperC",
        "chargeTempMinC",
        "chargeTempMaxC",
        "tempCompMvPerC",
        "source",
    ];

    private static readonly string[] NumberFields =
    [
        .. Fields.Where(f =>
            f.EndsWith('V') || f.EndsWith('A') || f.EndsWith('C') || f.EndsWith("Ah", StringComparison.Ordinal)
        ),
    ];

    private static readonly string[] Names = ["id", "chemistry", "manufacturer", "model"];
    private static readonly string[] Voltages = ["nominalV", "chargeV", "floatV", "cutoffV"];
    private static readonly string[] Currents = ["charge", "maxCharge", "taper"];

    public static List<string> Problems(JsonElement raw)
    {
        var notNumbers = NumberFields
            .Where(f =>
                raw.TryGetProperty(f, out var v) && v.ValueKind is not (JsonValueKind.Null or JsonValueKind.Number)
            )
            .ToList();
        var numbers = NumberFields.ToDictionary(f => f, f => CellJson.Number(raw, f));
        var baseline = raw.TryGetProperty("baseline", out var b) ? b.ValueKind : JsonValueKind.Undefined;
        return
        [
            .. raw.EnumerateObject().Where(p => !Fields.Contains(p.Name)).Select(p => $"unknown field '{p.Name}'"),
            .. Names.Where(f => string.IsNullOrEmpty(CellJson.Text(raw, f))).Select(f => $"'{f}' is missing"),
            .. Chemistry(CellJson.Text(raw, "chemistry")),
            .. notNumbers.Select(f => $"{f} must be a number"),
            .. Baseline(baseline),
            .. Required(baseline, numbers, notNumbers),
            .. Positive(numbers),
            .. VoltageOrder(numbers),
            .. AmpsOrRates(numbers),
            .. Temperatures(numbers),
            .. Source(raw),
        ];
    }

    private static IEnumerable<string> Chemistry(string? chemistry)
    {
        if (!string.IsNullOrEmpty(chemistry) && !CellLibrary.ClassOf.ContainsKey(chemistry))
        {
            yield return $"unknown chemistry '{chemistry}' (known: {string.Join(", ", CellLibrary.ClassOf.Keys)})";
        }
    }

    private static IEnumerable<string> Baseline(JsonValueKind baseline)
    {
        if (
            baseline is not (JsonValueKind.Undefined or JsonValueKind.Null or JsonValueKind.True or JsonValueKind.False)
        )
        {
            yield return "baseline must be true or false";
        }
    }

    // A base line describes a chemistry, not a product: capacity comes from the user
    private static IEnumerable<string> Required(
        JsonValueKind baseline,
        Dictionary<string, double?> numbers,
        List<string> notNumbers
    )
    {
        string[] required = baseline == JsonValueKind.True ? ["maxV", "minV"] : ["capacityAh", "maxV", "minV"];
        return required.Where(f => numbers[f] is null && !notNumbers.Contains(f)).Select(f => $"'{f}' is missing");
    }

    // Temperatures and the compensation slope may be zero or below
    private static IEnumerable<string> Positive(Dictionary<string, double?> numbers) =>
        numbers
            .Where(n =>
                n.Value <= 0 && !n.Key.StartsWith("chargeTemp", StringComparison.Ordinal) && n.Key != "tempCompMvPerC"
            )
            .Select(n => $"'{n.Key}' must be above zero");

    private static IEnumerable<string> VoltageOrder(Dictionary<string, double?> n)
    {
        if (n["minV"] is { } min && n["maxV"] is { } max)
        {
            if (min >= max)
            {
                yield return "minV must be below maxV";
            }
            foreach (var f in Voltages.Where(v => n[v] is { } x && (x < min || x > max)))
            {
                yield return $"{f} is outside minV..maxV";
            }
        }
        if (n["floatV"] > n["chargeV"])
        {
            yield return "floatV must not exceed chargeV";
        }
        foreach (
            var (low, high) in new[] { ("cutoffV", "floatV"), ("cutoffV", "chargeV") }.Where(p =>
                n[p.Item1] >= n[p.Item2]
            )
        )
        {
            yield return $"{low} must be below {high}";
        }
    }

    private static IEnumerable<string> AmpsOrRates(Dictionary<string, double?> n) =>
        Currents
            .Where(c => n[c + "A"] is not null && n[c + "C"] is not null)
            .Select(c => $"give {c}A or {c}C, not both");

    private static IEnumerable<string> Temperatures(Dictionary<string, double?> n)
    {
        if (n["chargeTempMinC"] >= n["chargeTempMaxC"])
        {
            yield return "chargeTempMinC must be below chargeTempMaxC";
        }
    }

    private static IEnumerable<string> Source(JsonElement raw)
    {
        if (!raw.TryGetProperty("source", out var source) || source.ValueKind != JsonValueKind.Object)
        {
            yield return "'source' is missing: say where the numbers come from";
        }
        else if (
            !source.TryGetProperty("verified", out var verified)
            || verified.ValueKind is not (JsonValueKind.True or JsonValueKind.False)
        )
        {
            yield return "source.verified must be true or false";
        }
    }
}

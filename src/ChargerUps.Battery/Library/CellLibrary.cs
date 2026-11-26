using System.Text.Json;
using ChargerUps.Shared.Catalog;
using ChargerUps.Shared.Data;
using ChargerUps.Shared.Errors;
using ChargerUps.Shared.Text;

namespace ChargerUps.Battery.Library;

public static class CellLibrary
{
    public static string DefaultDir => DataPaths.Get("library");

    public static readonly IReadOnlyDictionary<string, ChemistryClass> ClassOf = new Dictionary<string, ChemistryClass>
    {
        ["LTO"] = ChemistryClass.Lithium,
        ["LFP"] = ChemistryClass.Lithium,
        ["Li-ion"] = ChemistryClass.Lithium,
        ["NMC"] = ChemistryClass.Lithium,
        ["NCA"] = ChemistryClass.Lithium,
        ["LCO"] = ChemistryClass.Lithium,
        ["LMO"] = ChemistryClass.Lithium,
        ["AGM"] = ChemistryClass.LeadAcid,
        ["GEL"] = ChemistryClass.LeadAcid,
        ["Flooded"] = ChemistryClass.LeadAcid,
    };

    /// <summary>Entries with problems, for checking the library after editing it by hand; empty means all is well.</summary>
    public static IReadOnlyList<LibraryProblem> Check(string? dir = null) =>
        [.. Read(dir ?? DefaultDir).SelectMany(e => e.Problems.Select(p => new LibraryProblem(e.File, e.Id, p)))];

    /// <summary>Usable entries, base lines first. A broken entry is skipped and reported, so one typo does not take the library down.</summary>
    public static IReadOnlyList<CellSpec> Load(string? dir = null, ICollection<string>? skipped = null)
    {
        var specs = new List<CellSpec>();
        foreach (var e in Read(dir ?? DefaultDir))
        {
            if (e.Problems.Count > 0)
            {
                skipped?.Add($"{e.File} '{e.Id}': {string.Join("; ", e.Problems)}");
                continue;
            }
            specs.Add(CellSpecReader.Read(e.Raw, e.File));
        }
        return
        [
            .. specs
                .OrderBy(s => !s.Baseline)
                .ThenBy(s => s.Chemistry, StringComparer.OrdinalIgnoreCase)
                .ThenBy(s => s.Manufacturer, StringComparer.OrdinalIgnoreCase)
                .ThenBy(s => s.Model, StringComparer.OrdinalIgnoreCase),
        ];
    }

    public static CellSpec Get(string id, string? dir = null) =>
        Load(dir).FirstOrDefault(s => s.Id == id)
        ?? throw new ChargerUpsException(new Phrase("library.no-cell", ("id", id)));

    private static List<CellEntry> Read(string dir)
    {
        if (!Directory.Exists(dir))
        {
            return [];
        }
        var entries = new List<CellEntry>();
        var seen = new Dictionary<string, string>();
        foreach (var path in Directory.GetFiles(dir, "cells*.json").Order(StringComparer.OrdinalIgnoreCase))
        {
            var file = Path.GetFileName(path);
            foreach (var raw in RawEntries(path))
            {
                var problems = CellCheck.Problems(raw);
                var id = CellJson.Text(raw, "id") ?? "";
                if (id != "" && !seen.TryAdd(id, file))
                {
                    problems.Add($"duplicate id, first in {seen[id]}");
                }
                entries.Add(new CellEntry(file, id, raw, problems));
            }
        }
        return entries;
    }

    // A file without a 'cells' list is not a library file and is passed over
    private static List<JsonElement> RawEntries(string path)
    {
        using var doc = DataFile.Load(path, "file.library", text => JsonDocument.Parse(text));
        if (
            doc.RootElement.ValueKind != JsonValueKind.Object
            || !doc.RootElement.TryGetProperty("cells", out var cells)
        )
        {
            return [];
        }
        if (cells.ValueKind != JsonValueKind.Array)
        {
            throw new ChargerUpsException(new Phrase("library.cells-not-list", ("path", path)));
        }
        var entries = new List<JsonElement>();
        foreach (var raw in cells.EnumerateArray())
        {
            if (raw.ValueKind != JsonValueKind.Object)
            {
                throw new ChargerUpsException(new Phrase("library.entry-not-object", ("path", path)));
            }
            entries.Add(raw.Clone());
        }
        return entries;
    }
}

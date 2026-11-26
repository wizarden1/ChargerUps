using ChargerUps.Shared.Errors;
using ChargerUps.Shared.Text;

namespace ChargerUps.Shared.Data;

/// <summary>
/// What the program reads (maps, lang, library) sits in data\ next to it: the build copies it there.
/// A host that loads these libraries from another folder (pwsh and the module) finds data\ next to them instead.
/// CHARGERUPS_DATA points elsewhere, ahead of both.
/// </summary>
public static class DataPaths
{
    private static readonly Lazy<string> RootPath = new(FindRoot);

    public static string Root => RootPath.Value;

    public static string Get(string child) => Path.Combine(Root, child);

    // A single-file app has no location for this library: the app's own folder serves it first
    private static string FindRoot() =>
        Find(
            Environment.GetEnvironmentVariable("CHARGERUPS_DATA"),
            [AppContext.BaseDirectory, Path.GetDirectoryName(typeof(DataPaths).Assembly.Location)]
        ) ?? throw new ChargerUpsException(new Phrase("data.no-root", ("dir", AppContext.BaseDirectory)));

    /// <summary>The configured folder as given; otherwise data\ in the first of the places that has data\maps.</summary>
    internal static string? Find(string? configured, IEnumerable<string?> places) =>
        !string.IsNullOrEmpty(configured)
            ? Path.GetFullPath(configured)
            : places
                .Where(p => !string.IsNullOrEmpty(p))
                .Select(p => Path.Combine(p!, "data"))
                .FirstOrDefault(d => Directory.Exists(Path.Combine(d, "maps")));
}

using System.Reflection;

namespace ChargerUps.Gui.ViewModels.Shell;

/// <summary>What this build is: the publish script writes the version and git's commit into every assembly of the program.</summary>
public sealed record AppVersion(string Version, string Commit)
{
    private const int ShortCommit = 7;

    public static AppVersion Current { get; } =
        Parse(
            typeof(AppVersion)
                .Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()
                ?.InformationalVersion
                ?? ""
        );

    /// <summary>"1.1.0": what a release is known by, without the marks of a build in between.</summary>
    public string Number => Version.Split('-')[0];

    /// <summary>"1.1.0 (ffe6674)", or the version alone in a build made outside git.</summary>
    public override string ToString() => Commit.Length > 0 ? $"{Version} ({Commit})" : Version;

    /// <summary>"1.1.0-1-dirty+ffe6674…", as .NET puts them together; no commit in a build made outside git.</summary>
    internal static AppVersion Parse(string informational)
    {
        var parts = informational.Split('+', 2);
        var commit = parts.Length > 1 ? parts[1] : "";
        return new(parts[0], commit.Length > ShortCommit ? commit[..ShortCommit] : commit);
    }
}

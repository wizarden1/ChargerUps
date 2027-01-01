using System.Text.Json;
using System.Text.RegularExpressions;
using ChargerUps.Gui.ViewModels.Settings;
using ChargerUps.Gui.ViewModels.Shell;
using ChargerUps.ModbusMap.Driver;
using ChargerUps.Shared.Data;
using ChargerUps.Shared.Text;
using Xunit;

namespace ChargerUps.Gui.Tests;

/// <summary>The program holds ids only; every language file gives every id, with the same named values.</summary>
public sealed partial class LanguageFileTests
{
    private static readonly string Src = Path.Combine(RepositoryRoot(), "src");

    private static Dictionary<string, Dictionary<string, string>> Files() =>
        Directory
            .GetFiles(DataPaths.Get("lang"), "*.json")
            .ToDictionary(
                f => Path.GetFileNameWithoutExtension(f),
                f => JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(f))!
            );

    [Fact]
    public void Every_language_has_every_id_with_the_same_named_values()
    {
        var files = Files();
        Assert.Contains("ru", files.Keys);
        Assert.Contains("en", files.Keys);
        var ids = files.Values.SelectMany(f => f.Keys).ToHashSet();
        foreach (var (language, words) in files)
        {
            Assert.Empty(ids.Except(words.Keys).Select(id => $"{language}: {id}"));
        }
        foreach (var id in ids)
        {
            var slots = files.Values.Select(f => string.Join(",", Slot().Matches(f[id]).Select(m => m.Value).Order()));
            Assert.Single(slots.Distinct());
        }
    }

    [Fact]
    public void Every_id_the_program_uses_is_in_the_files()
    {
        var known = Files()["en"];
        var used = new List<string>();
        var prefixes = new List<string>();
        // The window's projects: below them the ids are the map's and the core's own
        var window = new[] { "ChargerUps.Gui", "ChargerUps.Gui.ViewModels" }.SelectMany(p =>
            Directory.EnumerateFiles(Path.Combine(Src, p), "*.*", SearchOption.AllDirectories)
        );
        foreach (var path in window.Where(Ours))
        {
            var text = File.ReadAllText(path);
            if (path.EndsWith(".xaml", StringComparison.Ordinal))
            {
                used.AddRange(XamlId().Matches(text).Select(m => m.Groups[1].Value));
                prefixes.AddRange(XamlWord().Matches(text).Select(m => m.Groups[1].Value));
            }
            else
            {
                used.AddRange(CodeId().Matches(text).Select(m => m.Groups[1].Value).Where(LooksLikeId));
            }
        }
        // Below the window an id is a phrase's: a dotted literal in one of the files' namespaces
        var spaces = known.Keys.Select(k => k.Split('.')[0]).ToHashSet();
        foreach (var path in Directory.EnumerateFiles(Src, "*.cs", SearchOption.AllDirectories).Where(Ours))
        {
            used.AddRange(
                CodeId()
                    .Matches(File.ReadAllText(path))
                    .Select(m => m.Groups[1].Value)
                    .Where(id => LooksLikeId(id) && spaces.Contains(id.Split('.')[0]))
            );
        }
        // Built from a number or a name: the transport's refusal codes and the drivers' log events
        used.AddRange(Enumerable.Range(1, 6).Select(c => $"modbus.code.{c}").Append("modbus.code.other"));
        used.AddRange(["log.LogNoLabels", "log.LogBlockRefused"]);
        // Values shown through a prefix: every value the window offers has its word
        used.AddRange(new MainViewModel(new FakeDialogs()).Monitor.ChartWindows.Select(w => $"chart.window.{w}"));
        used.AddRange(
            new[]
            {
                SettingsViewModel.ShowAll,
                SettingsViewModel.ShowInProfile,
                SettingsViewModel.ShowDiffering,
            }.Select(s => $"settings.shows.{s}")
        );
        used.Add($"settings.sections.{SettingsViewModel.AllSections}");
        used.Add($"settings.option.{SettingRowViewModel.NotInProfile}");
        used.AddRange(SettingRowViewModel.Statuses.Select(s => $"settings.status.{s}"));
        used.Add($"address.{Lang.Auto}");
        used.AddRange(Enum.GetValues<ConnectionKind>().Select(k => $"conn.kind.{k}"));
        used.Add($"conn.port.{PortItem.None.Device}");
        used.AddRange(MapDevice.CanAdapters.Select(a => $"conn.adapter.{a}"));
        used.AddRange(Files().Keys.Append(Lang.Auto).Select(l => $"language.{l}"));

        Assert.NotEmpty(used);
        var missing = used.Distinct().Where(id => !known.ContainsKey(id)).ToList();
        Assert.Empty(missing);
        var unused = prefixes
            .Distinct()
            .Where(p => !known.Keys.Any(k => k.StartsWith(p + ".", StringComparison.Ordinal)))
            .ToList();
        Assert.Empty(unused);
    }

    [Fact]
    public void No_text_in_a_language_is_left_in_the_code()
    {
        var found = new List<string>();
        foreach (var path in Directory.EnumerateFiles(Src, "*.*", SearchOption.AllDirectories).Where(Ours))
        {
            var text = File.ReadAllText(path);
            var values = path.EndsWith(".xaml", StringComparison.Ordinal)
                ? XamlValue().Matches(XamlComment().Replace(text, "")).Select(m => m.Value)
                : CodeString().Matches(LineComment().Replace(text, "")).Select(m => m.Value);
            found.AddRange(values.Where(v => Cyrillic().IsMatch(v)).Select(v => $"{Path.GetFileName(path)}: {v}"));
        }
        Assert.Empty(found);
    }

    private static bool Ours(string path) =>
        (path.EndsWith(".cs", StringComparison.Ordinal) || path.EndsWith(".xaml", StringComparison.Ordinal))
        && !path.Split(Path.DirectorySeparatorChar).Any(p => p is "bin" or "obj");

    // A dotted lower-case word that is not a file name
    private static bool LooksLikeId(string s) =>
        !new[] { ".json", ".csv", ".png", ".txt", ".exe" }.Any(e => s.EndsWith(e, StringComparison.Ordinal));

    [GeneratedRegex(@"\{(\w+)\}")]
    private static partial Regex Slot();

    [GeneratedRegex(@"\{l:T ([^}\s,]+)\}")]
    private static partial Regex XamlId();

    // The tests run from bin\..., several levels below the repository root
    private static string RepositoryRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "global.json")))
            {
                return dir.FullName;
            }
        }
        throw new InvalidOperationException($"global.json is not above {AppContext.BaseDirectory}");
    }

    [GeneratedRegex(@"\{l:Word ([^}\s,]+)")]
    private static partial Regex XamlWord();

    [GeneratedRegex(@"""([a-z][a-z0-9-]*(?:\.[a-z0-9*—-]+)+)""")]
    private static partial Regex CodeId();

    [GeneratedRegex(@"""(?:[^""\\\n]|\\.)*""")]
    private static partial Regex CodeString();

    [GeneratedRegex(@"(?m)^\s*//.*$")]
    private static partial Regex LineComment();

    [GeneratedRegex(@"=""[^""]*""")]
    private static partial Regex XamlValue();

    [GeneratedRegex(@"<!--.*?-->", RegexOptions.Singleline)]
    private static partial Regex XamlComment();

    [GeneratedRegex("[А-Яа-яЁё]")]
    private static partial Regex Cyrillic();
}

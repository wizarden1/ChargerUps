using System.Text.RegularExpressions;
using Xunit;

namespace ChargerUps.Shared.Tests;

/// <summary>
/// How the C# sources are laid out: one type per file, the file named after it. CSharpier puts every top-level
/// type of a file-scoped namespace at the start of a line, so a line pattern finds them without a parser.
/// </summary>
public partial class CodeLayoutTests
{
    private const string Modifiers =
        @"(?:(?:public|internal|private|protected|file|sealed|static|abstract|partial|readonly)\s+)*";
    private const string Kind = @"(?:class|record\s+struct|record|struct|interface|enum)";

    [Fact]
    public void Every_file_holds_one_type_named_like_the_file()
    {
        var problems = new List<string>();
        foreach (var path in SourceFiles())
        {
            var text = File.ReadAllText(path);
            var types = TopLevelType().Matches(text).Select(m => m.Groups[1].Value).ToList();
            var expected = TypeName(path);
            if (!FileScopedNamespace().IsMatch(text))
            {
                problems.Add($"{Relative(path)}: no file-scoped namespace");
            }
            else if (types.Count != 1 || types[0] != expected)
            {
                problems.Add($"{Relative(path)}: [{string.Join(", ", types)}], expected [{expected}]");
            }
        }
        Assert.Empty(problems);
    }

    // The one kind of nested type kept: the cases of a closed union, such as ParameterValue.Number
    [Fact]
    public void A_type_inside_another_is_only_a_case_of_it()
    {
        var problems = new List<string>();
        foreach (var path in SourceFiles())
        {
            var outer = TypeName(path);
            foreach (Match m in NestedType().Matches(File.ReadAllText(path)))
            {
                if (m.Groups[2].Value != outer)
                {
                    problems.Add($"{Relative(path)}: {m.Groups[1].Value} inside {outer}");
                }
            }
        }
        Assert.Empty(problems);
    }

    // IDE0130 checks the same in the build, but is silent when the solution path holds a '#' (H:\c#\...)
    [Fact]
    public void Every_namespace_follows_its_folder()
    {
        var problems = new List<string>();
        foreach (var path in SourceFiles())
        {
            // src\ChargerUps.Core\Plan\X.cs: the project folder is the root namespace, each folder below adds a part
            var folders = Path.GetRelativePath(Root(), Path.GetDirectoryName(path)!).Split(Path.DirectorySeparatorChar);
            var expected = string.Join('.', folders.Skip(1));
            var actual = FileScopedNamespace().Match(File.ReadAllText(path)).Groups[1].Value;
            if (actual != expected)
            {
                problems.Add($"{Relative(path)}: namespace {actual}, expected {expected}");
            }
        }
        Assert.Empty(problems);
    }

    [GeneratedRegex(@"^(?:\[[^\]\n]*\]\s*)?" + Modifiers + Kind + @"\s+(\w+)", RegexOptions.Multiline)]
    private static partial Regex TopLevelType();

    [GeneratedRegex(@"^[ \t]+" + Modifiers + Kind + @"\s+(\w+)[^:\n{]*(?::\s*(\w+))?", RegexOptions.Multiline)]
    private static partial Regex NestedType();

    [GeneratedRegex(@"^namespace ([\w.]+);", RegexOptions.Multiline)]
    private static partial Regex FileScopedNamespace();

    // App.xaml.cs holds App
    private static string TypeName(string path) => Path.GetFileName(path).Split('.')[0];

    private static IEnumerable<string> SourceFiles()
    {
        var root = Root();
        return new[] { "src", "test" }
            .SelectMany(d => Directory.EnumerateFiles(Path.Combine(root, d), "*.cs", SearchOption.AllDirectories))
            .Where(f =>
                !Path.GetRelativePath(root, f).Split(Path.DirectorySeparatorChar).Any(part => part is "obj" or "bin")
            );
    }

    private static string Relative(string path) => Path.GetRelativePath(Root(), path);

    // The tests run from bin\..., several levels below the repository root
    private static string Root()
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
}

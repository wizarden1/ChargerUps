using System.ComponentModel;
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using ChargerUps.Shared.Data;
using ChargerUps.Shared.Errors;

namespace ChargerUps.Shared.Text;

/// <summary>
/// Words for people. The program holds only ids; lang\&lt;language&gt;.json gives the text. A missing id falls back
/// to English, then to the id and its values, so a gap shows instead of hiding.
/// </summary>
public sealed partial class Lang : INotifyPropertyChanged
{
    /// <summary>The system's language: Windows' display language, then its formats, then English.</summary>
    public const string Auto = "auto";

    private const string Fallback = "en";

    private readonly string _dir;
    private Dictionary<string, string> _words = [];
    private Dictionary<string, string> _fallback = [];

    public static Lang Current { get; } = new(Folder());

    public Lang(string dir)
    {
        _dir = dir;
        Use(Auto);
    }

    /// <summary>The language in use, as its file is named.</summary>
    public string Language { get; private set; } = Fallback;

    /// <summary>Every language with a file.</summary>
    public IReadOnlyList<string> Available =>
        Directory.Exists(_dir)
            ? [.. Directory.GetFiles(_dir, "*.json").Select(f => Path.GetFileNameWithoutExtension(f)).Order()]
            : [];

    public string this[string id] => _words.GetValueOrDefault(id) ?? _fallback.GetValueOrDefault(id) ?? id;

    public event PropertyChangedEventHandler? PropertyChanged;

    public bool Has(string id) => _words.ContainsKey(id) || _fallback.ContainsKey(id);

    /// <summary>A language by name; Auto or one without a file picks as Auto says.</summary>
    public void Use(string? language)
    {
        var available = Available;
        Language = language is not null && available.Contains(language) ? language : Pick(available);
        _fallback = Load(Fallback);
        _words = Language == Fallback ? _fallback : Load(Language);
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("Item[]"));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Language)));
    }

    public static string T(string id) => Current[id];

    /// <summary>A phrase in the language in use; one no file knows shows as its id and values.</summary>
    public string Say(Phrase phrase) =>
        Has(phrase.Id) ? Fill(this[phrase.Id], [.. phrase.Values.Select(v => (v.Key, v.Value))])
        : phrase.Values.Count == 0 ? phrase.Id
        : $"{phrase.Id}({string.Join(", ", phrase.Values.Select(v => $"{v.Key}={v.Value}"))})";

    /// <summary>A text with named values: {file} in the text takes the value named file.</summary>
    public static string T(string id, params (string Name, object? Value)[] values) => Fill(Current[id], values);

    internal static string Fill(string text, (string Name, object? Value)[] values) =>
        Slot()
            .Replace(text, m =>
            {
                foreach (var (name, value) in values)
                {
                    if (name == m.Groups[1].Value)
                    {
                        return value is IFormattable f
                            ? f.ToString(null, CultureInfo.InvariantCulture)
                            : value?.ToString() ?? "";
                    }
                }
                return m.Value;
            });

    // Without the data folder there is nothing to say anything with, and the error saying so must not fail too
    private static string Folder()
    {
        try
        {
            return DataPaths.Get("lang");
        }
        catch (ChargerUpsException)
        {
            return "";
        }
    }

    private static string Pick(IReadOnlyList<string> available)
    {
        foreach (var culture in new[] { CultureInfo.CurrentUICulture, CultureInfo.CurrentCulture })
        {
            if (available.Contains(culture.TwoLetterISOLanguageName))
            {
                return culture.TwoLetterISOLanguageName;
            }
        }
        return Fallback;
    }

    private Dictionary<string, string> Load(string language)
    {
        var path = Path.Combine(_dir, $"{language}.json");
        return File.Exists(path)
            ? JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(path)) ?? []
            : [];
    }

    [GeneratedRegex(@"\{(\w+)\}")]
    private static partial Regex Slot();
}

using System.Collections;
using System.Management.Automation;
using System.Management.Automation.Language;
using ChargerUps.PowerShell.Devices;
using ChargerUps.Shared.Catalog;
using ChargerUps.Shared.Errors;

namespace ChargerUps.PowerShell.Completion;

/// <summary>What Tab offers for a parameter. It answers from the maps and the open unit's catalog, never from the bus.</summary>
public abstract class Completer : IArgumentCompleter
{
    public IEnumerable<CompletionResult> CompleteArgument(
        string commandName,
        string parameterName,
        string wordToComplete,
        CommandAst commandAst,
        IDictionary fakeBoundParameters
    )
    {
        // What is typed may open with a quote: Tab after 'CURVE keeps looking for CURVE
        var typed = new WildcardPattern(wordToComplete.Trim('\'', '"') + "*", WildcardOptions.IgnoreCase);
        try
        {
            return [.. Candidates(fakeBoundParameters).Where(c => typed.IsMatch(c.Text)).Select(Result)];
        }
        // Nothing to offer is not an error at the prompt: the cmdlet itself says what is wrong when it runs
        catch (ChargerUpsException)
        {
            return [];
        }
    }

    /// <summary>Everything the parameter takes, before what is typed narrows it; Hint is the line under the menu.</summary>
    protected abstract IEnumerable<(string Text, string Hint)> Candidates(IDictionary bound);

    /// <summary>A parameter typed earlier on the line, as far as pwsh could tell its value.</summary>
    protected static string? Bound(IDictionary bound, string name) => bound[name]?.ToString();

    /// <summary>The unit the cmdlet would work with: the one after -Device if its value is known, else the last connected.</summary>
    protected static DeviceCatalog? Catalog(IDictionary bound)
    {
        var given = bound["Device"] is PSObject wrapped ? wrapped.BaseObject : bound["Device"];
        var unit = given as CucDevice ?? DeviceRegistry.Current;
        return unit is { Connected: true } ? unit.Open.Describe() : null;
    }

    private static CompletionResult Result((string Text, string Hint) candidate)
    {
        var (text, hint) = candidate;
        var quoted = text.Any(char.IsWhiteSpace) ? $"'{text}'" : text;
        return new CompletionResult(quoted, text, CompletionResultType.ParameterValue, hint.Length > 0 ? hint : text);
    }
}

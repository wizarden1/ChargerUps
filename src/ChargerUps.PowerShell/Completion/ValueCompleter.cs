using System.Collections;

namespace ChargerUps.PowerShell.Completion;

/// <summary>The value names of the parameter given with -Name: on and off, custom, 3stage. A number has none to offer.</summary>
public sealed class ValueCompleter : Completer
{
    protected override IEnumerable<(string Text, string Hint)> Candidates(IDictionary bound) =>
        Bound(bound, "Name") is { } name && Catalog(bound)?.Find(name) is { } parameter
            ? parameter.Values.Select(v => (v, parameter.Label))
            : [];
}

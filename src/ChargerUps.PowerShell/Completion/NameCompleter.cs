using System.Collections;
using System.Globalization;
using ChargerUps.Core.Monitor;
using ChargerUps.Shared.Catalog;

namespace ChargerUps.PowerShell.Completion;

/// <summary>Names of the connected unit's parameters; the hint is the label in the user's language, the range and the unit.</summary>
public sealed class NameCompleter(NameSet names) : Completer
{
    protected override IEnumerable<(string Text, string Hint)> Candidates(IDictionary bound)
    {
        if (Catalog(bound) is not { } catalog)
        {
            return [];
        }
        return names switch
        {
            NameSet.Watched => catalog.MonitorItems().Select(i => (i.Name, i.Label)),
            NameSet.Settings => Of(catalog, ParameterRole.Setting),
            NameSet.Commands => Of(catalog, ParameterRole.Command),
            _ => catalog.Parameters.Select(p => (p.Name, Hint(p))),
        };
    }

    private static IEnumerable<(string Text, string Hint)> Of(DeviceCatalog catalog, ParameterRole role) =>
        catalog.Parameters.Where(p => p.Role == role).Select(p => (p.Name, Hint(p)));

    private static string Hint(Parameter p)
    {
        var range = p is { Min: { } min, Max: { } max }
            ? string.Create(CultureInfo.CurrentCulture, $"{min}…{max}")
            : "";
        var limits = $"{range} {p.Unit}".Trim();
        return limits.Length > 0 ? $"{p.Label}, {limits}" : p.Label;
    }
}

using System.Collections;
using ChargerUps.ModbusMap.Map;

namespace ChargerUps.PowerShell.Completion;

/// <summary>The models of the map already named on the line; of every map while none is.</summary>
public sealed class ModelCompleter : Completer
{
    protected override IEnumerable<(string Text, string Hint)> Candidates(IDictionary bound)
    {
        var map = Bound(bound, "Map");
        return DeviceMap
            .List()
            .Where(m => map is null || string.Equals(m.Name, map, StringComparison.OrdinalIgnoreCase))
            .SelectMany(m => m.Models.Select(model => (model, m.Name)));
    }
}

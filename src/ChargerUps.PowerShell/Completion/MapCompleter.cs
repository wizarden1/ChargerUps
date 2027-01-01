using System.Collections;
using ChargerUps.ModbusMap.Map;

namespace ChargerUps.PowerShell.Completion;

/// <summary>The maps in data\maps, each with its models as the hint.</summary>
public sealed class MapCompleter : Completer
{
    protected override IEnumerable<(string Text, string Hint)> Candidates(IDictionary bound) =>
        DeviceMap.List().Select(m => (m.Name, string.Join(", ", m.Models)));
}

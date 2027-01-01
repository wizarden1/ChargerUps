using System.Collections;
using ChargerUps.ModbusMap.Driver;

namespace ChargerUps.PowerShell.Completion;

/// <summary>The COM ports there are now, each with its device as the hint.</summary>
public sealed class PortCompleter : Completer
{
    protected override IEnumerable<(string Text, string Hint)> Candidates(IDictionary bound) =>
        ComPorts.List().Select(p => (p.Name, p.Device));
}

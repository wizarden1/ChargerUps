using System.Management.Automation;
using ChargerUps.ModbusMap.Map;
using ChargerUps.PowerShell.Completion;
using ChargerUps.Shared.Errors;
using ChargerUps.Shared.Text;

namespace ChargerUps.PowerShell.Maps;

/// <summary>The device maps in data\maps: the name to connect with and the models each one covers.</summary>
[Cmdlet(VerbsCommon.Get, "CucMap")]
[OutputType(typeof(MapInfo))]
public sealed class GetCucMapCommand : CucCmdlet
{
    private List<MapInfo>? _maps;

    /// <summary>Map names, wildcards allowed; every map without it.</summary>
    [Parameter(Position = 0, ValueFromPipeline = true, ValueFromPipelineByPropertyName = true)]
    [SupportsWildcards]
    [ArgumentCompleter(typeof(MapCompleter))]
    public string[]? Name { get; set; }

    protected override void Process()
    {
        // Read once per pipeline, however many names come down it
        _maps ??= [.. DeviceMap.List()];
        foreach (var name in Name ?? ["*"])
        {
            var pattern = new WildcardPattern(name, WildcardOptions.IgnoreCase);
            var found = _maps.Where(m => pattern.IsMatch(m.Name)).ToList();
            // A pattern that matches nothing is an empty answer; an exact name that matches nothing is a mistake
            if (found.Count == 0 && !WildcardPattern.ContainsWildcardCharacters(name))
            {
                var phrase = new Phrase("map.not-found", ("map", name), ("dir", DeviceMap.MapsDir));
                WriteError(Error(new ChargerUpsException(phrase)));
            }
            WriteObject(found, enumerateCollection: true);
        }
    }
}

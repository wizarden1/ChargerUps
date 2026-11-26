using System.Text.Json;
using System.Text.Json.Serialization;

namespace ChargerUps.ModbusMap.Schema;

/// <summary>
/// The map file as typed data; this folder is its whole shape, shared with the PowerShell driver (maps\*.map.json).
/// What this side does not use (can blocks, notes, dipPresets) is ignored on load. A word the map may only pick
/// from a list is an enum, so a typo stops the load instead of changing behaviour.
/// </summary>
public sealed class MapFile
{
    public string MapVersion { get; init; } = "";
    public string Family { get; init; } = "";
    public MapTransport Transport { get; init; } = new();
    public Dictionary<string, double?> FactorCodes { get; init; } = new();
    public MapIdentify Identify { get; init; } = new();
    public MapScaling? Scaling { get; init; }
    public List<string> Monitor { get; init; } = [];
    public MapCurve? Curve { get; init; }
    public MapMains? Mains { get; init; }
    public Dictionary<string, MapImport> Imports { get; init; } = new();
    public MapBattery? Battery { get; init; }
    public MapSimulation? Simulation { get; init; }
    public List<MapRule> Rules { get; init; } = [];
    public List<MapSection> Sections { get; init; } = [];
    public OrderedDictionary<string, MapComposite> Composites { get; init; } = new();
    public OrderedDictionary<string, MapRegister> Registers { get; init; } = new();
    public OrderedDictionary<string, MapModel> Models { get; init; } = new();

    internal static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter(namingPolicy: null, allowIntegerValues: false) },
    };
}

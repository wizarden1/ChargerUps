using System.Text.Json.Nodes;
using ChargerUps.ModbusMap.Driver;
using ChargerUps.Shared.Data;
using ChargerUps.Shared.Device;
using Microsoft.Extensions.Logging;
using Xunit;

namespace ChargerUps.ModbusMap.Tests;

internal static class TestHelpers
{
    public static CancellationToken Ct => TestContext.Current.CancellationToken;

    public static Task<MapDevice> Connect(
        string model = "DRS-480-48",
        int? slaveId = 0x83,
        string? language = "en",
        ILogger? logger = null
    ) =>
        MapDevice.ConnectAsync(
            new MapConnection("drs", LineAddress.Simulated(model), SlaveId: slaveId, Language: language),
            logger,
            Ct
        );

    /// <summary>The shipped map with one edit, saved aside in the folder given.</summary>
    public static string EditedMap(string folder, Action<JsonNode> edit)
    {
        var map = JsonNode.Parse(File.ReadAllText(DataPaths.Get("maps/drs.map.json")))!;
        edit(map);
        var path = Path.Combine(folder, "edited.map.json");
        File.WriteAllText(path, map.ToJsonString());
        return path;
    }

    public static async Task<ParameterValue> ReadOne(MapDevice device, string name) =>
        (await device.ReadAsync([name], Ct))[0].Value;

    public static int Count(byte[] request) => (request[4] << 8) | request[5];

    /// <summary>Waits for something another thread brings about, as long as a few seconds.</summary>
    public static async Task Until(Func<bool> condition)
    {
        for (var i = 0; i < 250 && !condition(); i++)
        {
            await Task.Delay(20, Ct);
        }
        Assert.True(condition());
    }
}

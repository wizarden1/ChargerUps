using ChargerUps.ModbusMap.Driver;
using ChargerUps.Shared.Device;
using Xunit;

namespace ChargerUps.Core.Tests;

internal static class TestHelpers
{
    public static CancellationToken Ct => TestContext.Current.CancellationToken;

    public static string Profile(string json)
    {
        var path = Path.Combine(Path.GetTempPath(), $"chargerups-core-{Guid.NewGuid():N}.json");
        File.WriteAllText(path, json);
        return path;
    }

    public static string TempDir() => Path.Combine(Path.GetTempPath(), $"chargerups-core-{Guid.NewGuid():N}");

    public static Task<MapDevice> Drs() =>
        MapDevice.ConnectAsync(
            new MapConnection("drs", LineAddress.Simulated("DRS-480-48"), SlaveId: 0x83, Language: "en"),
            null,
            Ct
        );

    public static string Lto => Path.Combine(RepositoryRoot(), "samples", "profiles", "lto-20s.json");

    // The tests run from bin\..., several levels below the repository root
    private static string RepositoryRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "global.json")))
            {
                return dir.FullName;
            }
        }
        throw new InvalidOperationException($"global.json is not above {AppContext.BaseDirectory}");
    }

    public static KeyValuePair<string, ParameterValue> Kv(string name, ParameterValue value) => new(name, value);
}

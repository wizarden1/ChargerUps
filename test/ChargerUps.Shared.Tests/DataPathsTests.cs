using ChargerUps.Shared.Data;
using Xunit;

namespace ChargerUps.Shared.Tests;

/// <summary>Where data\ is: the configured folder, else the first place that has data\maps.</summary>
public sealed class DataPathsTests
{
    private static readonly string Nowhere = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));

    [Fact]
    public void The_configured_folder_wins_as_given() =>
        Assert.Equal(Path.GetFullPath(Nowhere), DataPaths.Find(Nowhere, [AppContext.BaseDirectory]));

    [Fact]
    public void Without_one_the_first_place_with_maps_holds_it() =>
        Assert.Equal(
            Path.Combine(AppContext.BaseDirectory, "data"),
            DataPaths.Find("", [null, "", Nowhere, AppContext.BaseDirectory])
        );

    [Fact]
    public void No_place_with_maps_is_no_data() => Assert.Null(DataPaths.Find(null, [Nowhere]));
}

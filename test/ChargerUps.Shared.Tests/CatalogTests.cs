using ChargerUps.Shared.Catalog;
using Xunit;

namespace ChargerUps.Shared.Tests;

public class CatalogTests
{
    [Fact]
    public void A_parameter_fills_what_the_driver_left_out()
    {
        var p = new Parameter
        {
            Name = "V1",
            Kind = ParameterKind.Number,
            Writable = true,
        };
        Assert.Equal(("V1", "V1", ParameterRole.Setting), (p.Label, p.Group, p.Role));
        Assert.Equal(ParameterRole.Info, new Parameter { Name = "S", Kind = ParameterKind.Text }.Role);
        Assert.Equal(ParameterRole.Telemetry, new Parameter { Name = "T", Kind = ParameterKind.Number }.Role);
        Assert.Equal(ParameterRole.Telemetry, (p with { Role = ParameterRole.Telemetry }).Role);
        Assert.True(
            new Parameter
            {
                Name = "CURVE_CV",
                Kind = ParameterKind.Number,
                Aliases = ["CURVE_VBST"],
            }.Answers("curve_vbst")
        );
    }

    [Fact]
    public void A_catalog_targets_its_own_model_unless_told_otherwise()
    {
        var c = new DeviceCatalog
        {
            Driver = "D",
            Family = "F",
            Model = "M-1",
            Parameters = [],
        };
        Assert.Equal(new[] { "M-1" }, Assert.Single(c.Targets).Models);
    }
}

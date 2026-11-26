using System.Management.Automation;
using System.Reflection;
using Xunit;

namespace ChargerUps.PowerShell.Tests;

/// <summary>The module as a user gets it: Import-Module by its manifest, then its cmdlets from a script.</summary>
public sealed class ModuleTests
{
    [Fact]
    public void The_manifest_exports_every_cmdlet_in_the_dll()
    {
        var cmdlets = typeof(CucCmdlet)
            .Assembly.GetTypes()
            .Select(t => t.GetCustomAttribute<CmdletAttribute>())
            .OfType<CmdletAttribute>()
            .Select(a => $"{a.VerbName}-{a.NounName}")
            .Order();
        var (output, errors) = Pwsh.Run("(Get-Module ChargerUps).ExportedCmdlets.Keys");
        Assert.Empty(errors);
        Assert.Equal(cmdlets, output.Select(o => (string)o.BaseObject).Order());
    }

    [Fact]
    public void Every_map_in_data_is_listed()
    {
        var (output, errors) = Pwsh.Run("Get-CucMap | ForEach-Object Name");
        Assert.Empty(errors);
        Assert.Equal(["drs", "npb"], output.Select(o => (string)o.BaseObject));
    }

    [Fact]
    public void A_wildcard_picks_maps_by_name()
    {
        var (output, errors) = Pwsh.Run("Get-CucMap N* | ForEach-Object Name");
        Assert.Empty(errors);
        Assert.Equal(["npb"], output.Select(o => (string)o.BaseObject));
    }

    [Fact]
    public void An_unknown_map_is_an_error_a_script_matches_by_its_id()
    {
        var (output, errors) = Pwsh.Run("Get-CucMap drs, nosuch | ForEach-Object Name");
        Assert.Equal(["drs"], output.Select(o => (string)o.BaseObject));
        var error = Assert.Single(errors);
        Assert.Equal("map.not-found,ChargerUps.PowerShell.Maps.GetCucMapCommand", error.FullyQualifiedErrorId);
        Assert.Contains("nosuch", error.Exception.Message, StringComparison.Ordinal);
    }
}

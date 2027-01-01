using System.Management.Automation;
using ChargerUps.ModbusMap.Driver;
using ChargerUps.PowerShell.Devices;
using ChargerUps.PowerShell.Values;
using ChargerUps.Shared.Catalog;
using Xunit;

namespace ChargerUps.PowerShell.Tests;

/// <summary>Connect, read and disconnect on simulated units; what to expect comes from the same driver.</summary>
public sealed class DeviceTests
{
    private const string Drs = "Connect-CucDevice drs -Simulate DRS-480-48 | Out-Null\n";

    private static async Task<DeviceCatalog> CatalogAsync(string map, string model)
    {
        var line = LineAddress.Simulated(model);
        await using var device = await MapDevice.ConnectAsync(
            new MapConnection(map, line),
            cancellationToken: TestContext.Current.CancellationToken
        );
        return device.Describe();
    }

    [Fact]
    public void Connect_returns_the_unit_and_disconnect_lets_it_go()
    {
        var (output, errors) = Pwsh.Run(
            "$d = Connect-CucDevice drs -Simulate DRS-480-48\n$d\nDisconnect-CucDevice\n$d.Connected"
        );
        Assert.Empty(errors);
        var unit = Assert.IsType<CucDevice>(output[0].BaseObject);
        Assert.Equal(("DRS-480-48", "drs"), (unit.Model, unit.Map));
        Assert.False((bool)output[1].BaseObject);
    }

    [Fact]
    public async Task The_passport_holds_every_info_parameter()
    {
        var catalog = await CatalogAsync("drs", "DRS-480-48");
        var (output, errors) = Pwsh.Run(Drs + "Get-CucDeviceInfo");
        Assert.Empty(errors);
        var passport = Assert.Single(output);
        string[] expected =
        [
            "Model",
            "Address",
            .. catalog.Parameters.Where(p => p.Role == ParameterRole.Info).Select(p => p.Name),
        ];
        Assert.Equal(expected, passport.Names());
        Assert.Equal("DRS-480-48", passport.Properties["Model"].Value);
    }

    [Fact]
    public async Task Without_names_every_setting_is_read_as_a_number_or_text()
    {
        var catalog = await CatalogAsync("drs", "DRS-480-48");
        var (output, errors) = Pwsh.Run(Drs + "Get-CucValue");
        Assert.Empty(errors);
        var values = output.Select(o => Assert.IsType<CucValue>(o.BaseObject)).ToList();
        var settings = catalog.Parameters.Where(p => p.Role == ParameterRole.Setting).Select(p => p.Name);
        Assert.Equal(settings.Order(), values.Select(v => v.Name).Order());
        Assert.All(values, v => Assert.True(v.Value is double or string, $"{v.Name}: {v.Value.GetType()}"));
    }

    [Fact]
    public async Task A_pattern_reads_parameters_of_any_kind()
    {
        var catalog = await CatalogAsync("drs", "DRS-480-48");
        var pattern = new WildcardPattern("read_v*", WildcardOptions.IgnoreCase);
        var (output, errors) = Pwsh.Run(Drs + "Get-CucValue read_v*, OPERATION");
        Assert.Empty(errors);
        string[] expected = [.. catalog.Parameters.Select(p => p.Name).Where(pattern.IsMatch), "OPERATION"];
        Assert.Equal(expected, output.Select(o => ((CucValue)o.BaseObject).Name));
    }

    [Fact]
    public void An_unknown_name_is_an_error_of_its_own_and_the_rest_is_read()
    {
        var (output, errors) = Pwsh.Run(Drs + "Get-CucValue CURVE_CV, NOSUCH");
        Assert.Equal(["CURVE_CV"], output.Select(o => ((CucValue)o.BaseObject).Name));
        var error = Assert.Single(errors);
        Assert.Equal("ps.no-parameter,ChargerUps.PowerShell.Values.GetCucValueCommand", error.FullyQualifiedErrorId);
    }

    [Fact]
    public async Task A_sample_holds_its_time_and_what_the_map_suggests_watching()
    {
        var catalog = await CatalogAsync("drs", "DRS-480-48");
        var (output, errors) = Pwsh.Run(Drs + "Get-CucSample -MaxSamples 2 -SampleInterval 0.1");
        Assert.Empty(errors);
        Assert.Equal(2, output.Count);
        string[] expected = ["Time", .. catalog.Monitor.Select(n => catalog.Find(n)?.Name ?? n)];
        Assert.All(output, row => Assert.Equal(expected, row.Names()));
        Assert.IsType<DateTime>(output[0].Properties["Time"].Value);
    }

    [Fact]
    public void A_flag_register_samples_as_its_raised_flags()
    {
        var (output, errors) = Pwsh.Run(Drs + "Get-CucSample CHG_STATUS");
        Assert.Empty(errors);
        Assert.Equal(["Time", "CHG_STATUS"], Assert.Single(output).Names());
        Assert.IsType<string>(output[0].Properties["CHG_STATUS"].Value);
    }

    [Fact]
    public void The_last_unit_connected_is_the_default_and_device_picks_another()
    {
        var (output, errors) = Pwsh.Run(
            """
            $drs = Connect-CucDevice drs -Simulate DRS-480-48
            Connect-CucDevice npb -Simulate NPB-1700-48 | Out-Null
            (Get-CucDeviceInfo).Model
            (Get-CucDeviceInfo -Device $drs).Model
            ($drs | Get-CucValue CURVE_CV).Name
            """
        );
        Assert.Empty(errors);
        Assert.Equal(["NPB-1700-48", "DRS-480-48", "CURVE_CV"], output.Select(o => (string)o.BaseObject));
    }

    [Fact]
    public void A_unit_is_reached_on_the_bus_asked_for_if_its_map_has_it()
    {
        var (output, errors) = Pwsh.Run(
            """
            $can = Connect-CucDevice drs -Simulate DRS-480-48 -Bus Can
            $can.Address, $can.Line
            Connect-CucDevice npb -Simulate NPB-1700-48 -Bus Modbus
            """
        );
        Assert.Equal(["0x03", "CAN"], output.Select(o => (string)o.BaseObject));
        var error = Assert.Single(errors);
        Assert.Equal(
            "connect.no-bus,ChargerUps.PowerShell.Devices.ConnectCucDeviceCommand",
            error.FullyQualifiedErrorId
        );
    }

    [Fact]
    public void Nothing_connected_is_an_error_but_disconnecting_it_is_not()
    {
        var (output, errors) = Pwsh.Run("Get-CucValue\nDisconnect-CucDevice");
        Assert.Empty(output);
        var error = Assert.Single(errors);
        Assert.Equal("ps.not-connected,ChargerUps.PowerShell.Values.GetCucValueCommand", error.FullyQualifiedErrorId);
    }

    [Fact]
    public void A_disconnected_unit_says_so()
    {
        var (_, errors) = Pwsh.Run(
            "$d = Connect-CucDevice drs -Simulate DRS-480-48\n$d | Disconnect-CucDevice\nGet-CucValue -Device $d"
        );
        var error = Assert.Single(errors);
        Assert.Equal("ps.disconnected,ChargerUps.PowerShell.Values.GetCucValueCommand", error.FullyQualifiedErrorId);
    }
}

using ChargerUps.ModbusMap.Map;
using Xunit;

namespace ChargerUps.PowerShell.Tests;

/// <summary>What Tab offers, asked the way the prompt asks it.</summary>
public sealed class CompletionTests
{
    private const string Drs = "Connect-CucDevice drs -Simulate DRS-480-48 | Out-Null\n";

    /// <summary>Completions at the end of the line; the rest of the script runs before it.</summary>
    private static List<string> Tab(string line, string before = "")
    {
        var (output, errors) = Pwsh.Run(
            $"""
            {before}
            $line = '{line.Replace("'", "''", StringComparison.Ordinal)}'
            [System.Management.Automation.CommandCompletion]::CompleteInput($line, $line.Length, $null).CompletionMatches |
                ForEach-Object CompletionText
            """
        );
        Assert.Empty(errors);
        return [.. output.Select(o => (string)o.BaseObject)];
    }

    [Theory]
    [InlineData("Connect-CucDevice ")]
    [InlineData("Get-CucMap ")]
    public void Maps_are_offered_by_name(string line) => Assert.Equal(["drs", "npb"], Tab(line));

    [Fact]
    public void Models_are_those_of_the_map_on_the_line()
    {
        var npb = DeviceMap.List().Single(m => m.Name == "npb");
        Assert.Equal(npb.Models, Tab("Connect-CucDevice npb -Simulate "));
        Assert.Equal(["DRS-480-48"], Tab("Connect-CucDevice drs -Simulate drs-480-4"));
    }

    [Fact]
    public void A_setting_is_offered_to_Set_and_a_command_to_Invoke()
    {
        Assert.Equal(["CURVE_CC", "CURVE_CC_TIMEOUT"], Tab("Set-CucValue CURVE_CC", Drs).Order());
        Assert.Equal(["OPERATION"], Tab("Invoke-CucCommand OP", Drs));
        Assert.DoesNotContain("OPERATION", Tab("Set-CucValue OP", Drs));
    }

    [Fact]
    public void Reading_offers_parameters_of_any_kind_and_a_sample_the_live_ones()
    {
        Assert.Contains("MFR_SERIAL", Tab("Get-CucValue MFR_", Drs));
        Assert.Contains("CHG_STATUS", Tab("Get-CucSample ", Drs));
        Assert.DoesNotContain("CURVE_CV", Tab("Get-CucSample ", Drs));
    }

    [Theory]
    [InlineData("Set-CucValue CURVE_CONFIG.CUVS ", new[] { "custom", "gel", "flooded", "agm" })]
    [InlineData("Invoke-CucCommand OPERATION o", new[] { "off", "on" })]
    public void A_value_name_follows_the_parameter_on_the_line(string line, string[] expected) =>
        Assert.Equal(expected, Tab(line, Drs));

    [Fact]
    public void The_hint_is_the_label_the_range_and_the_unit()
    {
        var (output, _) = Pwsh.Run(
            Drs
                + """
                $line = 'Set-CucValue CURVE_CV'
                $all = [System.Management.Automation.CommandCompletion]::CompleteInput($line, $line.Length, $null)
                ($all.CompletionMatches | Where-Object CompletionText -eq CURVE_CV).ToolTip
                """
        );
        Assert.EndsWith(", 36…60 V", (string)Assert.Single(output).BaseObject, StringComparison.Ordinal);
    }

    [Fact]
    public void With_nothing_connected_no_name_is_offered_and_nothing_fails() =>
        Assert.DoesNotContain("CURVE_CV", Tab("Set-CucValue CURVE_C"));
}

using ChargerUps.Core.Plan;
using ChargerUps.PowerShell.Values;
using Xunit;

namespace ChargerUps.PowerShell.Tests;

/// <summary>Writes on a simulated DRS-480-48: settings, commands, profiles, and what -WhatIf leaves alone.</summary>
public sealed class WriteTests
{
    private const string Drs = "Connect-CucDevice drs -Simulate DRS-480-48 | Out-Null\n";

    private static List<CucWrite> Writes(PwshResult r) => [.. r.Output.Select(o => o.BaseObject).OfType<CucWrite>()];

    private static object Last(PwshResult r) => r.Output[^1].BaseObject;

    [Fact]
    public void A_setting_is_written_through_the_core_and_reported()
    {
        var r = Pwsh.Run(Drs + "Set-CucValue CURVE_CV 56 -Confirm:$false\n(Get-CucValue CURVE_CV).Value");
        Assert.Empty(r.Errors);
        var write = Assert.Single(Writes(r));
        Assert.Equal(
            ("CURVE_CV", 57.6, 56.0, WriteStatus.Written),
            (write.Name, (double?)write.Before, (double)write.After, write.Status)
        );
        Assert.Equal(56.0, (double)Last(r));
    }

    [Fact]
    public void WhatIf_writes_nothing()
    {
        var r = Pwsh.Run(Drs + "Set-CucValue CURVE_CV 56 -WhatIf\n(Get-CucValue CURVE_CV).Value");
        Assert.Empty(r.Errors);
        Assert.Empty(Writes(r));
        Assert.Equal(57.6, (double)Last(r));
    }

    [Fact]
    public void A_rule_breaker_is_refused_and_nothing_is_written()
    {
        var r = Pwsh.Run(Drs + "Set-CucValue CURVE_FV 58 -Confirm:$false\n(Get-CucValue CURVE_FV).Value");
        Assert.Single(r.Errors);
        Assert.Empty(Writes(r));
        Assert.Equal(55.2, (double)Last(r));
    }

    [Fact]
    public void Values_down_the_pipeline_are_one_plan()
    {
        // FV 51 under CV 57.6 and CV 52 over FV 51: each alone breaks nothing only after the other
        var r = Pwsh.Run(
            Drs
                + """
                @(
                    [pscustomobject]@{ Name = 'CURVE_CV'; Value = 52 }
                    [pscustomobject]@{ Name = 'CURVE_FV'; Value = 51 }
                ) | Set-CucValue -Confirm:$false | Out-Null
                (Get-CucValue CURVE_CV, CURVE_FV).Value
                """
        );
        Assert.Empty(r.Errors);
        Assert.Equal([52.0, 51.0], r.Output.Select(o => (double)o.BaseObject));
    }

    [Fact]
    public void A_number_with_this_machines_decimal_comma_is_a_number()
    {
        var r = Pwsh.Run(
            Drs
                + "[cultureinfo]::CurrentCulture = 'ru-RU'\n"
                + "Set-CucValue CURVE_CV '56,5' -Confirm:$false | Out-Null\n(Get-CucValue CURVE_CV).Value"
        );
        Assert.Empty(r.Errors);
        Assert.Equal(56.5, (double)Last(r));
    }

    [Fact]
    public void A_command_is_run_by_Invoke_and_refused_by_Set()
    {
        var r = Pwsh.Run(
            Drs
                + """
                Set-CucValue OPERATION off -Confirm:$false
                Invoke-CucCommand CURVE_CV 56 -Confirm:$false
                Invoke-CucCommand OPERATION off -Confirm:$false | Out-Null
                (Get-CucValue OPERATION).Value
                """
        );
        Assert.Equal(
            [
                "ps.is-command,ChargerUps.PowerShell.Values.SetCucValueCommand",
                "ps.not-command,ChargerUps.PowerShell.Values.InvokeCucCommandCommand",
            ],
            r.Errors.Select(e => e.FullyQualifiedErrorId)
        );
        Assert.Equal("off", (string)Last(r));
    }

    [Fact]
    public void An_exported_profile_puts_the_values_back_after_a_backup()
    {
        using var folder = Pwsh.Folder();
        var r = Pwsh.Run(
            Drs
                + $"""
                Set-Location '{folder.Path}'
                Export-CucProfile drs.json
                Set-CucValue CURVE_CV 56 -Confirm:$false | Out-Null
                Import-CucProfile drs.json -BackupPath backups -Confirm:$false | Where-Object Status -eq Written | ForEach-Object Name
                (Get-CucValue CURVE_CV).Value
                """
        );
        Assert.Empty(r.Errors);
        Assert.Equal(new object[] { "CURVE_CV", 57.6 }, r.Output.Select(o => o.BaseObject));
        // Relative to pwsh's location, not to the process's current directory
        Assert.True(File.Exists(folder.File("drs.json")));
        var backup = Assert.Single(Directory.GetFiles(folder.File("backups")));
        Assert.Contains(r.Information, i => i.MessageData.ToString()!.Contains(backup, StringComparison.Ordinal));
    }

    [Fact]
    public void Import_with_WhatIf_writes_nothing_and_backs_up_nothing()
    {
        using var folder = Pwsh.Folder();
        var r = Pwsh.Run(
            Drs
                + $"""
                Set-Location '{folder.Path}'
                Export-CucProfile drs.json
                Set-CucValue CURVE_CV 56 -Confirm:$false | Out-Null
                Import-CucProfile drs.json -BackupPath backups -WhatIf
                (Get-CucValue CURVE_CV).Value
                """
        );
        Assert.Empty(r.Errors);
        Assert.Equal(56.0, (double)Last(r));
        Assert.False(Directory.Exists(folder.File("backups")));
    }
}

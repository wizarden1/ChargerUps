using System.Management.Automation;
using Xunit;

namespace ChargerUps.PowerShell.Tests;

/// <summary>Get-Help in both languages: a parameter added to a cmdlet and not to its help fails here.</summary>
public sealed class HelpTests
{
    private static readonly string[] Common =
    [
        .. Cmdlet.CommonParameters,
        // Every cmdlet that supports ShouldProcess has these two, and their help is the same everywhere
        .. Cmdlet.OptionalCommonParameters,
    ];

    private static PwshResult Run(string culture, string script) =>
        Pwsh.Run($"[cultureinfo]::CurrentUICulture = '{culture}'\n{script}");

    [Theory]
    [InlineData("en-US")]
    [InlineData("ru-RU")]
    public void Every_cmdlet_has_a_synopsis_a_description_and_an_example(string culture)
    {
        var (output, errors) = Run(
            culture,
            """
            foreach ($name in (Get-Module ChargerUps).ExportedCmdlets.Keys) {
                $help = Get-Help $name -Full
                # Without a help file Get-Help makes one up, with the syntax for a synopsis
                if (-not $help.Synopsis -or $help.Synopsis -match "^\s*$name") { "$name synopsis" }
                if (-not $help.description.Text) { "$name description" }
                if (-not $help.examples.example.code) { "$name example" }
            }
            """
        );
        Assert.Empty(errors);
        Assert.Empty(output);
    }

    [Theory]
    [InlineData("en-US")]
    [InlineData("ru-RU")]
    public void Every_parameter_is_described(string culture)
    {
        var common = string.Join(',', Common.Select(p => $"'{p}'"));
        var (output, errors) = Run(
            culture,
            $$"""
            foreach ($cmdlet in (Get-Module ChargerUps).ExportedCmdlets.Values) {
                $described = (Get-Help $cmdlet.Name -Full).parameters.parameter |
                    Where-Object { $_.description.Text } | ForEach-Object name
                $cmdlet.Parameters.Keys | Where-Object { $_ -notin {{common}} -and $_ -notin $described } |
                    ForEach-Object { "$($cmdlet.Name) -$_" }
            }
            """
        );
        Assert.Empty(errors);
        Assert.Empty(output);
    }

    [Theory]
    [InlineData("en-US", "Lists the device maps")]
    [InlineData("ru-RU", "Показывает карты")]
    // Russian anywhere is Russian; a language the module does not speak gets English
    [InlineData("ru-UA", "Показывает карты")]
    [InlineData("uk-UA", "Lists the device maps")]
    public void The_language_follows_the_interface(string culture, string start)
    {
        var (output, errors) = Run(culture, "(Get-Help Get-CucMap).Synopsis");
        Assert.Empty(errors);
        Assert.StartsWith(start, (string)Assert.Single(output).BaseObject, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("en-US")]
    [InlineData("ru")]
    public void The_about_topic_stands_beside_the_help(string folder)
    {
        // Read as a file: Get-Help looks for about topics through every module on the machine, and that takes minutes
        var about = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, folder, "about_ChargerUps.help.txt"));
        Assert.Contains("    about_ChargerUps", about, StringComparison.Ordinal);
        Assert.All(about.Split('\n'), line => Assert.True(line.Length <= 80, line));
    }
}

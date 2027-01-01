using Xunit;

namespace ChargerUps.PowerShell.Tests;

/// <summary>How the module's objects look at the prompt without Format-* after them.</summary>
public sealed class FormatTests
{
    private const string Drs = "$d = Connect-CucDevice drs -Simulate DRS-480-48\n";

    [Theory]
    [InlineData("$d", "Model Map Connection Address Line Connected")]
    [InlineData("Get-CucMap", "Name Family Buses Models")]
    [InlineData("Get-CucValue CURVE_CV", "Name Value")]
    [InlineData("Set-CucValue CURVE_CV 56 -Confirm:$false", "Name Before After Status Message")]
    public void An_object_is_a_row_under_its_property_names(string script, string header)
    {
        var (output, errors) = Pwsh.Run(Drs + $"({script} | Out-String -Width 200) -split '\\r?\\n'");
        Assert.Empty(errors);
        var first = output.Select(o => (string)o.BaseObject).First(l => l.Trim().Length > 0);
        // Colours may stand around the words
        var words = System.Text.RegularExpressions.Regex.Replace(first, @"\e\[[\d;]*m", "");
        Assert.Equal(header, string.Join(' ', words.Split(' ', StringSplitOptions.RemoveEmptyEntries)));
    }
}

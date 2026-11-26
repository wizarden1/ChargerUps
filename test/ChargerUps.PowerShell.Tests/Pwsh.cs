using System.Management.Automation;
using System.Management.Automation.Runspaces;
using Shell = System.Management.Automation.PowerShell;

namespace ChargerUps.PowerShell.Tests;

/// <summary>A fresh runspace per script with the module imported by its manifest, as a user would.</summary>
internal static class Pwsh
{
    private static readonly string Manifest = Path.Combine(AppContext.BaseDirectory, "ChargerUps.psd1");

    public static PwshResult Run(string script)
    {
        var state = InitialSessionState.CreateDefault2();
        // The machine's execution policy is not what these tests check
        state.ExecutionPolicy = Microsoft.PowerShell.ExecutionPolicy.Bypass;
        using var shell = Shell.Create(state);
        shell.AddScript($"Import-Module '{Manifest}' -ErrorAction Stop\n{script}");
        var output = shell.Invoke().ToList();
        return new PwshResult(
            output,
            [.. shell.Streams.Error],
            [.. shell.Streams.Warning],
            [.. shell.Streams.Information]
        );
    }

    public static IEnumerable<string> Names(this PSObject row) => row.Properties.Select(p => p.Name);

    /// <summary>A folder of its own for a test's files, gone when the test ends.</summary>
    public static TempFolder Folder() => new();
}

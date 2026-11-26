using System.Management.Automation;

namespace ChargerUps.PowerShell.Tests;

/// <summary>What a script left in each stream; most tests need only the output and the errors.</summary>
internal sealed record PwshResult(
    List<PSObject> Output,
    List<ErrorRecord> Errors,
    List<WarningRecord> Warnings,
    List<InformationRecord> Information
)
{
    public void Deconstruct(out List<PSObject> output, out List<ErrorRecord> errors)
    {
        output = Output;
        errors = Errors;
    }
}

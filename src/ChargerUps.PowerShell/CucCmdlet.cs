using System.Management.Automation;
using ChargerUps.Shared.Device;
using ChargerUps.Shared.Errors;

namespace ChargerUps.PowerShell;

/// <summary>
/// What every cmdlet of the module shares: a ChargerUpsException becomes an error record in the user's language, with
/// the phrase id as its error id, and Ctrl+C cancels what the cmdlet waits for.
/// </summary>
public abstract class CucCmdlet : PSCmdlet, IDisposable
{
    private readonly CancellationTokenSource _stop = new();

    /// <summary>Cancelled by Ctrl+C or by a pipeline that stops early.</summary>
    protected CancellationToken Cancellation => _stop.Token;

    /// <summary>One input record's work, on the pipeline thread: pwsh takes Write* calls only from it.</summary>
    protected abstract void Process();

    /// <summary>After the last input record: for a cmdlet that gathers its input and acts once.</summary>
    protected virtual void End() { }

    protected sealed override void ProcessRecord() => Guard(Process);

    protected sealed override void EndProcessing() => Guard(End);

    protected override void StopProcessing() => _stop.Cancel();

    /// <summary>Async work waited for here, so its result is written from the pipeline thread.</summary>
    protected static T Wait<T>(Task<T> work) => work.GetAwaiter().GetResult();

    protected static void Wait(Task work) => work.GetAwaiter().GetResult();

    /// <summary>A script matches the error by its id whatever the language: $_.FullyQualifiedErrorId -like 'map.not-found,*'.</summary>
    protected static ErrorRecord Error(ChargerUpsException e) =>
        new(e, e.Phrase.Id, e is DeviceException ? ErrorCategory.DeviceError : ErrorCategory.InvalidOperation, null);

    /// <summary>A number stays a number for Where-Object and Measure-Object; text stays text.</summary>
    protected static object Plain(ParameterValue value) =>
        value is ParameterValue.Number n ? n.Value : value.ToString();

    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    protected virtual void Dispose(bool disposing)
    {
        if (disposing)
        {
            _stop.Dispose();
        }
    }

    private void Guard(Action work)
    {
        try
        {
            work();
        }
        catch (ChargerUpsException e)
        {
            WriteError(Error(e));
        }
        catch (OperationCanceledException) when (_stop.IsCancellationRequested)
        {
            // pwsh reports the stop itself
        }
    }
}

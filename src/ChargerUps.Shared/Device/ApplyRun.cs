using ChargerUps.Shared.Catalog;
using ChargerUps.Shared.Errors;
using ChargerUps.Shared.Rules;
using ChargerUps.Shared.Text;

namespace ChargerUps.Shared.Device;

/// <summary>One run of SequentialApply: writes its steps in order, reads each back, records what became of every name.</summary>
internal sealed class ApplyRun(
    IDevice device,
    DeviceCatalog catalog,
    IReadOnlyDictionary<string, ParameterValue> changes,
    Func<IReadOnlyDictionary<string, ParameterValue>, CancellationToken, Task> writeStep,
    IProgress<ApplyProgress>? progress
)
{
    /// <summary>After a failed step the rest is skipped, unless forced.</summary>
    public async Task<IReadOnlyList<ApplyResult>> RunAsync(
        IEnumerable<List<string>> steps,
        bool force,
        CancellationToken cancellationToken
    )
    {
        var results = new List<ApplyResult>();
        var failed = false;
        foreach (var names in steps)
        {
            if (failed && !force)
            {
                results.AddRange(names.Select(n => new ApplyResult(n, ApplyOutcome.Skipped)));
                continue;
            }
            var error = await TryStepAsync(names, cancellationToken).ConfigureAwait(false);
            failed |= error is not null;
            results.AddRange(
                names.Select(n =>
                    error is null
                        ? new ApplyResult(n, ApplyOutcome.Written)
                        : new ApplyResult(n, ApplyOutcome.Error, error)
                )
            );
        }
        return results;
    }

    // Only what a user can act on becomes a step result; a bug stops the run
    private async Task<Phrase?> TryStepAsync(List<string> names, CancellationToken cancellationToken)
    {
        try
        {
            progress?.Report(new ApplyProgress(names, ApplyStatus.Writing));
            await writeStep(names.ToDictionary(n => n, n => changes[n]), cancellationToken).ConfigureAwait(false);
            progress?.Report(new ApplyProgress(names, ApplyStatus.Reading));
            await ReadBackAsync(names, cancellationToken).ConfigureAwait(false);
            progress?.Report(new ApplyProgress(names, ApplyStatus.Ok));
            return null;
        }
        catch (ChargerUpsException e)
        {
            progress?.Report(new ApplyProgress(names, ApplyStatus.Error, e.Phrase));
            return e.Phrase;
        }
    }

    private async Task ReadBackAsync(List<string> names, CancellationToken cancellationToken)
    {
        var read = await device.ReadAsync(names, cancellationToken).ConfigureAwait(false);
        var back = read.ToDictionary(v => v.Name, v => v.Value, StringComparer.OrdinalIgnoreCase);
        foreach (var name in names)
        {
            back.TryGetValue(name, out var value);
            if (!ValueCompare.Same(value, changes[name], catalog.Find(name)?.Step))
            {
                throw new DeviceException(
                    new Phrase("device.read-back", ("name", name), ("wrote", changes[name]), ("holds", value))
                );
            }
        }
    }
}

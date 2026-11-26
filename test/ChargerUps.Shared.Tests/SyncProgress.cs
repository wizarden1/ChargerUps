using ChargerUps.Shared.Device;

namespace ChargerUps.Shared.Tests;

internal sealed class SyncProgress(Action<ApplyProgress> report) : IProgress<ApplyProgress>
{
    public void Report(ApplyProgress value) => report(value);
}

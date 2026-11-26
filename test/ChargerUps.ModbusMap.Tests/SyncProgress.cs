using ChargerUps.Shared.Device;

namespace ChargerUps.ModbusMap.Tests;

/// <summary>Reports on the calling thread: Progress&lt;T&gt; would post to the thread pool and arrive late in a test.</summary>
internal sealed class SyncProgress(Action<ApplyProgress> report) : IProgress<ApplyProgress>
{
    public void Report(ApplyProgress value) => report(value);
}

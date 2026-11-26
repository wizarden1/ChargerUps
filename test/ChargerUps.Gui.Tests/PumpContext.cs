using System.Collections.Concurrent;

namespace ChargerUps.Gui.Tests;

/// <summary>The window's thread as a test can have it: one thread and a queue, so a post runs later and in order.</summary>
internal sealed class PumpContext : SynchronizationContext, IDisposable
{
    private readonly BlockingCollection<(SendOrPostCallback Callback, object? State)> _queue = new();

    public int Thread { get; } = Environment.CurrentManagedThreadId;

    public override void Post(SendOrPostCallback d, object? state)
    {
        // A straggler after the body has ended has nowhere to run
        try
        {
            _queue.Add((d, state));
        }
        catch (InvalidOperationException) { }
    }

    /// <summary>Runs the body on this thread and pumps its posts until it ends; a body that never ends fails after a minute.</summary>
    public static void Run(Func<PumpContext, Task> body)
    {
        var previous = Current;
        using var context = new PumpContext();
        using var patience = new CancellationTokenSource(TimeSpan.FromMinutes(1));
        SetSynchronizationContext(context);
        try
        {
            var task = body(context);
            task.ContinueWith(
                _ => context._queue.CompleteAdding(),
                CancellationToken.None,
                TaskContinuationOptions.ExecuteSynchronously,
                TaskScheduler.Default
            );
            foreach (var (callback, state) in context._queue.GetConsumingEnumerable(patience.Token))
            {
                callback(state);
            }

            task.GetAwaiter().GetResult();
        }
        finally
        {
            SetSynchronizationContext(previous);
        }
    }

    public void Dispose() => _queue.Dispose();
}

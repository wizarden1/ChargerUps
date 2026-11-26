namespace ChargerUps.Gui.ViewModels.Shell;

/// <summary>
/// Reports on the context it was created on (the UI thread in the app), or at once when there is none (tests).
/// Progress&lt;T&gt; would post to the thread pool without a context and let a test assert before the report lands.
/// </summary>
public sealed class UiProgress<T>(Action<T> handler) : IProgress<T>
{
    private readonly SynchronizationContext? _context = SynchronizationContext.Current;
    private readonly int _thread = Environment.CurrentManagedThreadId;

    public void Report(T value)
    {
        if (_context is null || Environment.CurrentManagedThreadId == _thread)
        {
            handler(value);
        }
        else
        {
            _context.Post(_ => handler(value), null);
        }
    }
}

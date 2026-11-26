namespace ChargerUps.Gui.Tests;

/// <summary>A context that only counts what is posted to it, so a test can see whether the log went through it.</summary>
internal sealed class CountingContext : SynchronizationContext
{
    public int Posts { get; private set; }

    public override void Post(SendOrPostCallback d, object? state) => Posts++;
}

namespace ChargerUps.Gui.ViewModels.Shell;

/// <summary>A line test: how many requests went out and how long each answered one took.</summary>
public sealed record LineTestResult(int Count, IReadOnlyList<TimeSpan> Times)
{
    public int Answered => Times.Count;
    public int Lost => Count - Answered;

    /// <summary>Rounded down, as the square is: 100 only with nothing lost.</summary>
    public int Percent => Count == 0 ? 0 : Answered * 100 / Count;

    public TimeSpan Fastest => Times.Min();
    public TimeSpan Average => TimeSpan.FromTicks((long)Times.Average(t => t.Ticks));
    public TimeSpan Slowest => Times.Max();
}

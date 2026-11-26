namespace ChargerUps.Shared.Device;

/// <summary>
/// A driver that can judge its line: the share of recent requests answered at the first try, and single requests
/// for a test on demand. Optional: a driver with no line to judge leaves it out.
/// </summary>
public interface ILineHealth
{
    /// <summary>How many recent requests <see cref="LineQuality"/> covers; a test of that many replaces them all.</summary>
    int LineWindow { get; }

    /// <summary>Percent, rounded down; null until the line has carried a request.</summary>
    int? LineQuality { get; }

    /// <summary>Raised on whatever thread made the request.</summary>
    event EventHandler<int?>? LineQualityChanged;

    /// <summary>One request with no retry, counted in <see cref="LineQuality"/> even when lost: the answer time, or null.</summary>
    Task<TimeSpan?> ProbeLineAsync(CancellationToken cancellationToken = default);
}

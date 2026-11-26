using System.Diagnostics;
using ChargerUps.ModbusMap.Map;
using ChargerUps.Shared.Device;
using ChargerUps.Shared.Lines;

namespace ChargerUps.ModbusMap.Driver;

/// <summary>
/// Knows whether the device answers: every exchange reports to it, and while it runs it asks the device itself
/// once the line has been quiet for an interval. A port that failed is opened again on each check until it opens.
/// </summary>
internal sealed class LinkKeeper(IRegisterLine line, int address, MapRef probe) : IDisposable
{
    private readonly Lock _gate = new();
    private long _lastAnswer = Stopwatch.GetTimestamp();
    private bool _portFailed;
    private CancellationTokenSource? _cts;

    private TimeSpan _interval = TimeSpan.FromSeconds(5);

    /// <summary>A new interval applies at once: a running loop starts over with it.</summary>
    public TimeSpan Interval
    {
        get => _interval;
        set
        {
            _interval = value;
            if (Running)
            {
                Stop();
                Start();
            }
        }
    }
    public LinkState State { get; private set; } = LinkState.Up;
    public bool Running => _cts is not null;

    public event EventHandler<LinkState>? Changed;

    public void Start()
    {
        if (_cts is not null)
        {
            return;
        }
        _cts = new CancellationTokenSource();
        _ = LoopAsync(_cts.Token);
    }

    public void Stop()
    {
        _cts?.Cancel();
        _cts?.Dispose();
        _cts = null;
    }

    public void Dispose() => Stop();

    public void Answered()
    {
        _lastAnswer = Stopwatch.GetTimestamp();
        _portFailed = false;
        Set(LinkState.Up);
    }

    public void Silent() => Set(LinkState.Down);

    public void PortFailed()
    {
        _portFailed = true;
        Set(LinkState.Down);
    }

    /// <summary>One check, as the loop makes it: nothing while the line has just carried an answer.</summary>
    internal async Task CheckAsync(CancellationToken cancellationToken)
    {
        if (State == LinkState.Up && Stopwatch.GetElapsedTime(_lastAnswer) < Interval)
        {
            return;
        }
        try
        {
            if (_portFailed)
            {
                await line.ReopenAsync(cancellationToken).ConfigureAwait(false);
            }
            // The first identity register: any answer, a refusal included, means the device is there
            await line.ReadAsync(address, [probe], retries: 0, cancellationToken).ConfigureAwait(false);
            Answered();
        }
        catch (LineException e) when (e.Fault == LineFault.Refused)
        {
            Answered();
        }
        catch (TimeoutException)
        {
            Silent();
        }
        catch (LineException)
        {
            PortFailed();
        }
    }

    private async Task LoopAsync(CancellationToken cancellationToken)
    {
        try
        {
            while (true)
            {
                await Task.Delay(Interval, cancellationToken).ConfigureAwait(false);
                await CheckAsync(cancellationToken).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { }
    }

    private void Set(LinkState state)
    {
        lock (_gate)
        {
            if (State == state)
            {
                return;
            }
            State = state;
        }
        Changed?.Invoke(this, state);
    }
}

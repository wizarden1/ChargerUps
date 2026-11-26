using System.Diagnostics;
using ChargerUps.Can.Sbp;
using ChargerUps.Can.Serial;
using ChargerUps.Shared.Lines;

namespace ChargerUps.Can;

/// <summary>
/// One CAN line, whatever bridges it to the computer: one request at a time, at least MinInterval between request
/// starts, asked again when nobody answers. What the frames mean is the caller's; the line only finds the answer.
/// Requests run synchronously, as on the Modbus line: the async methods run them on a pool thread.
/// </summary>
public sealed class CanLine : IDisposable, IAsyncDisposable
{
    // The SBP-001's own program gives each command it does not answer 250 ms
    private static readonly TimeSpan SbpSettle = TimeSpan.FromMilliseconds(250);

    // A live NPB-1700 answered within 72 ms; a slower answer is asked for again, not lost
    private static readonly TimeSpan DefaultTimeout = TimeSpan.FromMilliseconds(200);

    private readonly Lock _gate = new();
    private readonly TimeSpan _timeout;
    private readonly TimeSpan _minInterval;
    private readonly TimeSpan _settle;
    private readonly Stopwatch _sinceLast = new();

    // Null on a simulated line: nothing there to open again
    private readonly Func<IBytePort>? _open;

    private IBytePort _port;
    private SbpBridge _bridge;

    private CanLine(
        IBytePort port,
        SbpBridge bridge,
        Func<IBytePort>? open,
        TimeSpan settle,
        TimeSpan timeout,
        TimeSpan minInterval
    )
    {
        Name = port.Name;
        _port = port;
        _bridge = bridge;
        _open = open;
        _settle = settle;
        _timeout = timeout;
        _minInterval = minInterval;
    }

    public string Name { get; }

    /// <summary>What carries the frames, as it names itself: "SBP-001 REV 01.3".</summary>
    public string Bridge => $"SBP-001 {_bridge.Firmware}";

    /// <summary>How the last requests went; as on the Modbus line, one lost for good is not counted.</summary>
    public LineQuality Quality { get; } = new();

    /// <summary>The SBP-001 on a COM port, set to the CAN bus; closing the line sets it back to UART.</summary>
    /// <param name="timeout">How long an answer is waited for; past it, silence.</param>
    public static CanLine OpenSbp(string portName, TimeSpan? timeout = null, TimeSpan minInterval = default)
    {
        var wait = timeout ?? DefaultTimeout;
        IBytePort OpenPort() => new SerialBytePort(portName, SbpBridge.BaudRate, wait);
        var port = Open(portName, OpenPort);
        return Start(port, new SbpBridge(port, SbpSettle), OpenPort, SbpSettle, wait, minInterval);
    }

    /// <summary>Some ports take seconds to open, and the bridge a second to set up: off the caller's thread.</summary>
    public static Task<CanLine> OpenSbpAsync(
        string portName,
        TimeSpan? timeout = null,
        TimeSpan minInterval = default,
        CancellationToken cancellationToken = default
    ) => Task.Run(() => OpenSbp(portName, timeout, minInterval), cancellationToken);

    /// <summary>A line to an emulated SBP-001 whose bus holds a node: a frame in, its answer or null (silence) out.</summary>
    public static CanLine OpenSimulated(Func<CanFrame, CanFrame?> node) => OpenSimulated(new SbpEmulator(node));

    internal static CanLine OpenSimulated(SbpEmulator emulator)
    {
        var port = new SimulatedBytePort(emulator.Answer);
        return Start(port, new SbpBridge(port, TimeSpan.Zero), null, TimeSpan.Zero, TimeSpan.Zero, TimeSpan.Zero);
    }

    /// <summary>
    /// Sends a frame and returns the first frame <paramref name="isAnswer"/> takes; any other passes by. Asked again on
    /// silence or a garbled answer; silence to the end is a TimeoutException.
    /// </summary>
    public CanFrame Request(CanFrame request, Func<CanFrame, bool> isAnswer, int retries = 2) =>
        Transact(request, isAnswer, retries, countLost: false);

    public Task<CanFrame> RequestAsync(
        CanFrame request,
        Func<CanFrame, bool> isAnswer,
        int retries = 2,
        CancellationToken cancellationToken = default
    ) => Task.Run(() => Request(request, isAnswer, retries), cancellationToken);

    /// <summary>
    /// One request, not asked again, for a line test: the time it took. Counted in Quality even when lost; silence is a
    /// TimeoutException.
    /// </summary>
    public TimeSpan Ping(CanFrame request, Func<CanFrame, bool> isAnswer)
    {
        var watch = Stopwatch.StartNew();
        Transact(request, isAnswer, retries: 0, countLost: true);
        return watch.Elapsed;
    }

    public Task<TimeSpan> PingAsync(
        CanFrame request,
        Func<CanFrame, bool> isAnswer,
        CancellationToken cancellationToken = default
    ) => Task.Run(() => Ping(request, isAnswer), cancellationToken);

    /// <summary>The port closed and opened from scratch, the bridge set up again: as after its adapter came back.</summary>
    public void Reopen()
    {
        if (_open is null)
        {
            return;
        }
        lock (_gate)
        {
            CloseQuietly(_port);
            var port = Open(Name, _open);
            var bridge = new SbpBridge(port, _settle);
            try
            {
                Run(Name, bridge.Start);
            }
            catch
            {
                CloseQuietly(port);
                throw;
            }
            (_port, _bridge) = (port, bridge);
        }
    }

    public Task ReopenAsync(CancellationToken cancellationToken = default) => Task.Run(Reopen, cancellationToken);

    /// <summary>A frame nobody answers, such as a write the device does not confirm: read the value back to check it.</summary>
    public void Send(CanFrame frame)
    {
        lock (_gate)
        {
            KeepInterval();
            Run(Name, () => _bridge.Send(frame));
        }
    }

    public Task SendAsync(CanFrame frame, CancellationToken cancellationToken = default) =>
        Task.Run(() => Send(frame), cancellationToken);

    /// <summary>Waits for the request on the line, sets the bridge back to UART and lets the port go.</summary>
    public void Dispose()
    {
        lock (_gate)
        {
            try
            {
                _bridge.Stop();
            }
            // A hung bridge or a pulled-out adapter cannot be set back; an error here would hide the one that led here
            catch (Exception e) when (e is CanLineException || IsPortFailure(e)) { }
            CloseQuietly(_port);
        }
    }

    public async ValueTask DisposeAsync() => await Task.Run(Dispose).ConfigureAwait(false);

    // The bridge set up for the bus, or the port let go of again
    private static CanLine Start(
        IBytePort port,
        SbpBridge bridge,
        Func<IBytePort>? open,
        TimeSpan settle,
        TimeSpan timeout,
        TimeSpan minInterval
    )
    {
        try
        {
            Run(port.Name, bridge.Start);
            return new CanLine(port, bridge, open, settle, timeout, minInterval);
        }
        catch
        {
            CloseQuietly(port);
            throw;
        }
    }

    private CanFrame Transact(CanFrame request, Func<CanFrame, bool> isAnswer, int retries, bool countLost)
    {
        lock (_gate)
        {
            for (var attempt = 0; ; attempt++)
            {
                KeepInterval();
                try
                {
                    var answer = Run(Name, () =>
                    {
                        _bridge.Discard();
                        _bridge.Send(request);
                        return Await(isAnswer);
                    });
                    Quality.Count(attempt, answered: true);
                    return answer;
                }
                // Nobody answered or the answer was garbled: ask again
                catch (Exception e) when ((e is TimeoutException or InvalidDataException) && attempt < retries) { }
                catch (Exception e) when (e is TimeoutException or InvalidDataException)
                {
                    // A request lost for good is as often the device's absence as the line's fault: only a test counts it
                    if (countLost)
                    {
                        Quality.Count(attempt + 1, answered: false);
                    }
                    if (e is InvalidDataException)
                    {
                        throw new CanLineException(LineFault.Garbled, Name, e.Message, e);
                    }
                    throw;
                }
            }
        }
    }

    private static IBytePort Open(string portName, Func<IBytePort> open)
    {
        try
        {
            return open();
        }
        catch (Exception e) when (IsPortFailure(e) || e is ArgumentException)
        {
            throw new CanLineException(LineFault.CannotOpen, portName, e.Message, e);
        }
    }

    // Frames that are not the answer pass by until the timeout
    private CanFrame Await(Func<CanFrame, bool> isAnswer)
    {
        var waited = Stopwatch.StartNew();
        while (true)
        {
            var frame = _bridge.Receive();
            if (isAnswer(frame))
            {
                return frame;
            }
            if (waited.Elapsed >= _timeout)
            {
                throw new TimeoutException($"CAN: no answer on {Name}, only other frames");
            }
        }
    }

    // A request sooner than the device's minimum pause after the last one waits for it
    private void KeepInterval()
    {
        var wait = _minInterval - _sinceLast.Elapsed;
        if (_sinceLast.IsRunning && wait > TimeSpan.Zero)
        {
            Thread.Sleep(wait);
        }
        _sinceLast.Restart();
    }

    // What the port throws when it is busy, missing or pulled out becomes the line's own failure
    private static T Run<T>(string port, Func<T> work)
    {
        try
        {
            return work();
        }
        catch (Exception e) when (IsPortFailure(e))
        {
            throw new CanLineException(LineFault.PortFailed, port, e.Message, e);
        }
    }

    private static void Run(string port, Action work) => Run(port, () =>
        {
            work();
            return true;
        });

    // A port that failed may fail to close too
    private static void CloseQuietly(IBytePort port)
    {
        try
        {
            port.Dispose();
        }
        catch (Exception e) when (IsPortFailure(e)) { }
    }

    // What SerialPort throws when the port is busy, missing or pulled out
    private static bool IsPortFailure(Exception e) =>
        e is IOException or UnauthorizedAccessException or InvalidOperationException;
}

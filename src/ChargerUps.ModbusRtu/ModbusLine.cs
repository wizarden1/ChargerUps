using System.Diagnostics;
using System.IO.Ports;
using ChargerUps.Shared.Lines;
using FluentModbus;

namespace ChargerUps.ModbusRtu;

/// <summary>
/// One Modbus line, whatever carries it: one request at a time, at least MinInterval between request starts
/// (DRS wants 50 ms), repeated when nobody answers, with <see cref="Quality"/> keeping how the attempts went.
/// Frames, CRC and exception replies are FluentModbus's job, so a new transport is one more Open method over its client.
/// Requests run synchronously on purpose: SerialPort's async reads ignore ReadTimeout, so the async
/// methods run the synchronous ones on a pool thread instead.
/// </summary>
public sealed class ModbusLine : IDisposable, IAsyncDisposable
{
    private readonly ModbusClient _client;
    private readonly Action _close;
    private readonly Lock _gate = new();
    private readonly TimeSpan _minInterval;
    private readonly Stopwatch _sinceLast = new();

    // Null on a simulated line: nothing there to open again
    private readonly Action? _reopen;

    // Each client closes its own way: a serial port closes, a socket disconnects
    private ModbusLine(ModbusClient client, string name, TimeSpan minInterval, Action close, Action? reopen = null)
    {
        _client = client;
        Name = name;
        _minInterval = minInterval;
        _close = close;
        _reopen = reopen;
    }

    public string Name { get; }

    public LineQuality Quality { get; } = new();

    public static ModbusLine OpenSerial(
        string portName,
        SerialSettings settings,
        TimeSpan minInterval,
        TimeSpan? timeout = null
    )
    {
        var ms = (int)(timeout ?? TimeSpan.FromMilliseconds(300)).TotalMilliseconds;
        var client = new ModbusRtuClient
        {
            BaudRate = settings.BaudRate,
            Parity = settings.Parity switch
            {
                LineParity.Even => Parity.Even,
                LineParity.Odd => Parity.Odd,
                _ => Parity.None,
            },
            StopBits = settings.StopBits switch
            {
                1 => StopBits.One,
                2 => StopBits.Two,
                _ => throw new ArgumentOutOfRangeException(
                    nameof(settings),
                    $"{settings.StopBits} stop bits: a line has 1 or 2"
                ),
            },
            ReadTimeout = ms,
            WriteTimeout = ms,
        };
        Connect(client, portName);
        return new ModbusLine(client, portName, minInterval, client.Close, () =>
        {
            CloseQuietly(client.Close);
            Connect(client, portName);
        });
    }

    /// <summary>The port closed and opened from scratch, as after its USB adapter came back.</summary>
    public void Reopen()
    {
        if (_reopen is null)
        {
            return;
        }
        lock (_gate)
        {
            _reopen();
        }
    }

    public Task ReopenAsync(CancellationToken cancellationToken = default) => Task.Run(Reopen, cancellationToken);

    /// <summary>Some ports take seconds to open: off the caller's thread, like the requests.</summary>
    public static Task<ModbusLine> OpenSerialAsync(
        string portName,
        SerialSettings settings,
        TimeSpan minInterval,
        TimeSpan? timeout = null,
        CancellationToken cancellationToken = default
    ) => Task.Run(() => OpenSerial(portName, settings, minInterval, timeout), cancellationToken);

    /// <summary>A line whose far end is a responder (an emulator): request frame in, reply frame or null (silence) out.</summary>
    /// <param name="gone">True while the far end is unplugged: closing then fails as a real port does.</param>
    public static ModbusLine OpenSimulated(
        Func<byte[], byte[]?> responder,
        TimeSpan minInterval = default,
        Func<bool>? gone = null
    )
    {
        var client = new ModbusRtuClient();
        client.Initialize(new SimulatedSerialPort(responder, gone), ModbusEndianness.BigEndian);
        return new ModbusLine(client, "simulated", minInterval, client.Close);
    }

    public ushort[] ReadRegisters(
        byte slaveId,
        ushort address,
        ushort count,
        RegisterTable table = RegisterTable.Holding,
        int retries = 2
    ) => Transact(Function(table), address, retries, () => Read(slaveId, address, count, table));

    /// <summary>
    /// One register read once, for a line test: the time the exchange took, or a TimeoutException.
    /// Counted in <see cref="Quality"/> even when lost; a refusal is an answer too.
    /// </summary>
    public TimeSpan Ping(byte slaveId, ushort address, RegisterTable table = RegisterTable.Holding)
    {
        var watch = new Stopwatch();
        try
        {
            return Transact(
                Function(table),
                address,
                0,
                () =>
                {
                    watch.Restart();
                    Read(slaveId, address, 1, table);
                    return watch.Elapsed;
                },
                countLost: true
            );
        }
        catch (ModbusDeviceException)
        {
            return watch.Elapsed;
        }
    }

    public Task<TimeSpan> PingAsync(
        byte slaveId,
        ushort address,
        RegisterTable table = RegisterTable.Holding,
        CancellationToken cancellationToken = default
    ) => Task.Run(() => Ping(slaveId, address, table), cancellationToken);

    public void WriteRegister(byte slaveId, ushort address, ushort value, int retries = 2) =>
        Transact(6, address, retries, () =>
        {
            _client.WriteSingleRegister(slaveId, address, value);
            return true;
        });

    public Task<ushort[]> ReadRegistersAsync(
        byte slaveId,
        ushort address,
        ushort count,
        RegisterTable table = RegisterTable.Holding,
        int retries = 2,
        CancellationToken cancellationToken = default
    ) => Task.Run(() => ReadRegisters(slaveId, address, count, table, retries), cancellationToken);

    public Task WriteRegisterAsync(
        byte slaveId,
        ushort address,
        ushort value,
        int retries = 2,
        CancellationToken cancellationToken = default
    ) => Task.Run(() => WriteRegister(slaveId, address, value, retries), cancellationToken);

    /// <summary>Waits for the request on the line: a port is not closed under it.</summary>
    public void Dispose()
    {
        lock (_gate)
        {
            CloseQuietly(_close);
        }
    }

    // A port that failed (a busy driver, an adapter pulled out) may fail to close too. Letting go of it is all
    // that is left, and an error here would hide the one that brought us here
    private static void CloseQuietly(Action close)
    {
        try
        {
            close();
        }
        catch (Exception e) when (IsPortFailure(e)) { }
    }

    public async ValueTask DisposeAsync() => await Task.Run(Dispose).ConfigureAwait(false);

    private static int Function(RegisterTable table) => table == RegisterTable.Holding ? 3 : 4;

    private ushort[] Read(byte slaveId, ushort address, ushort count, RegisterTable table)
    {
        var words =
            table == RegisterTable.Holding
                ? _client.ReadHoldingRegisters<ushort>(slaveId, address, count)
                : _client.ReadInputRegisters<ushort>(slaveId, address, count);
        if (words.Length != count)
        {
            throw new InvalidDataException($"Modbus: asked for {count} registers, got {words.Length}");
        }

        return words.ToArray();
    }

    // A request lost for good is as often the device's absence as the line's fault, so only a test counts it
    private T Transact<T>(int function, int address, int retries, Func<T> request, bool countLost = false)
    {
        lock (_gate)
        {
            for (var attempt = 0; ; attempt++)
            {
                KeepInterval();
                try
                {
                    var result = request();
                    Quality.Count(attempt, answered: true);
                    return result;
                }
                catch (ModbusException e) when (IsRefusal(e))
                {
                    Quality.Count(attempt, answered: true);
                    throw new ModbusDeviceException((int)e.ExceptionCode, function, address, e);
                }
                catch (Exception e) when (e is TimeoutException or InvalidDataException or ModbusException)
                {
                    if (attempt < retries)
                    {
                        // Nobody answered, a gateway's device did not, or the answer was garbled: ask again
                        continue;
                    }
                    if (countLost)
                    {
                        Quality.Count(attempt + 1, answered: false);
                    }
                    if (e is TimeoutException)
                    {
                        throw;
                    }
                    throw Unanswered(e);
                }
                catch (Exception e) when (IsPortFailure(e))
                {
                    throw new ModbusLineException(LineFault.PortFailed, Name, e.Message, e);
                }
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

    private static void Connect(ModbusRtuClient client, string portName)
    {
        try
        {
            client.Connect(portName, ModbusEndianness.BigEndian);
        }
        catch (Exception e) when (IsPortFailure(e) || e is ArgumentException)
        {
            throw new ModbusLineException(LineFault.CannotOpen, portName, e.Message, e);
        }
    }

    // The device itself said no; codes 10 and 11 come from a gateway whose device did not answer
    private static bool IsRefusal(ModbusException e) => (int)e.ExceptionCode is >= 1 and <= 8;

    // A gateway whose device did not answer is silence, as on a direct line; anything else stayed garbled
    private Exception Unanswered(Exception e) =>
        e
            is ModbusException
            {
                ExceptionCode: ModbusExceptionCode.GatewayPathUnavailable
                    or ModbusExceptionCode.GatewayTargetDeviceFailedToRespond,
            } gateway
            ? new TimeoutException($"Modbus gateway: {gateway.ExceptionCode}", e)
            : new ModbusLineException(LineFault.Garbled, Name, e.Message, e);

    // What SerialPort throws when the port is busy, missing or pulled out
    private static bool IsPortFailure(Exception e) =>
        e is IOException or UnauthorizedAccessException or InvalidOperationException;
}

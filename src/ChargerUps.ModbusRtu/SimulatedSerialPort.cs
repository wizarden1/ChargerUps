using FluentModbus;

namespace ChargerUps.ModbusRtu;

/// <summary>A serial port that hands each request to a responder instead of a wire; no reply reads as a timeout.</summary>
/// <param name="gone">True while the far end is unplugged: then closing fails the way a real port does.</param>
internal sealed class SimulatedSerialPort(Func<byte[], byte[]?> responder, Func<bool>? gone = null)
    : IModbusRtuSerialPort
{
    private byte[] _reply = [];
    private int _offset;

    public string PortName => "simulated";

    public bool IsOpen { get; private set; }

    public void Open() => IsOpen = true;

    public void Close()
    {
        IsOpen = false;
        if (gone?.Invoke() == true)
        {
            throw new UnauthorizedAccessException("Access to the path is denied.");
        }
    }

    public void Write(byte[] buffer, int offset, int count)
    {
        _reply = responder(buffer.AsSpan(offset, count).ToArray()) ?? [];
        _offset = 0;
    }

    public int Read(byte[] buffer, int offset, int count)
    {
        if (_offset >= _reply.Length)
        {
            throw new TimeoutException("Modbus: no answer on the simulated line");
        }

        var n = Math.Min(count, _reply.Length - _offset);
        Array.Copy(_reply, _offset, buffer, offset, n);
        _offset += n;
        return n;
    }

    public Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken token)
    {
        Write(buffer, offset, count);
        return Task.CompletedTask;
    }

    public Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken token) =>
        Task.FromResult(Read(buffer, offset, count));
}

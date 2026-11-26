using System.IO.Ports;

namespace ChargerUps.Can.Serial;

/// <summary>A COM port, 8N1 at the speed given; a read waits as long as the timeout for its first byte.</summary>
internal sealed class SerialBytePort : IBytePort
{
    private readonly SerialPort _port;

    public SerialBytePort(string name, int baudRate, TimeSpan timeout)
    {
        var ms = (int)timeout.TotalMilliseconds;
        _port = new SerialPort(name, baudRate, Parity.None, 8, StopBits.One) { ReadTimeout = ms, WriteTimeout = ms };
        try
        {
            _port.Open();
        }
        catch
        {
            _port.Dispose();
            throw;
        }
    }

    public string Name => _port.PortName;

    public void Write(byte[] bytes) => _port.Write(bytes, 0, bytes.Length);

    public int Read(byte[] buffer, int offset, int count) => _port.Read(buffer, offset, count);

    public void Discard() => _port.DiscardInBuffer();

    public void Dispose() => _port.Dispose();
}

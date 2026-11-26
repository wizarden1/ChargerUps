namespace ChargerUps.Can.Serial;

/// <summary>A port whose far end is a function: what is written goes to it, its answer waits to be read.</summary>
internal sealed class SimulatedBytePort(Func<byte[], byte[]> farEnd) : IBytePort
{
    private readonly Queue<byte> _answer = new();

    public string Name => "simulated";

    public void Write(byte[] bytes)
    {
        foreach (var b in farEnd(bytes))
        {
            _answer.Enqueue(b);
        }
    }

    public int Read(byte[] buffer, int offset, int count)
    {
        if (_answer.Count == 0)
        {
            throw new TimeoutException("No answer on the simulated port");
        }
        var n = 0;
        while (n < count && _answer.TryDequeue(out var b))
        {
            buffer[offset + n] = b;
            n++;
        }
        return n;
    }

    public void Discard() => _answer.Clear();

    public void Dispose() { }
}

namespace ChargerUps.Can.Serial;

/// <summary>The bytes of a serial port, real or simulated: what a bridge on it is sent and what it answers.</summary>
internal interface IBytePort : IDisposable
{
    string Name { get; }

    void Write(byte[] bytes);

    /// <summary>At least one byte, or a TimeoutException when none comes in time.</summary>
    int Read(byte[] buffer, int offset, int count);

    /// <summary>Drops what came unasked, so the next read starts at the next answer.</summary>
    void Discard();
}

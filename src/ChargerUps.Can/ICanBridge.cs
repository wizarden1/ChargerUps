namespace ChargerUps.Can;

/// <summary>
/// A CAN adapter at work, open and owned by one line: frames in, frames out. How it speaks to the computer, a serial
/// port or a driver of its own, is its business; a new adapter is one more class and a word in <see cref="CanAdapter"/>.
/// </summary>
internal interface ICanBridge : IDisposable
{
    /// <summary>As it names itself once started: "SBP-001 REV 01.3".</summary>
    string Name { get; }

    /// <summary>Sets it to the CAN bus; a CanLineException when it does not answer or is something else.</summary>
    void Start();

    /// <summary>Leaves it as its own program does, free for the next one.</summary>
    void Stop();

    void Send(CanFrame frame);

    /// <summary>The next frame from the bus; a TimeoutException when none comes, InvalidDataException when it is not one.</summary>
    CanFrame Receive();

    /// <summary>Drops what came unasked, so the next frame received is a new one.</summary>
    void Discard();
}

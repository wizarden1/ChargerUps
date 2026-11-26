using System.Globalization;

namespace ChargerUps.Can;

/// <summary>A CAN 2.0B frame: a 29-bit identifier and up to eight data bytes.</summary>
public sealed class CanFrame
{
    public const uint MaxId = 0x1FFF_FFFF;
    public const int MaxData = 8;

    private readonly byte[] _data;

    public CanFrame(uint id, ReadOnlySpan<byte> data)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan(id, MaxId);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(data.Length, MaxData, nameof(data));
        Id = id;
        _data = data.ToArray();
    }

    public uint Id { get; }

    public ReadOnlyMemory<byte> Data => _data;

    /// <summary>For logs and tests: the identifier, the length and the data, in hex.</summary>
    public override string ToString() =>
        $"{Id.ToString("X8", CultureInfo.InvariantCulture)} [{_data.Length}] {Hex.Of(_data)}".TrimEnd();
}

using ChargerUps.Can;
using ChargerUps.ModbusMap.Map;
using ChargerUps.ModbusMap.Schema;
using ChargerUps.Shared.Lines;

namespace ChargerUps.ModbusMap.Driver;

/// <summary>
/// A CAN line under the map logic, as the map's transport.can and the registers' can codes describe it: one request
/// per register, its code first in the frame and again in the answer, then the value. A write gets no answer.
/// </summary>
internal sealed class CanRegisterLine(CanLine line, MapCanLine can, string settings) : IRegisterLine
{
    private readonly bool _littleEndian = CanCodec.IsLittleEndian(can);

    public string Name => line.Name;

    public string Settings => settings;

    public MapBus Bus => MapBus.Can;

    public LineQuality Quality => line.Quality;

    public async Task<Dictionary<string, ushort[]>> ReadAsync(
        int address,
        IEnumerable<MapRef> refs,
        int retries,
        CancellationToken cancellationToken
    )
    {
        var words = new Dictionary<string, ushort[]>(StringComparer.OrdinalIgnoreCase);
        foreach (var r in refs.DistinctBy(r => r.Register, StringComparer.OrdinalIgnoreCase))
        {
            var answer = await line.RequestAsync(
                    Ask(address, r),
                    f => IsAnswer(f, address, r),
                    retries,
                    cancellationToken
                )
                .ConfigureAwait(false);
            words[r.Register] = Words(r, answer);
        }
        return words;
    }

    public Task WriteAsync(int address, MapRef register, ushort word, CancellationToken cancellationToken)
    {
        var command = Command(register);
        byte[] data =
        [
            .. CanCodec.CodeBytes(command.Code, _littleEndian),
            .. CanCodec.ToBytes(register.Reg, [word], command.Bytes, _littleEndian),
        ];
        return line.SendAsync(new CanFrame(CanCodec.Id(can.MessageId.FromMaster, address), data), cancellationToken);
    }

    public Task<TimeSpan> PingAsync(int address, MapRef probe, CancellationToken cancellationToken) =>
        line.PingAsync(Ask(address, probe), f => IsAnswer(f, address, probe), cancellationToken);

    public Task ReopenAsync(CancellationToken cancellationToken) => line.ReopenAsync(cancellationToken);

    public ValueTask DisposeAsync() => line.DisposeAsync();

    // A read is the code alone
    private CanFrame Ask(int address, MapRef r) =>
        new(CanCodec.Id(can.MessageId.FromMaster, address), CanCodec.CodeBytes(Command(r).Code, _littleEndian));

    private bool IsAnswer(CanFrame frame, int address, MapRef r) =>
        frame.Id == CanCodec.Id(can.MessageId.FromDevice, address)
        && frame.Data.Length >= 2
        && CanCodec.Code(frame.Data.Span, _littleEndian) == Command(r).Code;

    // A value of another length than the map says is the map's mistake or the device's: a garbled answer, not a guess
    private ushort[] Words(MapRef r, CanFrame answer)
    {
        var value = answer.Data.Span[2..];
        var expected = Command(r).Bytes;
        if (value.Length != expected)
        {
            throw new LineException(
                LineFault.Garbled,
                Name,
                $"{r.Register}: {value.Length} value bytes, the map says {expected}"
            );
        }
        return CanCodec.ToWords(r.Reg, value, _littleEndian);
    }

    private static MapCanCommand Command(MapRef r) =>
        r.Reg.Can ?? throw new InvalidOperationException($"{r.Register} has no CAN code in the map");
}
